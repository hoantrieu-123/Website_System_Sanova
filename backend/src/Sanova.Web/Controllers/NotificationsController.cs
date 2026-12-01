using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W16 — Thông báo (UC-014) cho TL và quản trị: kết quả các phiếu điện thoại gửi lên kho đang xem (đã ghi nhận / cần xử lý).
/// Mỗi phiếu một thông báo (API outcomesOnly). Mở hoặc đánh dấu một thông báo thì đánh dấu đã đọc mọi sự kiện của phiếu đó,
/// kể cả mốc "Lưu trên điện thoại" app Android hiển thị, để hai nơi khớp nhau. "Đọc tất cả" chỉ đến watermark lúc tải trang:
/// thông báo đến sau vẫn chưa đọc.
/// </summary>
[Route("notifications")]
public sealed class NotificationsController(IMemoryCache cache) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? view, string? type, string? result, string? creatorId, string? cursor)
    {
        var w = Wh;
        var f = new NotificationFilter(view == "unread", Fmt.ReceiptTypes.Any(x => x.Value == type) ? type : null,
            Fmt.EventResults.Any(x => x.Value == result) ? result : null, G(creatorId));
        var page = await Api.NotificationsAsync(w.Id, f, Clean(cursor), SanovaApiClient.PageSize, Ct);
        List<DeviceUser> people = [];
        try
        {
            people = await Api.DevicesAsync(w.Id, Ct);
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            // Danh sách người lập chỉ để lọc: không tải được thì vẫn hiện thông báo.
        }
        var pager = new PagerModel(
            page.NextCursor is null ? null : Links.With(Request, ("cursor", page.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        return View(new NotificationsViewModel(page, pager, f, people));
    }

    /// <summary>Mở thông báo: đánh dấu đã đọc rồi mở chi tiết phiếu.</summary>
    [HttpPost("{id:guid}/open")]
    public async Task<IActionResult> Open(Guid id, Guid receipt)
    {
        await MarkReceiptReadAsync(id, receipt);
        return Redirect(receipt == Guid.Empty ? "/notifications" : $"/receipts/{receipt}");
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, Guid receipt, string? returnUrl)
    {
        await MarkReceiptReadAsync(id, receipt);
        return Redirect(Links.SafeLocal(returnUrl, "/notifications"));
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll(long upTo, string? returnUrl)
    {
        var w = Wh;
        if (upTo > 0)
        {
            await Api.MarkAllReadAsync(w.Id, upTo, Ct);
            Toast("Đã đánh dấu tất cả thông báo là đã đọc.");
        }
        Forget(w.Id);
        return Redirect(Links.SafeLocal(returnUrl, "/notifications"));
    }

    /// <summary>
    /// Đánh dấu đã đọc mọi sự kiện chưa đọc của phiếu (lấy từ dòng thời gian của phiếu).
    /// Không tải được dòng thời gian thì vẫn đánh dấu sự kiện được bấm.
    /// </summary>
    private async Task MarkReceiptReadAsync(Guid eventId, Guid receiptId)
    {
        var ids = new HashSet<Guid> { eventId };
        if (receiptId != Guid.Empty)
        {
            try
            {
                ids.UnionWith((await Api.ReceiptEventsAsync(receiptId, Ct)).Where(e => e.Unread).Select(e => e.Id));
            }
            catch (ApiException e) when (e is not SessionLostException)
            {
                // Dòng thời gian là phần phụ: chỉ đánh dấu sự kiện được bấm.
            }
        }
        await Api.MarkReadAsync(ids, Ct);
        Forget(Wh.Id);
    }

    /// <summary>Bỏ dữ liệu chuông đã giữ để trang kế tiếp hiện đúng số chưa đọc.</summary>
    private void Forget(Guid warehouseId) => cache.Remove(LayoutDataFilter.BellKey(Web.UserId, warehouseId));
}
