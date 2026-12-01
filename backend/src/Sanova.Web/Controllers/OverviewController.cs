using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W02 — Tổng quan kho: số tồn, phiếu cần xử lý, nhập–xuất 7 ngày, phiếu gần đây, mức dùng kệ.</summary>
public sealed class OverviewController : AppController
{
    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        var w = Wh;
        var overview = await Api.OverviewAsync(w.Id, 7, Ct);
        List<Receipt>? recent = null;
        string? recentError = null;
        try
        {
            recent = (await Api.ReceiptsAsync(w.Id, new ReceiptFilter(null, null, null, null, null, null), null, 5, Ct)).Items;
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            recentError = e.Message;
        }
        return View(new OverviewViewModel(overview, recent, recentError));
    }

    [SkipLayoutData]
    [HttpGet("/export/overview")]
    public async Task<IActionResult> Export()
    {
        var o = await Api.OverviewAsync(Wh.Id, 7, Ct);
        return Csv.File($"tong-quan-{o.WarehouseCode}-{o.BusinessDate}.csv",
            [$"Kho {o.WarehouseCode} · dữ liệu máy chủ lúc {Fmt.DateTime(o.AsOf, o.TimeZone)}", $"Tồn hiện tại: {o.Totals.Pcs} PCS / {o.Totals.Boxes} box"],
            ["Ngày", "Đủ dữ liệu", "Nhập (PCS)", "Xuất (PCS)", "Hoàn (PCS)", "Điều chuyển (PCS)", "Số phiếu"],
            o.Daily.Select(d => (IReadOnlyList<object?>)[Fmt.Day(d.Date), d.Complete, d.InboundPcs, d.IssuedPcs, d.ReturnPcs, d.TransferPcs, d.Receipts]));
    }
}
