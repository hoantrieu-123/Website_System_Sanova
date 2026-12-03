using System.Collections.Concurrent;
using System.Globalization;

namespace Sanova.Web.Infrastructure;

/// <summary>
/// Định dạng hiển thị. Số kiểu Việt Nam (23.832). Thiếu dữ liệu là null và hiện "Chưa đủ dữ liệu", không bao giờ thành 0.
/// Thời điểm hiển thị theo múi giờ của kho (Asia/Manila), không theo máy chủ hay máy người dùng.
/// </summary>
public static class Fmt
{
    public const string Missing = "Chưa đủ dữ liệu";
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Zones = new();

    public static string Num(int? v, string missing = Missing) => v is null ? missing : v.Value.ToString("N0", Vi);
    public static string Num(long v) => v.ToString("N0", Vi);

    public static string Signed(int v) => (v > 0 ? "+" : "") + v.ToString("N0", Vi);

    public static string Pct(int part, int total) =>
        total <= 0 ? "0%" : (part * 100.0 / total).ToString("0.#", Vi) + "%";

    /// <summary>"2026-11-24" → "24/11/2026" (ngày nghiệp vụ, không đổi múi giờ).</summary>
    public static string Day(string? d) =>
        d is { Length: >= 10 } ? $"{d[8..10]}/{d[5..7]}/{d[..4]}" : "—";

    public static string ShortDay(string? d) => d is { Length: >= 10 } ? $"{d[8..10]}/{d[5..7]}" : "—";

    public static string DateTime(DateTimeOffset? t, string tz) =>
        t is null ? "—" : TimeZoneInfo.ConvertTime(t.Value, Zone(tz)).ToString("dd/MM/yyyy HH:mm", Vi);

    public static string TodayIn(string tz, TimeProvider? clock = null) =>
        TimeZoneInfo.ConvertTime((clock ?? TimeProvider.System).GetUtcNow(), Zone(tz)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string AddDays(string day, int n) =>
        DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(n).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Ngày hợp lệ dạng yyyy-MM-dd (tham số lọc từ URL).</summary>
    public static bool IsDay(string? s) =>
        s is { Length: 10 } && DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static string DayOr(string? s, string fallback) => IsDay(s) ? s! : fallback;

    /// <summary>Độ lệch UTC của múi giờ, ví dụ "UTC+8".</summary>
    public static string UtcOffset(string tz)
    {
        var off = Zone(tz).GetUtcOffset(System.DateTime.UtcNow);
        var sign = off < TimeSpan.Zero ? "−" : "+";
        var abs = off.Duration();
        return abs.Minutes == 0 ? $"UTC{sign}{abs.Hours}" : $"UTC{sign}{abs.Hours}:{abs.Minutes:00}";
    }

    private static TimeZoneInfo Zone(string tz) => Zones.GetOrAdd(tz, id =>
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    });

    // ------------------------------------------------------------------ nhãn tiếng Việt
    public static string ReceiptType(string? t) => t switch
    {
        "INBOUND" => "Nhập kho",
        "ISSUE" => "Xuất kho",
        "TRANSFER" => "Điều chuyển",
        "RETURN" => "Hoàn hàng",
        null => "—",
        _ => t,
    };

    public static readonly IReadOnlyList<(string Value, string Label)> ReceiptTypes =
        [("INBOUND", "Nhập kho"), ("ISSUE", "Xuất kho"), ("TRANSFER", "Điều chuyển"), ("RETURN", "Hoàn hàng")];

    public static string MovementKind(string k) => k switch
    {
        "RECEIVE" => "Nhập kho",
        "OPENING" => "Tồn đầu kỳ",
        "ISSUE" => "Xuất kho",
        "TRANSFER_OUT" => "Chuyển đi",
        "TRANSFER_IN" => "Chuyển đến",
        "RETURN" => "Hoàn hàng",
        _ => k,
    };

    public static string Role(string r) => r switch
    {
        "EMPLOYEE" => "Nhân viên kho",
        "TEAM_LEADER" => "Team Leader",
        "ADMIN" => "Quản trị hệ thống",
        _ => r,
    };

    public static readonly IReadOnlyList<(string Value, string Label)> AuditActions =
    [
        ("LOGIN", "Đăng nhập"), ("LOGIN_FAILED", "Đăng nhập thất bại"), ("CREATE", "Tạo mới"), ("UPDATE", "Cập nhật"), ("DELETE", "Xóa"),
        ("DEACTIVATE", "Ngưng sử dụng"), ("ACTIVATE", "Dùng lại"), ("LOCK", "Tạm khóa"), ("UNLOCK", "Mở khóa"),
        ("RESET_PASSWORD", "Đặt lại mật khẩu"), ("GRANT_ADMIN", "Cấp quyền quản trị"), ("REVOKE_ADMIN", "Thu hồi quyền quản trị"),
        ("UNDO", "Hoàn tác phiếu"), ("PURGE", "Dọn sạch dữ liệu kho"), ("STEP_UP_SENT", "Gửi mã xác nhận"), ("STEP_UP_FAILED", "Nhập sai mã xác nhận"),
    ];

    public static readonly IReadOnlyList<(string Value, string Label)> AuditEntities =
        [("SESSION", "Phiên đăng nhập"), ("USER", "Tài khoản"), ("PRODUCT", "Sản phẩm"), ("SHELF", "Kệ"), ("LOCATION", "Tầng / vị trí"),
         ("RECEIPT", "Phiếu"), ("WAREHOUSE", "Kho"), ("STEP_UP", "Mã xác nhận")];

    public static string AuditAction(string a) => AuditActions.FirstOrDefault(x => x.Value == a).Label ?? a;
    public static string AuditEntity(string e) => AuditEntities.FirstOrDefault(x => x.Value == e).Label ?? e;

    public static string ReceiptEvent(string e) => e switch
    {
        "SAVED_ON_DEVICE" => "Lưu trên điện thoại",
        "SYNCED" => "Máy chủ ghi nhận",
        "REJECTED" => "Máy chủ từ chối",
        "CANCELLED" => "Người lập hủy",
        _ => e,
    };

    // ------------------------------------------------------------------ thông báo (W16)
    /// <summary>Kết quả phiếu trong thông báo: (nhãn, tông màu badge/biểu tượng, tên biểu tượng).</summary>
    public static (string Label, string Tone, string Icon) EventStatus(string eventType) => eventType switch
    {
        "SYNCED" => ("Đã ghi nhận", "ok", "check"),
        "REJECTED" => ("Cần xử lý", "warn", "alert"),
        "CANCELLED" => ("Đã hủy", "mute", "x"),
        "SAVED_ON_DEVICE" => ("Lưu trên điện thoại", "info", "info"),
        _ => (eventType, "mute", "info"),
    };

    /// <summary>Bộ lọc "Kết quả" ở trang thông báo (giá trị eventType của API).</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> EventResults = [("SYNCED", "Đã ghi nhận"), ("REJECTED", "Cần xử lý")];

    /// <summary>Nội dung thông báo: số PCS đã ghi nhận, hoặc lý do bị từ chối (bỏ tiền tố "Cần xử lý · " máy chủ ghi sẵn).</summary>
    public static string EventDetail(string eventType, string summary, int totalPcs)
    {
        const string rejected = "Cần xử lý · ";
        return eventType switch
        {
            "SYNCED" => $"{Num(totalPcs)} PCS",
            "REJECTED" when summary.StartsWith(rejected, StringComparison.Ordinal) => summary[rejected.Length..],
            _ => summary,
        };
    }

    /// <summary>Ngày (yyyy-MM-dd) của một thời điểm theo múi giờ kho, để nhóm thông báo theo ngày.</summary>
    public static string LocalDay(DateTimeOffset t, string tz) =>
        TimeZoneInfo.ConvertTime(t, Zone(tz)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Giờ "14:05" theo múi giờ kho.</summary>
    public static string Time(DateTimeOffset t, string tz) =>
        TimeZoneInfo.ConvertTime(t, Zone(tz)).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Giờ ngắn của thông báo: hôm nay "14:05", hôm qua "Hôm qua 14:05", cùng năm "28/11 14:05", năm khác "28/11/2025".</summary>
    public static string When(DateTimeOffset t, string tz, string today)
    {
        var day = LocalDay(t, tz);
        var time = Time(t, tz);
        if (day == today) return time;
        if (day == AddDays(today, -1)) return "Hôm qua " + time;
        return day[..4] == today[..4] ? $"{ShortDay(day)} {time}" : Day(day);
    }

    /// <summary>Tiêu đề nhóm theo ngày: "Hôm nay · 01/12", "Hôm qua · 30/11", còn lại "Thứ Sáu · 28/11/2026".</summary>
    public static string DayHeading(string day, string today)
    {
        if (day == today) return "Hôm nay · " + ShortDay(day);
        if (day == AddDays(today, -1)) return "Hôm qua · " + ShortDay(day);
        var weekday = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek switch
        {
            DayOfWeek.Monday => "Thứ Hai",
            DayOfWeek.Tuesday => "Thứ Ba",
            DayOfWeek.Wednesday => "Thứ Tư",
            DayOfWeek.Thursday => "Thứ Năm",
            DayOfWeek.Friday => "Thứ Sáu",
            DayOfWeek.Saturday => "Thứ Bảy",
            _ => "Chủ Nhật",
        };
        return $"{weekday} · {Day(day)}";
    }

    /// <summary>Số trên chuông: tối đa "99+".</summary>
    public static string Badge(int n) => n > 99 ? "99+" : n.ToString(CultureInfo.InvariantCulture);

    /// <summary>Mức đủ dữ liệu của báo cáo: (nhãn, kiểu badge).</summary>
    public static (string Label, string Tone) Completeness(string c) => c switch
    {
        "COMPLETE" => ("Đủ dữ liệu", "ok"),
        "PARTIAL" => ("Thiếu một phần", "warn"),
        "OPENING_UNKNOWN" => ("Chưa đủ dữ liệu tồn đầu kỳ", "warn"),
        "INSUFFICIENT" or "INSUFFICIENT_DATA" => ("Chưa đủ dữ liệu", "err"),
        _ => (c, "warn"),
    };

    public static (string Label, string Tone) ReconResult(string r) => r switch
    {
        "MATCHED" => ("Khớp", "ok"),
        "MISMATCH" => ("Chênh lệch", "err"),
        "INSUFFICIENT_DATA" => ("Chưa đủ dữ liệu", "warn"),
        _ => (r, "mute"),
    };

    public static string ReconKind(string k) => k switch
    {
        "BOX_BALANCE" => "Số dư box",
        "RECEIPT_MOVEMENTS" => "Chuyển động theo phiếu",
        "LOCATION_OCCUPANCY" => "Chỗ chứa vị trí",
        "SCOPE" => "Phạm vi đối soát",
        _ => k,
    };

    public static string ContainerKind(string? k) => k switch
    {
        "ORIGINAL" => "thùng gốc",
        "EXISTING" => "thùng có sẵn",
        "NEW" => "thùng mới",
        _ => k ?? "",
    };
}
