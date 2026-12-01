using System.Security.Claims;
using Sanova.Web.Api;

namespace Sanova.Web.Auth;

/// <summary>Người dùng và kho đang xem của request hiện tại (đọc từ cookie phiên). Dùng trong controller và view.</summary>
public sealed class WebContext(IHttpContextAccessor accessor)
{
    public const string WarehouseCookie = "sanova.wh";
    public const string DefaultTimeZone = "Asia/Manila";

    private string? _whRaw;
    private List<WarehouseAccess> _warehouses = [];

    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsSignedIn => User.Identity?.IsAuthenticated == true;
    public Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    public string Username => User.FindFirstValue(ClaimTypes.Name) ?? "";
    public string DisplayName => User.FindFirstValue(WebClaims.DisplayName) ?? Username;
    public string EmployeeCode => User.FindFirstValue(WebClaims.EmployeeCode) ?? "";
    public bool IsAdmin => User.FindFirstValue(WebClaims.IsAdmin) == "true";
    public string RoleText => IsAdmin ? "Quản trị hệ thống" : "Team Leader";

    /// <summary>Số phiếu bị từ chối chưa có phiếu thay thế (mục Tiếp nhận thiết bị). null = chưa tải được.</summary>
    public int? Attention { get; set; }

    /// <summary>Chuông thông báo ở thanh trên cùng: số chưa đọc và vài thông báo mới nhất. null = chưa tải được.</summary>
    public BellData? Bell { get; set; }

    public IReadOnlyList<WarehouseAccess> Warehouses
    {
        get
        {
            var raw = User.FindFirstValue(WebClaims.Warehouses);
            if (!ReferenceEquals(raw, _whRaw))
            {
                _whRaw = raw;
                _warehouses = WebSession.ReadWarehouses(User);
            }
            return _warehouses;
        }
    }

    /// <summary>Kho đang xem: lựa chọn trước đó (cookie) nếu vẫn còn quyền, sau đó kho SANOVA, rồi kho đầu tiên.</summary>
    public WarehouseAccess? Warehouse
    {
        get
        {
            var list = Warehouses;
            if (list.Count == 0) return null;
            var chosen = accessor.HttpContext?.Request.Cookies[WarehouseCookie];
            if (Guid.TryParse(chosen, out var id) && list.FirstOrDefault(w => w.Id == id) is { } w) return w;
            return list.FirstOrDefault(x => x.Code == "SANOVA") ?? list[0];
        }
    }

    public string TimeZone => Warehouse?.BusinessTimeZone ?? DefaultTimeZone;

    public string Initials
    {
        get
        {
            var parts = DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            var first = parts[0][..1];
            var last = parts.Length > 1 ? parts[^1][..1] : "";
            return (first + last).ToUpperInvariant();
        }
    }
}

/// <summary>Dữ liệu chuông: Watermark dùng cho "Đọc tất cả" ngay trong bảng thông báo.</summary>
public sealed record BellData(int Unread, long Watermark, IReadOnlyList<ReceiptEvent> Latest);
