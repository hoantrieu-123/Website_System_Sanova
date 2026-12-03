using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Api.Admin;

public sealed record AdminProductDto(Guid Id, string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize,
    bool Active, int SortOrder, int Version, DateTimeOffset? UpdatedAt, int BoxesInStock, int PcsInStock);
public sealed record CreateProductRequest(string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize, int? SortOrder);
public sealed record UpdateProductRequest(string Name, int DefaultPackSize, bool Active, int SortOrder, int Version);

public sealed record WarehouseRoleDto(Guid WarehouseId, string WarehouseCode, string WarehouseName, string Role);
public sealed record AdminUserDto(Guid Id, string Username, string DisplayName, string EmployeeCode, bool IsAdmin, bool Active, bool Locked,
    DateTimeOffset? LockoutUntil, int Version, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt, int OpenSessions, List<WarehouseRoleDto> Roles);
public sealed record RoleAssignment(Guid WarehouseId, string Role);
public sealed record CreateUserRequest(string Username, string DisplayName, string EmployeeCode, string Password, bool IsAdmin, List<RoleAssignment>? Roles);
public sealed record UpdateUserRequest(string DisplayName, string EmployeeCode, bool IsAdmin, List<RoleAssignment>? Roles, int Version);
public sealed record SetLockRequest(bool Locked, int Version);
public sealed record ResetPasswordRequest(string Password, int Version);

public sealed record AuditEntryDto(string Id, string Source, DateTimeOffset At, Guid? ActorId, string ActorName, string Action, string EntityType,
    string? EntityId, string? EntityLabel, Guid? WarehouseId, string? WarehouseCode, string Result, string DetailJson);
public sealed record AuditFilter(DateOnly? From, DateOnly? To, string? EntityType, string? Action, string? Result, Guid? WarehouseId, string? Q,
    string? Cursor, int? Limit);

/// <summary>
/// Quản trị hệ thống cho web: danh mục sản phẩm, tài khoản/quyền và nhật ký. Mọi thao tác yêu cầu IsAdmin ở máy chủ,
/// kiểm tra version (không ghi đè người khác) và ghi nhật ký trước/sau đã làm sạch (không có mật khẩu, hash, token).
/// Mã sản phẩm, tiền tố box và mã ngắn không sửa sau khi tạo vì đã in trên QR/box và được Android dùng để nhận diện.
/// </summary>
public sealed partial class AdminService(SanovaDbContext db, TimeProvider clock, ILogger<AdminService> log)
{
    [GeneratedRegex("^[A-Z][A-Z0-9_]{1,31}$")]
    private static partial Regex ProductCodePattern();

    [GeneratedRegex("^[A-Z]{1,4}$")]
    private static partial Regex BoxPrefixPattern();

    [GeneratedRegex("^[A-Z0-9]{1,4}$")]
    private static partial Regex ShortCodePattern();

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,63}$")]
    private static partial Regex UsernamePattern();

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{0,31}$")]
    private static partial Regex EmployeeCodePattern();

    public const int MaxPackSize = 10_000;

    // ---------------- Sản phẩm ----------------

    public async Task<List<AdminProductDto>> ListProductsAsync(CancellationToken ct)
    {
        var stock = await (from s in db.BoxStates.AsNoTracking()
                           join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
                           where s.PhysicalState == BoxStates.OnShelf && s.OnShelfPcs > 0
                           group s by b.ProductId into g
                           select new { ProductId = g.Key, Boxes = g.Count(), Pcs = g.Sum(x => x.OnShelfPcs) })
            .ToDictionaryAsync(x => x.ProductId, ct);
        return (await db.Products.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.CanonicalCode).ToListAsync(ct))
            .Select(p => ToDto(p, stock.TryGetValue(p.Id, out var s) ? s.Boxes : 0, stock.TryGetValue(p.Id, out var t) ? t.Pcs : 0))
            .ToList();
    }

    public async Task<AdminProductDto> CreateProductAsync(UserContext actor, CreateProductRequest req, CancellationToken ct)
    {
        var code = (req.CanonicalCode ?? "").Trim().ToUpperInvariant();
        var name = (req.Name ?? "").Trim();
        var prefix = (req.BoxPrefix ?? "").Trim().ToUpperInvariant();
        var shortCode = (req.ShortCode ?? "").Trim().ToUpperInvariant();
        var fields = new List<string>();
        if (!ProductCodePattern().IsMatch(code)) fields.Add("canonicalCode");
        if (name.Length is 0 or > 128) fields.Add("name");
        if (!BoxPrefixPattern().IsMatch(prefix)) fields.Add("boxPrefix");
        if (!ShortCodePattern().IsMatch(shortCode)) fields.Add("shortCode");
        if (req.DefaultPackSize is <= 0 or > MaxPackSize) fields.Add("defaultPackSize");
        if (fields.Count > 0) throw ApiException.Validation("Thông tin sản phẩm chưa hợp lệ.", new { fields });

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.Products.AnyAsync(p => p.CanonicalCode == code, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã sản phẩm {code} đã tồn tại.", new { field = "canonicalCode" });
        if (await db.Products.AnyAsync(p => p.BoxPrefix == prefix, ct) ||
            await db.ProductAliases.AnyAsync(a => a.Context == AliasContexts.BoxPrefix && a.Alias == prefix, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Tiền tố box {prefix} đã được dùng.", new { field = "boxPrefix" });
        if (await db.Products.AnyAsync(p => p.ShortCode == shortCode, ct) ||
            await db.ProductAliases.AnyAsync(a => a.Context == AliasContexts.ShortCode && a.Alias == shortCode, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã ngắn {shortCode} đã được dùng.", new { field = "shortCode" });

        var now = clock.GetUtcNow();
        var sort = req.SortOrder ?? ((await db.Products.MaxAsync(p => (int?)p.SortOrder, ct) ?? 0) + 1);
        var p = new Product
        {
            Id = DeterministicGuid.From("product:" + code), CanonicalCode = code, Name = name, BoxPrefix = prefix, ShortCode = shortCode,
            DefaultPackSize = req.DefaultPackSize, Active = true, SortOrder = sort, Version = 1, UpdatedAt = now,
        };
        db.Products.Add(p);
        db.ProductAliases.Add(new ProductAlias { Id = DeterministicGuid.From($"alias:{AliasContexts.BoxPrefix}:{prefix}"), ProductId = p.Id, Context = AliasContexts.BoxPrefix, Alias = prefix });
        db.ProductAliases.Add(new ProductAlias { Id = DeterministicGuid.From($"alias:{AliasContexts.ShortCode}:{shortCode}"), ProductId = p.Id, Context = AliasContexts.ShortCode, Alias = shortCode });
        Audit(actor, "CREATE", "PRODUCT", p.Id.ToString(), code, null, new { after = Snapshot(p) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(p, 0, 0);
    }

    /// <summary>Sửa tên, quy cách mặc định, thứ tự và trạng thái. Quy cách mới chỉ áp dụng cho box nhập sau; box/phiếu cũ giữ quy cách đã chụp.</summary>
    public async Task<AdminProductDto> UpdateProductAsync(UserContext actor, Guid id, UpdateProductRequest req, CancellationToken ct)
    {
        var name = (req.Name ?? "").Trim();
        var fields = new List<string>();
        if (name.Length is 0 or > 128) fields.Add("name");
        if (req.DefaultPackSize is <= 0 or > MaxPackSize) fields.Add("defaultPackSize");
        if (req.SortOrder is < 0 or > 100_000) fields.Add("sortOrder");
        if (fields.Count > 0) throw ApiException.Validation("Thông tin sản phẩm chưa hợp lệ.", new { fields });

        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Không tìm thấy sản phẩm.");
        if (p.Version != req.Version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Sản phẩm vừa được người khác sửa. Tải bản mới để đối chiếu.",
                new { current = ToDto(p, 0, 0) });
        var before = Snapshot(p);
        p.Name = name;
        p.DefaultPackSize = req.DefaultPackSize;
        p.SortOrder = req.SortOrder;
        p.Active = req.Active;
        p.Version++;
        p.UpdatedAt = clock.GetUtcNow();
        var action = before.Active && !p.Active ? "DEACTIVATE" : !before.Active && p.Active ? "ACTIVATE" : "UPDATE";
        Audit(actor, action, "PRODUCT", p.Id.ToString(), p.CanonicalCode, null, new { before, after = Snapshot(p) });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Sản phẩm vừa được người khác sửa. Tải bản mới để đối chiếu.");
        }
        var stock = await (from s in db.BoxStates.AsNoTracking()
                           join b in db.Boxes.AsNoTracking() on s.BoxId equals b.Id
                           where b.ProductId == p.Id && s.PhysicalState == BoxStates.OnShelf && s.OnShelfPcs > 0
                           select s.OnShelfPcs).ToListAsync(ct);
        return ToDto(p, stock.Count, stock.Sum());
    }

    private static AdminProductDto ToDto(Product p, int boxes, int pcs) =>
        new(p.Id, p.CanonicalCode, p.Name, p.BoxPrefix, p.ShortCode, p.DefaultPackSize, p.Active, p.SortOrder, p.Version, p.UpdatedAt, boxes, pcs);

    private static ProductSnapshot Snapshot(Product p) => new(p.Name, p.DefaultPackSize, p.Active, p.SortOrder);

    private sealed record ProductSnapshot(string Name, int DefaultPackSize, bool Active, int SortOrder);

    // ---------------- Tài khoản ----------------

    public async Task<List<AdminUserDto>> ListUsersAsync(CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().Where(u => !u.IsSystem).OrderBy(u => u.Username).ToListAsync(ct);
        var roles = await (from r in db.UserWarehouseRoles.AsNoTracking()
                           join w in db.Warehouses.AsNoTracking() on r.WarehouseId equals w.Id
                           orderby w.Code
                           select new { r.UserId, Dto = new WarehouseRoleDto(w.Id, w.Code, w.Name, r.Role) }).ToListAsync(ct);
        var now = clock.GetUtcNow();
        var sessions = await db.UserSessions.AsNoTracking()
            .GroupBy(s => s.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                LastSeen = g.Max(s => (DateTimeOffset?)s.LastSeenAt),
                Open = g.Count(s => s.RevokedAt == null && s.RefreshExpiresAt > now),
            })
            .ToDictionaryAsync(x => x.UserId, ct);
        var byUser = roles.GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());
        return users.Select(u => ToDto(u, byUser.GetValueOrDefault(u.Id) ?? [],
            sessions.TryGetValue(u.Id, out var s) ? s.LastSeen : null, sessions.TryGetValue(u.Id, out var o) ? o.Open : 0)).ToList();
    }

    public async Task<AdminUserDto> CreateUserAsync(UserContext actor, CreateUserRequest req, CancellationToken ct)
    {
        var username = (req.Username ?? "").Trim().ToLowerInvariant();
        var displayName = (req.DisplayName ?? "").Trim();
        var employeeCode = (req.EmployeeCode ?? "").Trim().ToUpperInvariant();
        var fields = new List<string>();
        if (!UsernamePattern().IsMatch(username)) fields.Add("username");
        if (displayName.Length is 0 or > 128) fields.Add("displayName");
        if (!EmployeeCodePattern().IsMatch(employeeCode)) fields.Add("employeeCode");
        if (!IsAcceptablePassword(req.Password)) fields.Add("password");
        var roles = await ValidateRolesAsync(req.Roles, req.IsAdmin, fields, ct);
        if (fields.Count > 0) throw ApiException.Validation("Thông tin tài khoản chưa hợp lệ.", new { fields });

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Tên đăng nhập {username} đã tồn tại.", new { field = "username" });
        if (await db.Users.AnyAsync(u => u.EmployeeCode == employeeCode, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã nhân viên {employeeCode} đã được dùng.", new { field = "employeeCode" });
        var user = new AppUser
        {
            Id = Guid.NewGuid(), Username = username, DisplayName = displayName, EmployeeCode = employeeCode, Active = true,
            IsAdmin = req.IsAdmin, Version = 1, CreatedAt = clock.GetUtcNow(),
        };
        user.PasswordHash = AuthService.HashPassword(user, req.Password);
        db.Users.Add(user);
        foreach (var r in roles) db.UserWarehouseRoles.Add(new UserWarehouseRole { UserId = user.Id, WarehouseId = r.WarehouseId, Role = r.Role });
        Audit(actor, "CREATE", "USER", user.Id.ToString(), username, null, new { after = await UserSnapshotAsync(user, roles, ct) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        log.LogInformation("User {UserId} created by admin {ActorId}", user.Id, actor.UserId);
        return await GetUserAsync(user.Id, ct);
    }

    /// <summary>Sửa tên hiển thị, mã nhân viên, quyền quản trị và vai trò theo kho. Quyền mới có hiệu lực ngay ở request kế tiếp.</summary>
    public async Task<AdminUserDto> UpdateUserAsync(UserContext actor, Guid id, UpdateUserRequest req, CancellationToken ct)
    {
        var displayName = (req.DisplayName ?? "").Trim();
        var employeeCode = (req.EmployeeCode ?? "").Trim().ToUpperInvariant();
        var fields = new List<string>();
        if (displayName.Length is 0 or > 128) fields.Add("displayName");
        if (!EmployeeCodePattern().IsMatch(employeeCode)) fields.Add("employeeCode");
        var roles = await ValidateRolesAsync(req.Roles, req.IsAdmin, fields, ct);
        if (fields.Count > 0) throw ApiException.Validation("Thông tin tài khoản chưa hợp lệ.", new { fields });

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LoadEditableAsync(id, req.Version, ct);
        if (user.Id == actor.UserId && !req.IsAdmin)
            throw ApiException.Conflict(ErrorCodes.SelfActionNotAllowed, "Không tự bỏ quyền quản trị của chính mình.", new { field = "isAdmin" });
        if (user.IsAdmin && !req.IsAdmin) await EnsureAnotherAdminAsync(user.Id, ct);
        if (employeeCode != user.EmployeeCode && await db.Users.AnyAsync(u => u.EmployeeCode == employeeCode && u.Id != user.Id, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã nhân viên {employeeCode} đã được dùng.", new { field = "employeeCode" });

        var oldRoles = await db.UserWarehouseRoles.Where(r => r.UserId == user.Id).ToListAsync(ct);
        var before = await UserSnapshotAsync(user, oldRoles.Select(r => new RoleAssignment(r.WarehouseId, r.Role)).ToList(), ct);
        user.DisplayName = displayName;
        user.EmployeeCode = employeeCode;
        user.IsAdmin = req.IsAdmin;
        user.Version++;
        db.UserWarehouseRoles.RemoveRange(oldRoles);
        foreach (var r in roles) db.UserWarehouseRoles.Add(new UserWarehouseRole { UserId = user.Id, WarehouseId = r.WarehouseId, Role = r.Role });
        Audit(actor, "UPDATE", "USER", user.Id.ToString(), user.Username, null, new { before, after = await UserSnapshotAsync(user, roles, ct) });
        await SaveUserAsync(ct);
        await tx.CommitAsync(ct);
        return await GetUserAsync(user.Id, ct);
    }

    /// <summary>Tạm khóa/mở khóa. Khóa thu hồi mọi phiên (Android và web phải đăng nhập lại); phiếu chờ trên điện thoại vẫn được giữ.</summary>
    public async Task<AdminUserDto> SetLockAsync(UserContext actor, Guid id, SetLockRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LoadEditableAsync(id, req.Version, ct);
        if (user.Id == actor.UserId)
            throw ApiException.Conflict(ErrorCodes.SelfActionNotAllowed, "Không tự khóa tài khoản đang đăng nhập.");
        if (req.Locked && user.IsAdmin) await EnsureAnotherAdminAsync(user.Id, ct);
        var now = clock.GetUtcNow();
        var revoked = 0;
        if (req.Locked)
        {
            user.Locked = true;
            var sessions = await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ToListAsync(ct);
            foreach (var s in sessions) s.RevokedAt = now;
            revoked = sessions.Count;
        }
        else
        {
            user.Locked = false;
            user.FailedLoginCount = 0;
            user.LockoutUntil = null;
        }
        user.Version++;
        Audit(actor, req.Locked ? "LOCK" : "UNLOCK", "USER", user.Id.ToString(), user.Username, null, new { revokedSessions = revoked });
        await SaveUserAsync(ct);
        await tx.CommitAsync(ct);
        return await GetUserAsync(user.Id, ct);
    }

    /// <summary>Đặt mật khẩu tạm (người dùng đổi sau). Thu hồi mọi phiên đang mở; mật khẩu không được ghi vào log/nhật ký.</summary>
    public async Task<AdminUserDto> ResetPasswordAsync(UserContext actor, Guid id, ResetPasswordRequest req, CancellationToken ct)
    {
        if (!IsAcceptablePassword(req.Password))
            throw ApiException.Validation("Mật khẩu cần 8–128 ký tự.", new { fields = new[] { "password" } });
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LoadEditableAsync(id, req.Version, ct);
        if (user.Id == actor.UserId)
            throw ApiException.Conflict(ErrorCodes.SelfActionNotAllowed,
                "Không đặt lại mật khẩu của chính mình tại đây. Nhờ quản trị khác hoặc dùng lệnh reset-password trên máy chủ.");
        var now = clock.GetUtcNow();
        user.PasswordHash = AuthService.HashPassword(user, req.Password);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        user.Version++;
        var sessions = await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ToListAsync(ct);
        foreach (var s in sessions) s.RevokedAt = now;
        Audit(actor, "RESET_PASSWORD", "USER", user.Id.ToString(), user.Username, null, new { revokedSessions = sessions.Count });
        await SaveUserAsync(ct);
        await tx.CommitAsync(ct);
        return await GetUserAsync(user.Id, ct);
    }

    private static bool IsAcceptablePassword(string? password) => password is { Length: >= 8 and <= 128 } && !string.IsNullOrWhiteSpace(password);

    public static void EnsureAcceptablePassword(string? password)
    {
        if (!IsAcceptablePassword(password))
            throw ApiException.Validation("Mật khẩu cần 8–128 ký tự.", new { fields = new[] { "password" } });
    }

    /// <summary>
    /// Kiểm tra trước khi xin/dùng mã xác nhận cho khóa tài khoản, đặt mật khẩu: tài khoản tồn tại, đúng phiên bản, không phải chính mình.
    /// (Thao tác vẫn kiểm tra lại trong giao dịch.)
    /// </summary>
    public async Task EnsureUserActionAsync(UserContext actor, Guid id, int version, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && !u.IsSystem, ct)
                   ?? throw ApiException.NotFound("Không tìm thấy tài khoản.");
        if (user.Version != version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Tài khoản vừa được người khác sửa. Tải lại để xem bản mới.");
        if (user.Id == actor.UserId)
            throw ApiException.Conflict(ErrorCodes.SelfActionNotAllowed, "Không thực hiện thao tác này trên chính tài khoản đang đăng nhập.");
    }

    private async Task<List<RoleAssignment>> ValidateRolesAsync(List<RoleAssignment>? requested, bool isAdmin, List<string> fields, CancellationToken ct)
    {
        var roles = (requested ?? []).Select(r => new RoleAssignment(r.WarehouseId, (r.Role ?? "").Trim().ToUpperInvariant())).ToList();
        var ids = roles.Select(r => r.WarehouseId).ToList();
        var known = await db.Warehouses.AsNoTracking().Where(w => ids.Contains(w.Id)).Select(w => w.Id).ToListAsync(ct);
        if (roles.Any(r => !Roles.IsValid(r.Role)) || ids.Distinct().Count() != ids.Count || ids.Any(i => !known.Contains(i)))
            fields.Add("roles");
        else if (!isAdmin && roles.Count == 0)
            fields.Add("roles"); // Không có kho thì tài khoản không đăng nhập được.
        return roles;
    }

    private async Task<AppUser> LoadEditableAsync(Guid id, int version, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsSystem, ct) ?? throw ApiException.NotFound("Không tìm thấy tài khoản.");
        if (user.Version != version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Tài khoản vừa được người khác sửa. Tải bản mới để đối chiếu.");
        return user;
    }

    private async Task EnsureAnotherAdminAsync(Guid userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.IsAdmin && u.Active && !u.Locked && !u.IsSystem && u.Id != userId, ct))
            throw ApiException.Conflict(ErrorCodes.LastAdmin, "Đây là quản trị hệ thống đang hoạt động cuối cùng; cấp quyền cho người khác trước.");
    }

    private async Task SaveUserAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Tài khoản vừa được người khác sửa. Tải bản mới để đối chiếu.");
        }
    }

    private async Task<object> UserSnapshotAsync(AppUser u, List<RoleAssignment> roles, CancellationToken ct)
    {
        var ids = roles.Select(r => r.WarehouseId).ToList();
        var codes = await db.Warehouses.AsNoTracking().Where(w => ids.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Code, ct);
        return new
        {
            u.DisplayName, u.EmployeeCode, u.IsAdmin,
            roles = roles.OrderBy(r => codes.GetValueOrDefault(r.WarehouseId)).Select(r => $"{codes.GetValueOrDefault(r.WarehouseId)}:{r.Role}").ToList(),
        };
    }

    private async Task<AdminUserDto> GetUserAsync(Guid id, CancellationToken ct) =>
        (await ListUsersAsync(ct)).First(u => u.Id == id);

    private static AdminUserDto ToDto(AppUser u, List<WarehouseRoleDto> roles, DateTimeOffset? lastSeen, int open) =>
        new(u.Id, u.Username, u.DisplayName, u.EmployeeCode, u.IsAdmin, u.Active, u.Locked, u.LockoutUntil, u.Version, u.CreatedAt, lastSeen, open, roles);

    // ---------------- Nhật ký ----------------

    /// <summary>
    /// Gộp nhật ký quản trị (đăng nhập, sản phẩm, tài khoản) với nhật ký kệ/tầng, mới nhất trước. Cursor = thời điểm của dòng cuối trang.
    /// </summary>
    public async Task<Page<AuditEntryDto>> ListAuditAsync(AuditFilter f, CancellationToken ct)
    {
        var limit = Math.Clamp(f.Limit ?? 50, 1, 200);
        DateTimeOffset? before = null;
        if (!string.IsNullOrWhiteSpace(f.Cursor))
        {
            var c = SeqCursor.Decode(f.Cursor)!.Value;
            before = new DateTimeOffset(c.Seq, TimeSpan.Zero);
        }
        var fromAt = f.From is { } fd ? Insights.StartOfDay(fd, BusinessCalendar.DefaultTimeZone) : (DateTimeOffset?)null;
        var toAt = f.To is { } td ? Insights.StartOfDay(td.AddDays(1), BusinessCalendar.DefaultTimeZone) : (DateTimeOffset?)null;
        var type = f.EntityType?.Trim().ToUpperInvariant();
        var action = f.Action?.Trim().ToUpperInvariant();
        var result = f.Result?.Trim().ToUpperInvariant();
        var q = f.Q?.Trim();

        var items = new List<AuditEntryDto>();
        var catalogTypes = new[] { "SHELF", "LOCATION" };
        if (type is null or "" || type == "SESSION" || type == "USER" || type == "PRODUCT")
        {
            var a = db.AdminAuditLogs.AsNoTracking().AsQueryable();
            if (before is { } b) a = a.Where(x => x.At < b);
            if (fromAt is { } fa) a = a.Where(x => x.At >= fa);
            if (toAt is { } ta) a = a.Where(x => x.At < ta);
            if (!string.IsNullOrEmpty(type)) a = a.Where(x => x.EntityType == type);
            if (!string.IsNullOrEmpty(action)) a = a.Where(x => x.Action == action);
            if (!string.IsNullOrEmpty(result)) a = a.Where(x => x.Result == result);
            if (f.WarehouseId is { } wf) a = a.Where(x => x.WarehouseId == wf);
            if (!string.IsNullOrEmpty(q)) a = a.Where(x => EF.Functions.ILike(x.ActorName, $"%{q}%") || EF.Functions.ILike(x.EntityLabel ?? "", $"%{q}%"));
            items.AddRange((await a.OrderByDescending(x => x.At).Take(limit + 1).ToListAsync(ct))
                .Select(x => new AuditEntryDto("A" + x.Id, "ADMIN", x.At, x.ActorId, x.ActorName, x.Action, x.EntityType, x.EntityId, x.EntityLabel,
                    x.WarehouseId, null, x.Result, x.DetailJson)));
        }
        if ((type is null or "" || catalogTypes.Contains(type)) && result is null or "" or "OK")
        {
            var c = from x in db.CatalogAuditLogs.AsNoTracking()
                    join u in db.Users.AsNoTracking() on x.ActorId equals u.Id
                    select new { x, u.DisplayName };
            if (before is { } b) c = c.Where(r => r.x.At < b);
            if (fromAt is { } fa) c = c.Where(r => r.x.At >= fa);
            if (toAt is { } ta) c = c.Where(r => r.x.At < ta);
            if (!string.IsNullOrEmpty(type)) c = c.Where(r => r.x.EntityType == type);
            if (!string.IsNullOrEmpty(action)) c = c.Where(r => r.x.Action == action);
            if (f.WarehouseId is { } wf) c = c.Where(r => r.x.WarehouseId == wf);
            if (!string.IsNullOrEmpty(q)) c = c.Where(r => EF.Functions.ILike(r.DisplayName, $"%{q}%"));
            items.AddRange((await c.OrderByDescending(r => r.x.At).Take(limit + 1).ToListAsync(ct))
                .Select(r => new AuditEntryDto("C" + r.x.Id, "CATALOG", r.x.At, r.x.ActorId, r.DisplayName, r.x.Action, r.x.EntityType, r.x.EntityId.ToString(),
                    null, r.x.WarehouseId, null, "OK", r.x.DetailJson)));
        }
        var warehouses = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Code, ct);
        var ordered = items.OrderByDescending(i => i.At).ToList();
        var page = ordered.Take(limit).Select(i => i.WarehouseId is { } w ? i with { WarehouseCode = warehouses.GetValueOrDefault(w) } : i).ToList();
        var next = ordered.Count > limit ? new SeqCursor(page[^1].At.UtcTicks, 0, "").Encode() : null;
        return new Page<AuditEntryDto>(page, next);
    }

    private void Audit(UserContext actor, string action, string entityType, string? entityId, string? label, Guid? warehouseId, object detail) =>
        db.AdminAuditLogs.Add(new AdminAuditLog
        {
            At = clock.GetUtcNow(), ActorId = actor.UserId, ActorName = actor.DisplayName, Action = action, EntityType = entityType,
            EntityId = entityId, EntityLabel = label, WarehouseId = warehouseId, Result = "OK", DetailJson = Json.Serialize(detail),
        });
}
