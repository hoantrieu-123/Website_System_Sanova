using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Api.Admin;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Api.Security;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Tests;

/// <summary>
/// Mã xác nhận email cho thao tác nhạy cảm; xóa sản phẩm/kho chưa dùng; xóa phiếu bị từ chối; hoàn tác phiếu cuối (nhập, xuất, điều chuyển,
/// hoàn); dọn sạch dữ liệu kho (thiết bị được báo tải lại); thống kê phiếu theo thiết bị.
/// </summary>
[Collection("api")]
public sealed class DeletionTests(ApiFixture fx) : ApiTestBase(fx)
{
    private async Task<HttpClient> AdminAsync()
    {
        using (var scope = Fx.Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AdminCommands>()
                .CreateUserAsync("admin", "Quản trị", "AD01", TestConstants.Password, null, null, default, isAdmin: true);
        }
        return await LoginAsync("admin");
    }

    private static async Task<string?> CodeOf(HttpResponseMessage res) =>
        res.IsSuccessStatusCode ? null : (await res.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code;

    private async Task<HttpResponseMessage> DeleteReceiptAsync(HttpClient c, Guid id) =>
        await CallAsync(c, HttpMethod.Delete, $"/api/v1/receipts/{id}", null, await StepUpAsync(c, StepUpActions.ReceiptDelete, id));

    [Fact]
    public async Task Step_up_code_is_emailed_single_use_and_bound_to_its_target()
    {
        var admin = await AdminAsync();
        var users = (await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/v1/admin/users", JsonOpts))!;
        var nv1 = users.Single(u => u.Username == "nv1");
        var nv2 = users.Single(u => u.Username == "nv2");
        string Lock(AdminUserDto u) => $"/api/v1/admin/users/{u.Id}/lock";

        var tl = await LoginAsync("tl");
        var forbidden = await tl.PostAsJsonAsync("/api/v1/step-up", new StepUpRequest(StepUpActions.UserLock, nv1.Id.ToString()), JsonOpts);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var sentBefore = Fx.Mail.Sent.Count;
        var proof = await StepUpAsync(admin, StepUpActions.UserLock, nv1.Id);
        Assert.Equal(sentBefore + 1, Fx.Mail.Sent.Count);
        var mail = Fx.Mail.Sent.Last();
        Assert.Equal("owner@sanova.test", mail.To);
        Assert.Contains("Tài khoản nv1", mail.Body);
        var code = proof.Split(':')[1];

        var wrongCode = proof.Split(':')[0] + ":" + (code == "000000" ? "111111" : "000000");
        var wrong = await CallAsync(admin, HttpMethod.Post, Lock(nv1), new SetLockRequest(true, nv1.Version), wrongCode);
        Assert.Equal(ErrorCodes.StepUpInvalid, await CodeOf(wrong));
        var otherTarget = await CallAsync(admin, HttpMethod.Post, Lock(nv2), new SetLockRequest(true, nv2.Version), proof);
        Assert.Equal(ErrorCodes.StepUpInvalid, await CodeOf(otherTarget));

        var ok = await CallAsync(admin, HttpMethod.Post, Lock(nv1), new SetLockRequest(true, nv1.Version), proof);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var reused = await CallAsync(admin, HttpMethod.Post, Lock(nv1), new SetLockRequest(false, nv1.Version + 1), proof);
        Assert.Equal(ErrorCodes.StepUpExpired, await CodeOf(reused));

        await using var db = Fx.NewDb();
        var audits = await db.AdminAuditLogs.Where(a => a.EntityType == "STEP_UP").ToListAsync();
        Assert.Contains(audits, a => a.Action == "STEP_UP_SENT");
        Assert.Contains(audits, a => a.Action == "STEP_UP_FAILED");
        Assert.DoesNotContain(audits, a => a.DetailJson.Contains(code) || (a.EntityLabel ?? "").Contains(code));
    }

    [Fact]
    public async Task Unused_product_is_deleted_and_used_product_is_refused_before_asking_for_a_code()
    {
        var admin = await AdminAsync();
        var created = await admin.PostAsJsonAsync("/api/v1/admin/products", new CreateProductRequest("rose", "Rose", "ro", "r", 36, null), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var rose = (await created.Content.ReadFromJsonAsync<AdminProductDto>(JsonOpts))!;
        Assert.True((await admin.GetFromJsonAsync<ProductUsageDto>($"/api/v1/admin/products/{rose.Id}/usage", JsonOpts))!.Deletable);
        var deleted = await CallAsync(admin, HttpMethod.Delete, $"/api/v1/admin/products/{rose.Id}", null,
            await StepUpAsync(admin, StepUpActions.ProductDelete, rose.Id));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        var sentBefore = Fx.Mail.Sent.Count;
        var used = await CallAsync(admin, HttpMethod.Delete, $"/api/v1/admin/products/{W.Products["LAVENDER"]}");
        Assert.Equal(ErrorCodes.InUse, await CodeOf(used));
        Assert.Equal(sentBefore, Fx.Mail.Sent.Count);

        await using var db = Fx.NewDb();
        Assert.False(await db.Products.AnyAsync(p => p.CanonicalCode == "ROSE"));
        Assert.True(await db.Products.AnyAsync(p => p.CanonicalCode == "LAVENDER"));
        Assert.Contains(await db.AdminAuditLogs.Select(a => a.Action + ":" + a.EntityType).ToListAsync(), x => x == "DELETE:PRODUCT");
    }

    [Fact]
    public async Task Rejected_receipt_is_deleted_without_touching_stock_and_devices_drop_it()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        var (_, rejected, _) = await SendAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1")); // trùng mã box
        Assert.Equal(OperationResults.Rejected, rejected!.Result);
        var id = rejected.ReceiptId!.Value;

        var preview = (await admin.GetFromJsonAsync<ReceiptDeletionDto>($"/api/v1/receipts/{id}/deletion", JsonOpts))!;
        Assert.Equal("REJECTED", preview.Mode);
        Assert.True(preview.Allowed);
        var before = await TotalsAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, id)).StatusCode);
        var after = await TotalsAsync();
        Assert.Equal(before.Movements, after.Movements);
        Assert.Equal(before.PcsOnShelf, after.PcsOnShelf);
        Assert.Equal(before.Slots, after.Slots);

        await using var db = Fx.NewDb();
        Assert.False(await db.Receipts.AnyAsync(r => r.Id == id));
        var feed = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since=0", JsonOpts))!;
        Assert.Contains(id, feed.DeletedReceiptIds);
    }

    [Fact]
    public async Task Undo_inbound_removes_its_boxes_batches_and_frees_slots()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var preview = (await admin.GetFromJsonAsync<ReceiptDeletionDto>($"/api/v1/receipts/{inbound.ReceiptId}/deletion", JsonOpts))!;
        Assert.Equal("UNDO", preview.Mode);
        Assert.All(preview.Boxes, b => Assert.Equal("DELETE", b.Effect));

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, inbound.ReceiptId!.Value)).StatusCode);

        await using var db = Fx.NewDb();
        Assert.Equal(0, await db.Boxes.CountAsync());
        Assert.Equal(0, await db.BoxStates.CountAsync());
        Assert.Equal(0, await db.Batches.CountAsync());
        Assert.Equal(0, await db.StockMovements.CountAsync());
        Assert.Equal(0, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
        var feed = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since=0", JsonOpts))!;
        Assert.Equal(inbound.AffectedBoxes.Select(b => b.BoxId).Order(), feed.DeletedBoxIds.Order());
        Assert.Contains(inbound.ReceiptId!.Value, feed.DeletedReceiptIds);
        // Mã box được dùng lại sau khi hoàn tác.
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
    }

    [Fact]
    public async Task Undo_is_refused_while_a_later_receipt_touched_the_boxes_and_works_last_first()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        var box = inbound.AffectedBoxes.Single();
        var issue = await CommitOkAsync(nv, Issue("LAVENDER", [box]));

        var blocked = (await admin.GetFromJsonAsync<ReceiptDeletionDto>($"/api/v1/receipts/{inbound.ReceiptId}/deletion", JsonOpts))!;
        Assert.False(blocked.Allowed);
        Assert.Contains(blocked.Blockers, b => b.Contains("LA001"));
        var refused = await CallAsync(admin, HttpMethod.Delete, $"/api/v1/receipts/{inbound.ReceiptId}");
        Assert.Equal(ErrorCodes.NotDeletable, await CodeOf(refused));

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, issue.ReceiptId!.Value)).StatusCode);
        await using (var db = Fx.NewDb())
        {
            var state = await db.BoxStates.SingleAsync(s => s.BoxId == box.BoxId);
            Assert.Equal(BoxStates.OnShelf, state.PhysicalState);
            Assert.Equal(W.Loc["T001-L1"], state.CurrentLocationId);
            Assert.Equal(48, state.OnShelfPcs);
            Assert.Equal(inbound.OperationId, state.LastOperationId);
            Assert.Equal(0, await db.IssueLineBalances.CountAsync());
            Assert.Equal(1, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
        }
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, inbound.ReceiptId!.Value)).StatusCode);
    }

    [Fact]
    public async Task Undo_transfer_and_return_restore_location_state_and_issue_balance()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var (a, b) = (inbound.AffectedBoxes[0], inbound.AffectedBoxes[1]);

        var transfer = await CommitOkAsync(nv, Transfer("LAVENDER", [a], "T002-L1"));
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, transfer.ReceiptId!.Value)).StatusCode);
        await using (var db = Fx.NewDb())
        {
            Assert.Equal(W.Loc["T001-L1"], (await db.BoxStates.SingleAsync(s => s.BoxId == a.BoxId)).CurrentLocationId);
            Assert.Equal(2, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
            Assert.Equal(0, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T002-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
        }

        await CommitOkAsync(nv, Issue("LAVENDER", [b]));
        var issueLine = await IssueLineIdAsync(b.BoxId);
        var ret = await CommitOkAsync(nv, Return("LAVENDER", issueLine, b.BoxId, 48, ReturnModes.FullBox, ContainerKinds.Original, "T001-L3"));
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteReceiptAsync(admin, ret.ReceiptId!.Value)).StatusCode);
        await using (var db = Fx.NewDb())
        {
            var state = await db.BoxStates.SingleAsync(s => s.BoxId == b.BoxId);
            Assert.Equal(BoxStates.Issued, state.PhysicalState);
            Assert.Null(state.CurrentLocationId);
            Assert.Equal(0, state.OnShelfPcs);
            Assert.Equal(0, (await db.IssueLineBalances.SingleAsync(i => i.IssueLineId == issueLine)).ReturnedPcs);
            Assert.Equal(0, await db.ReturnAllocations.CountAsync());
            Assert.Equal(0, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L3"]).Select(o => o.OccupiedSlots).SingleAsync());
        }
    }

    private async Task<BulkReceiptDeletionDto> BulkPreviewAsync(HttpClient c, List<Guid>? receiptIds, List<Guid>? boxIds = null)
    {
        var res = await c.PostAsJsonAsync("/api/v1/receipts/bulk-deletion/preview", new BulkReceiptDeletionRequest(receiptIds, boxIds), JsonOpts);
        Assert.True(res.IsSuccessStatusCode, $"preview HTTP {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<BulkReceiptDeletionDto>(JsonOpts))!;
    }

    /// <summary>Xin mã cho đúng tập phiếu đã xem trước (mã tập = SetId, kèm danh sách phiếu).</summary>
    private async Task<string> BulkStepUpAsync(HttpClient c, BulkReceiptDeletionDto preview)
    {
        var res = await c.PostAsJsonAsync("/api/v1/step-up",
            new StepUpRequest(StepUpActions.ReceiptBulkDelete, preview.SetId.ToString(), preview.ReceiptIds), JsonOpts);
        Assert.True(res.IsSuccessStatusCode, $"step-up HTTP {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");
        var challenge = (await res.Content.ReadFromJsonAsync<StepUpChallengeDto>(JsonOpts))!;
        return $"{challenge.ChallengeId}:{Fx.Mail.LastCode}";
    }

    private static Task<HttpResponseMessage> BulkDeleteAsync(HttpClient c, List<Guid> receiptIds, string? stepUp) =>
        CallAsync(c, HttpMethod.Post, "/api/v1/receipts/bulk-deletion", new BulkReceiptDeletionRequest(receiptIds, null), stepUp);

    [Fact]
    public async Task Bulk_delete_previews_without_changes_then_removes_newest_first_with_one_code()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var (a, b) = (inbound.AffectedBoxes[0], inbound.AffectedBoxes[1]);
        var transfer = await CommitOkAsync(nv, Transfer("LAVENDER", [a], "T002-L1"));
        var issue = await CommitOkAsync(nv, Issue("LAVENDER", [b]));
        var (_, rejected, _) = await SendAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1")); // trùng mã box → bị từ chối
        Assert.Equal(OperationResults.Rejected, rejected!.Result);
        List<Guid> ids = [inbound.ReceiptId!.Value, transfer.ReceiptId!.Value, issue.ReceiptId!.Value, rejected.ReceiptId!.Value];

        var forbidden = await nv.PostAsJsonAsync("/api/v1/receipts/bulk-deletion/preview", new BulkReceiptDeletionRequest(ids, null), JsonOpts);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Xem trước: chạy thử rồi hoàn lại, dữ liệu giữ nguyên.
        var before = await TotalsAsync();
        var preview = await BulkPreviewAsync(admin, ids);
        Assert.Equal(before, await TotalsAsync());
        await using (var db = Fx.NewDb()) Assert.Equal(4, await db.Receipts.CountAsync(r => ids.Contains(r.Id)));
        Assert.False(preview.Committed);
        Assert.Equal((4, 0, 2), (preview.Deleted, preview.Kept, preview.BoxesDeleted));
        Assert.Equal(BulkOutcomes.Delete, preview.Items.Single(i => i.ReceiptId == rejected.ReceiptId).Outcome);
        Assert.All(preview.Items.Where(i => i.ReceiptId != rejected.ReceiptId), i => Assert.Equal(BulkOutcomes.Undo, i.Outcome));
        // Phiếu sau trên cùng box được hoàn tác trước, nên phiếu nhập không còn bị chặn.
        var order = preview.Items.Select(i => i.ReceiptId).ToList();
        Assert.True(order.IndexOf(issue.ReceiptId!.Value) < order.IndexOf(inbound.ReceiptId!.Value));
        Assert.True(order.IndexOf(transfer.ReceiptId!.Value) < order.IndexOf(inbound.ReceiptId!.Value));

        var proof = await BulkStepUpAsync(admin, preview);
        Assert.Contains("Xóa nhiều phiếu · 4 phiếu", Fx.Mail.Sent.Last().Body);
        // Mã gắn với đúng tập phiếu: tập khác (bớt một phiếu) không dùng được.
        Assert.Equal(ErrorCodes.StepUpInvalid, await CodeOf(await BulkDeleteAsync(admin, [.. ids.Take(3)], proof)));

        var res = await BulkDeleteAsync(admin, ids, proof);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var done = (await res.Content.ReadFromJsonAsync<BulkReceiptDeletionDto>(JsonOpts))!;
        Assert.True(done.Committed);
        Assert.Equal(4, done.Deleted);
        // Gửi lại sau khi đã xóa: máy chủ báo phiếu không còn (xem trước chạy trước bước kiểm tra mã).
        Assert.Equal(ErrorCodes.NotFound, await CodeOf(await BulkDeleteAsync(admin, ids, proof)));

        await using (var db = Fx.NewDb())
        {
            Assert.False(await db.Receipts.AnyAsync(r => ids.Contains(r.Id)));
            Assert.Equal(0, await db.Boxes.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.IssueLineBalances.CountAsync());
            Assert.Equal(0, await db.LocationOccupancies.SumAsync(o => o.OccupiedSlots));
            Assert.Contains(await db.AdminAuditLogs.Select(x => x.Action + ":" + x.EntityType).ToListAsync(), x => x == "BULK_DELETE:RECEIPT");
        }
        var feed = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since=0", JsonOpts))!;
        Assert.Equal(ids.Order(), feed.DeletedReceiptIds.Order());
        Assert.Equal(new[] { a.BoxId, b.BoxId }.Order(), feed.DeletedBoxIds.Order());
    }

    [Fact]
    public async Task Deleting_a_box_undoes_the_receipts_on_it_and_keeps_those_still_blocked()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var (a, b) = (inbound.AffectedBoxes[0], inbound.AffectedBoxes[1]);
        var transfer = await CommitOkAsync(nv, Transfer("LAVENDER", [a], "T002-L1"));
        var issue = await CommitOkAsync(nv, Issue("LAVENDER", [b]));

        // Chỉ chọn phiếu nhập: còn phiếu sau trên box nên không phiếu nào xóa được; chưa gửi mã.
        var sentBefore = Fx.Mail.Sent.Count;
        Assert.Equal(ErrorCodes.NotDeletable, await CodeOf(await BulkDeleteAsync(admin, [inbound.ReceiptId!.Value], null)));
        Assert.Equal(sentBefore, Fx.Mail.Sent.Count);

        // Chọn box a = phiếu nhập (tạo a và b) + phiếu điều chuyển a. Phiếu xuất b không có trên box a nên phiếu nhập vẫn bị chặn.
        var preview = await BulkPreviewAsync(admin, null, [a.BoxId]);
        Assert.Equal(new[] { inbound.ReceiptId!.Value, transfer.ReceiptId!.Value }.Order(), preview.ReceiptIds.Order());
        Assert.Equal((1, 1, 0, 1), (preview.Deleted, preview.Kept, preview.BoxesDeleted, preview.BoxesRestored));
        var kept = preview.Items.Single(i => i.Outcome == BulkOutcomes.Keep);
        Assert.Equal(inbound.ReceiptId, kept.ReceiptId);
        Assert.Contains(kept.Blockers, x => x.Contains(b.BoxCode));
        Assert.Equal(BulkOutcomes.Undo, preview.Items.Single(i => i.ReceiptId == transfer.ReceiptId).Outcome);
        // Xóa thật nhận danh sách phiếu đã xem trước, không nhận box.
        var withBoxes = await CallAsync(admin, HttpMethod.Post, "/api/v1/receipts/bulk-deletion", new BulkReceiptDeletionRequest(preview.ReceiptIds, [a.BoxId]));
        Assert.Equal(ErrorCodes.ValidationFailed, await CodeOf(withBoxes));

        var res = await BulkDeleteAsync(admin, preview.ReceiptIds, await BulkStepUpAsync(admin, preview));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var done = (await res.Content.ReadFromJsonAsync<BulkReceiptDeletionDto>(JsonOpts))!;
        Assert.Equal((1, 1), (done.Deleted, done.Kept));

        await using var db = Fx.NewDb();
        Assert.True(await db.Receipts.AnyAsync(r => r.Id == inbound.ReceiptId));
        Assert.True(await db.Receipts.AnyAsync(r => r.Id == issue.ReceiptId));
        Assert.False(await db.Receipts.AnyAsync(r => r.Id == transfer.ReceiptId));
        Assert.Equal(W.Loc["T001-L1"], (await db.BoxStates.SingleAsync(s => s.BoxId == a.BoxId)).CurrentLocationId);
        Assert.Equal(2, await db.Boxes.CountAsync());
    }

    [Fact]
    public async Task Purge_clears_one_warehouse_and_asks_devices_to_reload()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        await CommitOkAsync(nv, Issue("LAVENDER", [inbound.AffectedBoxes[0]]));
        var nvf = await LoginAsync("nvf");
        await CommitOkAsync(nvf, Inbound("LAVENDER", "LA900", 1, "FBB:T028-L1") with { WarehouseId = W.OtherWid });
        var cursor = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since=0", JsonOpts))!.Cursor;

        var mismatch = await CallAsync(admin, HttpMethod.Post, $"/api/v1/admin/warehouses/{W.Wid}/purge", new PurgeRequest("FBB"));
        Assert.Equal(ErrorCodes.ConfirmationMismatch, await CodeOf(mismatch));
        var purge = await CallAsync(admin, HttpMethod.Post, $"/api/v1/admin/warehouses/{W.Wid}/purge", new PurgeRequest("sanova"),
            await StepUpAsync(admin, StepUpActions.WarehousePurge, W.Wid));
        Assert.Equal(HttpStatusCode.OK, purge.StatusCode);
        var result = (await purge.Content.ReadFromJsonAsync<PurgeResultDto>(JsonOpts))!;
        Assert.Equal(2, result.Receipts);
        Assert.Equal(2, result.Boxes);

        await using (var db = Fx.NewDb())
        {
            Assert.False(await db.Receipts.AnyAsync(r => r.WarehouseId == W.Wid));
            Assert.False(await db.Boxes.AnyAsync(x => x.WarehouseId == W.Wid));
            Assert.False(await db.StockMovements.AnyAsync(m => m.WarehouseId == W.Wid));
            Assert.Equal(0, await db.LocationOccupancies.Where(o => o.WarehouseId == W.Wid).SumAsync(o => o.OccupiedSlots));
            Assert.True(await db.Receipts.AnyAsync(r => r.WarehouseId == W.OtherWid));
            Assert.True(await db.Boxes.AnyAsync(x => x.WarehouseId == W.OtherWid));
            Assert.True(await db.Shelves.AnyAsync(s => s.WarehouseId == W.Wid));
        }

        var feed = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since={cursor}", JsonOpts))!;
        Assert.True(feed.Reset);
        Assert.Equal(2, feed.DeletedReceiptIds.Count);
        var again = (await nv.GetFromJsonAsync<ChangesResponse>($"/api/v1/warehouses/{W.Wid}/changes?since={feed.Cursor}", JsonOpts))!;
        Assert.False(again.Reset);
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
    }

    [Fact]
    public async Task Empty_warehouse_is_deleted_and_warehouse_with_receipts_is_refused()
    {
        var admin = await AdminAsync();
        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        var list = (await admin.GetFromJsonAsync<List<AdminWarehouseDto>>("/api/v1/admin/warehouses", JsonOpts))!;
        Assert.True(list.Single(w => w.Code == "FBB").Deletable);
        Assert.False(list.Single(w => w.Code == "SANOVA").Deletable);

        var refused = await CallAsync(admin, HttpMethod.Delete, $"/api/v1/admin/warehouses/{W.Wid}");
        Assert.Equal(ErrorCodes.InUse, await CodeOf(refused));
        var deleted = await CallAsync(admin, HttpMethod.Delete, $"/api/v1/admin/warehouses/{W.OtherWid}", null,
            await StepUpAsync(admin, StepUpActions.WarehouseDelete, W.OtherWid));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await using var db = Fx.NewDb();
        Assert.False(await db.Warehouses.AnyAsync(w => w.Id == W.OtherWid));
        Assert.False(await db.Shelves.AnyAsync(s => s.WarehouseId == W.OtherWid));
        Assert.False(await db.UserWarehouseRoles.AnyAsync(r => r.WarehouseId == W.OtherWid));
    }

    private async Task<HttpClient> LoginOnAsync(string username, string deviceId, string deviceName)
    {
        var client = Fx.Factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(username, TestConstants.Password, deviceId, deviceName), JsonOpts);
        res.EnsureSuccessStatusCode();
        var session = (await res.Content.ReadFromJsonAsync<SessionResponse>(JsonOpts))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    [Fact]
    public async Task Devices_report_receipts_per_device_and_receipts_filter_by_device_name()
    {
        var phoneA = await LoginOnAsync("nv1", "device-aaaaaa111111", "Galaxy A10");
        await CommitOkAsync(phoneA, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        await CommitOkAsync(phoneA, Inbound("LAVENDER", "LA002", 1, "T001-L1"));
        var phoneB = await LoginOnAsync("nv1", "device-bbbbbb222222", "Redmi 13");
        await CommitOkAsync(phoneB, Inbound("LAVENDER", "LA003", 1, "T001-L1"));

        var tl = await LoginAsync("tl");
        var users = (await tl.GetFromJsonAsync<List<DeviceUserDto>>($"/api/v1/warehouses/{W.Wid}/insights/devices", JsonOpts))!;
        var nv1 = users.Single(u => u.Username == "nv1");
        Assert.Equal(2, nv1.Devices.Single(d => d.DeviceIdHint == "…111111").ReceiptCount);
        Assert.Equal(1, nv1.Devices.Single(d => d.DeviceIdHint == "…222222").ReceiptCount);
        Assert.All(nv1.Devices, d => Assert.NotNull(d.LastReceiptAt));
        Assert.All(nv1.Devices, d => Assert.NotNull(d.FirstReceiptAt));
        Assert.Equal(0, nv1.UnattributedReceipts);

        async Task<int> CountFor(string device) =>
            (await tl.GetFromJsonAsync<JsonElement>($"/api/v1/warehouses/{W.Wid}/receipts?device={Uri.EscapeDataString(device)}", JsonOpts))
                .GetProperty("items").GetArrayLength();
        Assert.Equal(2, await CountFor("Galaxy A10"));
        Assert.Equal(1, await CountFor("Redmi 13"));
        Assert.Equal(0, await CountFor("Không có máy này"));
    }

    [Fact]
    public async Task Devices_are_online_while_the_app_checks_in_and_offline_after_three_minutes_or_logout()
    {
        const string deviceId = "device-cccccc333333";
        var phone = await LoginOnAsync("nv1", deviceId, "Galaxy A10");
        var tl = await LoginAsync("tl");
        async Task<DeviceStatDto> Phone() =>
            (await tl.GetFromJsonAsync<List<DeviceUserDto>>($"/api/v1/warehouses/{W.Wid}/insights/devices", JsonOpts))!
                .Single(u => u.Username == "nv1").Devices.Single(d => d.DeviceIdHint == "…333333");
        async Task LastSeen(TimeSpan ago)
        {
            await using var db = Fx.NewDb();
            await db.UserSessions.Where(s => s.DeviceId == deviceId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, DateTimeOffset.UtcNow - ago));
        }

        Assert.True((await Phone()).Online); // vừa đăng nhập

        await LastSeen(TimeSpan.FromMinutes(10)); // 10 phút không liên lạc
        Assert.False((await Phone()).Online);

        // App mở lại: heartbeat ghi lần cuối thấy phiên → trực tuyến.
        var beat = await phone.PostAsync("/api/v1/auth/heartbeat", null);
        Assert.Equal(HttpStatusCode.NoContent, beat.StatusCode);
        var d = await Phone();
        Assert.True(d.Online);
        Assert.True(d.LastSeenAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        // Mọi request có token cũng tính (bản app cũ chưa có heartbeat).
        await LastSeen(TimeSpan.FromMinutes(10));
        (await phone.GetAsync("/api/v1/me")).EnsureSuccessStatusCode();
        Assert.True((await Phone()).Online);

        // Ghi tối đa mỗi 30 giây: request ngay sau đó không ghi lại.
        await LastSeen(TimeSpan.FromSeconds(10));
        var before = (await Phone()).LastSeenAt;
        (await phone.PostAsync("/api/v1/auth/heartbeat", null)).EnsureSuccessStatusCode();
        Assert.Equal(before, (await Phone()).LastSeenAt);

        // Đăng xuất: ngoại tuyến ngay, không chờ 3 phút.
        (await phone.PostAsync("/api/v1/auth/logout", null)).EnsureSuccessStatusCode();
        Assert.False((await Phone()).Online);
    }
}
