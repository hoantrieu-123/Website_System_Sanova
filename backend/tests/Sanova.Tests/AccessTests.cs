using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Identity;
using Sanova.Api.Notifications;
using Sanova.Api.Receipts;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Tests;

[Collection("api")]
public sealed class AccessTests(ApiFixture fx) : ApiTestBase(fx)
{
    [Fact]
    public async Task Login_errors_lockout_and_refresh_rotation()
    {
        var c = Fx.Factory.CreateClient();
        var bad = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", "wrong-pass", "d1", null), JsonOpts);
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        Assert.Equal(ErrorCodes.InvalidCredentials, (await bad.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        var missing = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("", "", "d1", null), JsonOpts);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        for (var i = 0; i < 5; i++) await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv2", "wrong-pass", "d1", null), JsonOpts);
        var locked = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv2", TestConstants.Password, "d1", null), JsonOpts);
        Assert.Equal(ErrorCodes.AccountTemporarilyLocked, (await locked.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        var ok = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", TestConstants.Password, "d1", null), JsonOpts);
        var session = (await ok.Content.ReadFromJsonAsync<SessionResponse>(JsonOpts))!;
        Assert.Single(session.Warehouses);
        Assert.True(session.OfflineGrantExpiresAt > DateTimeOffset.UtcNow.AddHours(23));
        var refreshed = await c.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(session.RefreshToken, "d1"), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var reused = await c.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(session.RefreshToken, "d1"), JsonOpts);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
    }

    [Fact]
    public async Task Reset_password_cli_replaces_password_clears_lockout_and_revokes_sessions()
    {
        const string envName = "SANOVA_TEST_RESET_PASSWORD";
        const string newPassword = "Reset@2026-new";
        var c = Fx.Factory.CreateClient();
        var before = (await (await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", TestConstants.Password, "d1", null), JsonOpts))
            .Content.ReadFromJsonAsync<SessionResponse>(JsonOpts))!;
        var oldTokenClient = Fx.Factory.CreateClient();
        oldTokenClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", before.AccessToken);
        for (var i = 0; i < 5; i++) await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", "wrong-pass", "d2", null), JsonOpts);

        async Task<int> Cli(params string[] args)
        {
            using var scope = Fx.Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<AdminCommands>().RunAsync(args, default);
        }
        try
        {
            Environment.SetEnvironmentVariable(envName, "short");
            Assert.Equal(2, await Cli("reset-password", "--username", "nv1", "--password-env", envName));
            Environment.SetEnvironmentVariable(envName, newPassword);
            Assert.Equal(2, await Cli("reset-password", "--username", "khong.ton.tai", "--password-env", envName));
            await using (var db = Fx.NewDb())
                await db.Users.Where(u => u.Username == "nv2").ExecuteUpdateAsync(s => s.SetProperty(u => u.IsSystem, true));
            Assert.Equal(2, await Cli("reset-password", "--username", "nv2", "--password-env", envName));
            Assert.Equal(0, await Cli("reset-password", "--username", " NV1 ", "--password-env", envName));
        }
        finally
        {
            Environment.SetEnvironmentVariable(envName, null);
        }

        await using (var db = Fx.NewDb())
        {
            var nv1Id = await db.Users.Where(u => u.Username == "nv1").Select(u => u.Id).SingleAsync();
            Assert.False(await db.UserSessions.AnyAsync(s => s.UserId == nv1Id && s.RevokedAt == null));
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldTokenClient.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await c.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(before.RefreshToken, "d1"), JsonOpts)).StatusCode);
        var old = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", TestConstants.Password, "d1", null), JsonOpts);
        Assert.Equal(ErrorCodes.InvalidCredentials, (await old.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        var fresh = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nv1", newPassword, "d1", null), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

    [Fact]
    public async Task Revoked_session_and_locked_account_lose_access_immediately()
    {
        var nv = await LoginAsync("nv1");
        Assert.Equal(HttpStatusCode.OK, (await nv.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await nv.PostAsync("/api/v1/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nv.GetAsync("/api/v1/me")).StatusCode);

        var nv2 = await LoginAsync("nv2");
        await using (var db = Fx.NewDb()) await db.Users.Where(u => u.Username == "nv2").ExecuteUpdateAsync(s => s.SetProperty(u => u.Locked, true));
        Assert.Equal(HttpStatusCode.Unauthorized, (await nv2.GetAsync($"/api/v1/warehouses/{W.Wid}/changes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Fx.Factory.CreateClient().GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Employee_sees_only_own_receipts_by_id_filter_and_notification_link()
    {
        var nv1 = await LoginAsync("nv1");
        var nv2 = await LoginAsync("nv2");
        var tl = await LoginAsync("tl");
        var mine = await CommitOkAsync(nv1, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        await CommitOkAsync(nv2, Inbound("PEACH", "PE001", 1, "T001-L1"));

        Assert.Equal(HttpStatusCode.Forbidden, (await nv2.GetAsync($"/api/v1/receipts/{mine.ReceiptId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nv2.GetAsync($"/api/v1/receipts/{mine.ReceiptId}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tl.GetAsync($"/api/v1/receipts/{mine.ReceiptId}")).StatusCode);

        var nv1Id = (await (await nv1.GetAsync("/api/v1/me")).Content.ReadFromJsonAsync<MeResponse>(JsonOpts))!.User.Id;
        var filtered = await nv2.GetFromJsonAsync<Page<ReceiptDto>>($"/api/v1/warehouses/{W.Wid}/receipts?creatorId={nv1Id}", JsonOpts);
        Assert.Empty(filtered!.Items);
        var all = await tl.GetFromJsonAsync<Page<ReceiptDto>>($"/api/v1/warehouses/{W.Wid}/receipts", JsonOpts);
        Assert.Equal(2, all!.Items.Count);
        var opResult = await nv2.GetAsync($"/api/v1/receipt-operations/{mine.OperationId}");
        Assert.Equal(HttpStatusCode.Forbidden, opResult.StatusCode);
    }

    [Fact]
    public async Task Warehouse_scope_and_team_leader_only_features_are_enforced_by_api()
    {
        var nv = await LoginAsync("nv1");
        var nvf = await LoginAsync("nvf");
        Assert.Equal(HttpStatusCode.Forbidden, (await nvf.GetAsync($"/api/v1/warehouses/{W.Wid}/changes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await nv.GetAsync($"/api/v1/warehouses/{W.Wid}/reports/shelf-stock?from={W.Today:yyyy-MM-dd}&to={W.Today:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await nv.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/shelves", new CreateShelfRequest("T099", "Kệ 99"), JsonOpts)).StatusCode);
        var cross = Inbound("LAVENDER", "LA001", 1, "T001-L1") with { WarehouseId = W.OtherWid };
        Assert.Equal(403, (await SendAsync(nv, cross)).Status);
    }

    [Fact]
    public async Task Notifications_read_state_is_per_viewer_and_mark_all_respects_watermark()
    {
        var nv1 = await LoginAsync("nv1");
        var nv2 = await LoginAsync("nv2");
        var tl = await LoginAsync("tl");
        await CommitOkAsync(nv1, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        await CommitOkAsync(nv1, Inbound("LAVENDER", "LA002", 1, "T001-L1"));

        var nvPage = (await nv1.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications", JsonOpts))!;
        Assert.Equal(4, nvPage.Items.Count);
        Assert.Empty((await nv2.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications", JsonOpts))!.Items);
        var tlPage = (await tl.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications", JsonOpts))!;
        Assert.Equal(4, tlPage.UnreadCount);

        // Web quản trị: chỉ sự kiện kết quả, bỏ mốc "Lưu trên điện thoại" đi kèm mỗi phiếu (cả danh sách lẫn số chưa đọc).
        var outcomes = (await tl.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications?outcomesOnly=true", JsonOpts))!;
        Assert.Equal(2, outcomes.Items.Count);
        Assert.All(outcomes.Items, e => Assert.Equal(EventTypes.Synced, e.EventType));
        Assert.Equal(2, outcomes.UnreadCount);
        Assert.Equal(tlPage.Watermark, outcomes.Watermark);

        await nv1.PostAsJsonAsync("/api/v1/notifications/read", new MarkReadRequest([nvPage.Items[0].Id]), JsonOpts);
        Assert.Equal(3, (await nv1.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications", JsonOpts))!.UnreadCount);
        Assert.Equal(4, (await tl.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications", JsonOpts))!.UnreadCount);

        var watermark = tlPage.Watermark;
        await CommitOkAsync(nv1, Inbound("LAVENDER", "LA003", 1, "T001-L1")); // sự kiện mới sau watermark
        await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/notifications/read-all", new MarkAllReadRequest(watermark), JsonOpts);
        var after = (await tl.GetFromJsonAsync<NotificationPage>($"/api/v1/warehouses/{W.Wid}/notifications?unreadOnly=true", JsonOpts))!;
        Assert.Equal(2, after.Items.Count);

        // Retry cùng operation không sinh thông báo trùng.
        var req = Inbound("PEACH", "PE005", 1, "T001-L1");
        await CommitOkAsync(nv1, req);
        await CommitOkAsync(nv1, req);
        await using var db = Fx.NewDb();
        Assert.Equal(2, await db.ReceiptEvents.CountAsync(e => e.OperationId == req.OperationId));
    }

    [Fact]
    public async Task Change_feed_bootstrap_then_delta_with_consistent_cursor()
    {
        var nv1 = await LoginAsync("nv1");
        var nv2 = await LoginAsync("nv2");
        await CommitOkAsync(nv1, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var boot = (await nv2.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since=0", JsonOpts))!;
        Assert.Equal(2, boot.Boxes.Count);
        Assert.Equal(8, boot.Products.Count);
        Assert.Equal(4, boot.Locations.Count);
        Assert.Empty(boot.Receipts); // NV2 không thấy phiếu của NV1
        Assert.False(boot.HasMore);

        var empty = (await nv2.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since={boot.Cursor}", JsonOpts))!;
        Assert.Empty(empty.Boxes);
        Assert.Equal(boot.Cursor, empty.Cursor);

        var moved = await CommitOkAsync(nv2, Inbound("OCEAN", "OC001", 1, "T002-L1"));
        var delta = (await nv2.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since={boot.Cursor}", JsonOpts))!;
        Assert.Single(delta.Boxes);
        Assert.Equal(moved.AffectedBoxes[0].BoxId, delta.Boxes[0].Id);
        Assert.Single(delta.Receipts);
        Assert.True(delta.Cursor > boot.Cursor);
        Assert.Contains(delta.Locations, l => l.Code == "T002-L1" && l.OccupiedSlots == 1);

        var reset = (await nv2.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since={delta.Cursor + 1000}", JsonOpts))!;
        Assert.True(reset.Reset);
    }

    [Fact]
    public async Task Box_history_hides_other_employees_receipt_details()
    {
        var nv1 = await LoginAsync("nv1");
        var nv2 = await LoginAsync("nv2");
        var r = await CommitOkAsync(nv1, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        var detail = await nv2.GetFromJsonAsync<Sanova.Api.Inventory.BoxDetailDto>($"/api/v1/boxes/{r.AffectedBoxes[0].BoxId}", JsonOpts);
        var item = Assert.Single(detail!.History);
        Assert.True(item.Restricted);
        Assert.Null(item.ReceiptNumber);
        var mine = await nv1.GetFromJsonAsync<Sanova.Api.Inventory.BoxDetailDto>($"/api/v1/boxes/{r.AffectedBoxes[0].BoxId}", JsonOpts);
        Assert.Equal(r.ServerDisplayNumber, mine!.History[0].ReceiptNumber);
    }

    [Fact]
    public async Task Unauthenticated_requests_get_problem_details()
    {
        var c = Fx.Factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        var res = await c.GetAsync($"/api/v1/warehouses/{W.Wid}/changes");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal(ErrorCodes.Unauthenticated, (await res.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        Assert.True(res.Headers.Contains("X-Correlation-Id"));
    }
}
