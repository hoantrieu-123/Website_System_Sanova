using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Core;

namespace Sanova.Api.Identity;

/// <summary>Danh tính lấy từ phiên máy chủ; không tin actorId/role do client gửi.</summary>
public sealed record UserContext(
    Guid UserId,
    Guid SessionId,
    string Username,
    string DisplayName,
    string EmployeeCode,
    IReadOnlyDictionary<Guid, string> Roles,
    bool IsAdmin = false)
{
    /// <summary>Xem/quản lý dữ liệu kho trên web: TEAM_LEADER của kho (quản trị hệ thống được coi là TEAM_LEADER mọi kho).</summary>
    public bool CanManage(Guid warehouseId) => IsTeamLeader(warehouseId);

    public bool IsTeamLeader(Guid warehouseId) => Roles.TryGetValue(warehouseId, out var r) && r == Sanova.Core.Roles.TeamLeader;
    public bool IsEmployee(Guid warehouseId) => Roles.TryGetValue(warehouseId, out var r) && r == Sanova.Core.Roles.Employee;
    public bool HasAccess(Guid warehouseId) => Roles.ContainsKey(warehouseId);
}

public sealed class CurrentUser(IHttpContextAccessor http, SanovaDbContext db)
{
    private UserContext? _cached;

    public async Task<UserContext> GetAsync(CancellationToken ct)
    {
        if (_cached is not null) return _cached;
        var principal = http.HttpContext?.User;
        var sub = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        var sid = principal?.FindFirst("sid")?.Value;
        if (!Guid.TryParse(sub, out var userId) || !Guid.TryParse(sid, out var sessionId))
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated, "Cần đăng nhập.");

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated, "Cần đăng nhập.");
        // Quản trị hệ thống: quyền TEAM_LEADER ở mọi kho đang hoạt động (xem phiếu, báo cáo, đối soát, quản lý kệ).
        // Không có quyền EMPLOYEE nên không tạo được phiếu kho (tách tài khoản quản trị khỏi tác nghiệp).
        var roles = user.IsAdmin
            ? await db.Warehouses.AsNoTracking().Where(w => w.Active).ToDictionaryAsync(w => w.Id, _ => Sanova.Core.Roles.TeamLeader, ct)
            : await db.UserWarehouseRoles.AsNoTracking()
                .Where(r => r.UserId == userId)
                .Join(db.Warehouses.Where(w => w.Active), r => r.WarehouseId, w => w.Id, (r, w) => r)
                .ToDictionaryAsync(r => r.WarehouseId, r => r.Role, ct);
        _cached = new UserContext(userId, sessionId, user.Username, user.DisplayName, user.EmployeeCode, roles, user.IsAdmin);
        return _cached;
    }

    /// <summary>Yêu cầu quyền trong kho; role null = chỉ cần được cấp kho.</summary>
    public async Task<UserContext> RequireAsync(Guid warehouseId, string? role, CancellationToken ct)
    {
        var u = await GetAsync(ct);
        if (!u.Roles.TryGetValue(warehouseId, out var r) || (role is not null && r != role))
            throw ApiException.Forbidden();
        return u;
    }

    /// <summary>Chỉ quản trị hệ thống (web quản trị: sản phẩm, tài khoản, nhật ký).</summary>
    public async Task<UserContext> RequireAdminAsync(CancellationToken ct)
    {
        var u = await GetAsync(ct);
        if (!u.IsAdmin) throw ApiException.Forbidden("Chức năng chỉ dành cho quản trị hệ thống.");
        return u;
    }

    /// <summary>TEAM_LEADER của kho hoặc quản trị hệ thống.</summary>
    public async Task<UserContext> RequireManagerAsync(Guid warehouseId, CancellationToken ct)
    {
        var u = await GetAsync(ct);
        if (!u.CanManage(warehouseId)) throw ApiException.Forbidden();
        return u;
    }
}

public sealed class TokenService(IOptions<AuthOptions> options, TimeProvider clock)
{
    private readonly AuthOptions _o = options.Value;

    public static SymmetricSecurityKey KeyFrom(AuthOptions o) => new(Encoding.UTF8.GetBytes(o.SigningKey));

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(AppUser user, Guid sessionId)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(_o.AccessTokenMinutes);
        var handler = new JsonWebTokenHandler();
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("sid", sessionId.ToString()),
                new Claim("name", user.Username),
            ]),
            SigningCredentials = new SigningCredentials(KeyFrom(_o), SecurityAlgorithms.HmacSha256),
        });
        return (token, expires);
    }
}

public sealed record LoginRequest(string Username, string Password, string DeviceId, string? DeviceName);
public sealed record RefreshRequest(string RefreshToken, string DeviceId);
public sealed record UserDto(Guid Id, string Username, string EmployeeCode, string DisplayName, bool IsAdmin = false);
public sealed record WarehouseAccessDto(Guid Id, string Code, string Name, string Role, string BusinessTimeZone, DateOnly? LedgerStartDate);
public sealed record SessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId,
    DateTimeOffset OfflineGrantExpiresAt,
    UserDto User,
    IReadOnlyList<WarehouseAccessDto> Warehouses,
    DateTimeOffset ServerTime);
public sealed record MeResponse(UserDto User, IReadOnlyList<WarehouseAccessDto> Warehouses, DateTimeOffset OfflineGrantExpiresAt, DateTimeOffset ServerTime);

public sealed class AuthService(
    SanovaDbContext db,
    TokenService tokens,
    TimeProvider clock,
    IOptions<AuthOptions> options,
    ILogger<AuthService> log)
{
    private readonly AuthOptions _o = options.Value;
    private static readonly PasswordHasher<AppUser> Hasher = new();

    public static string HashPassword(AppUser user, string password) => Hasher.HashPassword(user, password);

    public async Task<SessionResponse> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrEmpty(req.Password))
            throw ApiException.Validation("Nhập tên đăng nhập và mật khẩu.",
                new { fields = new[] { string.IsNullOrWhiteSpace(req.Username) ? "username" : null, string.IsNullOrEmpty(req.Password) ? "password" : null }.Where(f => f is not null) });
        if (string.IsNullOrWhiteSpace(req.DeviceId) || req.DeviceId.Length > 128)
            throw ApiException.Validation("Thiếu định danh thiết bị.");

        var now = clock.GetUtcNow();
        var username = req.Username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username && !u.IsSystem, ct);
        if (user is null)
        {
            // Không tiết lộ tài khoản có tồn tại hay không.
            await AuditAsync(null, username, "LOGIN_FAILED", "UNKNOWN_USER", req.DeviceName, ct);
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials, "Tên đăng nhập hoặc mật khẩu không đúng.");
        }
        if (!user.Active || user.Locked)
        {
            await AuditAsync(user, user.Username, "LOGIN_FAILED", "ACCOUNT_LOCKED", req.DeviceName, ct);
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.AccountLocked, "Tài khoản đã bị khóa. Liên hệ quản lý kho.");
        }
        if (user.LockoutUntil is { } until && until > now)
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.AccountTemporarilyLocked,
                "Đăng nhập sai quá nhiều lần. Thử lại sau.", new { retryAfter = until });

        var verify = Hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= _o.MaxFailedLogins)
            {
                user.LockoutUntil = now.AddMinutes(_o.LockoutMinutes);
                user.FailedLoginCount = 0;
            }
            AddAudit(user, user.Username, "LOGIN_FAILED", "INVALID_PASSWORD", req.DeviceName);
            await db.SaveChangesAsync(ct);
            log.LogWarning("Failed login for user {UserId}", user.Id);
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials, "Tên đăng nhập hoặc mật khẩu không đúng.");
        }
        if (verify == PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash = Hasher.HashPassword(user, req.Password);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;

        var warehouses = await LoadWarehousesAsync(user.Id, ct);
        if (warehouses.Count == 0)
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Tài khoản chưa được cấp kho làm việc.");

        var refresh = Tokens.NewOpaqueToken();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            DeviceId = req.DeviceId.Trim(),
            DeviceName = req.DeviceName?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 128)] : null,
            RefreshTokenHash = Tokens.Sha256(refresh),
            CreatedAt = now,
            LastSeenAt = now,
            RefreshExpiresAt = now.AddDays(_o.RefreshTokenDays),
        };
        db.UserSessions.Add(session);
        AddAudit(user, user.Username, "LOGIN", "OK", session.DeviceName);
        await db.SaveChangesAsync(ct);
        log.LogInformation("User {UserId} logged in on session {SessionId}", user.Id, session.Id);
        return Build(user, session, refresh, warehouses, now);
    }

    public async Task<SessionResponse> RefreshAsync(RefreshRequest req, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = Tokens.Sha256(req.RefreshToken ?? "");
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);
        if (session is null || session.RevokedAt is not null || session.RefreshExpiresAt <= now || session.DeviceId != req.DeviceId)
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.SessionExpired, "Phiên đã hết hạn. Đăng nhập lại khi có mạng.");
        var user = await db.Users.FirstAsync(u => u.Id == session.UserId, ct);
        if (!user.Active || user.Locked)
        {
            session.RevokedAt = now;
            await db.SaveChangesAsync(ct);
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.AccountLocked, "Tài khoản đã bị khóa. Liên hệ quản lý kho.");
        }
        var warehouses = await LoadWarehousesAsync(user.Id, ct);
        var refresh = Tokens.NewOpaqueToken();
        session.RefreshTokenHash = Tokens.Sha256(refresh);
        session.LastSeenAt = now;
        session.RefreshExpiresAt = now.AddDays(_o.RefreshTokenDays);
        await db.SaveChangesAsync(ct);
        return Build(user, session, refresh, warehouses, now);
    }

    public async Task LogoutAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is { RevokedAt: null })
        {
            session.RevokedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<MeResponse> MeAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var now = clock.GetUtcNow();
        return new MeResponse(ToDto(user), await LoadWarehousesAsync(userId, ct), now.AddHours(_o.OfflineGrantHours), now);
    }

    private async Task<List<WarehouseAccessDto>> LoadWarehousesAsync(Guid userId, CancellationToken ct)
    {
        // Quản trị hệ thống thấy mọi kho với vai trò TEAM_LEADER (Android chỉ biết hai vai trò EMPLOYEE/TEAM_LEADER).
        if (await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsAdmin, ct))
            return await db.Warehouses.AsNoTracking().Where(w => w.Active).OrderBy(w => w.Code)
                .Select(w => new WarehouseAccessDto(w.Id, w.Code, w.Name, Sanova.Core.Roles.TeamLeader, w.BusinessTimeZone, w.LedgerStartDate))
                .ToListAsync(ct);
        return await (from r in db.UserWarehouseRoles.AsNoTracking()
                      join w in db.Warehouses.AsNoTracking() on r.WarehouseId equals w.Id
                      where r.UserId == userId && w.Active
                      orderby w.Code
                      select new WarehouseAccessDto(w.Id, w.Code, w.Name, r.Role, w.BusinessTimeZone, w.LedgerStartDate))
            .ToListAsync(ct);
    }

    /// <summary>Nhật ký đăng nhập: chỉ tên đăng nhập, thiết bị và kết quả; không ghi mật khẩu/token.</summary>
    private void AddAudit(AppUser? user, string username, string action, string result, string? device)
    {
        var name = username.Length > 64 ? username[..64] : username;
        db.AdminAuditLogs.Add(new AdminAuditLog
        {
            At = clock.GetUtcNow(), ActorId = user?.Id, ActorName = user?.DisplayName ?? name, Action = action, EntityType = "SESSION",
            EntityId = user?.Id.ToString(), EntityLabel = name, Result = result == "OK" ? "OK" : "FAILED",
            DetailJson = Json.Serialize(new { reason = result == "OK" ? null : result, device = device is { Length: > 128 } d ? d[..128] : device }),
        });
    }

    private async Task AuditAsync(AppUser? user, string username, string action, string result, string? device, CancellationToken ct)
    {
        AddAudit(user, username, action, result, device);
        await db.SaveChangesAsync(ct);
    }

    private SessionResponse Build(AppUser user, UserSession session, string refresh, List<WarehouseAccessDto> warehouses, DateTimeOffset now)
    {
        var (access, accessExp) = tokens.CreateAccessToken(user, session.Id);
        return new SessionResponse(access, accessExp, refresh, session.RefreshExpiresAt, session.Id,
            now.AddHours(_o.OfflineGrantHours), ToDto(user), warehouses, now);
    }

    private static UserDto ToDto(AppUser u) => new(u.Id, u.Username, u.EmployeeCode, u.DisplayName, u.IsAdmin);
}

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/auth").WithTags("Auth");
        g.MapPost("/login", async (LoginRequest req, AuthService auth, CancellationToken ct) => Results.Ok(await auth.LoginAsync(req, ct)))
            .AllowAnonymous().RequireRateLimiting("login");
        g.MapPost("/refresh", async (RefreshRequest req, AuthService auth, CancellationToken ct) => Results.Ok(await auth.RefreshAsync(req, ct)))
            .AllowAnonymous().RequireRateLimiting("login");
        g.MapPost("/logout", async (CurrentUser cu, AuthService auth, CancellationToken ct) =>
        {
            var u = await cu.GetAsync(ct);
            await auth.LogoutAsync(u.SessionId, ct);
            return Results.NoContent();
        }).RequireAuthorization();
        // App báo "đang mở" mỗi 60 giây khi ở tiền cảnh. Không cần làm gì thêm: bước xác thực token đã ghi LastSeenAt (Presence).
        g.MapPost("/heartbeat", () => Results.NoContent()).RequireAuthorization();
        app.MapGet("/api/v1/me", async (CurrentUser cu, AuthService auth, CancellationToken ct) =>
        {
            var u = await cu.GetAsync(ct);
            return Results.Ok(await auth.MeAsync(u.UserId, ct));
        }).RequireAuthorization().WithTags("Auth");
    }
}
