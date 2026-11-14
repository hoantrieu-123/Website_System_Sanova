using System.Data;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Reconciliation;

public static class ReconResults
{
    public const string Matched = "MATCHED";
    public const string Mismatch = "MISMATCH";
    public const string InsufficientData = "INSUFFICIENT_DATA";
}

public static class ReconKinds
{
    public const string BoxBalance = "BOX_BALANCE";
    public const string ReceiptMovements = "RECEIPT_MOVEMENTS";
    public const string LocationOccupancy = "LOCATION_OCCUPANCY";
    public const string Scope = "SCOPE";
}

public sealed record ReconciliationRequest(DateOnly From, DateOnly To, Guid? LocationId, Guid? ProductId, Guid? BatchId);
public sealed record ReconciliationItemDto(Guid Id, string Kind, Guid? BoxId, string? BoxCode, Guid? LocationId, string? LocationCode,
    Guid? ProductId, Guid? ReceiptId, string? ReceiptNumber, int? ReferencePcs, int? ComputedPcs, int? DeltaPcs, string Result, string Detail,
    string? Cause, string? Note, string? Resolution);
public sealed record ReconciliationRunDto(Guid Id, Guid WarehouseId, DateOnly From, DateOnly To, Guid? LocationId, Guid? ProductId, Guid? BatchId,
    long Watermark, string Status, int Version, DateTimeOffset CreatedAt, string CreatedByName, DateTimeOffset? SavedAt, string? SavedByName,
    int MatchedCount, int MismatchCount, int InsufficientCount, bool ScopeComplete, List<ReconciliationItemDto> Items);
public sealed record ReconciliationNote(Guid ItemId, string? Cause, string? Note, string? Resolution);
public sealed record SaveReconciliationRequest(int Version, List<ReconciliationNote> Items);

/// <summary>
/// UC-005: so sánh số dư lưu (projection) với số tính lại từ movement đã commit; kiểm tra mỗi phiếu commit có đúng movement.
/// Không nhập số đếm kiểm kê; lưu kết quả chỉ ghi nguyên nhân/ghi chú, KHÔNG đổi tồn.
/// </summary>
public sealed class ReconciliationService(SanovaDbContext db, TimeProvider clock, ReceiptQueries receipts)
{
    public async Task<ReconciliationRunDto> CreateAsync(UserContext user, Guid wid, ReconciliationRequest req, CancellationToken ct)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
        if (req.From > req.To) throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.InvalidDate, "Khoảng ngày không hợp lệ.");
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var w = await db.Warehouses.AsNoTracking().FirstAsync(x => x.Id == wid, ct);
        var watermark = await db.WarehouseChangeCounters.AsNoTracking().Where(c => c.WarehouseId == wid).Select(c => (long?)c.LastSeq).FirstOrDefaultAsync(ct) ?? 0;
        var complete = w.LedgerStartDate is { } ledger && req.From > ledger;
        var run = new ReconciliationRun
        {
            Id = Guid.NewGuid(), WarehouseId = wid, CreatedBy = user.UserId, CreatedAt = now, FromDate = req.From, ToDate = req.To,
            LocationId = req.LocationId, ProductId = req.ProductId, BatchId = req.BatchId, Watermark = watermark, Status = "DRAFT", Version = 1,
            ScopeComplete = complete,
        };
        var items = new List<ReconciliationItem>();
        if (!complete)
        {
            items.Add(new ReconciliationItem
            {
                Id = Guid.NewGuid(), RunId = run.Id, Kind = ReconKinds.Scope, Result = ReconResults.InsufficientData,
                Detail = w.LedgerStartDate is { } l
                    ? $"Phạm vi bắt đầu trước/đúng mốc chuyển đổi {l:dd/MM/yyyy}: tồn đầu kỳ chưa đủ căn cứ, không suy ra chênh lệch."
                    : "Kho chưa có mốc tồn đầu kỳ được xác nhận.",
            });
        }

        // 1) Số dư từng box: projection so với tổng movement.
        var boxScope = db.Boxes.AsNoTracking().Where(b => b.WarehouseId == wid);
        if (req.ProductId is { } pid) boxScope = boxScope.Where(b => b.ProductId == pid);
        if (req.BatchId is { } bid) boxScope = boxScope.Where(b => b.BatchId == bid);
        var inScope = boxScope.Where(b =>
            db.StockMovements.Any(m => m.BoxId == b.Id && m.BusinessDate >= req.From && m.BusinessDate <= req.To &&
                                       (req.LocationId == null || m.LocationId == req.LocationId)) ||
            db.BoxStates.Any(s => s.BoxId == b.Id && s.PhysicalState == BoxStates.OnShelf && (req.LocationId == null || s.CurrentLocationId == req.LocationId)));
        var rows = await (from b in inScope
                          join s in db.BoxStates.AsNoTracking() on b.Id equals s.BoxId
                          select new
                          {
                              b.Id, b.BoxCode, b.ProductId, s.OnShelfPcs, s.CurrentLocationId, s.PhysicalState,
                              Computed = db.StockMovements.Where(m => m.BoxId == b.Id).Sum(m => (int?)m.DeltaPcs) ?? 0,
                              LastLocation = db.StockMovements.Where(m => m.BoxId == b.Id && m.DeltaPcs > 0).OrderByDescending(m => m.Id)
                                  .Select(m => m.LocationId).FirstOrDefault(),
                          }).Take(5000).ToListAsync(ct);
        var locationCodes = await db.Locations.AsNoTracking().Where(l => l.WarehouseId == wid).ToDictionaryAsync(l => l.Id, l => l.Code, ct);
        foreach (var r in rows)
        {
            var locationOk = r.Computed == 0 ? r.PhysicalState != BoxStates.OnShelf : r.CurrentLocationId == r.LastLocation;
            var match = r.Computed == r.OnShelfPcs && locationOk;
            var loc = r.CurrentLocationId ?? r.LastLocation;
            items.Add(new ReconciliationItem
            {
                Id = Guid.NewGuid(), RunId = run.Id, Kind = ReconKinds.BoxBalance, BoxId = r.Id, BoxCode = r.BoxCode, ProductId = r.ProductId,
                LocationId = loc, LocationCode = loc is { } lid ? locationCodes.GetValueOrDefault(lid) : null,
                ReferencePcs = r.OnShelfPcs, ComputedPcs = r.Computed, DeltaPcs = r.OnShelfPcs - r.Computed,
                Result = match ? ReconResults.Matched : ReconResults.Mismatch,
                Detail = match ? "Số dư khớp lịch sử cập nhật."
                    : !locationOk ? "Vị trí hiện tại không khớp movement gần nhất." : "Số dư lưu khác tổng movement đã commit.",
            });
        }

        // 2) Mỗi phiếu đã commit trong kỳ phải có đúng movement theo dòng.
        var receiptQuery = db.Receipts.AsNoTracking().Where(r => r.WarehouseId == wid && r.Status == ReceiptStatuses.Synced &&
                                                                 r.BusinessDate >= req.From && r.BusinessDate <= req.To);
        if (req.ProductId is { } p2) receiptQuery = receiptQuery.Where(r => db.ReceiptLines.Any(l => l.ReceiptId == r.Id && l.ProductId == p2));
        if (req.LocationId is { } l2)
            receiptQuery = receiptQuery.Where(r => db.ReceiptLines.Any(l => l.ReceiptId == r.Id && (l.SourceLocationId == l2 || l.DestinationLocationId == l2)));
        var receiptRows = await receiptQuery.Select(r => new
        {
            r.Id, r.Type, Number = r.ServerDisplayNumber ?? r.LocalDisplayNumber,
            Expected = db.ReceiptLines.Where(l => l.ReceiptId == r.Id).Sum(l => (int?)l.ActualPcs) ?? 0,
            LineCount = db.ReceiptLines.Count(l => l.ReceiptId == r.Id),
            MovementCount = db.StockMovements.Count(m => m.ReceiptId == r.Id),
            AbsMoved = db.StockMovements.Where(m => m.ReceiptId == r.Id).Sum(m => (int?)(m.DeltaPcs < 0 ? -m.DeltaPcs : m.DeltaPcs)) ?? 0,
        }).Take(5000).ToListAsync(ct);
        foreach (var r in receiptRows)
        {
            var factor = r.Type == ReceiptTypes.Transfer ? 2 : 1;
            var ok = r.MovementCount == r.LineCount * factor && r.AbsMoved == r.Expected * factor;
            items.Add(new ReconciliationItem
            {
                Id = Guid.NewGuid(), RunId = run.Id, Kind = ReconKinds.ReceiptMovements, ReceiptId = r.Id, ReceiptNumber = r.Number,
                ReferencePcs = r.Expected * factor, ComputedPcs = r.AbsMoved, DeltaPcs = r.Expected * factor - r.AbsMoved,
                Result = ok ? ReconResults.Matched : ReconResults.Mismatch,
                Detail = ok ? "Phiếu khớp lịch sử cập nhật." : "Phiếu đã commit nhưng lịch sử cập nhật không khớp số dòng/số lượng.",
            });
        }

        // 3) Số chỗ đang dùng so với số box đang trên kệ tại vị trí.
        var occQuery = from o in db.LocationOccupancies.AsNoTracking()
                       join l in db.Locations.AsNoTracking() on o.LocationId equals l.Id
                       where o.WarehouseId == wid && (req.LocationId == null || o.LocationId == req.LocationId)
                       select new
                       {
                           o.LocationId, l.Code, o.OccupiedSlots,
                           Counted = db.BoxStates.Count(s => s.CurrentLocationId == o.LocationId && s.PhysicalState == BoxStates.OnShelf),
                       };
        foreach (var o in await occQuery.ToListAsync(ct))
        {
            if (o.OccupiedSlots == o.Counted && o.Counted == 0) continue;
            var ok = o.OccupiedSlots == o.Counted;
            items.Add(new ReconciliationItem
            {
                Id = Guid.NewGuid(), RunId = run.Id, Kind = ReconKinds.LocationOccupancy, LocationId = o.LocationId, LocationCode = o.Code,
                ReferencePcs = o.OccupiedSlots, ComputedPcs = o.Counted, DeltaPcs = o.OccupiedSlots - o.Counted,
                Result = ok ? ReconResults.Matched : ReconResults.Mismatch,
                Detail = ok ? "Số chỗ khớp số box trên kệ." : "Số chỗ đang dùng khác số box đang trên kệ.",
            });
        }

        run.MatchedCount = items.Count(i => i.Result == ReconResults.Matched);
        run.MismatchCount = items.Count(i => i.Result == ReconResults.Mismatch);
        run.InsufficientCount = items.Count(i => i.Result == ReconResults.InsufficientData);
        await tx.CommitAsync(ct);

        db.ReconciliationRuns.Add(run);
        db.ReconciliationItems.AddRange(items);
        await db.SaveChangesAsync(ct);
        return await GetAsync(user, run.Id, ct);
    }

    public async Task<ReconciliationRunDto> GetAsync(UserContext user, Guid runId, CancellationToken ct)
    {
        var run = await db.ReconciliationRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == runId, ct) ?? throw ApiException.NotFound();
        if (!user.IsTeamLeader(run.WarehouseId)) throw ApiException.Forbidden();
        var items = await db.ReconciliationItems.AsNoTracking().Where(i => i.RunId == runId)
            .OrderBy(i => i.Result == ReconResults.Matched).ThenBy(i => i.Kind).ThenBy(i => i.BoxCode).ToListAsync(ct);
        var names = await db.Users.AsNoTracking().Where(u => u.Id == run.CreatedBy || u.Id == run.SavedBy).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        return new ReconciliationRunDto(run.Id, run.WarehouseId, run.FromDate, run.ToDate, run.LocationId, run.ProductId, run.BatchId, run.Watermark,
            run.Status, run.Version, run.CreatedAt, names.GetValueOrDefault(run.CreatedBy, ""), run.SavedAt,
            run.SavedBy is { } sb ? names.GetValueOrDefault(sb) : null, run.MatchedCount, run.MismatchCount, run.InsufficientCount, run.ScopeComplete,
            items.Select(i => new ReconciliationItemDto(i.Id, i.Kind, i.BoxId, i.BoxCode, i.LocationId, i.LocationCode, i.ProductId, i.ReceiptId,
                i.ReceiptNumber, i.ReferencePcs, i.ComputedPcs, i.DeltaPcs, i.Result, i.Detail, i.Cause, i.Note, i.Resolution)).ToList());
    }

    public async Task<List<ReconciliationRunDto>> ListAsync(UserContext user, Guid wid, CancellationToken ct)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
        var ids = await db.ReconciliationRuns.AsNoTracking().Where(r => r.WarehouseId == wid).OrderByDescending(r => r.CreatedAt)
            .Select(r => r.Id).Take(20).ToListAsync(ct);
        var list = new List<ReconciliationRunDto>();
        foreach (var id in ids)
        {
            var dto = await GetAsync(user, id, ct);
            list.Add(dto with { Items = [] });
        }
        return list;
    }

    /// <summary>Lưu nguyên nhân/ghi chú; kiểm tra dữ liệu trong phạm vi chưa đổi kể từ mốc của lần chạy. Không cập nhật tồn.</summary>
    public async Task<ReconciliationRunDto> SaveAsync(UserContext user, Guid runId, SaveReconciliationRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var run = await db.ReconciliationRuns.FromSqlInterpolated($"SELECT * FROM reconciliation_runs WHERE id = {runId} FOR UPDATE").FirstOrDefaultAsync(ct)
                  ?? throw ApiException.NotFound();
        if (!user.IsTeamLeader(run.WarehouseId)) throw ApiException.Forbidden();
        if (run.Version != req.Version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Kết quả đối soát vừa được lưu bởi người khác. Tải lại để xem.");

        var changes = db.StockMovements.AsNoTracking().Where(m => m.WarehouseId == run.WarehouseId && m.ChangeSeq > run.Watermark);
        if (run.ProductId is { } pid) changes = changes.Where(m => m.ProductId == pid);
        if (run.LocationId is { } lid) changes = changes.Where(m => m.LocationId == lid);
        var changed = await changes.Select(m => m.ReceiptId).Distinct().ToListAsync(ct);
        if (changed.Count > 0)
        {
            var numbers = await db.Receipts.AsNoTracking().Where(r => changed.Contains(r.Id)).Select(r => r.ServerDisplayNumber ?? r.LocalDisplayNumber)
                .Take(10).ToListAsync(ct);
            throw ApiException.Conflict(ErrorCodes.SnapshotChanged, "Có dữ liệu mới trong phạm vi đối soát. Tải lại phần liên quan trước khi lưu.",
                new { newReceipts = numbers, count = changed.Count, watermark = run.Watermark });
        }

        var items = await db.ReconciliationItems.Where(i => i.RunId == runId).ToDictionaryAsync(i => i.Id, ct);
        foreach (var n in req.Items ?? [])
        {
            if (!items.TryGetValue(n.ItemId, out var item)) continue;
            item.Cause = Trim(n.Cause, 64);
            item.Note = Trim(n.Note, 1000);
            item.Resolution = n.Resolution is "RESOLVED" or "NEEDS_ACTION" ? n.Resolution : item.Resolution;
        }
        foreach (var item in items.Values.Where(i => i.Result != ReconResults.Matched && i.Resolution is null))
            item.Resolution = "NEEDS_ACTION";
        run.Status = "SAVED";
        run.Version++;
        run.SavedAt = clock.GetUtcNow();
        run.SavedBy = user.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(user, runId, ct);
    }

    /// <summary>Phiếu máy chủ đã nhận nhưng chưa áp dụng (bị từ chối) trong phạm vi. Không bao gồm phiếu còn trên máy khác.</summary>
    public async Task<List<ReceiptDto>> ServerPendingAsync(UserContext user, Guid wid, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
        var rows = await db.Receipts.AsNoTracking()
            .Where(r => r.WarehouseId == wid && r.Status == ReceiptStatuses.Rejected && r.BusinessDate >= from && r.BusinessDate <= to)
            .Where(r => !db.Receipts.Any(x => x.ReplacesOperationId == r.OperationId && x.Status == ReceiptStatuses.Synced))
            .OrderByDescending(r => r.ChangeSeq).Take(200).ToListAsync(ct);
        return await receipts.ToDtosAsync(rows, false, ct);
    }

    private static string? Trim(string? v, int max) => string.IsNullOrWhiteSpace(v) ? null : v.Trim() is var t && t.Length > max ? t[..max] : v.Trim();
}
