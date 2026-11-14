using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Reconciliation;
using Sanova.Api.Reports;
using Sanova.Core;

namespace Sanova.Tests;

[Collection("api")]
public sealed class ReportReconShelfTests(ApiFixture fx) : ApiTestBase(fx)
{
    [Fact]
    public async Task Report_closing_equals_opening_plus_inbound_plus_returns_minus_issues()
    {
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        var inbound = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 3, "T001-L1"));
        await CommitOkAsync(nv, Issue("LAVENDER", inbound.AffectedBoxes.Take(1)));
        var issueLine = await IssueLineIdAsync(inbound.AffectedBoxes[0].BoxId);
        await CommitOkAsync(nv, Return("LAVENDER", issueLine, inbound.AffectedBoxes[0].BoxId, 20, ReturnModes.Loose, ContainerKinds.Original, "T001-L3"));
        await CommitOkAsync(nv, Transfer("LAVENDER", inbound.AffectedBoxes.Skip(1).Take(1).Select(b => b with { Version = 1 }), "T002-L1"));

        var report = (await tl.GetFromJsonAsync<ShelfStockReportDto>(
            $"/api/v1/warehouses/{W.Wid}/reports/shelf-stock?from={W.Today:yyyy-MM-dd}&to={W.Today:yyyy-MM-dd}", JsonOpts))!;
        Assert.Equal(Completeness.Complete, report.Completeness);
        var lav = report.Products.Single(p => p.ProductCode == "LAVENDER");
        Assert.Equal(0, lav.OpeningPcs);
        Assert.Equal(144, lav.InboundPcs);
        Assert.Equal(48, lav.IssuedPcs);
        Assert.Equal(20, lav.ReturnPcs);
        Assert.Equal(48, lav.TransferredPcs);
        Assert.Equal(144 + 20 - 48, lav.ClosingPcs);
        Assert.Equal(3, lav.ClosingBoxes);
        await using var db = Fx.NewDb();
        Assert.Equal(lav.ClosingPcs, await db.BoxStates.SumAsync(s => s.OnShelfPcs));
    }

    [Fact]
    public async Task No_movement_in_period_still_shows_closing_from_opening_and_missing_opening_is_not_zero()
    {
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        var req = Inbound("OCEAN", "OC001", 2, "T001-L1") with { BusinessDate = W.Today.AddDays(-3) };
        var fixedLines = req.Lines.Select(l => l with { Batch = l.Batch! with { ReceivedDate = W.Today.AddDays(-4) }, ShelvedDate = W.Today.AddDays(-3) }).ToList();
        await CommitOkAsync(nv, req with { Lines = fixedLines });

        var period = (await tl.GetFromJsonAsync<ShelfStockReportDto>(
            $"/api/v1/warehouses/{W.Wid}/reports/shelf-stock?from={W.Today.AddDays(-1):yyyy-MM-dd}&to={W.Today:yyyy-MM-dd}", JsonOpts))!;
        var ocean = period.Products.Single(p => p.ProductCode == "OCEAN");
        Assert.False(ocean.HasMovements);
        Assert.Equal(96, ocean.OpeningPcs);
        Assert.Equal(96, ocean.ClosingPcs);

        var beforeLedger = (await tl.GetFromJsonAsync<ShelfStockReportDto>(
            $"/api/v1/warehouses/{W.Wid}/reports/shelf-stock?from={W.Today.AddDays(-20):yyyy-MM-dd}&to={W.Today:yyyy-MM-dd}", JsonOpts))!;
        Assert.Equal(Completeness.OpeningUnknown, beforeLedger.Completeness);
        Assert.Null(beforeLedger.Totals.OpeningPcs);
        Assert.Equal(96, beforeLedger.Totals.ClosingPcs);

        var invalid = await tl.GetAsync($"/api/v1/warehouses/{W.Wid}/reports/shelf-stock?from={W.Today:yyyy-MM-dd}&to={W.Today.AddDays(-2):yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Reconciliation_matches_saving_notes_does_not_change_stock_and_detects_new_data()
    {
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 2, "T001-L1"));
        var run = (await (await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/reconciliations",
            new ReconciliationRequest(W.Today, W.Today, null, null, null), JsonOpts)).Content.ReadFromJsonAsync<ReconciliationRunDto>(JsonOpts))!;
        Assert.Equal(0, run.MismatchCount);
        Assert.True(run.MatchedCount >= 3);
        var before = await TotalsAsync();

        var saved = await tl.PostAsJsonAsync($"/api/v1/reconciliations/{run.Id}/save",
            new SaveReconciliationRequest(run.Version, [new ReconciliationNote(run.Items[0].Id, "OTHER", "Đã kiểm tra phiếu nguồn", "RESOLVED")]), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(before, await TotalsAsync());

        var run2 = (await (await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/reconciliations",
            new ReconciliationRequest(W.Today, W.Today, null, null, null), JsonOpts)).Content.ReadFromJsonAsync<ReconciliationRunDto>(JsonOpts))!;
        await CommitOkAsync(nv, Inbound("LAVENDER", "LA010", 1, "T001-L1"));
        var stale = await tl.PostAsJsonAsync($"/api/v1/reconciliations/{run2.Id}/save", new SaveReconciliationRequest(run2.Version, []), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(ErrorCodes.SnapshotChanged, (await stale.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
    }

    [Fact]
    public async Task Reconciliation_detects_projection_drift_and_missing_opening()
    {
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        var r = await CommitOkAsync(nv, Inbound("LAVENDER", "LA001", 1, "T001-L1"));
        await using (var db = Fx.NewDb())
            await db.BoxStates.Where(s => s.BoxId == r.AffectedBoxes[0].BoxId).ExecuteUpdateAsync(s => s.SetProperty(x => x.OnShelfPcs, 40));
        var run = (await (await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/reconciliations",
            new ReconciliationRequest(W.Today.AddDays(-30), W.Today, null, null, null), JsonOpts)).Content.ReadFromJsonAsync<ReconciliationRunDto>(JsonOpts))!;
        var drift = run.Items.Single(i => i.Kind == ReconKinds.BoxBalance);
        Assert.Equal(ReconResults.Mismatch, drift.Result);
        Assert.Equal(-8, drift.DeltaPcs);
        Assert.Contains(run.Items, i => i.Result == ReconResults.InsufficientData);
        Assert.False(run.ScopeComplete);
    }

    [Fact]
    public async Task Shelf_rules_capacity_occupancy_version_and_stable_qr()
    {
        var nv = await LoginAsync("nv1");
        var tl = await LoginAsync("tl");
        var shelf = (await (await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/shelves", new CreateShelfRequest("t010", "Kệ 10"), JsonOpts))
            .Content.ReadFromJsonAsync<ShelfDto>(JsonOpts))!;
        Assert.Equal("T010", shelf.Code);
        var dup = await tl.PostAsJsonAsync($"/api/v1/warehouses/{W.Wid}/shelves", new CreateShelfRequest("T010", "Trùng"), JsonOpts);
        Assert.Equal(ErrorCodes.CodeExists, (await dup.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        var loc = (await (await tl.PostAsJsonAsync($"/api/v1/shelves/{shelf.Id}/locations",
            new CreateLocationRequest("1", "Tầng 1", 2, [W.Products["LAVENDER"]], null), JsonOpts)).Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;
        Assert.Equal("T010-L1", loc.Code);

        var wrongProduct = Inbound("OCEAN", "OC001", 1, "T001-L1");
        wrongProduct.Lines[0] = wrongProduct.Lines[0] with { DestinationLocationId = loc.Id };
        Assert.Equal(ErrorCodes.ProductNotAllowed, (await SendAsync(nv, wrongProduct)).Body!.Errors[0].Code);
        var ok = Inbound("LAVENDER", "LA001", 2, "T001-L1");
        foreach (var i in Enumerable.Range(0, 2)) ok.Lines[i] = ok.Lines[i] with { DestinationLocationId = loc.Id };
        await CommitOkAsync(nv, ok);

        var below = await tl.PutAsJsonAsync($"/api/v1/locations/{loc.Id}", new UpdateLocationRequest("Tầng 1", 1, true, null, loc.Version), JsonOpts);
        Assert.Equal(ErrorCodes.CapacityBelowOccupancy, (await below.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        var deactivate = await tl.PutAsJsonAsync($"/api/v1/locations/{loc.Id}", new UpdateLocationRequest("Tầng 1", 2, false, null, loc.Version), JsonOpts);
        Assert.Equal(ErrorCodes.LocationOccupied, (await deactivate.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);
        var renamed = await tl.PutAsJsonAsync($"/api/v1/locations/{loc.Id}", new UpdateLocationRequest("Tầng một", 30, true, null, loc.Version), JsonOpts);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var stale = await tl.PutAsJsonAsync($"/api/v1/locations/{loc.Id}", new UpdateLocationRequest("Tầng 1", 30, true, null, loc.Version), JsonOpts);
        Assert.Equal(ErrorCodes.VersionConflict, (await stale.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts))!.Code);

        var label = (await tl.GetFromJsonAsync<LocationLabelDto>($"/api/v1/locations/{loc.Id}/label", JsonOpts))!;
        Assert.Equal("T010-L1", label.Code);
        var parsed = Assert.IsType<QrTypedLocation>(QrParser.Parse(label.QrPayload));
        Assert.Equal(loc.Id, parsed.LocationId);
        Assert.DoesNotContain("occupied", label.QrPayload, StringComparison.OrdinalIgnoreCase);
    }
}
