using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W08 — Lô hàng và box: mã box thực tế, lô, vị trí hiện tại, PCS còn lại; chi tiết box có lịch sử theo phiếu.</summary>
[Route("boxes")]
public sealed class BoxesController : AppController
{
    private static BoxFilter Filter(string? q, string? productId, string? shelfId, string? locationId, string? state) =>
        new(Clean(q), G(productId), G(shelfId), G(locationId), state == "ISSUED" ? "ISSUED" : "ON_SHELF");

    private static Dictionary<Guid, string> LocationCodes(IEnumerable<ShelfOverview> shelves) =>
        shelves.SelectMany(s => s.Tiers).GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First().Code);

    /// <summary>
    /// Danh sách box. ?delete=bulk&amp;boxIds=… mở hộp thoại xóa các box đã đánh dấu: box chỉ xóa được bằng cách hoàn tác các phiếu đã ghi nhận
    /// trên box, nên hộp thoại liệt kê các phiếu đó.
    /// </summary>
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? productId, string? shelfId, string? locationId, string? state, string? cursor,
        [FromQuery] BulkDeleteQuery bulkQuery)
    {
        var w = Wh;
        var f = Filter(q, productId, shelfId, locationId, state);
        var products = await Api.ProductsAsync(Ct);
        var shelves = await Api.ShelvesAsync(w.Id, Ct);
        var page = await Api.BoxesAsync(w.Id, f, Clean(cursor), SanovaApiClient.PageSize, Ct);
        var pager = new PagerModel(
            page.NextCursor is null ? null : Links.With(Request, ("cursor", page.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        var bulk = await BulkDeleteDialogAsync(bulkQuery);
        return View(new BoxesViewModel(page.Items, pager, f, products, shelves, LocationCodes(shelves), bulk));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id) => View(new BoxDetailViewModel(await Api.BoxAsync(id, Ct)));

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? q, string? productId, string? shelfId, string? locationId, string? state)
    {
        var w = Wh;
        var f = Filter(q, productId, shelfId, locationId, state);
        var codes = LocationCodes(await Api.ShelvesAsync(w.Id, Ct));
        var (all, truncated) = await SanovaApiClient.FetchAllAsync(c => Api.BoxesAsync(w.Id, f, c, SanovaApiClient.ExportPageSize, Ct));
        return Csv.File($"box-{w.Code}.csv",
            [$"Box kho {w.Code} · xuất lúc {Fmt.DateTime(DateTimeOffset.UtcNow, w.BusinessTimeZone)}{Csv.TruncatedNote(truncated)}"],
            ["Mã box", "Sản phẩm", "Ngày nhập lô", "Mã lô ngoài", "Ngày lên kệ", "Vị trí hiện tại", "PCS còn lại", "Quy cách", "Trạng thái"],
            all.Select(b => (IReadOnlyList<object?>)[b.BoxCode, b.ProductCode, Fmt.Day(b.ReceivedDate), b.ExternalBatchCode, Fmt.Day(b.ShelvedDate),
                b.LocationId is { } l && codes.TryGetValue(l, out var code) ? code : "", b.OnShelfPcs, b.PackSize, StateText(b)]));
    }

    public static string StateText(BoxDto b) => b.State == "ISSUED" ? "Đã xuất" : b.OnShelfPcs < b.PackSize ? "Box lẻ" : "Trên kệ";
}
