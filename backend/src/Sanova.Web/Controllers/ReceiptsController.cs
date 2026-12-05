using System.Globalization;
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
    private ReceiptFilter Filter(string? from, string? to, string? type, string? status, string? productId, string? creatorId, string? device)
    {
        var today = Today;
        var t = Fmt.DayOr(to, today);
        var f = Fmt.DayOr(from, Fmt.AddDays(t, -29));
        return new ReceiptFilter(f, t, Fmt.ReceiptTypes.Any(x => x.Value == type) ? type : null, status is "SYNCED" or "REJECTED" ? status : null,
            G(productId), G(creatorId), Clean(device));
    }

    /// <summary>Danh sách phiếu. ?delete=bulk&amp;ids=… mở hộp thoại xóa các phiếu đã đánh dấu (challenge/sentTo/exp: sau khi xin mã).</summary>
    [HttpGet("")]
    public async Task<IActionResult> Index(string? from, string? to, string? type, string? status, string? productId, string? creatorId, string? device,
        string? cursor, [FromQuery] BulkDeleteQuery bulkQuery)
    {
        var w = Wh;
        var f = Filter(from, to, type, status, productId, creatorId, device);
        var products = await Api.ProductsAsync(Ct);
        var people = await Api.DevicesAsync(w.Id, Ct);
        var page = await Api.ReceiptsAsync(w.Id, f, Clean(cursor), SanovaApiClient.PageSize, Ct);
        var pager = new PagerModel(
            page.NextCursor is null ? null : Links.With(Request, ("cursor", page.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        var bulk = await BulkDeleteDialogAsync(bulkQuery);
        return View(new ReceiptsViewModel(page.Items, pager, f, products, people, bulk));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, string? delete, string? challenge, string? to, string? exp)
    {
        var vm = await LoadDetailAsync(id);
        if (delete != "1") return View(vm);
        var deletion = await Api.ReceiptDeletionAsync(id, Ct);
        return View(vm with { Deletion = deletion, StepUp = DeleteStepUp(deletion, challenge, to, exp) });
    }

    // ------------------------------------------------------------------ xóa phiếu (cần mã xác nhận email)
    // Bị từ chối: xóa (không đổi tồn). Đã ghi nhận: hoàn tác nếu là phiếu cuối cùng chạm tới mọi box của nó.
    private StepUpViewModel DeleteStepUp(ReceiptDeletion d, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/receipts/{d.ReceiptId}/delete/code", d.Mode == "UNDO" ? "Hoàn tác và xóa phiếu" : "Xóa phiếu",
            $"/receipts/{d.ReceiptId}", challenge, to, exp, error, canConfirm: d.Allowed);

    [HttpPost("{id:guid}/delete/code")]
    public Task<IActionResult> DeleteCode(Guid id) => RequestStepUpAsync(StepUpActions.ReceiptDelete, id, $"/receipts/{id}?delete=1");

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? challenge, string? to, string? exp, string? code)
    {
        var deletion = await Api.ReceiptDeletionAsync(id, Ct);
        try
        {
            await Api.DeleteReceiptAsync(id, StepUpProof(challenge, code), Ct);
            Toast(deletion.Mode == "UNDO" ? $"Đã hoàn tác và xóa phiếu {deletion.Number}." : $"Đã xóa phiếu {deletion.Number}.");
            return Redirect("/receipts");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            var vm = await LoadDetailAsync(id);
            StepUpViewModel stepUp;
            string? error = null;
            if (IsStepUpError(e, out var keep))
                stepUp = keep ? DeleteStepUp(deletion, challenge, to, exp, e.Message) : DeleteStepUp(deletion, null, null, null, e.Message);
            else
            {
                error = e.SaveMessage;
                stepUp = DeleteStepUp(deletion, null, null, null);
            }
            return View("Detail", vm with { Deletion = deletion, StepUp = stepUp, DeleteError = error });
        }
    }

    // ------------------------------------------------------------------ xóa nhiều phiếu (từ danh sách phiếu hoặc danh sách box)
    // Một mã xác nhận cho cả tập phiếu đã xem trước. Máy chủ xóa phiếu mới nhất trước; phiếu còn bị chặn được giữ lại.
    /// <summary>Danh sách để quay về sau khi xóa hoặc khi bấm Hủy: chỉ trang phiếu hoặc trang box của web này.</summary>
    private static string BulkBack(string? back)
    {
        var url = Links.SafeLocal(back, "/receipts");
        return url.StartsWith("/receipts", StringComparison.OrdinalIgnoreCase) || url.StartsWith("/boxes", StringComparison.OrdinalIgnoreCase)
            ? url : "/receipts";
    }

    [HttpPost("bulk-delete/code")]
    public async Task<IActionResult> BulkDeleteCode(string[]? ids, string[]? boxIds, string? set, string? back)
    {
        var receiptIds = Ids(ids);
        var boxes = Ids(boxIds);
        var list = BulkBack(back);
        try
        {
            var c = await Api.RequestReceiptsStepUpAsync(G(set) ?? Guid.Empty, receiptIds, Ct);
            return Redirect(BulkDeleteUrl(list, receiptIds, boxes, c.ChallengeId.ToString(), c.SentTo,
                c.ExpiresAt.ToString("O", CultureInfo.InvariantCulture)));
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            TempData["stepUpError"] = e.Message;
            return Redirect(BulkDeleteUrl(list, receiptIds, boxes));
        }
    }

    /// <summary>Xóa các phiếu đã xem trước. <paramref name="to"/>: địa chỉ nhận mã (ô ẩn của bước nhập mã).</summary>
    [HttpPost("bulk-delete")]
    public async Task<IActionResult> BulkDelete(string[]? ids, string[]? boxIds, string? back, string? challenge, string? to, string? exp, string? code)
    {
        var receiptIds = Ids(ids);
        var boxes = Ids(boxIds);
        var list = BulkBack(back);
        try
        {
            Toast(BulkSummary(await Api.DeleteReceiptsAsync(receiptIds, StepUpProof(challenge, code), Ct)));
            return Redirect(list);
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            if (IsStepUpError(e, out var keep))
            {
                TempData["stepUpError"] = e.Message;
                return Redirect(keep ? BulkDeleteUrl(list, receiptIds, boxes, challenge, to, exp) : BulkDeleteUrl(list, receiptIds, boxes));
            }
            TempData["bulkError"] = e.SaveMessage;
            return Redirect(BulkDeleteUrl(list, receiptIds, boxes));
        }
    }

    public static string BulkSummary(BulkReceiptDeletion r)
    {
        var boxes = new List<string>();
        if (r.BoxesDeleted > 0) boxes.Add($"xóa {r.BoxesDeleted} box");
        if (r.BoxesRestored > 0) boxes.Add($"khôi phục {r.BoxesRestored} box");
        var text = $"Đã xóa {r.Deleted} phiếu" + (boxes.Count > 0 ? $" ({string.Join(", ", boxes)})" : "") + ".";
        return r.Kept > 0 ? $"{text} Giữ lại {r.Kept} phiếu vì vẫn còn phiếu khác phụ thuộc." : text;
    }

    private async Task<ReceiptDetailViewModel> LoadDetailAsync(Guid id)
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
        return new ReceiptDetailViewModel(r, events, replaced);
    }

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? from, string? to, string? type, string? status, string? productId, string? creatorId, string? device)
    {
        var w = Wh;
        var f = Filter(from, to, type, status, productId, creatorId, device);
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
