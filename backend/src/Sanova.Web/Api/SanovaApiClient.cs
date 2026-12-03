using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Sanova.Web.Auth;

namespace Sanova.Web.Api;

/// <summary>Kết quả rỗng cho các lệnh API không cần đọc nội dung trả về.</summary>
public readonly record struct NoContent;

/// <summary>
/// Gọi API SANOVA từ máy chủ web (không qua trình duyệt). Gắn access token của phiên; access token sắp hết hạn hoặc bị
/// từ chối (401) thì làm mới đúng một lần rồi gửi lại. Làm mới thất bại → <see cref="SessionLostException"/>.
/// </summary>
public sealed partial class SanovaApiClient(
    HttpClient http, IHttpContextAccessor accessor, WebSession session, TokenRefreshCoordinator coordinator, TimeProvider clock)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromSeconds(60);
    private const string ExpiredMessage = "Phiên làm việc đã hết hạn hoặc đã bị thu hồi. Đăng nhập lại để tiếp tục.";

    // ------------------------------------------------------------------ không cần phiên
    public async Task<SessionResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "auth/login") { Content = JsonContent.Create(request, options: Json) };
        AddClientIp(msg);
        using var res = await SendRawAsync(msg, ct);
        return await ReadAsync<SessionResponse>(res, ct);
    }

    /// <summary>Thu hồi phiên trên API. Lỗi mạng bỏ qua: phiên sẽ tự hết hạn, cookie web vẫn bị xóa.</summary>
    public async Task LogoutAsync(CancellationToken ct)
    {
        var tokens = await session.GetTokensAsync();
        if (tokens is not null) await RevokeAsync(tokens.AccessToken, ct);
    }

    /// <summary>Thu hồi một phiên API theo access token (ví dụ phiên vừa tạo của tài khoản không có quyền web).</summary>
    public async Task RevokeAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Post, "auth/logout");
            msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var res = await http.SendAsync(msg, ct);
        }
        catch (HttpRequestException)
        {
            // Mất kết nối API: phiên sẽ tự hết hạn, không chặn đăng xuất trên web.
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // API không phản hồi kịp: như trên.
        }
    }

    // ------------------------------------------------------------------ có phiên
    public Task<T> GetAsync<T>(string path, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, path, null, ct);
    public Task<T> PostAsync<T>(string path, object? body, CancellationToken ct) => SendAsync<T>(HttpMethod.Post, path, body ?? new { }, ct);
    public Task<T> PutAsync<T>(string path, object body, CancellationToken ct) => SendAsync<T>(HttpMethod.Put, path, body, ct);
    public Task<T> DeleteAsync<T>(string path, CancellationToken ct) => SendAsync<T>(HttpMethod.Delete, path, null, ct);

    /// <summary>Thao tác nhạy cảm: gửi kèm mã xác nhận email (header X-Step-Up: {challengeId}:{mã 6 số}).</summary>
    public Task<T> SendWithStepUpAsync<T>(HttpMethod method, string path, object? body, string stepUp, CancellationToken ct) =>
        SendAsync<T>(method, path, body, ct, stepUp);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct, string? stepUp = null)
    {
        var tokens = await session.GetTokensAsync() ?? throw new SessionLostException(SessionLostException.Expired, ExpiredMessage);
        if (tokens.AccessExpiresAt - clock.GetUtcNow() < RefreshSkew) tokens = await RefreshAsync(tokens, ct);

        using (var first = await SendWithTokenAsync(method, path, body, tokens.AccessToken, stepUp, ct))
        {
            if (first.StatusCode != HttpStatusCode.Unauthorized) return await ReadAsync<T>(first, ct);
        }
        tokens = await RefreshAsync(tokens, ct);
        using var second = await SendWithTokenAsync(method, path, body, tokens.AccessToken, stepUp, ct);
        if (second.StatusCode == HttpStatusCode.Unauthorized) throw new SessionLostException(SessionLostException.Expired, ExpiredMessage);
        return await ReadAsync<T>(second, ct);
    }

    private async Task<HttpResponseMessage> SendWithTokenAsync(HttpMethod method, string path, object? body, string accessToken, string? stepUp,
        CancellationToken ct)
    {
        using var msg = new HttpRequestMessage(method, path);
        msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (stepUp is not null) msg.Headers.Add("X-Step-Up", stepUp);
        if (body is not null) msg.Content = JsonContent.Create(body, body.GetType(), options: Json);
        return await SendRawAsync(msg, ct);
    }

    private async Task<SessionTokens> RefreshAsync(SessionTokens tokens, CancellationToken ct)
    {
        var fresh = await coordinator.RefreshAsync(tokens.SessionId, tokens.RefreshToken, () => RefreshCoreAsync(tokens, ct), ct);
        await session.ApplyRefreshAsync(fresh, tokens.DeviceId);
        return await session.GetTokensAsync() ?? throw new SessionLostException(SessionLostException.Expired, ExpiredMessage);
    }

    private async Task<SessionResponse> RefreshCoreAsync(SessionTokens tokens, CancellationToken ct)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "auth/refresh")
        {
            Content = JsonContent.Create(new RefreshRequest(tokens.RefreshToken, tokens.DeviceId), options: Json),
        };
        AddClientIp(msg);
        using var res = await SendRawAsync(msg, ct);
        if (res.StatusCode == HttpStatusCode.Unauthorized) throw new SessionLostException(SessionLostException.Expired, ExpiredMessage);
        if (res.StatusCode == HttpStatusCode.Forbidden)
        {
            var e = await ParseErrorAsync(res, ct);
            throw new SessionLostException(e.Code == ApiException.AccountLocked ? SessionLostException.Locked : SessionLostException.Expired, e.Message);
        }
        return await ReadAsync<SessionResponse>(res, ct);
    }

    // ------------------------------------------------------------------ tiện ích
    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage msg, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(msg, HttpCompletionOption.ResponseContentRead, ct);
        }
        catch (HttpRequestException)
        {
            throw new ApiException(0, ApiException.NetworkError, "Không kết nối được máy chủ API. Thử lại sau ít phút.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ApiException(0, ApiException.NetworkError, "Máy chủ API không phản hồi kịp. Thử lại sau ít phút.");
        }
    }

    /// <summary>
    /// Giới hạn số lần đăng nhập ở API tính theo IP. Web gọi API từ một IP duy nhất (container), nên chuyển IP thật
    /// của trình duyệt (đã được Caddy ghi trong X-Forwarded-For) sang API để giới hạn vẫn tính theo từng người.
    /// </summary>
    private void AddClientIp(HttpRequestMessage msg)
    {
        var ip = accessor.HttpContext?.Connection.RemoteIpAddress;
        if (ip is not null) msg.Headers.TryAddWithoutValidation("X-Forwarded-For", ip.ToString());
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage res, CancellationToken ct)
    {
        if (!res.IsSuccessStatusCode) throw await ParseErrorAsync(res, ct);
        if (typeof(T) == typeof(NoContent)) return default!;
        return await res.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException((int)res.StatusCode, "EMPTY_RESPONSE", "Máy chủ API trả về dữ liệu rỗng.");
    }

    internal static async Task<ApiException> ParseErrorAsync(HttpResponseMessage res, CancellationToken ct)
    {
        var status = (int)res.StatusCode;
        var problem = ReadProblem(await res.Content.ReadAsStringAsync(ct));
        var message = problem.Message ?? status switch
        {
            403 => "Bạn không có quyền thực hiện chức năng này.",
            404 => "Không tìm thấy dữ liệu.",
            429 => "Quá nhiều yêu cầu. Thử lại sau ít phút.",
            >= 500 => "Máy chủ API đang gặp sự cố. Thử lại sau.",
            _ => string.Create(CultureInfo.InvariantCulture, $"Lỗi {status}."),
        };
        return new ApiException(status, problem.Code ?? $"HTTP_{status}", message, problem.Details, problem.CorrelationId);
    }

    private readonly record struct Problem(string? Code, string? Message, string? CorrelationId, JsonElement? Details);

    /// <summary>Đọc problem+json của API ({ code, message, correlationId, details }); nội dung khác JSON thì bỏ qua.</summary>
    private static Problem ReadProblem(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return default;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return default;
            JsonElement? details = root.TryGetProperty("details", out var d) && d.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
                ? d.Clone()
                : null;
            return new Problem(Str(root, "code"), Str(root, "message"), Str(root, "correlationId"), details);
        }
        catch (JsonException)
        {
            return default;
        }

        static string? Str(JsonElement root, string name) =>
            root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }
}
