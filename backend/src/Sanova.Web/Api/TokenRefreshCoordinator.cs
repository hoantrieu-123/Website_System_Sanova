using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace Sanova.Web.Api;

/// <summary>
/// API xoay vòng refresh token: dùng xong một lần là token cũ hết hiệu lực. Nếu hai request (hai tab, hoặc hai lệnh gọi
/// song song) cùng làm mới bằng một token cũ, request thứ hai sẽ bị từ chối và người dùng bị đăng xuất oan.
/// Lớp này xếp hàng các lần làm mới theo phiên và cho request đến sau dùng lại kết quả vừa có (giữ 2 phút).
/// </summary>
public sealed class TokenRefreshCoordinator(IMemoryCache cache)
{
    private static readonly TimeSpan ReuseWindow = TimeSpan.FromMinutes(2);
    private readonly SemaphoreSlim[] _gates = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<SessionResponse> RefreshAsync(Guid sessionId, string refreshToken, Func<Task<SessionResponse>> refresh, CancellationToken ct)
    {
        var key = "sanova.refresh:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
        if (cache.TryGetValue(key, out SessionResponse? done) && done is not null) return done;

        var gate = _gates[(sessionId.GetHashCode() & int.MaxValue) % _gates.Length];
        await gate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(key, out done) && done is not null) return done;
            var fresh = await refresh();
            cache.Set(key, fresh, ReuseWindow);
            return fresh;
        }
        finally
        {
            gate.Release();
        }
    }
}
