using System.Data;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Reports;

public static class Completeness
{
    /// <summary>Tồn đầu và tồn cuối đều có căn cứ.</summary>
    public const string Complete = "COMPLETE";
    /// <summary>Kỳ bắt đầu trước mốc chuyển đổi: tồn đầu chưa đủ dữ liệu, tồn cuối có căn cứ.</summary>
    public const string OpeningUnknown = "OPENING_UNKNOWN";
    /// <summary>Không đủ dữ liệu cho cả kỳ (chưa có mốc hoặc kỳ trước mốc).</summary>
    public const string InsufficientData = "INSUFFICIENT_DATA";
}

/// <summary>Số liệu null = chưa đủ dữ liệu; không bao giờ đổi null thành 0.</summary>
public sealed record ReportLineDto(Guid? ProductId, string ProductCode, int? OpeningPcs, int CutoverOpeningPcs, int InboundPcs, int ReturnPcs,
    int IssuedPcs, int TransferredPcs, int? ClosingPcs, int? ClosingBoxes, bool HasMovements);

public sealed record ShelfStockReportDto(Guid WarehouseId, string Scope, DateOnly From, DateOnly To, Guid? ProductId, DateTimeOffset AsOf,
    long Cursor, string Completeness, DateOnly? LedgerStartDate, string? MissingReason, ReportLineDto Totals, List<ReportLineDto> Products,
    int SourceReceiptCount);

/// <summary>
/// UC-004 — Tồn trên kệ (D06): tồn cuối = tồn đầu + nhập + hoàn − xuất cho bộ phận (các phiếu đã commit).
/// Điều chuyển cùng kho không đổi tổng. Phiếu chờ trên thiết bị không bao giờ được cộng vào đây.
/// </summary>
public sealed class ReportService(SanovaDbContext db, TimeProvider clock, ReceiptQueries receipts)
{
    public async Task<ShelfStockReportDto> ShelfStockAsync(UserContext user, Guid wid, DateOnly from, DateOnly to, Guid? productId, CancellationToken ct)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var w = await db.Warehouses.AsNoTracking().FirstAsync(x => x.Id == wid, ct);
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.ToBusinessDate(now, w.BusinessTimeZone);
        if (from > to || to > today)
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.InvalidDate, "Kỳ báo cáo không hợp lệ. Chọn lại từ ngày/đến ngày (không sau hôm nay).");
        var cursor = await db.WarehouseChangeCounters.AsNoTracking().Where(c => c.WarehouseId == wid).Select(c => (long?)c.LastSeq).FirstOrDefaultAsync(ct) ?? 0;

        string completeness;
        string? missing = null;
        if (w.LedgerStartDate is not { } ledger)
        {
            completeness = Completeness.InsufficientData;
            missing = "Kho chưa có mốc tồn đầu kỳ (cutover) được xác nhận.";
        }
        else if (to < ledger)
        {
            completeness = Completeness.InsufficientData;
            missing = $"Kỳ báo cáo trước mốc chuyển đổi {ledger:dd/MM/yyyy}.";
        }
        else if (from <= ledger)
        {
            completeness = Completeness.OpeningUnknown;
            missing = $"Trước mốc chuyển đổi {ledger:dd/MM/yyyy} chưa có dữ liệu; tồn đầu kỳ chưa đủ căn cứ.";
        }
        else completeness = Completeness.Complete;

        var mv = db.StockMovements.AsNoTracking().Where(m => m.WarehouseId == wid && m.BusinessDate <= to);
        if (productId is { } pid) mv = mv.Where(m => m.ProductId == pid);
        var openingRows = await mv.Where(m => m.BusinessDate < from).GroupBy(m => m.ProductId)
            .Select(g => new { ProductId = g.Key, Pcs = g.Sum(x => x.DeltaPcs) }).ToListAsync(ct);
        var periodRows = await mv.Where(m => m.BusinessDate >= from).GroupBy(m => new { m.ProductId, m.Kind })
            .Select(g => new { g.Key.ProductId, g.Key.Kind, Pcs = g.Sum(x => x.DeltaPcs), Count = g.Count() }).ToListAsync(ct);
        var boxRows = await mv.GroupBy(m => new { m.ProductId, m.BoxId }).Select(g => new { g.Key.ProductId, Pcs = g.Sum(x => x.DeltaPcs) })
            .Where(x => x.Pcs > 0).ToListAsync(ct);
        var products = await db.Products.AsNoTracking().OrderBy(p => p.SortOrder).ToListAsync(ct);
        if (productId is { } only) products = products.Where(p => p.Id == only).ToList();

        var openingKnown = completeness == Completeness.Complete;
        var closingKnown = completeness != Completeness.InsufficientData;
        var lines = products.Select(p =>
        {
            int Sum(string kind) => periodRows.Where(r => r.ProductId == p.Id && r.Kind == kind).Sum(r => r.Pcs);
            var opening = openingRows.Where(r => r.ProductId == p.Id).Sum(r => r.Pcs);
            var cutover = Sum(MovementKinds.Opening);
            var inbound = Sum(MovementKinds.Receive);
            var ret = Sum(MovementKinds.Return);
            var issued = -Sum(MovementKinds.Issue);
            var moved = Sum(MovementKinds.TransferIn);
            var closing = opening + cutover + inbound + ret - issued;
            var boxes = boxRows.Count(b => b.ProductId == p.Id);
            var has = periodRows.Any(r => r.ProductId == p.Id);
            return new ReportLineDto(p.Id, p.CanonicalCode, openingKnown ? opening : null, cutover, inbound, ret, issued, moved,
                closingKnown ? closing : null, closingKnown ? boxes : null, has);
        }).ToList();
        var totals = new ReportLineDto(null, "TOTAL",
            openingKnown ? lines.Sum(l => l.OpeningPcs ?? 0) : null,
            lines.Sum(l => l.CutoverOpeningPcs), lines.Sum(l => l.InboundPcs), lines.Sum(l => l.ReturnPcs), lines.Sum(l => l.IssuedPcs),
            lines.Sum(l => l.TransferredPcs),
            closingKnown ? lines.Sum(l => l.ClosingPcs ?? 0) : null,
            closingKnown ? lines.Sum(l => l.ClosingBoxes ?? 0) : null,
            lines.Any(l => l.HasMovements));
        var sourceCount = await mv.Where(m => m.BusinessDate >= from).Select(m => m.ReceiptId).Distinct().CountAsync(ct);
        await tx.CommitAsync(ct);
        return new ShelfStockReportDto(wid, "ON_SHELF", from, to, productId, now, cursor, completeness, w.LedgerStartDate, missing, totals, lines, sourceCount);
    }

    /// <summary>Drill-down: các phiếu đã commit có phát sinh trong kỳ (theo sản phẩm nếu có).</summary>
    public async Task<Page<ReceiptDto>> SourcesAsync(UserContext user, Guid wid, DateOnly from, DateOnly to, Guid? productId, string? cursor, CancellationToken ct)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
        var mv = db.StockMovements.AsNoTracking().Where(m => m.WarehouseId == wid && m.BusinessDate >= from && m.BusinessDate <= to);
        if (productId is { } pid) mv = mv.Where(m => m.ProductId == pid);
        var q = db.Receipts.AsNoTracking().Where(r => r.WarehouseId == wid && mv.Any(m => m.ReceiptId == r.Id));
        if (SeqCursor.Decode(cursor) is { } cur) { var seq = cur.Seq; q = q.Where(r => r.ChangeSeq < seq); }
        var rows = await q.OrderByDescending(r => r.ChangeSeq).Take(51).ToListAsync(ct);
        var page = rows.Take(50).ToList();
        return new Page<ReceiptDto>(await receipts.ToDtosAsync(page, false, ct),
            rows.Count > 50 ? new SeqCursor(page[^1].ChangeSeq, 0, "").Encode() : null);
    }
}
