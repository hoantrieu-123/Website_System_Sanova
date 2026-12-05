using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>Khung chung cho các màn quản trị: cần đăng nhập, có kho đang xem, gọi API theo phiên hiện tại.</summary>
[Authorize]
public abstract class AppController : Controller
{
    protected WebContext Web => HttpContext.RequestServices.GetRequiredService<WebContext>();
    protected SanovaApiClient Api => HttpContext.RequestServices.GetRequiredService<SanovaApiClient>();
    protected CancellationToken Ct => HttpContext.RequestAborted;

    /// <summary>Kho đang xem. Tài khoản không có kho nào (hiếm) → báo không có quyền.</summary>
    protected WarehouseAccess Wh => Web.Warehouse ?? throw new ApiException(403, "NO_WAREHOUSE",
        "Tài khoản chưa được cấp kho nào để xem. Liên hệ quản trị hệ thống.");

    protected string Today => Infrastructure.Fmt.TodayIn(Web.TimeZone);

    /// <summary>Thông báo ngắn hiện ở trang kế tiếp (sau khi lưu rồi chuyển trang).</summary>
    protected void Toast(string message) => TempData["toast"] = message;

    protected static Guid? G(string? s) => Guid.TryParse(s, out var g) ? g : null;
    protected static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ------------------------------------------------------------------ mã xác nhận email (thao tác nhạy cảm)
    /// <summary>Trạng thái bước nhập mã: từ query sau khi xin mã, hoặc từ form khi cần nhập lại. Lỗi xin mã (nếu có) đọc từ TempData.</summary>
    protected StepUpViewModel StepUpState(string codeAction, string confirmText, string cancelUrl, string? challenge, string? to, string? exp,
        string? error = null, bool danger = true, bool canConfirm = true) =>
        new(codeAction, confirmText, cancelUrl, G(challenge), Clean(to),
            DateTimeOffset.TryParse(exp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var e) ? e : null,
            error ?? TempData["stepUpError"] as string, danger, canConfirm);

    /// <summary>Xin mã xác nhận (máy chủ gửi email) rồi quay lại hộp thoại kèm mã phiên. Mã 6 số không bao giờ nằm trong URL.</summary>
    protected async Task<IActionResult> RequestStepUpAsync(string action, Guid target, string backUrl)
    {
        try
        {
            var c = await Api.RequestStepUpAsync(action, target, Ct);
            return Redirect(Links.Append(backUrl, ("challenge", c.ChallengeId.ToString()), ("to", c.SentTo),
                ("exp", c.ExpiresAt.ToString("O", CultureInfo.InvariantCulture))));
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            TempData["stepUpError"] = e.Message;
            return Redirect(Links.Append(backUrl, ("challenge", null), ("to", null), ("exp", null)));
        }
    }

    protected static string StepUpProof(string? challenge, string? code) => $"{G(challenge)}:{(code ?? "").Trim()}";

    /// <summary>Lỗi của bước mã xác nhận. keep = mã nhập sai: giữ mã phiên để nhập lại; còn lại (hết hạn, đã dùng): xin mã mới.</summary>
    protected static bool IsStepUpError(ApiException e, out bool keep)
    {
        keep = e.Code == "STEP_UP_INVALID";
        return e.Code is "STEP_UP_INVALID" or "STEP_UP_EXPIRED" or "STEP_UP_REQUIRED" or "STEP_UP_UNAVAILABLE";
    }

    // ------------------------------------------------------------------ xóa nhiều phiếu (danh sách phiếu, danh sách box)
    /// <summary>Danh sách id từ query/form: tham số lặp lại (ô đánh dấu) hoặc nối bằng dấu phẩy (đường dẫn sau khi xin mã).</summary>
    protected static List<Guid> Ids(string[]? values) =>
        (values ?? []).SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(G).OfType<Guid>().Distinct().ToList();

    /// <summary>
    /// Đường dẫn mở hộp thoại xóa nhiều phiếu trên danh sách <paramref name="back"/> (kèm mã phiên xác nhận nếu đã xin mã).
    /// Địa chỉ nhận mã đi trong tham số "sentTo" vì "to" là bộ lọc Đến ngày của trang phiếu. Xóa box: chỉ mang mã box, phiếu được tính lại
    /// từ box (50 box có thể kéo theo tới 200 phiếu, quá dài cho một đường dẫn).
    /// </summary>
    protected static string BulkDeleteUrl(string back, IReadOnlyCollection<Guid> receiptIds, IReadOnlyCollection<Guid> boxIds,
        string? challenge = null, string? to = null, string? exp = null) =>
        Links.Append(back, ("delete", "bulk"), ("ids", receiptIds.Count == 0 || boxIds.Count > 0 ? null : string.Join(',', receiptIds)),
            ("boxIds", boxIds.Count == 0 ? null : string.Join(',', boxIds)), ("challenge", challenge), ("sentTo", to), ("exp", exp));

    /// <summary>
    /// Hộp thoại xóa nhiều phiếu trên danh sách đang xem (?delete=bulk). Máy chủ chạy thử việc xóa rồi hoàn lại để báo trước chính xác phiếu nào
    /// được xóa, box nào bị xóa/khôi phục, phiếu nào phải giữ lại. Trả về null khi không mở hộp thoại.
    /// </summary>
    protected async Task<BulkDeleteViewModel?> BulkDeleteDialogAsync(BulkDeleteQuery? q)
    {
        if (q?.Delete != "bulk") return null;
        var receiptIds = Ids(q.Ids);
        var boxes = Ids(q.BoxIds);
        // "sentTo" (không phải "to"): trang phiếu đã dùng "to" cho bộ lọc Đến ngày.
        var back = Links.With(Request, ("delete", null), ("ids", null), ("boxIds", null), ("challenge", null), ("sentTo", null), ("exp", null));
        var error = TempData["bulkError"] as string;
        BulkReceiptDeletion? preview = null;
        if (receiptIds.Count == 0 && boxes.Count == 0)
            error ??= "Chưa chọn dòng nào. Đánh dấu ô ở đầu các dòng cần xóa rồi bấm lại nút Xóa.";
        else
        {
            try
            {
                preview = await Api.PreviewReceiptsDeletionAsync(receiptIds, boxes, Ct);
            }
            catch (ApiException e) when (e is not SessionLostException)
            {
                error ??= e.Message;
            }
        }
        var verb = preview?.Items.Exists(i => i.Outcome == "UNDO") == true ? "Hoàn tác và xóa" : "Xóa";
        var confirm = preview is null ? verb : $"{verb} {preview.Deleted} phiếu";
        var stepUp = StepUpState("/receipts/bulk-delete/code", confirm, back, preview is null ? null : q.Challenge, q.SentTo, q.Exp,
            canConfirm: preview is { Deleted: > 0 });
        return new BulkDeleteViewModel(preview, stepUp, preview?.ReceiptIds ?? receiptIds, boxes, back, error);
    }
}
