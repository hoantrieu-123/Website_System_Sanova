namespace Sanova.Web.Auth;

/// <summary>
/// Mã thiết bị của trình duyệt ("web-…"), giữ trong cookie riêng một năm. API gắn phiên với mã này và hiện nó
/// trong danh sách phiên ở màn Tiếp nhận thiết bị, nên mỗi trình duyệt là một "thiết bị" như điện thoại.
/// </summary>
public static class DeviceIdentity
{
    public const string CookieName = "sanova.device";

    public static string GetOrCreate(HttpContext http, bool secureCookies)
    {
        var id = http.Request.Cookies[CookieName];
        if (IsValid(id)) return id!;
        id = "web-" + Guid.NewGuid().ToString("D");
        http.Response.Cookies.Append(CookieName, id, new CookieOptions
        {
            HttpOnly = true,
            Secure = secureCookies,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddYears(1),
        });
        return id;
    }

    public static bool IsValid(string? id) =>
        id is { Length: 40 } && id.StartsWith("web-", StringComparison.Ordinal) && Guid.TryParse(id.AsSpan(4), out _);

    /// <summary>Tên hiển thị của phiên, ví dụ "Web Edge" — không ghi chi tiết User-Agent.</summary>
    public static string Name(string? userAgent)
    {
        var ua = userAgent ?? "";
        var browser = ua.Contains("Edg/", StringComparison.Ordinal) ? "Edge"
            : ua.Contains("Chrome/", StringComparison.Ordinal) ? "Chrome"
            : ua.Contains("Firefox/", StringComparison.Ordinal) ? "Firefox"
            : ua.Contains("Safari/", StringComparison.Ordinal) ? "Safari"
            : "Trình duyệt";
        return "Web " + browser;
    }
}
