using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Catalog;

public sealed record ProductDto(Guid Id, string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize,
    bool Active, int SortOrder, List<string> Aliases);
public sealed record DepartmentDto(Guid Id, string Code, string Name, string Kind, bool Active);
public sealed record ShelfDto(Guid Id, string Code, string Name, bool Active, int Version, long ChangeSeq);
public sealed record LocationDto(Guid Id, Guid ShelfId, string ShelfCode, string TierCode, string TierName, string Code, int CapacitySlots,
    int OccupiedSlots, bool Active, int Version, int SortOrder, List<Guid> AllowedProductIds, long ChangeSeq);
public sealed record BoxDto(Guid Id, string BoxCode, Guid ProductId, string ProductCode, Guid BatchId, DateOnly ReceivedDate,
    string? ExternalBatchCode, DateOnly? ExpiryDate, DateOnly? ShelvedDate, int PackSize, string State, Guid? LocationId, int OnShelfPcs,
    int Version, Guid? LastOperationId, Guid? SourceBoxId, DateTimeOffset UpdatedAt, long ChangeSeq);
public sealed record IssueLineDto(Guid IssueLineId, Guid ReceiptId, string ReceiptNumber, DateOnly IssueDate, Guid BoxId, string BoxCode,
    Guid ProductId, Guid? DepartmentId, int PackSize, int IssuedPcs, int ReturnedPcs, int RemainingPcs, long ChangeSeq);
public sealed record EventDto(Guid Id, Guid ReceiptId, Guid OperationId, string EventType, int StatusVersion, string ReceiptType,
    string ReceiptNumber, Guid CreatorId, string CreatorName, string SummaryCode, string Summary, int TotalPcs, DateTimeOffset ServerAt,
    DateTimeOffset? ClientReportedAt, DateTimeOffset? ReadAt, long ChangeSeq);

/// <summary>
/// Một trang thay đổi cache. Trang luôn kết thúc ở ranh giới commit (cùng ChangeSeq), nên thiết bị áp dụng từng trang
/// trong một transaction cục bộ mà không trộn nửa giao dịch. Reset=true: cursor của thiết bị vượt máy chủ (ví dụ sau khôi phục backup),
/// thiết bị phải xóa cache đã xác nhận của kho và tải lại. Reset cũng bật khi quản trị đã dọn sạch dữ liệu kho sau lần đồng bộ trước.
/// DeletedBoxIds/DeletedReceiptIds: box, phiếu quản trị đã xóa (hoàn tác phiếu, xóa phiếu bị từ chối, dọn kho); thiết bị gỡ khỏi máy.
/// </summary>
public sealed record ChangesResponse(
    Guid WarehouseId,
    long Since,
    long Cursor,
    bool HasMore,
    bool Reset,
    DateTimeOffset ServerTime,
    DateOnly BusinessDate,
    List<ProductDto> Products,
    List<DepartmentDto> Departments,
    List<ShelfDto> Shelves,
    List<LocationDto> Locations,
    List<BoxDto> Boxes,
    List<IssueLineDto> IssueLines,
    List<ReceiptDto> Receipts,
    List<EventDto> Events,
    List<Guid> DeletedShelfIds,
    List<Guid> DeletedLocationIds,
    List<Guid> DeletedBoxIds,
    List<Guid> DeletedReceiptIds);

public sealed class ChangeFeedService(SanovaDbContext db, TimeProvider clock, IOptions<SanovaOptions> options, ReceiptQueries receipts)
{
    public async Task<ChangesResponse> GetAsync(UserContext user, Guid wid, long since, CancellationToken ct)
    {
        if (!user.HasAccess(wid)) throw ApiException.Forbidden();
        var isTl = user.IsTeamLeader(wid);
        var o = options.Value;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var warehouse = await db.Warehouses.AsNoTracking().FirstAsync(w => w.Id == wid, ct);
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.ToBusinessDate(now, warehouse.BusinessTimeZone);
        var counterRow = await db.WarehouseChangeCounters.AsNoTracking().Where(c => c.WarehouseId == wid)
            .Select(c => new { c.LastSeq, c.ResetBeforeSeq }).FirstOrDefaultAsync(ct);
        var counter = counterRow?.LastSeq ?? 0;
        // Cursor vượt máy chủ (khôi phục backup), hoặc máy đồng bộ lần cuối trước khi quản trị dọn sạch dữ liệu kho.
        var reset = since > counter || (since > 0 && since < (counterRow?.ResetBeforeSeq ?? 0));
        if (since < 0 || reset) since = 0;
        var bootstrap = since == 0;

        var limit = o.ChangesPageCommits;
        var seqs = await db.Database.SqlQuery<long>($"""
            SELECT DISTINCT s AS "Value" FROM (
              SELECT change_seq AS s FROM shelves WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM locations WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM location_occupancy WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM departments WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM box_states WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM issue_line_balances WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM receipts WHERE warehouse_id = {wid} AND change_seq > {since}
              UNION ALL SELECT change_seq FROM catalog_tombstones WHERE warehouse_id = {wid} AND change_seq > {since}
            ) x ORDER BY 1 LIMIT {limit + 1}
            """).ToListAsync(ct);
        seqs.Sort();
        var hasMore = seqs.Count > limit;
        var upper = hasMore ? seqs[limit - 1] : counter;
        var historyCutoff = today.AddDays(-o.BootstrapHistoryDays);
        var historyCutoffInstant = now.AddDays(-o.BootstrapHistoryDays);

        var products = await LoadProductsAsync(ct);
        var departments = await db.Departments.AsNoTracking().Where(d => d.WarehouseId == wid).OrderBy(d => d.Code)
            .Select(d => new DepartmentDto(d.Id, d.Code, d.Name, d.Kind, d.Active)).ToListAsync(ct);
        var shelves = await db.Shelves.AsNoTracking().Where(s => s.WarehouseId == wid && s.ChangeSeq > since && s.ChangeSeq <= upper)
            .OrderBy(s => s.Code).Select(s => new ShelfDto(s.Id, s.Code, s.Name, s.Active, s.Version, s.ChangeSeq)).ToListAsync(ct);
        var locations = await LoadLocationsAsync(wid, since, upper, ct);
        // Kệ/vị trí đã xóa: thiết bị gỡ khỏi cache. Gửi cả khi tải đầu (since = 0) vì máy có thể còn cache cũ của kho.
        var tombstones = await db.CatalogTombstones.AsNoTracking()
            .Where(t => t.WarehouseId == wid && t.ChangeSeq > since && t.ChangeSeq <= upper).ToListAsync(ct);

        var boxQuery =
            from s in db.BoxStates.AsNoTracking()
            join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
            join bt in db.Batches.AsNoTracking() on b.BatchId equals bt.Id
            join p in db.Products.AsNoTracking() on b.ProductId equals p.Id
            where s.WarehouseId == wid && s.ChangeSeq > since && s.ChangeSeq <= upper
            select new { s, b, bt, p };
        if (bootstrap)
        {
            boxQuery = boxQuery.Where(x => x.s.PhysicalState == BoxStates.OnShelf ||
                db.IssueLineBalances.Any(i => i.BoxId == x.b.Id && i.ReturnedPcs < i.IssuedPcs));
        }
        var boxes = (await boxQuery.ToListAsync(ct)).Select(x => new BoxDto(x.b.Id, x.b.BoxCode, x.b.ProductId, x.p.CanonicalCode, x.b.BatchId,
            x.bt.ReceivedDate, x.bt.ExternalBatchCode, x.bt.ExpiryDate, x.b.ShelvedDate, x.b.PackSizeSnapshot, x.s.PhysicalState,
            x.s.CurrentLocationId, x.s.OnShelfPcs, x.s.Version, x.s.LastOperationId, x.b.SourceBoxId, x.s.UpdatedAt, x.s.ChangeSeq)).ToList();

        var issueQuery = db.IssueLineBalances.AsNoTracking().Where(i => i.WarehouseId == wid && i.ChangeSeq > since && i.ChangeSeq <= upper);
        if (bootstrap) issueQuery = issueQuery.Where(i => i.ReturnedPcs < i.IssuedPcs);
        var issueLines = await issueQuery.Select(i => new IssueLineDto(i.IssueLineId, i.ReceiptId, i.ReceiptNumber, i.IssueDate, i.BoxId, i.BoxCode,
            i.ProductId, i.DepartmentId, i.PackSize, i.IssuedPcs, i.ReturnedPcs, i.IssuedPcs - i.ReturnedPcs, i.ChangeSeq)).ToListAsync(ct);

        var receiptQuery = receipts.Visible(user, wid).Where(r => r.ChangeSeq > since && r.ChangeSeq <= upper);
        if (bootstrap) receiptQuery = receiptQuery.Where(r => r.BusinessDate >= historyCutoff);
        var receiptRows = await receiptQuery.OrderBy(r => r.ChangeSeq).ToListAsync(ct);
        var receiptDtos = await receipts.ToDtosAsync(receiptRows, includeLines: true, ct);

        var eventQuery = db.ReceiptEvents.AsNoTracking().Where(e => e.WarehouseId == wid && e.ChangeSeq > since && e.ChangeSeq <= upper);
        if (!isTl) eventQuery = eventQuery.Where(e => e.CreatorId == user.UserId);
        if (bootstrap) eventQuery = eventQuery.Where(e => e.ServerAt >= historyCutoffInstant);
        var events = await ToEventDtosAsync(eventQuery, user.UserId, ct);

        await tx.CommitAsync(ct);
        return new ChangesResponse(wid, since, upper, hasMore, reset, now, today, products, departments, shelves, locations, boxes,
            issueLines, receiptDtos, events,
            tombstones.Where(t => t.EntityType == TombstoneTypes.Shelf).Select(t => t.EntityId).ToList(),
            tombstones.Where(t => t.EntityType == TombstoneTypes.Location).Select(t => t.EntityId).ToList(),
            tombstones.Where(t => t.EntityType == TombstoneTypes.Box).Select(t => t.EntityId).ToList(),
            tombstones.Where(t => t.EntityType == TombstoneTypes.Receipt).Select(t => t.EntityId).ToList());
    }

    public async Task<List<ProductDto>> LoadProductsAsync(CancellationToken ct)
    {
        var aliases = (await db.ProductAliases.AsNoTracking().ToListAsync(ct)).GroupBy(a => a.ProductId)
            .ToDictionary(g => g.Key, g => g.Select(a => $"{a.Context}:{a.Alias}").OrderBy(x => x).ToList());
        return (await db.Products.AsNoTracking().OrderBy(p => p.SortOrder).ToListAsync(ct))
            .Select(p => new ProductDto(p.Id, p.CanonicalCode, p.Name, p.BoxPrefix, p.ShortCode, p.DefaultPackSize, p.Active, p.SortOrder,
                aliases.GetValueOrDefault(p.Id) ?? [])).ToList();
    }

    public async Task<List<LocationDto>> LoadLocationsAsync(Guid wid, long since, long upper, CancellationToken ct)
    {
        var rows = await (
            from l in db.Locations.AsNoTracking()
            join o in db.LocationOccupancies.AsNoTracking() on l.Id equals o.LocationId
            join s in db.Shelves.AsNoTracking() on l.ShelfId equals s.Id
            where l.WarehouseId == wid &&
                  ((l.ChangeSeq > since && l.ChangeSeq <= upper) || (o.ChangeSeq > since && o.ChangeSeq <= upper))
            orderby s.Code, l.SortOrder, l.TierCode
            select new { l, o.OccupiedSlots, ShelfCode = s.Code, Seq = l.ChangeSeq > o.ChangeSeq ? l.ChangeSeq : o.ChangeSeq }).ToListAsync(ct);
        var ids = rows.Select(r => r.l.Id).ToList();
        var rules = (await db.LocationProductRules.AsNoTracking().Where(r => ids.Contains(r.LocationId)).ToListAsync(ct))
            .GroupBy(r => r.LocationId).ToDictionary(g => g.Key, g => g.Select(r => r.ProductId).ToList());
        return rows.Select(r => new LocationDto(r.l.Id, r.l.ShelfId, r.ShelfCode, r.l.TierCode, r.l.TierName, r.l.Code, r.l.CapacitySlots,
            r.OccupiedSlots, r.l.Active, r.l.Version, r.l.SortOrder, rules.GetValueOrDefault(r.l.Id) ?? [], r.Seq)).ToList();
    }

    public async Task<List<EventDto>> ToEventDtosAsync(IQueryable<ReceiptEvent> query, Guid viewerId, CancellationToken ct)
    {
        var rows = await (
            from e in query
            join u in db.Users.AsNoTracking() on e.CreatorId equals u.Id
            join r in db.NotificationReads.AsNoTracking().Where(x => x.ViewerId == viewerId) on e.Id equals r.EventId into reads
            from read in reads.DefaultIfEmpty()
            orderby e.ServerAt descending, e.StatusVersion descending
            select new EventDto(e.Id, e.ReceiptId, e.OperationId, e.EventType, e.StatusVersion, e.ReceiptType, e.ReceiptNumber, e.CreatorId,
                u.DisplayName, e.SummaryCode, e.Summary, e.TotalPcs, e.ServerAt, e.ClientReportedAt, read == null ? null : read.ReadAt, e.ChangeSeq)
        ).ToListAsync(ct);
        return rows;
    }
}
