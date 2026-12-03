using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Api.Admin;
using Sanova.Api.Common;
using Sanova.Api.Identity;
using Sanova.Api.Security;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Tests;

/// <summary>Web quản trị: quyền ở máy chủ, không rò kho khác, quy cách không sửa lịch sử, khóa tài khoản, nhật ký không lộ bí mật.</summary>
[Collection("api")]
public sealed class AdminTests(ApiFixture fx) : ApiTestBase(fx)
{
    private async Task CreateAdminAsync(string username = "admin")
    {
        using var scope = Fx.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AdminCommands>()
            .CreateUserAsync(username, "Quản trị " + username, username.ToUpperInvariant(), TestConstants.Password, null, null, default, isAdmin: true);
    }

    [Fact]
    public async Task Admin_endpoints_require_admin_and_insights_are_scoped_by_warehouse()
    {
        await CreateAdminAsync();
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        var admin = await LoginAsync("admin");

        foreach (var c in new[] { nv, tl })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/v1/admin/products")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/v1/admin/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/v1/admin/audit")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/admin/products")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/admin/users")).StatusCode);

        // Nhân viên không xem số liệu quản lý; TL chỉ kho được cấp; quản trị xem mọi kho.
        Assert.Equal(HttpStatusCode.Forbidden, (await nv.GetAsync($"/api/v1/warehouses/{W.Wid}/insights/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tl.GetAsync($"/api/v1/warehouses/{W.Wid}/insights/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.GetAsync($"/api/v1/warehouses/{W.OtherWid}/insights/stock")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.GetAsync($"/api/v1/warehouses/{W.OtherWid}/insights/devices")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/warehouses/{W.OtherWid}/insights/stock")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/warehouses/{W.OtherWid}/receipts")).StatusCode);

        // Phiên quản trị thấy cả hai kho với vai trò TEAM_LEADER và cờ isAdmin.
        var me = (await admin.GetFromJsonAsync<MeResponse>("/api/v1/me", JsonOpts))!;
        Assert.True(me.User.IsAdmin);
        Assert.Equal(2, me.Warehouses.Count);
        Assert.All(me.Warehouses, w => Assert.Equal(Roles.TeamLeader, w.Role));
    }

    [Fact]
    public async Task Admin_cannot_create_stock_transactions()
    {
        await CreateAdminAsync();
        var admin = await LoginAsync("admin");
        var (status, _, problem) = await SendAsync(admin, Inbound("PEACH", "PE001", 1, "T001-L1"));
        Assert.Equal(403, status);
        Assert.Equal(ErrorCodes.Forbidden, problem!.Code);
        Assert.Equal(0, (await TotalsAsync()).Movements);
    }

    [Fact]
    public async Task Pack_size_change_keeps_existing_boxes_and_detects_concurrent_edit()
    {
        await CreateAdminAsync();
        var nv = await LoginAsync("nv1");
        var admin = await LoginAsync("admin");
        await CommitOkAsync(nv, Inbound("PEACH", "PE001", 2, "T001-L1", pack: 48, pcs: 40));

        var products = (await admin.GetFromJsonAsync<List<AdminProductDto>>("/api/v1/admin/products", JsonOpts))!;
        var peach = products.Single(p => p.CanonicalCode == "PEACH");
        Assert.Equal(2, peach.BoxesInStock);
        Assert.Equal(80, peach.PcsInStock);

        var res = await admin.PutAsJsonAsync($"/api/v1/admin/products/{peach.Id}",
            new UpdateProductRequest(peach.Name, 60, true, peach.SortOrder, peach.Version), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var updated = (await res.Content.ReadFromJsonAsync<AdminProductDto>(JsonOpts))!;
        Assert.Equal(60, updated.DefaultPackSize);
        Assert.Equal(peach.Version + 1, updated.Version);

        await using (var db = Fx.NewDb())
        {
            Assert.All(await db.Boxes.Where(b => b.ProductId == peach.Id).ToListAsync(), b => Assert.Equal(48, b.PackSizeSnapshot));
            Assert.All(await db.ReceiptLines.Where(l => l.ProductId == peach.Id).ToListAsync(), l => Assert.Equal(48, l.PackSizeSnapshot));
            Assert.Equal(80, await db.BoxStates.SumAsync(s => s.OnShelfPcs));
        }

        var stale = await admin.PutAsJsonAsync($"/api/v1/admin/products/{peach.Id}",
            new UpdateProductRequest("Peach cũ", 24, true, peach.SortOrder, peach.Version), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(ErrorCodes.VersionConflict, (await stale.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        var dupe = await admin.PostAsJsonAsync("/api/v1/admin/products", new CreateProductRequest("ROSE", "Rose", "PE", "R", 48, null), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, dupe.StatusCode);
        var created = await admin.PostAsJsonAsync("/api/v1/admin/products", new CreateProductRequest("rose", "Rose", "ro", "r", 36, null), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var rose = (await created.Content.ReadFromJsonAsync<AdminProductDto>(JsonOpts))!;
        Assert.Equal(("ROSE", "RO", "R"), (rose.CanonicalCode, rose.BoxPrefix, rose.ShortCode));

        // Android nhận sản phẩm mới qua danh mục chung.
        var catalog = await nv.GetStringAsync("/api/v1/products");
        Assert.Contains("ROSE", catalog);
    }

    [Fact]
    public async Task Lock_revokes_sessions_and_last_admin_is_protected()
    {
        await CreateAdminAsync();
        var admin = await LoginAsync("admin");
        var create = await admin.PostAsJsonAsync("/api/v1/admin/users", new CreateUserRequest("nv.moi", "NV mới", "NV09", "Matkhau@123", false,
            [new RoleAssignment(W.Wid, Roles.Employee)]), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var user = (await create.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts))!;
        Assert.DoesNotContain("Matkhau", await create.Content.ReadAsStringAsync());

        var c = Fx.Factory.CreateClient();
        var login = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv.moi", "Matkhau@123", "phone-1", "Phone"), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var session = (await login.Content.ReadFromJsonAsync<SessionResponse>(JsonOpts))!;
        c.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/v1/me")).StatusCode);

        var noRole = await admin.PostAsJsonAsync("/api/v1/admin/users", new CreateUserRequest("nv.trong", "NV", "NV10", "Matkhau@123", false, []), JsonOpts);
        Assert.Equal(HttpStatusCode.BadRequest, noRole.StatusCode);

        var noCode = await admin.PostAsJsonAsync($"/api/v1/admin/users/{user.Id}/lock", new SetLockRequest(true, user.Version), JsonOpts);
        Assert.Equal(ErrorCodes.StepUpRequired, (await noCode.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        var locked = await CallAsync(admin, HttpMethod.Post, $"/api/v1/admin/users/{user.Id}/lock", new SetLockRequest(true, user.Version),
            await StepUpAsync(admin, StepUpActions.UserLock, user.Id));
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me")).StatusCode);
        var again = await Fx.Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv.moi", "Matkhau@123", "phone-1", null), JsonOpts);
        Assert.Equal(ErrorCodes.AccountLocked, (await again.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        // Không tự khóa / tự bỏ quyền; không bỏ quản trị cuối cùng.
        var users = (await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/v1/admin/users", JsonOpts))!;
        var self = users.Single(u => u.Username == "admin");
        var selfLock = await admin.PostAsJsonAsync($"/api/v1/admin/users/{self.Id}/lock", new SetLockRequest(true, self.Version), JsonOpts);
        Assert.Equal(ErrorCodes.SelfActionNotAllowed, (await selfLock.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        await CreateAdminAsync("admin2");
        var admin2 = await LoginAsync("admin2");
        var demote = await admin2.PutAsJsonAsync($"/api/v1/admin/users/{self.Id}",
            new UpdateUserRequest(self.DisplayName, self.EmployeeCode, false, [], self.Version), JsonOpts);
        Assert.Equal(HttpStatusCode.BadRequest, demote.StatusCode); // không còn quản trị thì phải có ít nhất một kho
        demote = await admin2.PutAsJsonAsync($"/api/v1/admin/users/{self.Id}",
            new UpdateUserRequest(self.DisplayName, self.EmployeeCode, false, [new RoleAssignment(W.Wid, Roles.TeamLeader)], self.Version), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, demote.StatusCode);
        // admin (cũ) mất quyền quản trị ngay ở request kế tiếp.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/admin/users")).StatusCode);
        users = (await admin2.GetFromJsonAsync<List<AdminUserDto>>("/api/v1/admin/users", JsonOpts))!;
        var last = users.Single(u => u.Username == "admin2");
        var selfDemote = await admin2.PutAsJsonAsync($"/api/v1/admin/users/{last.Id}",
            new UpdateUserRequest(last.DisplayName, last.EmployeeCode, false, [new RoleAssignment(W.Wid, Roles.TeamLeader)], last.Version), JsonOpts);
        Assert.Equal(ErrorCodes.SelfActionNotAllowed, (await selfDemote.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        // Nhật ký có đăng nhập, tạo, khóa; không chứa mật khẩu.
        var audit = await admin2.GetStringAsync("/api/v1/admin/audit?limit=200");
        Assert.Contains("\"LOGIN\"", audit);
        Assert.Contains("\"LOCK\"", audit);
        Assert.Contains("\"LOGIN_FAILED\"", audit);
        Assert.DoesNotContain("Matkhau", audit);
        Assert.DoesNotContain(TestConstants.Password, audit);
    }

    [Fact]
    public async Task Insights_count_only_committed_data_and_mark_days_before_ledger_as_insufficient()
    {
        await CreateAdminAsync();
        var nv = await LoginAsync("nv1");
        var admin = await LoginAsync("admin");
        var inbound = await CommitOkAsync(nv, Inbound("PEACH", "PE001", 3, "T001-L1", pack: 48));
        await CommitOkAsync(nv, Issue("PEACH", inbound.AffectedBoxes.Take(1)));
        var rejected = await SendAsync(nv, Inbound("PEACH", "PE001", 1, "T001-L1")); // mã box trùng → bị từ chối
        Assert.Equal(OperationResults.Rejected, rejected.Body!.Result);

        var overview = (await admin.GetFromJsonAsync<OverviewDto>($"/api/v1/warehouses/{W.Wid}/insights/overview?days=7", JsonOpts))!;
        Assert.Equal(96, overview.Totals.Pcs);
        Assert.Equal(2, overview.Totals.Boxes);
        Assert.Equal(2, overview.Totals.OccupiedSlots);
        Assert.Equal(1, overview.RejectedOpen);
        var today = overview.Daily.Single(d => d.Date == W.Today);
        Assert.Equal((144, 48), (today.InboundPcs!.Value, today.IssuedPcs!.Value));

        var stock = (await admin.GetFromJsonAsync<StockDto>($"/api/v1/warehouses/{W.Wid}/insights/stock?groupBy=location", JsonOpts))!;
        var row = Assert.Single(stock.Rows);
        Assert.Equal(("T001-L1", 2, 96), (row.LocationCode, row.Boxes, row.Pcs));

        var report = (await admin.GetFromJsonAsync<MovementReportDto>(
            $"/api/v1/warehouses/{W.Wid}/insights/movements?from={W.Today.AddDays(-15):yyyy-MM-dd}&to={W.Today:yyyy-MM-dd}", JsonOpts))!;
        Assert.Equal("PARTIAL", report.Completeness);
        Assert.Null(report.Days[0].InboundPcs); // trước mốc sổ: chưa đủ dữ liệu, không phải 0
        Assert.Null(report.Totals.InboundPcs);
        Assert.Equal(0, report.Days.Single(d => d.Date == W.Today.AddDays(-1)).InboundPcs);

        var intake = (await admin.GetFromJsonAsync<IntakePageDto>($"/api/v1/warehouses/{W.Wid}/insights/intake", JsonOpts))!;
        Assert.Equal((2, 1), (intake.Summary.Committed, intake.Summary.Rejected));
        Assert.Contains(intake.Items, i => i.Result == OperationResults.Rejected && i.Errors.Count > 0);
        var one = (await admin.GetFromJsonAsync<IntakePageDto>(
            $"/api/v1/warehouses/{W.Wid}/insights/intake?operationId={inbound.OperationId}", JsonOpts))!;
        Assert.Equal(OperationResults.Committed, Assert.Single(one.Items).Result);

        var devices = (await admin.GetFromJsonAsync<List<DeviceUserDto>>($"/api/v1/warehouses/{W.Wid}/insights/devices", JsonOpts))!;
        var nvRow = devices.Single(d => d.Username == "nv1");
        Assert.NotNull(nvRow.LastOperationAt);
        Assert.Equal(1, nvRow.RejectedOpenCount);
        Assert.DoesNotContain(devices, d => d.Username == "nvf"); // người của kho khác không lộ
    }
}
