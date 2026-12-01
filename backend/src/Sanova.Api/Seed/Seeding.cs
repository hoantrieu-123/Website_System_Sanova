using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.DataImport;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Seed;

public static class DeterministicGuid
{
    /// <summary>GUID ổn định từ chuỗi (dùng cho id danh mục và operationId của import để chạy lại không nhân đôi).</summary>
    public static Guid From(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}

/// <summary>Danh mục mã sản phẩm theo mục 8.1 của đặc tả (tiền tố box và mã gõ nhanh là hai bộ mã khác nhau).</summary>
public sealed class CatalogSeeder(SanovaDbContext db, ILogger<CatalogSeeder> log)
{
    public static readonly (string Code, string Name, string Prefix, string Short, string[] Legacy)[] Products =
    [
        ("LEMONGRASS", "Lemongrass", "LE", "G", ["LEMONGRASS", "LEMON"]),
        ("PEACH", "Peach", "PE", "P", ["PEACH"]),
        ("OCEAN", "Ocean", "OC", "O", ["OCEAN"]),
        ("LAVENDER", "Lavender", "LA", "L", ["LAVENDER"]),
        ("VANI", "Vani", "VA", "V", ["VANI", "VANILLA"]),
        ("MELON", "Melon", "ME", "M", ["MELON"]),
        ("GENTLEMAN", "Gentleman", "GE", "GT", ["GENTLEMAN", "GENTLEMENT"]),
        ("MOTION", "Motion", "MO", "MT", ["MOTION"]),
    ];

    public const int DefaultPackSize = 48;

    public async Task SeedProductsAsync(CancellationToken ct)
    {
        var existing = await db.Products.ToDictionaryAsync(p => p.CanonicalCode, ct);
        var order = 0;
        foreach (var (code, name, prefix, shortCode, legacy) in Products)
        {
            order++;
            if (!existing.TryGetValue(code, out var p))
            {
                p = new Product
                {
                    Id = DeterministicGuid.From("product:" + code), CanonicalCode = code, Name = name, BoxPrefix = prefix, ShortCode = shortCode,
                    DefaultPackSize = DefaultPackSize, Active = true, SortOrder = order,
                };
                db.Products.Add(p);
            }
            var aliases = await db.ProductAliases.Where(a => a.ProductId == p.Id).Select(a => a.Context + ":" + a.Alias).ToListAsync(ct);
            void Add(string ctx, string alias)
            {
                if (aliases.Contains(ctx + ":" + alias)) return;
                db.ProductAliases.Add(new ProductAlias { Id = DeterministicGuid.From($"alias:{ctx}:{alias}"), ProductId = p.Id, Context = ctx, Alias = alias });
                aliases.Add(ctx + ":" + alias);
            }
            Add(AliasContexts.BoxPrefix, prefix);
            Add(AliasContexts.ShortCode, shortCode);
            foreach (var l in legacy) Add(AliasContexts.LegacyName, l);
        }
        await db.SaveChangesAsync(ct);
        log.LogInformation("Catalog seeded: {Count} products", Products.Length);
    }
}

public sealed class AdminCommands(
    SanovaDbContext db,
    CatalogSeeder catalog,
    DemoSeeder demo,
    ExcelProfiler excel,
    CsvImporter csv,
    TimeProvider clock,
    ILogger<AdminCommands> log)
{
    private static readonly HashSet<string> Commands =
    [
        "migrate", "seed-catalog", "seed-demo", "create-warehouse", "create-user", "reset-password", "set-ledger-start", "set-admin",
        "import-excel", "import-locations", "import-opening",
    ];

    public static bool IsCommand(string arg) => Commands.Contains(arg);

    public async Task<int> RunAsync(string[] args, CancellationToken ct)
    {
        var opts = ParseOptions(args.Skip(1).ToArray());
        try
        {
            switch (args[0])
            {
                case "migrate":
                    await db.Database.MigrateAsync(ct);
                    Console.WriteLine("Database migrated.");
                    return 0;
                case "seed-catalog":
                    await catalog.SeedProductsAsync(ct);
                    return 0;
                case "seed-demo":
                    await db.Database.MigrateAsync(ct);
                    await demo.SeedAsync(Environment.GetEnvironmentVariable(opts.GetValueOrDefault("password-env", "SEED_DEMO_PASSWORD")), ct);
                    return 0;
                case "create-warehouse":
                    await CreateWarehouseAsync(Req(opts, "code"), Req(opts, "name"), opts.GetValueOrDefault("tz", BusinessCalendar.DefaultTimeZone), null, ct);
                    return 0;
                case "create-user":
                {
                    // --admin: tài khoản quản trị hệ thống cho web (không cần --warehouse/--role; xem mọi kho như TEAM_LEADER).
                    var isAdmin = opts.ContainsKey("admin");
                    await CreateUserAsync(Req(opts, "username"), Req(opts, "display-name"), Req(opts, "employee-code"), PasswordFromEnv(opts),
                        isAdmin ? opts.GetValueOrDefault("warehouse") : Req(opts, "warehouse"), isAdmin ? opts.GetValueOrDefault("role") : Req(opts, "role"),
                        ct, isAdmin: isAdmin);
                    return 0;
                }
                case "set-admin":
                    return await SetAdminAsync(Req(opts, "username"), !opts.ContainsKey("revoke"), ct);
                case "reset-password":
                    await ResetPasswordAsync(Req(opts, "username"), PasswordFromEnv(opts), ct);
                    return 0;
                case "set-ledger-start":
                {
                    var w = await db.Warehouses.FirstAsync(x => x.Code == Req(opts, "warehouse").ToUpperInvariant(), ct);
                    w.LedgerStartDate = DateOnly.ParseExact(Req(opts, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    w.Version++;
                    await db.SaveChangesAsync(ct);
                    Console.WriteLine($"Ledger start of {w.Code} = {w.LedgerStartDate:yyyy-MM-dd}");
                    return 0;
                }
                case "import-excel":
                    return await excel.RunAsync(Req(opts, "file"), opts.GetValueOrDefault("warehouse"), opts.GetValueOrDefault("mode", "dry-run"),
                        opts.GetValueOrDefault("out", "import-reports"), ct);
                case "import-locations":
                    return await csv.ImportLocationsAsync(Req(opts, "file"), Req(opts, "warehouse"), opts.GetValueOrDefault("mode", "dry-run"), ct);
                case "import-opening":
                    return await csv.ImportOpeningAsync(Req(opts, "file"), Req(opts, "warehouse"), opts.GetValueOrDefault("mode", "dry-run"),
                        DateOnly.ParseExact(Req(opts, "business-date"), "yyyy-MM-dd", CultureInfo.InvariantCulture), ct);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException or FileNotFoundException)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 2;
        }
        return 1;
    }

    public async Task<Warehouse> CreateWarehouseAsync(string code, string name, string tz, DateOnly? ledgerStart, CancellationToken ct)
    {
        code = code.Trim().ToUpperInvariant();
        _ = TimeZoneInfo.FindSystemTimeZoneById(tz);
        var existing = await db.Warehouses.FirstOrDefaultAsync(w => w.Code == code, ct);
        if (existing is not null)
        {
            log.LogInformation("Warehouse {Code} already exists", code);
            return existing;
        }
        var w = new Warehouse
        {
            Id = DeterministicGuid.From("warehouse:" + code), Code = code, Name = name.Trim(), BusinessTimeZone = tz, LedgerStartDate = ledgerStart,
            Active = true, Version = 1, CreatedAt = clock.GetUtcNow(),
        };
        db.Warehouses.Add(w);
        db.WarehouseChangeCounters.Add(new WarehouseChangeCounter { WarehouseId = w.Id, LastSeq = 1 });
        db.Departments.Add(new Department
        {
            Id = DeterministicGuid.From($"dept:{code}:PRE_PACKING"), WarehouseId = w.Id, Code = "PRE_PACKING", Name = "Pre-Packing",
            Kind = DepartmentKinds.PrePacking, Active = true, ChangeSeq = 1,
        });
        db.Departments.Add(new Department
        {
            Id = DeterministicGuid.From($"dept:{code}:LOOSE_PACKING"), WarehouseId = w.Id, Code = "LOOSE_PACKING", Name = "Đóng gói lẻ",
            Kind = DepartmentKinds.LoosePacking, Active = true, ChangeSeq = 1,
        });
        await db.SaveChangesAsync(ct);
        Console.WriteLine($"Warehouse {code} created ({w.Id}).");
        return w;
    }

    public async Task<AppUser> CreateUserAsync(string username, string displayName, string employeeCode, string password, string? warehouseCode,
        string? role, CancellationToken ct, bool isSystem = false, bool isAdmin = false)
    {
        Warehouse? w = null;
        if (!isAdmin || !string.IsNullOrWhiteSpace(warehouseCode))
        {
            role = (role ?? "").Trim().ToUpperInvariant();
            if (!Roles.IsValid(role)) throw new ArgumentException("role must be EMPLOYEE or TEAM_LEADER");
            w = await db.Warehouses.FirstOrDefaultAsync(x => x.Code == (warehouseCode ?? "").Trim().ToUpperInvariant(), ct)
                ?? throw new InvalidOperationException($"Warehouse {warehouseCode} not found.");
        }
        username = username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
        if (user is null)
        {
            user = new AppUser
            {
                Id = DeterministicGuid.From("user:" + username), Username = username, DisplayName = displayName.Trim(),
                EmployeeCode = employeeCode.Trim().ToUpperInvariant(), Active = true, IsSystem = isSystem, IsAdmin = isAdmin && !isSystem,
                CreatedAt = clock.GetUtcNow(),
            };
            user.PasswordHash = AuthService.HashPassword(user, password);
            db.Users.Add(user);
        }
        else if (isAdmin && !user.IsAdmin)
        {
            user.IsAdmin = true;
            user.Version++;
        }
        if (w is not null)
        {
            var link = await db.UserWarehouseRoles.FirstOrDefaultAsync(r => r.UserId == user.Id && r.WarehouseId == w.Id, ct);
            if (link is null) db.UserWarehouseRoles.Add(new UserWarehouseRole { UserId = user.Id, WarehouseId = w.Id, Role = role! });
            else link.Role = role!;
        }
        await db.SaveChangesAsync(ct);
        Console.WriteLine(w is null ? $"User {username} (ADMIN)." : $"User {username} ({role}{(user.IsAdmin ? ", ADMIN" : "")}) in {w.Code}.");
        return user;
    }

    /// <summary>Cấp/thu hồi quyền quản trị hệ thống (web). Không thu hồi được quản trị đang hoạt động cuối cùng.</summary>
    public async Task<int> SetAdminAsync(string username, bool grant, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct)
                   ?? throw new InvalidOperationException($"User {username} not found.");
        if (user.IsSystem) throw new InvalidOperationException($"User {username} is a system account.");
        if (!grant && user.IsAdmin && !await db.Users.AnyAsync(u => u.IsAdmin && u.Active && !u.Locked && u.Id != user.Id, ct))
            throw new InvalidOperationException("Cannot revoke the last active administrator.");
        if (user.IsAdmin != grant)
        {
            user.IsAdmin = grant;
            user.Version++;
            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                At = clock.GetUtcNow(), ActorName = "CLI", Action = grant ? "GRANT_ADMIN" : "REVOKE_ADMIN", EntityType = "USER",
                EntityId = user.Id.ToString(), EntityLabel = user.Username, Result = "OK", DetailJson = "{}",
            });
            await db.SaveChangesAsync(ct);
        }
        Console.WriteLine($"User {username}: admin = {grant}.");
        return 0;
    }

    /// <summary>
    /// Đặt lại mật khẩu (quản trị qua CLI; v1 chưa có màn hình quản lý tài khoản). Xóa khóa tạm do nhập sai và thu hồi mọi phiên
    /// đang mở, nên mọi máy phải đăng nhập lại bằng mật khẩu mới. Phiếu chờ đồng bộ trên máy vẫn được giữ. Trả về số phiên đã thu hồi.
    /// </summary>
    public async Task<int> ResetPasswordAsync(string username, string password, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct)
                   ?? throw new InvalidOperationException($"User {username} not found.");
        if (user.IsSystem) throw new InvalidOperationException($"User {username} is a system account and cannot sign in.");
        var now = clock.GetUtcNow();
        user.PasswordHash = AuthService.HashPassword(user, password);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        var sessions = await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ToListAsync(ct);
        foreach (var s in sessions) s.RevokedAt = now;
        await db.SaveChangesAsync(ct);
        log.LogInformation("Password reset for user {UserId}; {Count} open sessions revoked", user.Id, sessions.Count);
        Console.WriteLine($"Password of {username} reset; {sessions.Count} open session(s) revoked.");
        if (!user.Active || user.Locked)
            Console.WriteLine($"Note: {username} is {(user.Locked ? "locked" : "inactive")}; sign-in stays blocked until the account is re-enabled.");
        return sessions.Count;
    }

    /// <summary>Mật khẩu chỉ đọc từ biến môi trường (không đặt trên dòng lệnh, không ghi log).</summary>
    private static string PasswordFromEnv(Dictionary<string, string> opts)
    {
        var envName = Req(opts, "password-env");
        var password = Environment.GetEnvironmentVariable(envName);
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            throw new InvalidOperationException($"Environment variable {envName} must contain a password of at least 8 characters.");
        return password;
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            var key = args[i][2..];
            d[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "true";
        }
        return d;
    }

    private static string Req(Dictionary<string, string> opts, string key) =>
        opts.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : throw new ArgumentException($"Missing --{key}");
}

/// <summary>Dữ liệu DEMO có nhãn rõ, không phải dữ liệu thật. Tồn demo được tạo qua dịch vụ commit như phiếu thật.</summary>
public sealed class DemoSeeder(
    SanovaDbContext db,
    CatalogSeeder catalog,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<DemoSeeder> log)
{
    public async Task SeedAsync(string? password, CancellationToken ct)
    {
        await catalog.SeedProductsAsync(ct);
        if (await db.Warehouses.AnyAsync(w => w.Code == "SANOVA", ct))
        {
            Console.WriteLine("Demo data already present; nothing to do.");
            return;
        }
        var generated = string.IsNullOrEmpty(password);
        password ??= Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
        var admin = services.GetRequiredService<AdminCommands>();
        var now = clock.GetUtcNow();
        var today = BusinessCalendar.ToBusinessDate(now, BusinessCalendar.DefaultTimeZone);
        // Kho demo bắt đầu sổ từ hôm qua với tồn 0 → báo cáo kỳ từ hôm nay có tồn đầu có căn cứ.
        var sanova = await admin.CreateWarehouseAsync("SANOVA", "Kho SANOVA", BusinessCalendar.DefaultTimeZone, today.AddDays(-1), ct);
        var fbb = await admin.CreateWarehouseAsync("FBB", "Kho FB Branding", BusinessCalendar.DefaultTimeZone, today.AddDays(-1), ct);

        // Kho SANOVA: 33 kệ T001–T033, mỗi kệ 4 tầng; sức chứa (chỗ box) theo DANH_MUC: tầng 1–4 = 24, 24, 12, 36.
        var capacities = new[] { 24, 24, 12, 36 };
        foreach (var shelf in Enumerable.Range(1, 33).Select(i => $"T{i:000}"))
            await AddShelfAsync(sanova, shelf, Enumerable.Range(1, 4).Select(i => (i.ToString(CultureInfo.InvariantCulture), $"Tầng {i}", capacities[i - 1])).ToArray(), ct);
        foreach (var shelf in new[] { "T028", "T029" })
            await AddShelfAsync(fbb, shelf, Enumerable.Range(1, 4).Select(i => (i.ToString(CultureInfo.InvariantCulture), $"Tầng {i}", capacities[i - 1])).ToArray(), ct);
        await AddShelfAsync(fbb, "KU-001", [("K0", "Tầng K0", 20)], ct);

        var nv1 = await admin.CreateUserAsync("nv.kho01", "Demo NV01", "NV01", password, "SANOVA", Roles.Employee, ct);
        await admin.CreateUserAsync("nv.kho02", "Demo NV02", "NV02", password, "SANOVA", Roles.Employee, ct);
        await admin.CreateUserAsync("tl.kho01", "Demo TL01", "TL01", password, "SANOVA", Roles.TeamLeader, ct);
        await admin.CreateUserAsync("nv.fbb01", "Demo NV FBB", "NVF01", password, "FBB", Roles.Employee, ct);
        await admin.CreateUserAsync("admin.demo", "Demo Quản trị", "AD01", password, null, null, ct, isAdmin: true);

        var ctx = new UserContext(nv1.Id, Guid.Empty, nv1.Username, nv1.DisplayName, nv1.EmployeeCode,
            new Dictionary<Guid, string> { [sanova.Id] = Roles.Employee });
        var commit = services.GetRequiredService<ReceiptCommitService>();
        var loc = await db.Locations.AsNoTracking().Where(l => l.WarehouseId == sanova.Id).ToDictionaryAsync(l => l.Code, l => l.Id, ct);
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.CanonicalCode, p => p, ct);

        var lines = new List<ReceiptLineRequest>();
        void Box(string product, string code, string location, int pack, int pcs)
        {
            var p = products[product];
            lines.Add(new ReceiptLineRequest
            {
                LineId = DeterministicGuid.From("demo-line:" + code), ProductId = p.Id, BoxId = DeterministicGuid.From("demo-box:" + code), BoxCode = code,
                Batch = new BatchRequest { BatchId = DeterministicGuid.From($"demo-batch:{product}"), ReceivedDate = today.AddDays(-1) },
                ShelvedDate = today, DestinationLocationId = loc[location], PackSize = pack, ActualPcs = pcs,
            });
        }
        foreach (var c in new[] { "LA021", "LA022", "LA023", "LA024" }) Box("LAVENDER", c, "T001-L1", 48, 48);
        Box("LEMONGRASS", "LE001", "T001-L1", 48, 48);
        Box("PEACH", "PE015", "T001-L1", 48, 48);
        Box("PEACH", "PE016", "T001-L1", 48, 48);
        Box("OCEAN", "OC003", "T002-L2", 50, 50);
        foreach (var c in new[] { "VA010", "VA011", "VA012" }) Box("VANI", c, "T003-L1", 48, 48);
        Box("MELON", "ME001", "T004-L1", 48, 48);
        Box("MELON", "ME002", "T004-L1", 48, 46);
        Box("GENTLEMAN", "GE001", "T005-L1", 48, 48);
        Box("MOTION", "MO001", "T006-L1", 48, 12);
        var inbound = new ReceiptOperationRequest
        {
            OperationId = DeterministicGuid.From("demo-op:inbound-1"), WarehouseId = sanova.Id, ClientReceiptId = DeterministicGuid.From("demo-receipt:1"),
            LocalDisplayNumber = "NK-DEMO-01", Type = ReceiptTypes.Inbound, BusinessDate = today, ClientCreatedAt = now,
            Reason = "DEMO – dữ liệu minh họa, không phải tồn thật", Lines = lines,
        };
        var r1 = await commit.CommitAsync(ctx, inbound, ct);
        log.LogInformation("Demo inbound: {Result}", r1.Response?.Result ?? r1.Error?.Code);

        var dept = await db.Departments.AsNoTracking().FirstAsync(d => d.WarehouseId == sanova.Id && d.Code == "PRE_PACKING", ct);
        var issue = new ReceiptOperationRequest
        {
            OperationId = DeterministicGuid.From("demo-op:issue-1"), WarehouseId = sanova.Id, ClientReceiptId = DeterministicGuid.From("demo-receipt:2"),
            LocalDisplayNumber = "XK-DEMO-01", Type = ReceiptTypes.Issue, BusinessDate = today, ClientCreatedAt = now, DepartmentId = dept.Id,
            Reason = "DEMO – giao Pre-Packing để minh họa hoàn hàng",
            Lines =
            [
                new ReceiptLineRequest
                {
                    LineId = DeterministicGuid.From("demo-line:issue:LA021"), ProductId = products["LAVENDER"].Id,
                    BoxId = DeterministicGuid.From("demo-box:LA021"), BoxCode = "LA021", SourceLocationId = loc["T001-L1"], PackSize = 48, ActualPcs = 48,
                },
            ],
        };
        var r2 = await commit.CommitAsync(ctx, issue, ct);
        log.LogInformation("Demo issue: {Result}", r2.Response?.Result ?? r2.Error?.Code);

        Console.WriteLine("Demo seeded: warehouses SANOVA, FBB; users nv.kho01, nv.kho02, tl.kho01, nv.fbb01, admin.demo (web admin).");
        Console.WriteLine(generated
            ? $"Generated demo password (shown once): {password}"
            : "Demo password taken from the configured environment variable.");
    }

    private async Task AddShelfAsync(Warehouse w, string code, (string Tier, string Name, int Capacity)[] tiers, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var shelf = new Shelf
        {
            Id = DeterministicGuid.From($"shelf:{w.Code}:{code}"), WarehouseId = w.Id, Code = code, Name = $"Kệ {code}", Active = true, Version = 1,
            ChangeSeq = 1, CreatedAt = now, UpdatedAt = now,
        };
        db.Shelves.Add(shelf);
        var order = 0;
        foreach (var (tier, name, capacity) in tiers)
        {
            var location = new Location
            {
                Id = DeterministicGuid.From($"location:{w.Code}:{code}:{tier}"), WarehouseId = w.Id, ShelfId = shelf.Id, TierCode = tier, TierName = name,
                Code = $"{code}-L{tier}", CapacitySlots = capacity, Active = true, Version = 1, SortOrder = ++order, ChangeSeq = 1,
                CreatedAt = now, UpdatedAt = now,
            };
            db.Locations.Add(location);
            db.LocationOccupancies.Add(new LocationOccupancy { LocationId = location.Id, WarehouseId = w.Id, OccupiedSlots = 0, Version = 1, ChangeSeq = 1 });
        }
        await db.SaveChangesAsync(ct);
    }
}
