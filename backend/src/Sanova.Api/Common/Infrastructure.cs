using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Sanova.Core;

namespace Sanova.Api.Common;

public sealed class SanovaOptions
{
    public const string Section = "Sanova";
    /// <summary>Giới hạn số dòng mỗi phiếu (cấu hình được).</summary>
    public int MaxLinesPerReceipt { get; set; } = 200;
    /// <summary>Số ngày phiếu/sự kiện gửi kèm lần tải đầu tiên.</summary>
    public int BootstrapHistoryDays { get; set; } = 30;
    /// <summary>Số commit tối đa mỗi trang đồng bộ cache.</summary>
    public int ChangesPageCommits { get; set; } = 300;
    public int MaxPageSize { get; set; } = 200;
}

public sealed class AuthOptions
{
    public const string Section = "Auth";
    public string Issuer { get; set; } = "sanova-api";
    public string Audience { get; set; } = "sanova-clients";
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
    /// <summary>Thời hạn mở phiên ngoại tuyến (D10, mặc định đề xuất 24 giờ).</summary>
    public int OfflineGrantHours { get; set; } = 24;
    public int MaxFailedLogins { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 5;
    /// <summary>Số yêu cầu đăng nhập/làm mới mỗi phút cho một địa chỉ IP.</summary>
    public int LoginPermitPerMinute { get; set; } = 30;
}

/// <summary>Lỗi nghiệp vụ/quyền trả về dạng ProblemDetails có mã ổn định.</summary>
public sealed class ApiException(int status, string code, string message, object? details = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public object? Details { get; } = details;

    public static ApiException Forbidden(string message = "Bạn không có quyền thực hiện chức năng này.") =>
        new(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, message);

    public static ApiException NotFound(string message = "Không tìm thấy dữ liệu.") =>
        new(StatusCodes.Status404NotFound, ErrorCodes.NotFound, message);

    public static ApiException Validation(string message, object? details = null) =>
        new(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, message, details);

    public static ApiException Conflict(string code, string message, object? details = null) =>
        new(StatusCodes.Status409Conflict, code, message, details);
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = Create();

    public static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };
        return o;
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

    /// <summary>SHA-256 hex của dạng JSON chuẩn hóa (thứ tự thuộc tính cố định theo DTO).</summary>
    public static string Hash<T>(T value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}

public static class Tokens
{
    public static string NewOpaqueToken() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Sha256(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Gắn correlationId cho mỗi request (header X-Correlation-Id) và scope log; không log token/mật khẩu.</summary>
public sealed class CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> log)
{
    public const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext ctx)
    {
        var incoming = ctx.Request.Headers[Header].ToString();
        var id = !string.IsNullOrWhiteSpace(incoming) && incoming.Length <= 64 && incoming.All(c => char.IsLetterOrDigit(c) || c == '-')
            ? incoming
            : Guid.NewGuid().ToString("N");
        ctx.TraceIdentifier = id;
        ctx.Response.Headers[Header] = id;
        var sw = Stopwatch.StartNew();
        using (log.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(ctx);
            log.LogInformation("HTTP {Method} {Path} -> {Status} in {Elapsed} ms",
                ctx.Request.Method, ctx.Request.Path.Value, ctx.Response.StatusCode, sw.ElapsedMilliseconds);
        }
    }
}

/// <summary>Chuyển ApiException/lỗi không mong đợi thành ProblemDetails; không lộ chi tiết nội bộ.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> log)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (ApiException ex)
        {
            if (ctx.Response.HasStarted) throw;
            await WriteProblem(ctx, ex.Status, ex.Code, ex.Message, ex.Details);
        }
        catch (BadHttpRequestException ex)
        {
            if (ctx.Response.HasStarted) throw;
            await WriteProblem(ctx, StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Yêu cầu không hợp lệ.", new { reason = ex.Message });
        }
        catch (JsonException)
        {
            if (ctx.Response.HasStarted) throw;
            await WriteProblem(ctx, StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Dữ liệu JSON không hợp lệ.", null);
        }
        catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested)
        {
            log.LogWarning("Request aborted by client");
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Unhandled error");
            if (ctx.Response.HasStarted) throw;
            await WriteProblem(ctx, StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Lỗi máy chủ. Vui lòng thử lại sau.", null);
        }
    }

    public static Task WriteProblem(HttpContext ctx, int status, string code, string message, object? details)
    {
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/problem+json";
        var body = new ProblemBody(
            Type: "about:blank",
            Title: code,
            Status: status,
            Code: code,
            Message: message,
            CorrelationId: ctx.TraceIdentifier,
            Details: details);
        return ctx.Response.WriteAsJsonAsync(body, Json.Options, "application/problem+json");
    }
}

public sealed record ProblemBody(string Type, string Title, int Status, string Code, string Message, string CorrelationId, object? Details);

/// <summary>
/// Cursor ổn định cho danh sách sắp xếp giảm dần theo (ChangeSeq, Minor).
/// ChangeSeq tăng theo thứ tự commit trong kho nên không bị trùng/nhảy khi có dữ liệu mới.
/// </summary>
public readonly record struct SeqCursor(long Seq, int Minor, string Key)
{
    public string Encode() => Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Seq}:{Minor}:{Key}"));

    public static SeqCursor? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor)) return null;
        try
        {
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var parts = text.Split(':', 3);
            return new SeqCursor(long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), parts.Length > 2 ? parts[2] : "");
        }
        catch (Exception)
        {
            throw ApiException.Validation("Cursor không hợp lệ.");
        }
    }
}

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);
