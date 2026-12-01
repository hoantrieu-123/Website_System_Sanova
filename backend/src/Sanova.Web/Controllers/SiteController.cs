using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Auth;
using Sanova.Web.Infrastructure;

namespace Sanova.Web.Controllers;

/// <summary>Đổi kho đang xem và các trang lỗi chung.</summary>
public sealed class SiteController(WebContext web, CookieSettings cookies) : Controller
{
    /// <summary>
    /// Đổi kho (SANOVA/FBB) ở thanh trên cùng. Quay về trang danh sách của mục đang xem, vì chi tiết kệ/box
    /// và bộ lọc theo kệ của kho cũ không còn đúng ở kho mới.
    /// </summary>
    [HttpPost("/warehouse")]
    public IActionResult SelectWarehouse(Guid id, string? returnUrl)
    {
        if (web.Warehouses.Any(w => w.Id == id))
        {
            Response.Cookies.Append(WebContext.WarehouseCookie, id.ToString(), new CookieOptions
            {
                HttpOnly = true,
                Secure = cookies.Secure,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Expires = DateTimeOffset.UtcNow.AddYears(1),
            });
        }
        var back = Links.SafeLocal(returnUrl);
        var path = back.Split('?')[0];
        var section = path.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return LocalRedirect(section is null ? "/" : "/" + section);
    }

    // Trang lỗi chạy lại theo phương thức của request gốc (có thể là POST), nên nhận mọi phương thức và không kiểm tra token biểu mẫu.
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [Route("/status/{code:int}")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [Route("/error")]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        return View("StatusCode", 500);
    }
}
