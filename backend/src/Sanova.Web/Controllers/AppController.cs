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
}
