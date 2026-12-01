using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W03 — Tồn kho theo sản phẩm / vị trí / lô. Chỉ đọc: tồn chỉ đổi qua phiếu đã ghi nhận từ app Android.</summary>
[Route("stock")]
public sealed class StockController : AppController
{
    private static string Group(string? g) => g is "location" or "batch" ? g : "product";

    [HttpGet("")]
    public async Task<IActionResult> Index(string? groupBy, string? q, string? productId, string? shelfId)
    {
        var w = Wh;
        var g = Group(groupBy);
        var products = await Api.ProductsAsync(Ct);
        var shelves = await Api.ShelvesAsync(w.Id, Ct);
        var data = await Api.StockAsync(w.Id, g, Clean(q), G(productId), G(shelfId), Ct);
        return View(new StockViewModel(data, g, Clean(q), G(productId), G(shelfId), products, shelves));
    }

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? groupBy, string? q, string? productId, string? shelfId)
    {
        var w = Wh;
        var g = Group(groupBy);
        var s = await Api.StockAsync(w.Id, g, Clean(q), G(productId), G(shelfId), Ct);
        var products = await Api.ProductsAsync(Ct);
        var shelves = await Api.ShelvesAsync(w.Id, Ct);
        var groupText = g switch { "location" => "vị trí", "batch" => "lô", _ => "sản phẩm" };
        string[] meta =
        [
            $"Tồn kho {w.Code} · nhóm theo {groupText} · máy chủ lúc {Fmt.DateTime(s.AsOf, w.BusinessTimeZone)}",
            $"Bộ lọc: tìm \"{Clean(q)}\" · sản phẩm {products.FirstOrDefault(p => p.Id == G(productId))?.CanonicalCode ?? "tất cả"} · kệ {shelves.FirstOrDefault(x => x.Id == G(shelfId))?.Code ?? "tất cả"}",
        ];
        return g switch
        {
            "location" => Csv.File($"ton-kho-vi-tri-{w.Code}.csv", meta,
                ["Vị trí", "Kệ", "Tầng", "Box", "Box lẻ", "PCS thực tế", "Chỗ đã dùng", "Sức chứa", "Sản phẩm"],
                s.Rows.Select(r => (IReadOnlyList<object?>)[r.LocationCode, r.ShelfCode, r.TierName, r.Boxes, r.LooseBoxes, r.Pcs, r.OccupiedSlots, r.CapacitySlots, string.Join(' ', r.Products)])),
            "batch" => Csv.File($"ton-kho-lo-{w.Code}.csv", meta,
                ["Sản phẩm", "Ngày nhập lô", "Mã lô ngoài", "Box", "Box lẻ", "PCS thực tế", "Vị trí"],
                s.Rows.Select(r => (IReadOnlyList<object?>)[r.ProductCode, Fmt.Day(r.ReceivedDate), r.ExternalBatchCode, r.Boxes, r.LooseBoxes, r.Pcs, string.Join(' ', r.Places)])),
            _ => Csv.File($"ton-kho-san-pham-{w.Code}.csv", meta,
                ["Sản phẩm", "Tên", "Box còn hàng", "Box lẻ", "PCS thực tế", "Quy cách mặc định", "Kệ đang chứa"],
                s.Rows.Select(r => (IReadOnlyList<object?>)[r.ProductCode, r.ProductName, r.Boxes, r.LooseBoxes, r.Pcs, r.DefaultPackSize, string.Join(' ', r.Places)])),
        };
    }

    /// <summary>Bấm vào một dòng tồn → danh sách box tương ứng.</summary>
    public static string DrillUrl(StockRow r, string groupBy, Guid? shelfId)
    {
        var q = new List<(string, object?)>();
        if (r.ProductId is { } p && groupBy != "location") q.Add(("productId", p));
        if (r.LocationId is { } l) q.Add(("locationId", l));
        if (shelfId is { } s) q.Add(("shelfId", s));
        if (groupBy == "batch" && r.BatchId is not null) q.Add(("q", r.ExternalBatchCode));
        return Query.Build("/boxes", [.. q]);
    }
}
