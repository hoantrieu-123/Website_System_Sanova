using System.Text.Json;

namespace Sanova.Web.Api;

/// <summary>Lỗi do API trả về (problem+json: code, message, details, correlationId) hoặc lỗi mạng (Status = 0).</summary>
public class ApiException(int status, string code, string message, JsonElement? details = null, string? correlationId = null)
    : Exception(message)
{
    public const string NetworkError = "NETWORK_ERROR";
    public const string VersionConflict = "VERSION_CONFLICT";
    public const string SessionExpired = "SESSION_EXPIRED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string AccountTemporarilyLocked = "ACCOUNT_TEMPORARILY_LOCKED";
    public const string NoWebAccess = "NO_WEB_ACCESS";

    public int Status { get; } = status;
    public string Code { get; } = code;
    public JsonElement? Details { get; } = details;
    public string? CorrelationId { get; } = correlationId;

    public bool IsNetwork => Status == 0;

    /// <summary>Tên trường bị lỗi do máy chủ chỉ ra (details.fields[] hoặc details.field), dùng để tô đỏ ô nhập.</summary>
    public IReadOnlyList<string> Fields
    {
        get
        {
            if (Details is not { ValueKind: JsonValueKind.Object } d) return [];
            if (d.TryGetProperty("fields", out var arr) && arr.ValueKind == JsonValueKind.Array)
                return arr.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList();
            if (d.TryGetProperty("field", out var one) && one.ValueKind == JsonValueKind.String) return [one.GetString()!];
            return [];
        }
    }

    /// <summary>Thời điểm được thử lại (details.retryAfter) khi tài khoản bị khóa tạm vì sai mật khẩu.</summary>
    public DateTimeOffset? RetryAfter
    {
        get
        {
            if (Details is { ValueKind: JsonValueKind.Object } d && d.TryGetProperty("retryAfter", out var v) &&
                v.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(v.GetString(), out var t)) return t;
            return null;
        }
    }

    /// <summary>Câu báo lỗi khi lưu biểu mẫu: thêm hướng dẫn tải lại nếu dữ liệu đã bị người khác sửa.</summary>
    public string SaveMessage => Code == VersionConflict ? Message + " Đóng hộp thoại và mở lại để xem bản mới nhất." : Message;
}

/// <summary>Phiên web không còn dùng được (refresh token hết hạn/bị thu hồi, tài khoản bị khóa hoặc mất quyền web).</summary>
public sealed class SessionLostException(string reason, string message)
    : ApiException(401, ApiException.SessionExpired, message)
{
    public const string Expired = "expired";
    public const string Locked = "locked";
    public const string NoAccess = "no-access";

    public string Reason { get; } = reason;
}
