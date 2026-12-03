using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Admin;

public sealed record StockTotalsDto(int Pcs, int Boxes, int ProductsInStock, int ActiveProducts, int CapacitySlots, int OccupiedSlots,
    int LocationsWithStock, int ShelvesWithStock, int ActiveShelves);
public sealed record DailyMovementDto(DateOnly Date, bool Complete, int? InboundPcs, int? IssuedPcs, int? ReturnPcs, int? TransferPcs, int Receipts);
public sealed record ShelfUsageDto(Guid ShelfId, string Code, int OccupiedSlots, int CapacitySlots);
public sealed record OverviewDto(Guid WarehouseId, string WarehouseCode, string TimeZone, DateOnly BusinessDate, DateTimeOffset AsOf, long Cursor,
    StockTotalsDto Totals, int RejectedOpen, int Processing, List<DailyMovementDto> Daily, List<ShelfUsageDto> Shelves);

public sealed record StockRowDto(string Key, Guid? ProductId, string? ProductCode, string? ProductName, int? DefaultPackSize, Guid? LocationId,
    string? LocationCode, string? ShelfCode, string? TierName, int? CapacitySlots, int? OccupiedSlots, Guid? BatchId, DateOnly? ReceivedDate,
    string? ExternalBatchCode, int Boxes, int Pcs, int LooseBoxes, List<string> Places, List<string> Products);
public sealed record StockDto(Guid WarehouseId, string GroupBy, DateTimeOffset AsOf, long Cursor, StockTotalsDto Totals, List<StockRowDto> Rows);

public sealed record ShelfTierDto(Guid Id, string Code, string TierCode, string TierName, int CapacitySlots, int OccupiedSlots, bool Active,
    int Version, int SortOrder, List<Guid> AllowedProductIds, int Boxes, int Pcs, List<string> ProductCodes);
public sealed record ShelfOverviewDto(Guid Id, string Code, string Name, bool Active, int Version, DateTimeOffset UpdatedAt, int CapacitySlots,
    int OccupiedSlots, int Boxes, int Pcs, List<string> ProductCodes, List<ShelfTierDto> Tiers);

public sealed record MovementReportDto(Guid WarehouseId, DateOnly From, DateOnly To, Guid? ProductId, DateOnly? LedgerStartDate, string Completeness,
    string? MissingReason, DateTimeOffset AsOf, List<DailyMovementDto> Days, DailyMovementDto Totals);

public sealed record IntakeItemDto(Guid OperationId, string? ReceiptType, string Result, DateTimeOffset ReceivedAt, DateTimeOffset? CompletedAt,
    Guid OwnerId, string OwnerName, string OwnerCode, Guid? ReceiptId, string? ReceiptNumber, string? ReceiptStatus, int? TotalPcs, bool Replaced,
    List<OperationError> Errors);
public sealed record IntakeSummaryDto(int Committed, int Rejected, int Processing, int RejectedOpen);
public sealed record IntakePageDto(IReadOnlyList<IntakeItemDto> Items, string? NextCursor, IntakeSummaryDto Summary);
public sealed record IntakeFilter(DateOnly? From, DateOnly? To, string? Result, Guid? UserId, Guid? OperationId, string? Cursor, int? Limit);

public sealed record DeviceSessionDto(Guid SessionId, string? DeviceName, string DeviceIdHint, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt,
    DateTimeOffset RefreshExpiresAt, DateTimeOffset? RevokedAt, bool Open);
/// <summary>
/// Một thiết bị (theo mã máy của các phiên đăng nhập) của một người dùng, kèm số phiếu máy chủ đã nhận từ máy đó trong kho.
/// <c>Online</c>: có phiên còn hiệu lực được máy chủ thấy trong 3 phút qua (<see cref="Presence"/>).
/// </summary>
public sealed record DeviceStatDto(string DeviceIdHint, string? DeviceName, int ReceiptCount, DateTimeOffset? LastReceiptAt,
    DateTimeOffset LastSeenAt, bool Open, DateTimeOffset? FirstReceiptAt, bool Online);
public sealed record DeviceUserDto(Guid UserId, string Username, string DisplayName, string EmployeeCode, string Role, bool Locked,
    DateTimeOffset? LastOperationAt, string? LastOperationResult, int ProcessingCount, int RejectedOpenCount, List<DeviceSessionDto> Sessions,
    List<DeviceStatDto> Devices, int UnattributedReceipts);

public static class Insights
{
    /// <summary>Thời điểm 00:00 của ngày kho (theo múi giờ kho) quy về UTC.</summary>
    public static DateTimeOffset StartOfDay(DateOnly date, string? timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(timeZoneId) ? BusinessCalendar.DefaultTimeZone : timeZoneId);
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }
}

/// <summary>
/// Số liệu chỉ đọc cho web quản trị (TEAM_LEADER của kho hoặc quản trị hệ thống). Mọi con số lấy từ dữ liệu máy chủ đã commit:
/// phiếu còn nằm trên điện thoại chưa gửi không bao giờ được tính. PCS, box và chỗ chứa là ba đại lượng tách riêng.
/// </summary>
public sealed class InsightService(SanovaDbContext db, TimeProvider clock)
{
    private sealed record LiveBox(Guid BoxId, string BoxCode, Guid ProductId, Guid BatchId, Guid? LocationId, int Pcs, int PackSize);

    private async Task<Warehouse> WarehouseAsync(Guid wid, CancellationToken ct) =>
        await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wid, ct) ?? throw ApiException.NotFound("Không tìm thấy kho.");

    private async Task<long> CursorAsync(Guid wid, CancellationToken ct) =>
        await db.WarehouseChangeCounters.AsNoTracking().Where(c => c.WarehouseId == wid).Select(c => c.LastSeq).FirstOrDefaultAsync(ct);

    private async Task<List<LiveBox>> LiveBoxesAsync(Guid wid, CancellationToken ct) =>
        (await (from s in db.BoxStates.AsNoTracking()
                join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
                where s.WarehouseId == wid && s.PhysicalState == BoxStates.OnShelf && s.OnShelfPcs > 0
                select new { b.Id, b.BoxCode, b.ProductId, b.BatchId, s.CurrentLocationId, s.OnShelfPcs, b.PackSizeSnapshot }).ToListAsync(ct))
        .Select(x => new LiveBox(x.Id, x.BoxCode, x.ProductId, x.BatchId, x.CurrentLocationId, x.OnShelfPcs, x.PackSizeSnapshot)).ToList();

    private async Task<StockTotalsDto> TotalsAsync(Guid wid, List<LiveBox> boxes, CancellationToken ct)
    {
        var locations = await db.Locations.AsNoTracking().Where(l => l.WarehouseId == wid).Select(l => new { l.Id, l.ShelfId, l.Active, l.CapacitySlots })
            .ToListAsync(ct);
        var occ = await db.LocationOccupancies.AsNoTracking().Where(o => o.WarehouseId == wid).ToDictionaryAsync(o => o.LocationId, o => o.OccupiedSlots, ct);
        var activeShelves = await db.Shelves.AsNoTracking().CountAsync(s => s.WarehouseId == wid && s.Active, ct);
        var activeProducts = await db.Products.AsNoTracking().CountAsync(p => p.Active, ct);
        var withStock = locations.Where(l => occ.GetValueOrDefault(l.Id) > 0).ToList();
        return new StockTotalsDto(boxes.Sum(b => b.Pcs), boxes.Count, boxes.Select(b => b.ProductId).Distinct().Count(), activeProducts,
            locations.Where(l => l.Active).Sum(l => l.CapacitySlots), occ.Values.Sum(), withStock.Count, withStock.Select(l => l.ShelfId).Distinct().Count(),
            activeShelves);
    }

    public async Task<OverviewDto> OverviewAsync(Guid wid, int days, CancellationToken ct)
    {
        var w = await WarehouseAsync(wid, ct);
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.ToBusinessDate(now, w.BusinessTimeZone);
        days = Math.Clamp(days, 1, 31);
        var boxes = await LiveBoxesAsync(wid, ct);
        var totals = await TotalsAsync(wid, boxes, ct);
        var report = await MovementsAsync(wid, today.AddDays(1 - days), today, null, ct);
        var rejectedOpen = await RejectedOpenQuery(wid).CountAsync(ct);
        var processing = await db.SyncOperations.AsNoTracking().CountAsync(o => o.WarehouseId == wid && o.Result == OperationResults.Processing, ct);
        var shelves = await ShelfUsageAsync(wid, ct);
        return new OverviewDto(wid, w.Code, w.BusinessTimeZone, today, now, await CursorAsync(wid, ct), totals, rejectedOpen, processing, report.Days,
            shelves.OrderByDescending(s => s.CapacitySlots == 0 ? 0 : (double)s.OccupiedSlots / s.CapacitySlots).ThenBy(s => s.Code).ToList());
    }

    /// <summary>Phiếu bị từ chối chưa có phiếu thay thế (máy chủ đã trả lỗi nghiệp vụ, người lập cần xử lý trên điện thoại).</summary>
    private IQueryable<Receipt> RejectedOpenQuery(Guid wid) =>
        db.Receipts.AsNoTracking().Where(r => r.WarehouseId == wid && r.Status == ReceiptStatuses.Rejected &&
                                              !db.Receipts.Any(x => x.ReplacesOperationId == r.OperationId));

    private async Task<List<ShelfUsageDto>> ShelfUsageAsync(Guid wid, CancellationToken ct)
    {
        var rows = await (from s in db.Shelves.AsNoTracking()
                          join l in db.Locations.AsNoTracking() on s.Id equals l.ShelfId
                          join o in db.LocationOccupancies.AsNoTracking() on l.Id equals o.LocationId
                          where s.WarehouseId == wid && s.Active && l.Active
                          select new { s.Id, s.Code, l.CapacitySlots, o.OccupiedSlots }).ToListAsync(ct);
        return rows.GroupBy(r => (r.Id, r.Code)).Select(g => new ShelfUsageDto(g.Key.Id, g.Key.Code, g.Sum(x => x.OccupiedSlots), g.Sum(x => x.CapacitySlots)))
            .ToList();
    }

    public async Task<StockDto> StockAsync(Guid wid, string? groupBy, Guid? productId, Guid? shelfId, Guid? locationId, Guid? batchId, string? q,
        CancellationToken ct)
    {
        groupBy = (groupBy ?? "product").Trim().ToLowerInvariant();
        if (groupBy is not ("product" or "location" or "batch"))
            throw ApiException.Validation("groupBy phải là product, location hoặc batch.", new { fields = new[] { "groupBy" } });
        var all = await LiveBoxesAsync(wid, ct);
        var totals = await TotalsAsync(wid, all, ct);
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var locations = await (from l in db.Locations.AsNoTracking()
                               join s in db.Shelves.AsNoTracking() on l.ShelfId equals s.Id
                               join o in db.LocationOccupancies.AsNoTracking() on l.Id equals o.LocationId
                               where l.WarehouseId == wid
                               select new { l.Id, l.Code, l.ShelfId, ShelfCode = s.Code, l.TierName, l.CapacitySlots, l.SortOrder, l.Active, o.OccupiedSlots })
            .ToDictionaryAsync(l => l.Id, ct);
        var batchIds = all.Select(b => b.BatchId).Distinct().ToList();
        var batches = await db.Batches.AsNoTracking().Where(b => batchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);

        var text = q?.Trim();
        var boxes = all.Where(b =>
                (productId is null || b.ProductId == productId) &&
                (locationId is null || b.LocationId == locationId) &&
                (batchId is null || b.BatchId == batchId) &&
                (shelfId is null || (b.LocationId is { } l && locations.TryGetValue(l, out var loc) && loc.ShelfId == shelfId)) &&
                (string.IsNullOrEmpty(text) ||
                 b.BoxCode.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                 (products.TryGetValue(b.ProductId, out var p) && (p.CanonicalCode.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                                                                   p.Name.Contains(text, StringComparison.OrdinalIgnoreCase))) ||
                 (b.LocationId is { } li && locations.TryGetValue(li, out var lc) && lc.Code.Contains(text, StringComparison.OrdinalIgnoreCase)) ||
                 (batches.TryGetValue(b.BatchId, out var bt) && (bt.ExternalBatchCode ?? "").Contains(text, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        string LocCode(Guid? id) => id is { } l && locations.TryGetValue(l, out var x) ? x.Code : "?";
        string ShelfCode(Guid? id) => id is { } l && locations.TryGetValue(l, out var x) ? x.ShelfCode : "?";
        string ProdCode(Guid id) => products.TryGetValue(id, out var p) ? p.CanonicalCode : "?";
        var rows = new List<StockRowDto>();
        switch (groupBy)
        {
            case "product":
            {
                var grouped = boxes.GroupBy(b => b.ProductId).ToDictionary(g => g.Key, g => g.ToList());
                // Sản phẩm đang dùng mà không có box trên kệ vẫn hiện với 0 (số 0 có căn cứ: trạng thái box hiện tại của máy chủ).
                var ids = products.Values.Where(p => (p.Active || grouped.ContainsKey(p.Id)) && (productId is null || p.Id == productId) &&
                                                     (string.IsNullOrEmpty(text) || grouped.ContainsKey(p.Id) ||
                                                      p.CanonicalCode.Contains(text, StringComparison.OrdinalIgnoreCase)) &&
                                                     (shelfId is null && locationId is null && batchId is null || grouped.ContainsKey(p.Id)))
                    .OrderBy(p => p.SortOrder).Select(p => p.Id);
                foreach (var id in ids)
                {
                    var list = grouped.GetValueOrDefault(id) ?? [];
                    var p = products[id];
                    rows.Add(new StockRowDto(id.ToString(), id, p.CanonicalCode, p.Name, p.DefaultPackSize, null, null, null, null, null, null, null, null,
                        null, list.Count, list.Sum(b => b.Pcs), list.Count(b => b.Pcs < b.PackSize),
                        list.Select(b => ShelfCode(b.LocationId)).Distinct().Order().ToList(), [p.CanonicalCode]));
                }
                break;
            }
            case "location":
                foreach (var g in boxes.GroupBy(b => b.LocationId).OrderBy(g => ShelfCode(g.Key)).ThenBy(g => g.Key is { } k && locations.TryGetValue(k, out var x) ? x.SortOrder : 0))
                {
                    var loc = g.Key is { } k && locations.TryGetValue(k, out var x) ? x : null;
                    rows.Add(new StockRowDto(g.Key?.ToString() ?? "none", null, null, null, null, g.Key, loc?.Code, loc?.ShelfCode, loc?.TierName,
                        loc?.CapacitySlots, loc?.OccupiedSlots, null, null, null, g.Count(), g.Sum(b => b.Pcs), g.Count(b => b.Pcs < b.PackSize),
                        [], g.Select(b => ProdCode(b.ProductId)).Distinct().Order().ToList()));
                }
                break;
            default:
                foreach (var g in boxes.GroupBy(b => b.BatchId)
                             .OrderByDescending(g => batches.TryGetValue(g.Key, out var b) ? b.ReceivedDate : DateOnly.MinValue))
                {
                    var b = batches.GetValueOrDefault(g.Key);
                    var pid = g.First().ProductId;
                    rows.Add(new StockRowDto(g.Key.ToString(), pid, ProdCode(pid), products.GetValueOrDefault(pid)?.Name, null, null, null, null, null, null, null,
                        g.Key, b?.ReceivedDate, b?.ExternalBatchCode, g.Count(), g.Sum(x => x.Pcs), g.Count(x => x.Pcs < x.PackSize),
                        g.Select(x => LocCode(x.LocationId)).Distinct().Order().ToList(), [ProdCode(pid)]));
                }
                break;
        }
        return new StockDto(wid, groupBy, clock.GetUtcNow(), await CursorAsync(wid, ct), totals, rows);
    }

    public async Task<List<ShelfOverviewDto>> ShelvesAsync(Guid wid, CancellationToken ct)
    {
        await WarehouseAsync(wid, ct);
        var shelves = await db.Shelves.AsNoTracking().Where(s => s.WarehouseId == wid).OrderBy(s => s.Code).ToListAsync(ct);
        var locations = await db.Locations.AsNoTracking().Where(l => l.WarehouseId == wid).OrderBy(l => l.SortOrder).ThenBy(l => l.TierCode).ToListAsync(ct);
        var occ = await db.LocationOccupancies.AsNoTracking().Where(o => o.WarehouseId == wid).ToDictionaryAsync(o => o.LocationId, o => o.OccupiedSlots, ct);
        var ids = locations.Select(l => l.Id).ToList();
        var rules = (await db.LocationProductRules.AsNoTracking().Where(r => ids.Contains(r.LocationId)).ToListAsync(ct))
            .GroupBy(r => r.LocationId).ToDictionary(g => g.Key, g => g.Select(r => r.ProductId).ToList());
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.CanonicalCode, ct);
        var boxes = (await LiveBoxesAsync(wid, ct)).Where(b => b.LocationId is not null).GroupBy(b => b.LocationId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var byShelf = locations.GroupBy(l => l.ShelfId).ToDictionary(g => g.Key, g => g.ToList());
        return shelves.Select(s =>
        {
            var tiers = (byShelf.GetValueOrDefault(s.Id) ?? []).Select(l =>
            {
                var list = boxes.GetValueOrDefault(l.Id) ?? [];
                return new ShelfTierDto(l.Id, l.Code, l.TierCode, l.TierName, l.CapacitySlots, occ.GetValueOrDefault(l.Id), l.Active, l.Version, l.SortOrder,
                    rules.GetValueOrDefault(l.Id) ?? [], list.Count, list.Sum(b => b.Pcs),
                    list.Select(b => products.GetValueOrDefault(b.ProductId, "?")).Distinct().Order().ToList());
            }).ToList();
            return new ShelfOverviewDto(s.Id, s.Code, s.Name, s.Active, s.Version, s.UpdatedAt, tiers.Where(t => t.Active).Sum(t => t.CapacitySlots),
                tiers.Sum(t => t.OccupiedSlots), tiers.Sum(t => t.Boxes), tiers.Sum(t => t.Pcs), tiers.SelectMany(t => t.ProductCodes).Distinct().Order().ToList(),
                tiers);
        }).ToList();
    }

    /// <summary>
    /// Nhập/xuất/hoàn/điều chuyển theo ngày từ sổ chuyển động đã commit. Ngày trước mốc sổ (LedgerStartDate) = chưa đủ dữ liệu (null), không phải 0.
    /// </summary>
    public async Task<MovementReportDto> MovementsAsync(Guid wid, DateOnly from, DateOnly to, Guid? productId, CancellationToken ct)
    {
        if (to < from) throw ApiException.Validation("Khoảng ngày không hợp lệ.", new { fields = new[] { "from", "to" } });
        if (to.DayNumber - from.DayNumber > 366) throw ApiException.Validation("Khoảng ngày tối đa 366 ngày.", new { fields = new[] { "from", "to" } });
        var w = await WarehouseAsync(wid, ct);
        var q = db.StockMovements.AsNoTracking().Where(m => m.WarehouseId == wid && m.BusinessDate >= from && m.BusinessDate <= to);
        if (productId is { } pid) q = q.Where(m => m.ProductId == pid);
        var sums = await q.GroupBy(m => new { m.BusinessDate, m.Kind }).Select(g => new { g.Key.BusinessDate, g.Key.Kind, Pcs = g.Sum(m => m.DeltaPcs) })
            .ToListAsync(ct);
        var receipts = (await q.Where(m => m.Kind != MovementKinds.Opening).Select(m => new { m.BusinessDate, m.ReceiptId }).Distinct().ToListAsync(ct))
            .GroupBy(x => x.BusinessDate).ToDictionary(g => g.Key, g => g.Count());
        int Sum(DateOnly d, string kind) => Math.Abs(sums.Where(s => s.BusinessDate == d && s.Kind == kind).Sum(s => s.Pcs));
        var days = new List<DailyMovementDto>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var complete = w.LedgerStartDate is { } ls && d >= ls;
            days.Add(complete
                ? new DailyMovementDto(d, true, Sum(d, MovementKinds.Receive), Sum(d, MovementKinds.Issue), Sum(d, MovementKinds.Return),
                    Sum(d, MovementKinds.TransferIn), receipts.GetValueOrDefault(d))
                : new DailyMovementDto(d, false, null, null, null, null, receipts.GetValueOrDefault(d)));
        }
        var allComplete = days.All(x => x.Complete);
        var anyComplete = days.Any(x => x.Complete);
        int? Total(Func<DailyMovementDto, int?> f) => allComplete ? days.Sum(x => f(x) ?? 0) : null;
        var totals = new DailyMovementDto(to, allComplete, Total(x => x.InboundPcs), Total(x => x.IssuedPcs), Total(x => x.ReturnPcs),
            Total(x => x.TransferPcs), days.Sum(x => x.Receipts));
        var completeness = allComplete ? "COMPLETE" : anyComplete ? "PARTIAL" : "INSUFFICIENT";
        var reason = w.LedgerStartDate is null
            ? "Kho chưa có mốc bắt đầu sổ (tồn đầu kỳ); chưa tính được số liệu đầy đủ."
            : allComplete ? null : $"Sổ kho bắt đầu từ {w.LedgerStartDate:dd/MM/yyyy}; các ngày trước mốc chưa đủ dữ liệu.";
        return new MovementReportDto(wid, from, to, productId, w.LedgerStartDate, completeness, reason, clock.GetUtcNow(), days, totals);
    }

    /// <summary>Operation máy chủ đã nhận từ thiết bị và kết quả nghiệp vụ. Nháp/phiếu chưa gửi không có ở đây.</summary>
    public async Task<IntakePageDto> IntakeAsync(Guid wid, IntakeFilter f, CancellationToken ct)
    {
        var w = await WarehouseAsync(wid, ct);
        var limit = Math.Clamp(f.Limit ?? 50, 1, 200);
        var q = db.SyncOperations.AsNoTracking().Where(o => o.WarehouseId == wid);
        if (f.From is { } from)
        {
            var fromAt = Insights.StartOfDay(from, w.BusinessTimeZone);
            q = q.Where(o => o.ReceivedAt >= fromAt);
        }
        if (f.To is { } to)
        {
            var toAt = Insights.StartOfDay(to.AddDays(1), w.BusinessTimeZone);
            q = q.Where(o => o.ReceivedAt < toAt);
        }
        if (f.UserId is { } uid) q = q.Where(o => o.OwnerId == uid);
        if (f.OperationId is { } op) q = q.Where(o => o.OperationId == op);
        var summary = new IntakeSummaryDto(
            await q.CountAsync(o => o.Result == OperationResults.Committed, ct),
            await q.CountAsync(o => o.Result == OperationResults.Rejected, ct),
            await q.CountAsync(o => o.Result == OperationResults.Processing, ct),
            await RejectedOpenQuery(wid).CountAsync(ct));
        if (!string.IsNullOrWhiteSpace(f.Result)) q = q.Where(o => o.Result == f.Result.Trim().ToUpperInvariant());
        if (SeqCursor.Decode(f.Cursor) is { } c)
        {
            var before = new DateTimeOffset(c.Seq, TimeSpan.Zero);
            q = q.Where(o => o.ReceivedAt < before);
        }
        var ops = await q.OrderByDescending(o => o.ReceivedAt).Take(limit + 1).ToListAsync(ct);
        var page = ops.Take(limit).ToList();
        var ownerIds = page.Select(o => o.OwnerId).Distinct().ToList();
        var owners = await db.Users.AsNoTracking().Where(u => ownerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        var opIds = page.Select(o => o.OperationId).ToList();
        var receipts = await db.Receipts.AsNoTracking().Where(r => opIds.Contains(r.OperationId)).ToDictionaryAsync(r => r.OperationId, ct);
        var replaced = (await db.Receipts.AsNoTracking().Where(r => r.ReplacesOperationId != null && opIds.Contains(r.ReplacesOperationId!.Value))
            .Select(r => r.ReplacesOperationId!.Value).ToListAsync(ct)).ToHashSet();
        var items = page.Select(o =>
        {
            var r = receipts.GetValueOrDefault(o.OperationId);
            var owner = owners.GetValueOrDefault(o.OwnerId);
            var errors = o.ResponseJson is { Length: > 0 } json ? Json.Deserialize<ReceiptOperationResponse>(json)?.Errors ?? [] : [];
            return new IntakeItemDto(o.OperationId, o.ReceiptType ?? r?.Type, o.Result, o.ReceivedAt, o.CompletedAt, o.OwnerId, owner?.DisplayName ?? "?",
                owner?.EmployeeCode ?? "", r?.Id, r is null ? null : r.ServerDisplayNumber ?? r.LocalDisplayNumber, r?.Status, r?.TotalPcs,
                replaced.Contains(o.OperationId), errors);
        }).ToList();
        var next = ops.Count > limit ? new SeqCursor(page[^1].ReceivedAt.UtcTicks, 0, "").Encode() : null;
        return new IntakePageDto(items, next, summary);
    }

    /// <summary>
    /// Người dùng của kho và các phiên đăng nhập. LastSeenAt là lần cuối máy chủ thấy phiên (đăng nhập, làm mới, mọi request có token,
    /// heartbeat của app), ghi tối đa mỗi 30 giây; trực tuyến theo <see cref="Presence"/>.
    /// </summary>
    public async Task<List<DeviceUserDto>> DevicesAsync(Guid wid, CancellationToken ct)
    {
        await WarehouseAsync(wid, ct);
        var members = await (from r in db.UserWarehouseRoles.AsNoTracking()
                             join u in db.Users.AsNoTracking() on r.UserId equals u.Id
                             where r.WarehouseId == wid && !u.IsSystem
                             select new { u, r.Role }).ToListAsync(ct);
        var ids = members.Select(m => m.u.Id).ToList();
        var now = clock.GetUtcNow();
        var sessions = (await db.UserSessions.AsNoTracking().Where(s => ids.Contains(s.UserId)).OrderByDescending(s => s.LastSeenAt).ToListAsync(ct))
            .GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var ops = await db.SyncOperations.AsNoTracking().Where(o => o.WarehouseId == wid && ids.Contains(o.OwnerId))
            .GroupBy(o => o.OwnerId)
            .Select(g => new
            {
                OwnerId = g.Key,
                Last = g.Max(o => (DateTimeOffset?)o.ReceivedAt),
                Processing = g.Count(o => o.Result == OperationResults.Processing),
            }).ToDictionaryAsync(x => x.OwnerId, ct);
        var lastResults = new Dictionary<Guid, string>();
        foreach (var id in ops.Keys)
            lastResults[id] = await db.SyncOperations.AsNoTracking().Where(o => o.WarehouseId == wid && o.OwnerId == id)
                .OrderByDescending(o => o.ReceivedAt).Select(o => o.Result).FirstAsync(ct);
        var rejectedOpen = await RejectedOpenQuery(wid).GroupBy(r => r.CreatorId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        // Phiếu theo phiên gửi (receipts.session_id) → theo máy. Phiếu không rõ phiên (CLI/import, phiếu cũ không gán được) đếm riêng.
        var receiptStats = await db.Receipts.AsNoTracking().Where(r => r.WarehouseId == wid && ids.Contains(r.CreatorId))
            .GroupBy(r => new { r.CreatorId, r.SessionId })
            .Select(g => new
            {
                g.Key.CreatorId, g.Key.SessionId, Count = g.Count(), Last = g.Max(r => r.ServerReceivedAt), First = g.Min(r => r.ServerReceivedAt),
            }).ToListAsync(ct);
        return members.OrderBy(m => m.u.DisplayName).Select(m => new DeviceUserDto(m.u.Id, m.u.Username, m.u.DisplayName, m.u.EmployeeCode, m.Role,
            m.u.Locked || !m.u.Active, ops.TryGetValue(m.u.Id, out var o) ? o.Last : null, lastResults.GetValueOrDefault(m.u.Id),
            ops.TryGetValue(m.u.Id, out var p) ? p.Processing : 0, rejectedOpen.GetValueOrDefault(m.u.Id),
            (sessions.GetValueOrDefault(m.u.Id) ?? []).Take(10).Select(s => new DeviceSessionDto(s.Id, s.DeviceName,
                Hint(s.DeviceId), s.CreatedAt, s.LastSeenAt, s.RefreshExpiresAt, s.RevokedAt,
                s.RevokedAt is null && s.RefreshExpiresAt > now)).ToList(),
            Devices(sessions.GetValueOrDefault(m.u.Id) ?? [], receiptStats.Where(x => x.CreatorId == m.u.Id && x.SessionId != null)
                .Select(x => (x.SessionId!.Value, x.Count, x.Last, x.First)).ToList(), now),
            receiptStats.Where(x => x.CreatorId == m.u.Id && x.SessionId == null).Sum(x => x.Count))).ToList();
    }

    /// <summary>Gom phiên theo mã máy: tên máy của phiên gần nhất, số phiếu và lần gửi cuối từ các phiên của máy đó.</summary>
    private static List<DeviceStatDto> Devices(List<UserSession> sessions,
        List<(Guid SessionId, int Count, DateTimeOffset Last, DateTimeOffset First)> receipts, DateTimeOffset now) =>
        sessions.GroupBy(s => s.DeviceId).Select(g =>
        {
            var ids = g.Select(s => s.Id).ToHashSet();
            var mine = receipts.Where(r => ids.Contains(r.SessionId)).ToList();
            var latest = g.OrderByDescending(s => s.LastSeenAt).First();
            return new DeviceStatDto(Hint(g.Key),
                g.OrderByDescending(s => s.LastSeenAt).Select(s => s.DeviceName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                mine.Sum(r => r.Count), mine.Count == 0 ? null : mine.Max(r => r.Last), latest.LastSeenAt,
                g.Any(s => s.RevokedAt is null && s.RefreshExpiresAt > now), mine.Count == 0 ? null : mine.Min(r => r.First),
                g.Any(s => Presence.IsOnline(s, now)));
        }).OrderByDescending(d => d.LastReceiptAt ?? d.LastSeenAt).ToList();

    private static string Hint(string deviceId) => deviceId.Length <= 6 ? deviceId : "…" + deviceId[^6..];
}
