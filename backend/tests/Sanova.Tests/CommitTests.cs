using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Tests;

[Collection("api")]
public sealed class CommitTests(ApiFixture fx) : ApiTestBase(fx)
{
    [Fact]
    public async Task Inbound_LA040_plus_4_commits_boxes_movements_and_slots()
    {
        var nv = await LoginAsync("nv1");
        var r = await CommitOkAsync(nv, Inbound("LAVENDER", "LA040", 4, "T001-L1"));
        Assert.Equal(["LA040", "LA041", "LA042", "LA043"], r.AffectedBoxes.Select(b => b.BoxCode).OrderBy(x => x));
        Assert.StartsWith("NK-SANOVA-", r.ServerDisplayNumber);
        var t = await TotalsAsync();
        Assert.Equal((4, 192, 4, 2), t);
    }

    [Fact]
    public async Task Inbound_reason_is_optional_but_other_receipts_still_require_it()
    {
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA050", 1, "T001-L1") with { Reason = "" });
        Assert.Single(inbound.AffectedBoxes);
        var issue = await SendAsync(nv, Issue("LAVENDER", inbound.AffectedBoxes) with { Reason = " " });
        Assert.Contains(issue.Body!.Errors, e => e.Code == ErrorCodes.ReasonRequired);
    }

    [Fact]
    public async Task Mixed_pack_sizes_sum_actual_pcs_and_partial_box_takes_one_slot()
    {
        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1", pack: 48));
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA002", 1, "T001-L1", pack: 50));
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA003", 1, "T001-L1", pack: 48, pcs: 12));
        var t = await TotalsAsync();
        Assert.Equal(48 + 50 + 12, t.PcsOnShelf);
        Assert.Equal(3, t.Slots);

        // Sửa quy cách mặc định sản phẩm không sửa snapshot của phiếu/box cũ.
        await using (var db = Fx.NewDb())
        {
            await db.Products.Where(p => p.CanonicalCode == "LAVENDER").ExecuteUpdateAsync(s => s.SetProperty(p => p.DefaultPackSize, 30));
            Assert.Equal(new[] { 48, 48, 50 }, (await db.Boxes.Select(b => b.PackSizeSnapshot).ToListAsync()).Order());
            Assert.Equal(new[] { 12, 48, 50 }, (await db.ReceiptLines.Select(l => l.ActualPcs).ToListAsync()).Order());
        }
    }

    [Fact]
    public async Task Same_operation_sent_ten_times_applies_once()
    {
        var nv = await LoginAsync("nv1");
        var req = Inbound("PEACH", "PE001", 2, "T001-L1");
        var first = await CommitOkAsync(nv, req);
        for (var i = 0; i < 10; i++)
        {
            var again = await CommitOkAsync(nv, req);
            Assert.Equal(first.ServerDisplayNumber, again.ServerDisplayNumber);
            Assert.Equal(first.ReceiptId, again.ReceiptId);
        }
        Assert.Equal((2, 96, 2, 2), await TotalsAsync());
    }

    [Fact]
    public async Task Concurrent_duplicates_of_same_operation_apply_once()
    {
        var nv = await LoginAsync("nv1");
        var req = Inbound("PEACH", "PE100", 3, "T001-L1");
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendAsync(nv, req)));
        Assert.All(results, r => Assert.Equal(200, r.Status));
        Assert.Single(results.Select(r => r.Body!.ReceiptId).Distinct());
        Assert.Equal((3, 144, 3, 2), await TotalsAsync());
    }

    [Fact]
    public async Task Same_operation_with_different_payload_is_rejected_with_mismatch()
    {
        var nv = await LoginAsync("nv1");
        var req = Inbound("PEACH", "PE010", 1, "T001-L1");
        await CommitOkAsync(nv, req);
        var changed = req with { Reason = "Đã sửa nội dung" };
        var (status, _, problem) = await SendAsync(nv, changed);
        Assert.Equal(409, status);
        Assert.Equal(ErrorCodes.IdempotencyPayloadMismatch, problem!.Code);
        Assert.Equal((1, 48, 1, 2), await TotalsAsync());
    }

    [Fact]
    public async Task One_bad_line_rejects_whole_receipt_without_partial_commit_and_result_is_durable()
    {
        var nv = await LoginAsync("nv1");
        var req = Inbound("LAVENDER", "LA200", 3, "T001-L1");
        req.Lines[1] = req.Lines[1] with { BoxCode = "PE201" }; // sai tiền tố sản phẩm
        var (status, body, _) = await SendAsync(nv, req);
        Assert.Equal(200, status);
        Assert.Equal(OperationResults.Rejected, body!.Result);
        var err = Assert.Single(body.Errors);
        Assert.Equal(ErrorCodes.BoxPrefixMismatch, err.Code);
        Assert.Equal(req.Lines[1].LineId, err.LineId);
        var t = await TotalsAsync();
        Assert.Equal(0, t.Movements);
        Assert.Equal(0, t.Slots);
        await using var db = Fx.NewDb();
        Assert.Equal(0, await db.Boxes.CountAsync());
        Assert.Equal(ReceiptStatuses.Rejected, (await db.Receipts.SingleAsync()).Status);

        var check = await nv.GetFromJsonAsync<ReceiptOperationResponse>($"/api/v1/receipt-operations/{req.OperationId}", JsonOpts);
        Assert.Equal(OperationResults.Rejected, check!.Result);
    }

    [Fact]
    public async Task Duplicate_code_in_database_blocks_and_names_the_code()
    {
        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA041", 1, "T001-L1"));
        var (_, body, _) = await SendAsync(nv, Inbound("LAVENDER", "LA040", 4, "T001-L1"));
        Assert.Equal(OperationResults.Rejected, body!.Result);
        var e = Assert.Single(body.Errors);
        Assert.Equal(ErrorCodes.BoxCodeExists, e.Code);
        Assert.Equal("LA041", e.Params!["code"]);
        Assert.Equal(1, (await TotalsAsync()).Slots);
    }

    [Fact]
    public async Task Capacity_is_checked_in_box_slots()
    {
        var nv = await LoginAsync("nv1");
        var (_, body, _) = await SendAsync(nv, Inbound("LAVENDER", "LA300", 2, "T001-L2"));
        Assert.Equal(ErrorCodes.LocationFull, Assert.Single(body!.Errors).Code);
    }

    [Fact]
    public async Task Two_devices_racing_for_the_last_slot_never_exceed_capacity()
    {
        var a = await LoginAsync("nv1", "device-a");
        var b = await LoginAsync("nv2", "device-b");
        var results = await Task.WhenAll(SendAsync(a, Inbound("LAVENDER", "LA500", 1, "T001-L2")), SendAsync(b, Inbound("OCEAN", "OC500", 1, "T001-L2")));
        Assert.Equal(1, results.Count(r => r.Body!.Result == OperationResults.Committed));
        var rejected = results.Single(r => r.Body!.Result == OperationResults.Rejected);
        Assert.Equal(ErrorCodes.LocationFull, rejected.Body!.Errors[0].Code);
        await using var db = Fx.NewDb();
        Assert.Equal(1, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L2"]).Select(o => o.OccupiedSlots).SingleAsync());
    }

    [Fact]
    public async Task Two_devices_issuing_the_same_box_only_one_succeeds_and_stock_never_negative()
    {
        var a = await LoginAsync("nv1", "device-a");
        var b = await LoginAsync("nv2", "device-b");
        var inbound = await CommitOkAsync(a, Inbound("LAVENDER", "LA021", 1, "T001-L1"));
        var results = await Task.WhenAll(SendAsync(a, Issue("LAVENDER", inbound.AffectedBoxes)), SendAsync(b, Issue("LAVENDER", inbound.AffectedBoxes)));
        Assert.Equal(1, results.Count(r => r.Body!.Result == OperationResults.Committed));
        Assert.Equal(1, results.Count(r => r.Body!.Result == OperationResults.Rejected));
        var t = await TotalsAsync();
        Assert.Equal(0, t.PcsOnShelf);
        Assert.Equal(0, t.Slots);
        await using var db = Fx.NewDb();
        Assert.Equal(48, await db.IssueLineBalances.SumAsync(i => i.IssuedPcs));
    }

    [Fact]
    public async Task Box_not_existing_cannot_be_issued_and_new_box_without_cache_can_be_received()
    {
        var nv = await LoginAsync("nv1");
        var fake = new AffectedBox(Guid.NewGuid(), "LA777", W.Loc["T001-L1"], 48, BoxStates.OnShelf, 1, null);
        var (_, body, _) = await SendAsync(nv, Issue("LAVENDER", [fake]));
        Assert.Equal(ErrorCodes.BoxNotFound, body!.Errors[0].Code);
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA777", 1, "T001-L1"));
    }

    [Fact]
    public async Task Stale_version_is_rejected_as_source_changed()
    {
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA060", 1, "T001-L1"));
        await CommitOkAsync(nv, Transfer("LAVENDER", inbound.AffectedBoxes, "T001-L3"));
        var stale = inbound.AffectedBoxes.Select(b => b with { LocationId = W.Loc["T001-L3"] }).ToList();
        var (_, body, _) = await SendAsync(nv, Issue("LAVENDER", stale));
        Assert.Equal(ErrorCodes.SourceChanged, body!.Errors[0].Code);
    }

    [Fact]
    public async Task Transfer_keeps_total_and_rolls_back_both_sides_on_error()
    {
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("OCEAN", "OC001", 2, "T001-L1"));
        var before = await TotalsAsync();
        await CommitOkAsync(nv, Transfer("OCEAN", inbound.AffectedBoxes, "T002-L1"));
        var after = await TotalsAsync();
        Assert.Equal(before.PcsOnShelf, after.PcsOnShelf);
        Assert.Equal(before.Slots, after.Slots);

        await using (var db = Fx.NewDb())
        {
            Assert.Equal(2, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T002-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
            Assert.Equal(0, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
        }
        // Đích chỉ 1 chỗ cho 2 box → toàn phiếu bị từ chối, nguồn và đích giữ nguyên.
        var moved = inbound.AffectedBoxes.Select(b => b with { LocationId = W.Loc["T002-L1"], Version = 2 }).ToList();
        var (_, body, _) = await SendAsync(nv, Transfer("OCEAN", moved, "T001-L2"));
        Assert.Equal(OperationResults.Rejected, body!.Result);
        await using (var db = Fx.NewDb())
        {
            Assert.Equal(2, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T002-L1"]).Select(o => o.OccupiedSlots).SingleAsync());
            Assert.Equal(0, await db.LocationOccupancies.Where(o => o.LocationId == W.Loc["T001-L2"]).Select(o => o.OccupiedSlots).SingleAsync());
        }
    }

    [Fact]
    public async Task Return_24_of_48_then_24_more_then_exceeding_is_rejected()
    {
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA021", 1, "T001-L1"));
        var box = inbound.AffectedBoxes[0];
        await CommitOkAsync(nv, Issue("LAVENDER", inbound.AffectedBoxes));
        var issueLine = await IssueLineIdAsync(box.BoxId);

        await CommitOkAsync(nv, Return("LAVENDER", issueLine, box.BoxId, 24, ReturnModes.Loose, ContainerKinds.Original, "T001-L3"));
        // Thùng gốc đã ở trên kệ: lần hoàn sau phải gộp vào đúng thùng/vị trí đó (không tạo một box ở hai vị trí).
        var (_, dup, _) = await SendAsync(nv, Return("LAVENDER", issueLine, box.BoxId, 10, ReturnModes.Loose, ContainerKinds.Original, "T001-L1"));
        Assert.Equal(ErrorCodes.ContainerOnShelf, dup!.Errors[0].Code);
        await CommitOkAsync(nv, Return("LAVENDER", issueLine, box.BoxId, 24, ReturnModes.Loose, ContainerKinds.Existing, "T001-L3", box.BoxId));
        var (_, over, _) = await SendAsync(nv, Return("LAVENDER", issueLine, box.BoxId, 1, ReturnModes.Loose, ContainerKinds.New, "T001-L1", null, "LA900"));
        Assert.Equal(ErrorCodes.ReturnExceedsIssued, over!.Errors[0].Code);

        await using var db = Fx.NewDb();
        var state = await db.BoxStates.SingleAsync(s => s.BoxId == box.BoxId);
        Assert.Equal(48, state.OnShelfPcs);
        Assert.Equal(W.Loc["T001-L3"], state.CurrentLocationId);
        Assert.Equal(2, await db.ReturnAllocations.CountAsync(a => a.IssueLineId == issueLine));
    }

    [Fact]
    public async Task Concurrent_returns_cannot_exceed_issued_quantity()
    {
        var a = await LoginAsync("nv1", "device-a");
        var b = await LoginAsync("nv2", "device-b");
        var inbound = await CommitOkAsync(a, Inbound("LAVENDER", "LA030", 1, "T001-L1"));
        var box = inbound.AffectedBoxes[0];
        await CommitOkAsync(a, Issue("LAVENDER", inbound.AffectedBoxes));
        var issueLine = await IssueLineIdAsync(box.BoxId);
        var results = await Task.WhenAll(
            SendAsync(a, Return("LAVENDER", issueLine, box.BoxId, 30, ReturnModes.Loose, ContainerKinds.New, "T001-L1", null, "LA901")),
            SendAsync(b, Return("LAVENDER", issueLine, box.BoxId, 30, ReturnModes.Loose, ContainerKinds.New, "T001-L1", null, "LA902")));
        Assert.Equal(1, results.Count(r => r.Body!.Result == OperationResults.Committed));
        await using var db = Fx.NewDb();
        Assert.Equal(30, await db.IssueLineBalances.Where(i => i.IssueLineId == issueLine).Select(i => i.ReturnedPcs).SingleAsync());
    }

    [Fact]
    public async Task New_return_container_has_lineage_and_cross_batch_merge_is_blocked()
    {
        var nv = await LoginAsync("nv1");
        var first = await CommitOkAsync(nv, Inbound("LAVENDER", "LA040", 1, "T001-L1"));
        var other = await CommitOkAsync(nv, Inbound("LAVENDER", "LA041", 1, "T001-L1", pcs: 10)); // khác lô
        await CommitOkAsync(nv, Issue("LAVENDER", first.AffectedBoxes));
        var issueLine = await IssueLineIdAsync(first.AffectedBoxes[0].BoxId);

        var (_, merge, _) = await SendAsync(nv, Return("LAVENDER", issueLine, first.AffectedBoxes[0].BoxId, 5, ReturnModes.Loose, ContainerKinds.Existing,
            "T001-L1", other.AffectedBoxes[0].BoxId));
        Assert.Equal(ErrorCodes.ContainerMismatch, merge!.Errors[0].Code);

        var ok = await CommitOkAsync(nv, Return("LAVENDER", issueLine, first.AffectedBoxes[0].BoxId, 12, ReturnModes.Loose, ContainerKinds.New, "T001-L3",
            null, "LA950"));
        await using var db = Fx.NewDb();
        var created = await db.Boxes.SingleAsync(b => b.BoxCode == "LA950");
        Assert.Equal(first.AffectedBoxes[0].BoxId, created.SourceBoxId);
        Assert.Equal(ok.ReceiptId, created.OriginReceiptId);
        var line = await db.ReceiptLines.SingleAsync(l => l.ReceiptId == ok.ReceiptId);
        Assert.Equal(issueLine, line.OriginalIssueLineId);
    }

    [Fact]
    public async Task Return_requires_issue_line_and_eligibility_confirmation()
    {
        var nv = await LoginAsync("nv1");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA070", 1, "T001-L1"));
        var req = Return("LAVENDER", Guid.Empty, inbound.AffectedBoxes[0].BoxId, 10, ReturnModes.Loose, ContainerKinds.Original, "T001-L1");
        req.Lines[0] = req.Lines[0] with { OriginalIssueLineId = null };
        var (_, body, _) = await SendAsync(nv, req with { EligibilityConfirmed = false });
        Assert.Contains(body!.Errors, e => e.Code == ErrorCodes.OriginalIssueRequired);
        Assert.Contains(body.Errors, e => e.Code == ErrorCodes.QualityConfirmationRequired);
    }

    [Fact]
    public async Task Child_waits_for_parent_and_parent_rejection_blocks_child()
    {
        var nv = await LoginAsync("nv1");
        var parent = Inbound("MELON", "ME001", 1, "T001-L1");
        var boxId = parent.Lines[0].BoxId!.Value;
        var projected = new AffectedBox(boxId, "ME001", W.Loc["T001-L1"], 48, BoxStates.OnShelf, 1, parent.OperationId);
        var child = Transfer("MELON", [projected], "T001-L3", [parent.OperationId], parent.OperationId);

        var (status, _, problem) = await SendAsync(nv, child);
        Assert.Equal(409, status);
        Assert.Equal(ErrorCodes.DependencyNotCommitted, problem!.Code);
        await using (var db = Fx.NewDb()) Assert.False(await db.SyncOperations.AnyAsync(o => o.OperationId == child.OperationId));

        await CommitOkAsync(nv, parent);
        await CommitOkAsync(nv, child);

        var badParent = Inbound("MELON", "LA999", 1, "T001-L1"); // sai tiền tố → bị từ chối
        Assert.Equal(OperationResults.Rejected, (await SendAsync(nv, badParent)).Body!.Result);
        var orphan = Transfer("MELON", [projected with { BoxId = badParent.Lines[0].BoxId!.Value }], "T001-L3", [badParent.OperationId]);
        var (s2, _, p2) = await SendAsync(nv, orphan);
        Assert.Equal(409, s2);
        Assert.Equal(ErrorCodes.DependencyRejected, p2!.Code);
        await using (var db = Fx.NewDb()) Assert.Equal(1, await db.Boxes.CountAsync());
    }

    [Fact]
    public async Task Cancel_guarantees_operation_never_commits_and_committed_cannot_be_cancelled()
    {
        var nv = await LoginAsync("nv1");
        var req = Inbound("VANI", "VA001", 1, "T001-L1");
        var cancel = await nv.PostAsJsonAsync($"/api/v1/receipt-operations/{req.OperationId}/cancel", new { warehouseId = W.Wid }, JsonOpts);
        var cancelled = (await cancel.Content.ReadFromJsonAsync<ReceiptOperationResponse>(JsonOpts))!;
        Assert.Equal(ErrorCodes.CancelledByOwner, cancelled.Errors[0].Code);
        var (_, late, _) = await SendAsync(nv, req);
        Assert.Equal(OperationResults.Rejected, late!.Result);
        Assert.Equal(0, (await TotalsAsync()).Movements);

        var req2 = Inbound("VANI", "VA002", 1, "T001-L1");
        await CommitOkAsync(nv, req2);
        var c2 = await nv.PostAsJsonAsync($"/api/v1/receipt-operations/{req2.OperationId}/cancel", new { warehouseId = W.Wid }, JsonOpts);
        Assert.Equal(OperationResults.Committed, (await c2.Content.ReadFromJsonAsync<ReceiptOperationResponse>(JsonOpts))!.Result);
    }

    [Fact]
    public async Task Replacement_only_for_rejected_original_and_only_once()
    {
        var nv = await LoginAsync("nv1");
        var bad = Inbound("LAVENDER", "LA080", 2, "T001-L2"); // vượt sức chứa
        Assert.Equal(OperationResults.Rejected, (await SendAsync(nv, bad)).Body!.Result);
        var fix = Inbound("LAVENDER", "LA080", 2, "T001-L1") with { ReplacesOperationId = bad.OperationId };
        await CommitOkAsync(nv, fix);
        var second = Inbound("LAVENDER", "LA090", 1, "T001-L1") with { ReplacesOperationId = bad.OperationId };
        Assert.Equal(ErrorCodes.OriginalAlreadyReplaced, (await SendAsync(nv, second)).Body!.Errors[0].Code);

        var committed = Inbound("LAVENDER", "LA100", 1, "T001-L1");
        await CommitOkAsync(nv, committed);
        var dupe = Inbound("LAVENDER", "LA101", 1, "T001-L1") with { ReplacesOperationId = committed.OperationId };
        Assert.Equal(ErrorCodes.ReplacementNotAllowed, (await SendAsync(nv, dupe)).Body!.Errors[0].Code);

        var unknown = Inbound("LAVENDER", "LA102", 1, "T001-L1") with { ReplacesOperationId = Guid.NewGuid() };
        Assert.Equal(409, (await SendAsync(nv, unknown)).Status);
    }

    [Fact]
    public async Task Stock_movements_are_append_only_in_database()
    {
        var nv = await LoginAsync("nv1");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA010", 1, "T001-L1"));
        await using var db = Fx.NewDb();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("UPDATE stock_movements SET delta_pcs = 999"));
        Assert.Contains("append-only", ex.Message);
    }

    [Fact]
    public async Task Team_leader_cannot_create_receipts_by_default()
    {
        var tl = await LoginAsync("tl");
        var (status, _, problem) = await SendAsync(tl, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        Assert.Equal(403, status);
        Assert.Equal(ErrorCodes.Forbidden, problem!.Code);
    }
}
