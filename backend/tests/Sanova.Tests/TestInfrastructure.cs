using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Api.Security;
using Sanova.Api.Seed;
using Sanova.Core;
using Testcontainers.PostgreSql;

namespace Sanova.Tests;

public static class TestConstants
{
    public const string PostgresImage = "postgres:17.12-alpine";
    public const string Password = "Test@12345";
}

/// <summary>Một PostgreSQL thật (Testcontainers) cho cả bộ test tích hợp; dữ liệu được làm sạch giữa các test.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder().WithImage(TestConstants.PostgresImage).Build();
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    /// <summary>Email giả: thay SMTP để test đọc được mã xác nhận đã "gửi".</summary>
    public FakeEmailSender Mail { get; } = new();

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__Sanova", _pg.GetConnectionString());
        Environment.SetEnvironmentVariable("Auth__SigningKey", "integration-test-signing-key-0123456789abcdef");
        Environment.SetEnvironmentVariable("Auth__LoginPermitPerMinute", "100000");
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Sanova", _pg.GetConnectionString());
            b.UseSetting("Auth:SigningKey", "integration-test-signing-key-0123456789abcdef");
            b.UseSetting("StepUp:Recipient", "owner@sanova.test");
            b.ConfigureTestServices(s => s.AddSingleton<IEmailSender>(Mail));
        });
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SanovaDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _pg.DisposeAsync();
    }

    public SanovaDbContext NewDb()
    {
        var scope = Factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<SanovaDbContext>();
    }

    public async Task ResetAsync()
    {
        await using var db = NewDb();
        await db.Database.ExecuteSqlRawAsync("""
            DO $$ DECLARE r record; BEGIN
              FOR r IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__ef_migrations_history' LOOP
                EXECUTE 'TRUNCATE TABLE ' || quote_ident(r.tablename) || ' CASCADE';
              END LOOP;
            END $$;
            """);
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;

public sealed class World
{
    public Guid Wid { get; init; }
    public Guid OtherWid { get; init; }
    public Dictionary<string, Guid> Products { get; init; } = [];
    public Dictionary<string, Guid> Loc { get; init; } = [];
    public Guid PrePacking { get; init; }
    public DateOnly Today { get; init; }
}

public abstract class ApiTestBase(ApiFixture fx) : IAsyncLifetime
{
    protected ApiFixture Fx { get; } = fx;
    protected World W { get; private set; } = null!;
    protected static readonly JsonSerializerOptions JsonOpts = Json.Create();

    public async Task InitializeAsync()
    {
        await Fx.ResetAsync();
        W = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Kho SANOVA (mốc sổ 10 ngày trước) + FBB; kệ T001 (tầng 1: 24 chỗ, tầng 2: 1 chỗ, tầng 3: 24 chỗ), T002 tầng 1: 24 chỗ.</summary>
    private async Task<World> SeedAsync()
    {
        using var scope = Fx.Factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        await sp.GetRequiredService<CatalogSeeder>().SeedProductsAsync(default);
        var admin = sp.GetRequiredService<AdminCommands>();
        var today = BusinessCalendar.ToBusinessDate(DateTimeOffset.UtcNow, BusinessCalendar.DefaultTimeZone);
        var w = await admin.CreateWarehouseAsync("SANOVA", "Kho SANOVA", BusinessCalendar.DefaultTimeZone, today.AddDays(-10), default);
        var other = await admin.CreateWarehouseAsync("FBB", "Kho FB Branding", BusinessCalendar.DefaultTimeZone, today.AddDays(-10), default);
        var db = sp.GetRequiredService<SanovaDbContext>();
        var loc = new Dictionary<string, Guid>();
        async Task Shelf(Guid wid, string code, params (string Tier, int Cap)[] tiers)
        {
            var shelf = new Shelf { Id = Guid.NewGuid(), WarehouseId = wid, Code = code, Name = "Kệ " + code, Active = true, Version = 1, ChangeSeq = 1 };
            db.Shelves.Add(shelf);
            foreach (var (tier, cap) in tiers)
            {
                var l = new Location
                {
                    Id = Guid.NewGuid(), WarehouseId = wid, ShelfId = shelf.Id, TierCode = tier, TierName = "Tầng " + tier, Code = $"{code}-L{tier}",
                    CapacitySlots = cap, Active = true, Version = 1, ChangeSeq = 1,
                };
                db.Locations.Add(l);
                db.LocationOccupancies.Add(new LocationOccupancy { LocationId = l.Id, WarehouseId = wid, Version = 1, ChangeSeq = 1 });
                loc[(wid == other.Id ? "FBB:" : "") + l.Code] = l.Id;
            }
            await db.SaveChangesAsync();
        }
        await Shelf(w.Id, "T001", ("1", 24), ("2", 1), ("3", 24));
        await Shelf(w.Id, "T002", ("1", 24));
        await Shelf(other.Id, "T028", ("1", 24));
        await admin.CreateUserAsync("nv1", "Nhân viên 1", "NV01", TestConstants.Password, "SANOVA", Roles.Employee, default);
        await admin.CreateUserAsync("nv2", "Nhân viên 2", "NV02", TestConstants.Password, "SANOVA", Roles.Employee, default);
        await admin.CreateUserAsync("tl", "Team Leader", "TL01", TestConstants.Password, "SANOVA", Roles.TeamLeader, default);
        await admin.CreateUserAsync("nvf", "NV FBB", "NVF1", TestConstants.Password, "FBB", Roles.Employee, default);
        var products = await db.Products.ToDictionaryAsync(p => p.CanonicalCode, p => p.Id);
        var pre = await db.Departments.Where(d => d.WarehouseId == w.Id && d.Code == "PRE_PACKING").Select(d => d.Id).FirstAsync();
        return new World { Wid = w.Id, OtherWid = other.Id, Products = products, Loc = loc, PrePacking = pre, Today = today };
    }

    protected async Task<HttpClient> LoginAsync(string username, string device = "test-device")
    {
        var client = Fx.Factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(username, TestConstants.Password, device, "Test"), JsonOpts);
        res.EnsureSuccessStatusCode();
        var session = (await res.Content.ReadFromJsonAsync<SessionResponse>(JsonOpts))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    protected static async Task<(int Status, ReceiptOperationResponse? Body, ProblemBody? Problem)> SendAsync(HttpClient c, ReceiptOperationRequest req)
    {
        var res = await c.PostAsJsonAsync("/api/v1/receipt-operations", req, JsonOpts);
        var status = (int)res.StatusCode;
        if (res.IsSuccessStatusCode) return (status, await res.Content.ReadFromJsonAsync<ReceiptOperationResponse>(JsonOpts), null);
        return (status, null, await res.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts));
    }

    protected static async Task<ReceiptOperationResponse> CommitOkAsync(HttpClient c, ReceiptOperationRequest req)
    {
        var (status, body, problem) = await SendAsync(c, req);
        Assert.True(status == 200, $"HTTP {status} {problem?.Code} {problem?.Message}");
        Assert.True(body!.Result == OperationResults.Committed, $"Expected COMMITTED but {body.Result}: {string.Join("; ", body.Errors.Select(e => e.Code + " " + e.Message))}");
        return body;
    }

    protected ReceiptOperationRequest Inbound(string product, string firstCode, int count, string location, int pack = 48, int? pcs = null,
        List<Guid>? dependsOn = null)
    {
        var first = BoxCode.Parse(firstCode).Code;
        var batch = Guid.NewGuid();
        return new ReceiptOperationRequest
        {
            OperationId = Guid.NewGuid(), WarehouseId = W.Wid, ClientReceiptId = Guid.NewGuid(), LocalDisplayNumber = "NK-TEST",
            Type = ReceiptTypes.Inbound, BusinessDate = W.Today, ClientCreatedAt = DateTimeOffset.UtcNow, Reason = "Nhận hàng từ nhà cung cấp",
            DependsOnOperationIds = dependsOn ?? [],
            Lines = Enumerable.Range(0, count).Select(i => new ReceiptLineRequest
            {
                LineId = Guid.NewGuid(), ProductId = W.Products[product], BoxId = Guid.NewGuid(), BoxCode = first.WithNumber(first.Number + i).Value,
                Batch = new BatchRequest { BatchId = batch, ReceivedDate = W.Today.AddDays(-1) }, ShelvedDate = W.Today,
                DestinationLocationId = W.Loc[location], PackSize = pack, ActualPcs = pcs ?? pack,
            }).ToList(),
        };
    }

    protected ReceiptOperationRequest Issue(string product, IEnumerable<AffectedBox> boxes, bool withVersion = true) => new()
    {
        OperationId = Guid.NewGuid(), WarehouseId = W.Wid, ClientReceiptId = Guid.NewGuid(), LocalDisplayNumber = "XK-TEST", Type = ReceiptTypes.Issue,
        BusinessDate = W.Today, ClientCreatedAt = DateTimeOffset.UtcNow, Reason = "Giao hàng để đóng gói", DepartmentId = W.PrePacking,
        Lines = boxes.Select(b => new ReceiptLineRequest
        {
            LineId = Guid.NewGuid(), ProductId = W.Products[product], BoxId = b.BoxId, BoxCode = b.BoxCode, SourceLocationId = b.LocationId,
            ActualPcs = b.OnShelfPcs, Precondition = withVersion ? new LinePrecondition { BoxVersion = b.Version } : null,
        }).ToList(),
    };

    protected ReceiptOperationRequest Transfer(string product, IEnumerable<AffectedBox> boxes, string destination, List<Guid>? dependsOn = null,
        Guid? afterOperation = null) => new()
    {
        OperationId = Guid.NewGuid(), WarehouseId = W.Wid, ClientReceiptId = Guid.NewGuid(), LocalDisplayNumber = "DC-TEST", Type = ReceiptTypes.Transfer,
        BusinessDate = W.Today, ClientCreatedAt = DateTimeOffset.UtcNow, Reason = "Sắp xếp lại kệ", DependsOnOperationIds = dependsOn ?? [],
        Lines = boxes.Select(b => new ReceiptLineRequest
        {
            LineId = Guid.NewGuid(), ProductId = W.Products[product], BoxId = b.BoxId, BoxCode = b.BoxCode, SourceLocationId = b.LocationId,
            DestinationLocationId = W.Loc[destination], ActualPcs = b.OnShelfPcs,
            Precondition = afterOperation is { } a ? new LinePrecondition { AfterOperationId = a } : new LinePrecondition { BoxVersion = b.Version },
        }).ToList(),
    };

    protected ReceiptOperationRequest Return(string product, Guid issueLineId, Guid sourceBoxId, int pcs, string mode, string containerKind, string destination,
        Guid? containerBoxId = null, string? newCode = null) => new()
    {
        OperationId = Guid.NewGuid(), WarehouseId = W.Wid, ClientReceiptId = Guid.NewGuid(), LocalDisplayNumber = "HH-TEST", Type = ReceiptTypes.Return,
        BusinessDate = W.Today, ClientCreatedAt = DateTimeOffset.UtcNow, Reason = "Còn lại sau khi đóng gói", DepartmentId = W.PrePacking,
        EligibilityConfirmed = true,
        Lines =
        [
            new ReceiptLineRequest
            {
                LineId = Guid.NewGuid(), ProductId = W.Products[product], BoxId = sourceBoxId, OriginalIssueLineId = issueLineId, ActualPcs = pcs,
                ReturnMode = mode, DestinationLocationId = W.Loc[destination],
                Container = new ReturnContainerRequest { Kind = containerKind, BoxId = containerBoxId, NewBoxCode = newCode },
            },
        ],
    };

    /// <summary>Xin mã xác nhận cho thao tác và trả về giá trị header X-Step-Up (mã đọc từ email giả).</summary>
    protected async Task<string> StepUpAsync(HttpClient c, string action, Guid target)
    {
        var res = await c.PostAsJsonAsync("/api/v1/step-up", new StepUpRequest(action, target.ToString()), JsonOpts);
        Assert.True(res.IsSuccessStatusCode, $"step-up HTTP {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");
        var challenge = (await res.Content.ReadFromJsonAsync<StepUpChallengeDto>(JsonOpts))!;
        return $"{challenge.ChallengeId}:{Fx.Mail.LastCode}";
    }

    /// <summary>Gọi API kèm header X-Step-Up (nếu có).</summary>
    protected static async Task<HttpResponseMessage> CallAsync(HttpClient c, HttpMethod method, string url, object? body = null, string? stepUp = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), options: JsonOpts);
        if (stepUp is not null) req.Headers.Add(StepUpService.Header, stepUp);
        return await c.SendAsync(req);
    }

    protected async Task<Guid> IssueLineIdAsync(Guid boxId)
    {
        await using var db = Fx.NewDb();
        return await db.IssueLineBalances.Where(i => i.BoxId == boxId).OrderByDescending(i => i.ChangeSeq).Select(i => i.IssueLineId).FirstAsync();
    }

    protected async Task<(int Movements, int PcsOnShelf, int Slots, int Events)> TotalsAsync()
    {
        await using var db = Fx.NewDb();
        return (await db.StockMovements.CountAsync(), await db.BoxStates.SumAsync(s => s.OnShelfPcs),
            await db.LocationOccupancies.SumAsync(o => o.OccupiedSlots), await db.ReceiptEvents.CountAsync());
    }
}

/// <summary>Thay bộ gửi email trong test: ghi lại thư đã gửi, đọc mã 6 số ở tiêu đề.</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<(string To, string Subject, string Body)> _sent = new();
    public bool Configured => true;
    public IReadOnlyCollection<(string To, string Subject, string Body)> Sent => _sent;
    public string LastCode => SixDigits().Match(_sent.Last().Subject).Value;

    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        _sent.Enqueue((to, subject, body));
        return Task.CompletedTask;
    }

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex SixDigits();
}
