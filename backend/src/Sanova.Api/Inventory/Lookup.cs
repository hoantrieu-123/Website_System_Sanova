using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Inventory;

public sealed record BoxHistoryItem(long MovementId, string Kind, DateOnly BusinessDate, DateTimeOffset CommittedAt, Guid? LocationId,
    string? LocationCode, int DeltaPcs, Guid? ReceiptId, string? ReceiptNumber, string? ReceiptType, string? CreatorName, bool Restricted);

public sealed record BoxDetailDto(BoxDto Box, string? LocationCode, string? SourceBoxCode, List<BoxHistoryItem> History, List<IssueLineDto> IssueLines);

public sealed record ReturnableIssueLineDto(IssueLineDto Line, string? DepartmentName, string BoxState, Guid? BoxLocationId, string? BoxLocationCode,
    int BoxOnShelfPcs);

public sealed class LookupService(SanovaDbContext db, IOptions<SanovaOptions> options)
{
    /// <summary>Tìm box online (mã/sản phẩm/vị trí/trạng thái). Box là dữ liệu chung trong kho được cấp.</summary>
    public async Task<Page<BoxDto>> SearchAsync(UserContext user, Guid wid, string? q, Guid? productId, Guid? locationId, Guid? shelfId,
        string? state, string? cursor, int? limit, CancellationToken ct)
    {
        if (!user.HasAccess(wid)) throw ApiException.Forbidden();
        var query =
            from s in db.BoxStates.AsNoTracking()
            join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
            join bt in db.Batches.AsNoTracking() on b.BatchId equals bt.Id
            join p in db.Products.AsNoTracking() on b.ProductId equals p.Id
            where s.WarehouseId == wid
            select new { s, b, bt, p };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = BoxCode.NormalizeRaw(q);
            query = query.Where(x => x.b.BoxCode.Contains(term) || x.p.CanonicalCode.Contains(term));
        }
        if (productId is { } pid) query = query.Where(x => x.b.ProductId == pid);
        if (locationId is { } lid) query = query.Where(x => x.s.CurrentLocationId == lid);
        if (shelfId is { } sid) query = query.Where(x => db.Locations.Any(l => l.Id == x.s.CurrentLocationId && l.ShelfId == sid));
        if (!string.IsNullOrWhiteSpace(state)) query = query.Where(x => x.s.PhysicalState == state);
        if (SeqCursor.Decode(cursor) is { } cur)
        {
            var key = cur.Key;
            query = query.Where(x => string.Compare(x.b.BoxCode, key) > 0);
        }
        var take = Math.Clamp(limit ?? 50, 1, options.Value.MaxPageSize);
        var rows = await query.OrderBy(x => x.b.BoxCode).Take(take + 1).ToListAsync(ct);
        var items = rows.Take(take).Select(x => ToDto(x.b, x.s, x.bt, x.p)).ToList();
        var next = rows.Count > take ? new SeqCursor(0, 0, items[^1].BoxCode).Encode() : null;
        return new Page<BoxDto>(items, next);
    }

    public async Task<BoxDetailDto> GetBoxAsync(UserContext user, Guid boxId, CancellationToken ct)
    {
        var row = await (from s in db.BoxStates.AsNoTracking()
                         join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
                         join bt in db.Batches.AsNoTracking() on b.BatchId equals bt.Id
                         join p in db.Products.AsNoTracking() on b.ProductId equals p.Id
                         where b.Id == boxId
                         select new { s, b, bt, p }).FirstOrDefaultAsync(ct) ?? throw ApiException.NotFound("Không tìm thấy box.");
        if (!user.HasAccess(row.b.WarehouseId)) throw ApiException.Forbidden();
        var isTl = user.IsTeamLeader(row.b.WarehouseId);
        var locationCode = row.s.CurrentLocationId is { } lid ? await db.Locations.Where(l => l.Id == lid).Select(l => l.Code).FirstOrDefaultAsync(ct) : null;
        var sourceCode = row.b.SourceBoxId is { } src ? await db.Boxes.Where(b => b.Id == src).Select(b => b.BoxCode).FirstOrDefaultAsync(ct) : null;
        var moves = await (from m in db.StockMovements.AsNoTracking()
                           join r in db.Receipts.AsNoTracking() on m.ReceiptId equals r.Id
                           join u in db.Users.AsNoTracking() on r.CreatorId equals u.Id
                           join l in db.Locations.AsNoTracking() on m.LocationId equals (Guid?)l.Id into ls
                           from loc in ls.DefaultIfEmpty()
                           where m.BoxId == boxId
                           orderby m.Id descending
                           select new { m, r.ServerDisplayNumber, r.Type, r.CreatorId, u.DisplayName, LocationCode = loc == null ? null : loc.Code })
            .Take(200).ToListAsync(ct);
        // NV thấy sự kiện kho cần thiết nhưng không thấy chi tiết phiếu của người khác.
        var history = moves.Select(x =>
        {
            var restricted = !isTl && x.CreatorId != user.UserId;
            return new BoxHistoryItem(x.m.Id, x.m.Kind, x.m.BusinessDate, x.m.CommittedAt, x.m.LocationId, x.LocationCode, x.m.DeltaPcs,
                restricted ? null : x.m.ReceiptId, restricted ? null : x.ServerDisplayNumber, x.Type, restricted ? null : x.DisplayName, restricted);
        }).ToList();
        var issueLines = await db.IssueLineBalances.AsNoTracking().Where(i => i.BoxId == boxId).OrderByDescending(i => i.IssueDate)
            .Select(i => new IssueLineDto(i.IssueLineId, i.ReceiptId, i.ReceiptNumber, i.IssueDate, i.BoxId, i.BoxCode, i.ProductId, i.DepartmentId,
                i.PackSize, i.IssuedPcs, i.ReturnedPcs, i.IssuedPcs - i.ReturnedPcs, i.ChangeSeq)).ToListAsync(ct);
        return new BoxDetailDto(ToDto(row.b, row.s, row.bt, row.p), locationCode, sourceCode, history, issueLines);
    }

    /// <summary>Các dòng xuất còn được hoàn của một box (D03). Validate tại đây không thay thế kiểm tra lúc commit.</summary>
    public async Task<List<ReturnableIssueLineDto>> ReturnableAsync(UserContext user, Guid wid, string? boxCode, Guid? boxId, CancellationToken ct)
    {
        if (!user.HasAccess(wid)) throw ApiException.Forbidden();
        Guid? id = boxId;
        if (id is null)
        {
            var parsed = BoxCode.Parse(boxCode);
            if (!parsed.Ok) throw ApiException.Validation("Mã box không hợp lệ.", new { fields = new[] { "boxCode" } });
            id = await db.Boxes.Where(b => b.WarehouseId == wid && b.BoxCode == parsed.Code.Value).Select(b => (Guid?)b.Id).FirstOrDefaultAsync(ct);
            if (id is null) return [];
        }
        var rows = await (from i in db.IssueLineBalances.AsNoTracking()
                          join s in db.BoxStates.AsNoTracking() on i.BoxId equals s.BoxId
                          join d in db.Departments.AsNoTracking() on i.DepartmentId equals (Guid?)d.Id into ds
                          from dept in ds.DefaultIfEmpty()
                          join l in db.Locations.AsNoTracking() on s.CurrentLocationId equals (Guid?)l.Id into ls
                          from loc in ls.DefaultIfEmpty()
                          where i.WarehouseId == wid && i.BoxId == id && i.ReturnedPcs < i.IssuedPcs
                          orderby i.IssueDate descending
                          select new { i, DeptName = dept == null ? null : dept.Name, s.PhysicalState, s.CurrentLocationId, s.OnShelfPcs, LocCode = loc == null ? null : loc.Code })
            .ToListAsync(ct);
        return rows.Select(x => new ReturnableIssueLineDto(
            new IssueLineDto(x.i.IssueLineId, x.i.ReceiptId, x.i.ReceiptNumber, x.i.IssueDate, x.i.BoxId, x.i.BoxCode, x.i.ProductId, x.i.DepartmentId,
                x.i.PackSize, x.i.IssuedPcs, x.i.ReturnedPcs, x.i.IssuedPcs - x.i.ReturnedPcs, x.i.ChangeSeq),
            x.DeptName, x.PhysicalState, x.CurrentLocationId, x.LocCode, x.OnShelfPcs)).ToList();
    }

    private static BoxDto ToDto(Box b, BoxState s, Batch bt, Product p) => new(b.Id, b.BoxCode, b.ProductId, p.CanonicalCode, b.BatchId,
        bt.ReceivedDate, bt.ExternalBatchCode, bt.ExpiryDate, b.ShelvedDate, b.PackSizeSnapshot, s.PhysicalState, s.CurrentLocationId,
        s.OnShelfPcs, s.Version, s.LastOperationId, b.SourceBoxId, s.UpdatedAt, s.ChangeSeq);
}
