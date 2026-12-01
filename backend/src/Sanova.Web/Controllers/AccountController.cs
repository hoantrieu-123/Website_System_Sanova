using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W01 — Đăng nhập. Chỉ quản trị hệ thống và Team Leader được vào web; nhân viên kho dùng app Android.</summary>
public sealed class AccountController(SanovaApiClient api, WebSession session, WebContext web, CookieSettings cookies) : Controller
{
    private bool SecureCookies => cookies.Secure;

    [AllowAnonymous]
    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl, string? reason)
    {
        if (web.IsSignedIn) return LocalRedirect(Links.SafeLocal(returnUrl));
        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl,
            Notice = reason switch
            {
                SessionLostException.Expired => "Phiên làm việc đã hết hạn hoặc đã bị thu hồi. Đăng nhập lại để tiếp tục.",
                SessionLostException.Locked => "Tài khoản đã bị khóa. Liên hệ quản trị hệ thống.",
                SessionLostException.NoAccess => "Tài khoản không còn quyền dùng web quản trị.",
                "signed-out" => "Bạn đã đăng xuất.",
                _ => null,
            },
        });
    }

    [AllowAnonymous]
    [HttpPost("/login")]
    public async Task<IActionResult> Login(LoginViewModel m)
    {
        m.Username = (m.Username ?? "").Trim();
        if (m.Username.Length == 0) m.Errors["username"] = "Nhập tên đăng nhập.";
        if (string.IsNullOrEmpty(m.Password)) m.Errors["password"] = "Nhập mật khẩu.";
        if (m.Errors.Count > 0) return View(m);

        var device = DeviceIdentity.GetOrCreate(HttpContext, SecureCookies);
        try
        {
            var s = await api.LoginAsync(new LoginRequest(m.Username, m.Password, device, DeviceIdentity.Name(Request.Headers.UserAgent)), HttpContext.RequestAborted);
            if (!WebSession.CanUseWeb(s.User, s.Warehouses))
            {
                await api.RevokeAsync(s.AccessToken, HttpContext.RequestAborted);
                m.Error = "Tài khoản này chưa được cấp quyền dùng web quản trị. Nhân viên kho tiếp tục làm việc trên app Android; liên hệ quản trị nếu cần quyền.";
            }
            else
            {
                await session.SignInAsync(s, device);
                return LocalRedirect(Links.SafeLocal(m.ReturnUrl));
            }
        }
        catch (ApiException e)
        {
            m.Error = e.Message;
            if (e.Code == ApiException.AccountTemporarilyLocked)
            {
                var when = e.RetryAfter is { } t ? Fmt.DateTime(t, WebContext.DefaultTimeZone) : "ít phút";
                m.Error = $"Đăng nhập sai quá nhiều lần. Thử lại sau {when}.";
            }
        }
        m.Password = "";
        return View(m);
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await api.LogoutAsync(HttpContext.RequestAborted);
        await session.SignOutAsync();
        return Redirect("/login?reason=signed-out");
    }

    [HttpGet("/denied")]
    public IActionResult Denied() => View();
}
