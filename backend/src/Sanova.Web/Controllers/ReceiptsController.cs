using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W09, W10 — Phiếu kho máy chủ đã nhận và chi tiết phiếu. Web không tạo, không sửa, không ép ghi nhận phiếu:
/// phiếu bị từ chối do người lập sửa và gửi phiếu thay thế trên điện thoại.
/// </summary>
[Route("receipts")]
public sealed class ReceiptsController : AppController
{
    private ReceiptFilter Filter(string? from, string? to, string? type, string? status, string? productId, string? creatorId)
    {
        var today = Today;
        var t = Fmt.DayOr(to, today);
        var f = Fmt.DayOr(from, Fmt.AddDays(t, -29));
        return new ReceiptFilter(f, t, Fmt.ReceiptTypes.Any(x => x.Value == type) ? type : null, status is "SYNCED" or "REJECTED" ? status : null,
            G(productId), G(creatorId));
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? from, string? to, string? type, string? status, string? productId, string? creatorId, string? cursor)
    {
        var w = Wh;
        var f = Filter(from, to, type, status, productId, creatorId);
        var products = await Api.ProductsAsync(Ct);
        var people = await Api.DevicesAsync(w.Id, Ct);
        var page = await Api.ReceiptsAsync(w.Id, f, Clean(cursor), SanovaApiClient.PageSize, Ct);
        var pager = new PagerModel(
            page.NextCursor is null ? null : Links.With(Request, ("cursor", page.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        return View(new ReceiptsViewModel(page.Items, pager, f, products, people));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id)
    {
        var r = await Api.ReceiptAsync(id, Ct);
        List<ReceiptEvent>? events = null;
        var replaced = false;
        try
        {
            events = await Api.ReceiptEventsAsync(id, Ct);
            if (r.Status == "REJECTED")
            {
                var intake = await Api.IntakeAsync(r.WarehouseId, new IntakeFilter("", "", null, null, r.OperationId), null, 1, Ct);
                replaced = intake.Items.FirstOrDefault()?.Replaced ?? false;
            }
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            // Dòng thời gian là phần phụ: vẫn hiện phiếu khi không tải được.
        }
        return View(new ReceiptDetailViewModel(r, events, replaced));
    }

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? from, string? to, string? type, string? status, string? productId, string? creatorId)
    {
        var w = Wh;
        var f = Filter(from, to, type, status, productId, creatorId);
        var (all, truncated) = await SanovaApiClient.FetchAllAsync(c => Api.ReceiptsAsync(w.Id, f, c, SanovaApiClient.ExportPageSize, Ct));
        var tz = w.BusinessTimeZone;
        return Csv.File($"phieu-{w.Code}-{f.From}-{f.To}.csv",
            [$"Phiếu kho {w.Code} · {Fmt.Day(f.From)}–{Fmt.Day(f.To)}{Csv.TruncatedNote(truncated)}"],
            ["Mã phiếu", "Loại", "Ngày nghiệp vụ", "Người lập", "Mã NV", "Số dòng", "PCS", "Nghiệp vụ", "Máy chủ nhận lúc", "Ghi nhận lúc", "Lý do", "Lỗi"],
            all.Select(r => (IReadOnlyList<object?>)[r.Number, Fmt.ReceiptType(r.Type), Fmt.Day(r.BusinessDate), r.CreatorName, r.CreatorCode, r.LineCount,
                r.TotalPcs, r.Status == "SYNCED" ? "Đã ghi nhận" : "Cần xử lý", Fmt.DateTime(r.ServerReceivedAt, tz), Fmt.DateTime(r.CommittedAt, tz),
                r.Reason, string.Join(' ', r.Errors.Select(e => e.Code))]));
    }
}
