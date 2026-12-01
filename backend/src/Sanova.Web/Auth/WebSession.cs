using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Sanova.Web.Api;

namespace Sanova.Web.Auth;

/// <summary>Bộ token của phiên web, giữ trong cookie xác thực đã mã hóa (Data Protection). Trình duyệt không đọc được token.</summary>
public sealed record SessionTokens(string AccessToken, DateTimeOffset AccessExpiresAt, string RefreshToken, string DeviceId, Guid SessionId);

public static class WebClaims
{
    public const string DisplayName = "sanova:display";
    public const string EmployeeCode = "sanova:code";
    public const string IsAdmin = "sanova:admin";
    public const string SessionId = "sanova:session";
    public const string Warehouses = "sanova:warehouses";
}

/// <summary>
/// Đăng nhập/đăng xuất phía web. Phiên web = cookie phiên (đóng trình duyệt là hết) chứa thông tin người dùng
/// và token của API. Chỉ quản trị hệ thống và Team Leader được dùng web; quyền thật vẫn kiểm tra ở API cho từng request.
/// </summary>
public sealed class WebSession(IHttpContextAccessor accessor)
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string AdminPolicy = "Admin";
    private const string TokensKey = "sanova.tokens";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private HttpContext Http => accessor.HttpContext ?? throw new InvalidOperationException("Không có HttpContext.");

    public static bool CanUseWeb(UserDto user, IEnumerable<WarehouseAccess> warehouses) =>
        user.IsAdmin || warehouses.Any(w => w.Role == Roles.TeamLeader);

    /// <summary>Kho hiện trên web: quản trị thấy mọi kho (API đã trả vai trò TEAM_LEADER); TL chỉ thấy kho mình là TL.</summary>
    public static List<WarehouseAccess> WebWarehouses(UserDto user, IEnumerable<WarehouseAccess> warehouses) =>
        (user.IsAdmin ? warehouses : warehouses.Where(w => w.Role == Roles.TeamLeader)).OrderBy(w => w.Code, StringComparer.Ordinal).ToList();

    public static ClaimsPrincipal BuildPrincipal(SessionResponse s)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, s.User.Id.ToString()),
            new(ClaimTypes.Name, s.User.Username),
            new(WebClaims.DisplayName, s.User.DisplayName),
            new(WebClaims.EmployeeCode, s.User.EmployeeCode),
            new(WebClaims.IsAdmin, s.User.IsAdmin ? "true" : "false"),
            new(WebClaims.SessionId, s.SessionId.ToString()),
            new(WebClaims.Warehouses, JsonSerializer.Serialize(WebWarehouses(s.User, s.Warehouses), Json)),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme, ClaimTypes.Name, ClaimTypes.Role));
    }

    public static List<WarehouseAccess> ReadWarehouses(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(WebClaims.Warehouses);
        if (string.IsNullOrEmpty(raw)) return [];
        try { return JsonSerializer.Deserialize<List<WarehouseAccess>>(raw, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    public async Task SignInAsync(SessionResponse s, string deviceId)
    {
        var props = new AuthenticationProperties { IsPersistent = false, AllowRefresh = true };
        props.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = s.AccessToken },
            new AuthenticationToken { Name = "access_expires", Value = s.AccessTokenExpiresAt.ToString("O") },
            new AuthenticationToken { Name = "refresh_token", Value = s.RefreshToken },
            new AuthenticationToken { Name = "device_id", Value = deviceId },
        ]);
        var principal = BuildPrincipal(s);
        await Http.SignInAsync(Scheme, principal, props);
        Http.User = principal;
        Http.Items[TokensKey] = new SessionTokens(s.AccessToken, s.AccessTokenExpiresAt, s.RefreshToken, deviceId, s.SessionId);
    }

    public async Task<SessionTokens?> GetTokensAsync()
    {
        var http = accessor.HttpContext;
        if (http is null) return null;
        if (http.Items.TryGetValue(TokensKey, out var cached) && cached is SessionTokens t) return t;
        var auth = await http.AuthenticateAsync(Scheme);
        if (!auth.Succeeded || auth.Properties is null) return null;
        var access = auth.Properties.GetTokenValue("access_token");
        var refresh = auth.Properties.GetTokenValue("refresh_token");
        var device = auth.Properties.GetTokenValue("device_id");
        var expires = auth.Properties.GetTokenValue("access_expires");
        var session = auth.Principal?.FindFirstValue(WebClaims.SessionId);
        if (access is null || refresh is null || device is null || !DateTimeOffset.TryParse(expires, out var exp) || !Guid.TryParse(session, out var sid))
            return null;
        t = new SessionTokens(access, exp, refresh, device, sid);
        http.Items[TokensKey] = t;
        return t;
    }

    /// <summary>Sau khi làm mới token: ghi lại cookie với token mới và quyền mới nhất (vai trò có thể vừa đổi).</summary>
    public async Task ApplyRefreshAsync(SessionResponse s, string deviceId)
    {
        if (!CanUseWeb(s.User, s.Warehouses))
            throw new SessionLostException(SessionLostException.NoAccess, "Tài khoản không còn quyền dùng web quản trị.");
        await SignInAsync(s, deviceId);
    }

    public async Task SignOutAsync()
    {
        var http = accessor.HttpContext;
        if (http is null) return;
        http.Items.Remove(TokensKey);
        await http.SignOutAsync(Scheme);
        http.User = new ClaimsPrincipal(new ClaimsIdentity());
    }
}
