using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;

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
}
