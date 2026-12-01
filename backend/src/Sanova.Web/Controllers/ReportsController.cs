using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W15 — Báo cáo: tồn trên kệ theo kỳ và nhập–xuất–hoàn theo ngày, chỉ từ phiếu đã ghi nhận. Ô thiếu dữ liệu để trống, không ghi 0.</summary>
[Route("reports")]
public sealed class ReportsController : AppController
{
    private (string Tab, string From, string To, Guid? ProductId, bool Valid) Params(string? tab, string? from, string? to, string? productId)
    {
        var today = Today;
        var t = Fmt.DayOr(to, today);
        if (string.CompareOrdinal(t, today) > 0) t = today;
        var f = Fmt.DayOr(from, Fmt.AddDays(t, -6));
        return (tab == "daily" ? "daily" : "stock", f, t, G(productId), string.CompareOrdinal(f, t) <= 0);
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? tab, string? from, string? to, string? productId)
    {
        var w = Wh;
        var p = Params(tab, from, to, productId);
        var products = await Api.ProductsAsync(Ct);
        ShelfStockReport? stock = null;
        MovementReport? daily = null;
        if (p.Valid && p.Tab == "stock") stock = await Api.ShelfStockReportAsync(w.Id, p.From, p.To, p.ProductId, Ct);
        if (p.Valid && p.Tab == "daily") daily = await Api.MovementsAsync(w.Id, p.From, p.To, p.ProductId, Ct);
        return View(new ReportsViewModel(p.Tab, p.From, p.To, p.ProductId, Today, products, stock, daily, p.Valid));
    }

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? tab, string? from, string? to, string? productId)
    {
        var w = Wh;
        var p = Params(tab, from, to, productId);
        if (!p.Valid) return BadRequest();
        var code = (await Api.ProductsAsync(Ct)).FirstOrDefault(x => x.Id == p.ProductId)?.CanonicalCode ?? "Tất cả";
        var meta = new List<string> { $"Kho {w.Code} · {Fmt.Day(p.From)} – {Fmt.Day(p.To)} · sản phẩm {code}", "Ô trống = chưa đủ dữ liệu (không phải 0)." };
        if (p.Tab == "daily")
        {
            var r = await Api.MovementsAsync(w.Id, p.From, p.To, p.ProductId, Ct);
            if (r.MissingReason is not null) meta.Add(r.MissingReason);
            var rows = r.Days.Select(d => (IReadOnlyList<object?>)[Fmt.Day(d.Date), d.Complete, d.InboundPcs, d.IssuedPcs, d.ReturnPcs, d.TransferPcs, d.Receipts])
                .Append([ "TỔNG", r.Totals.Complete, r.Totals.InboundPcs, r.Totals.IssuedPcs, r.Totals.ReturnPcs, r.Totals.TransferPcs, r.Totals.Receipts ]);
            return Csv.File($"nhap-xuat-hoan-{w.Code}-{p.From}-{p.To}.csv", meta,
                ["Ngày", "Đủ dữ liệu", "Nhập (PCS)", "Xuất (PCS)", "Hoàn (PCS)", "Điều chuyển (PCS)", "Số phiếu"], rows);
        }
        var s = await Api.ShelfStockReportAsync(w.Id, p.From, p.To, p.ProductId, Ct);
        if (s.MissingReason is not null) meta.Add(s.MissingReason);
        var lines = s.Products.Select(l => (IReadOnlyList<object?>)[l.ProductCode, l.OpeningPcs, l.InboundPcs, l.ReturnPcs, l.IssuedPcs, l.TransferredPcs, l.ClosingPcs, l.ClosingBoxes])
            .Append(["TỔNG", s.Totals.OpeningPcs, s.Totals.InboundPcs, s.Totals.ReturnPcs, s.Totals.IssuedPcs, s.Totals.TransferredPcs, s.Totals.ClosingPcs, s.Totals.ClosingBoxes]);
        return Csv.File($"ton-tren-ke-{w.Code}-{p.From}-{p.To}.csv", meta,
            ["Sản phẩm", "Tồn đầu kỳ", "Nhập", "Hoàn", "Xuất cho bộ phận", "Điều chuyển (nội bộ)", "Tồn cuối kỳ (PCS)", "Box cuối kỳ"], lines);
    }
}
