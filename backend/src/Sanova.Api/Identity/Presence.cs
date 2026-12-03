using Sanova.Api.Data;

namespace Sanova.Api.Identity;

/// <summary>
/// Trạng thái trực tuyến của thiết bị (W12, thẻ Thiết bị).
/// <list type="bullet">
/// <item>Mỗi request có token hợp lệ cập nhật <see cref="UserSession.LastSeenAt"/>, nhưng tối đa <see cref="TouchEvery"/> mới ghi một lần
/// (bước xác thực token, ServiceSetup).</item>
/// <item>App Android gửi <c>POST /api/v1/auth/heartbeat</c> mỗi 60 giây khi đang mở trên màn hình. Web quản trị gọi API theo từng trang.</item>
/// <item>Trực tuyến = phiên còn hiệu lực (chưa đăng xuất/thu hồi, chưa hết hạn) và máy chủ thấy phiên trong <see cref="OnlineWindow"/>.</item>
/// </list>
/// </summary>
public static class Presence
{
    public static readonly TimeSpan TouchEvery = TimeSpan.FromSeconds(30);

    /// <summary>3 heartbeat liên tiếp: mạng chập chờn mất một hai lần vẫn không bị báo ngoại tuyến.</summary>
    public static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(3);

    public static bool IsOnline(UserSession s, DateTimeOffset now) =>
        s.RevokedAt is null && s.RefreshExpiresAt > now && now - s.LastSeenAt <= OnlineWindow;
}
