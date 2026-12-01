using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W11 — Đối soát: đối chiếu số dư box, chuyển động theo phiếu và chỗ chứa với sổ kho. Ghi chú không làm đổi tồn;
/// thiếu tồn đầu kỳ thì kết quả là "Chưa đủ dữ liệu", không thay bằng 0.
/// </summary>
[Route("reconciliation")]
public sealed class ReconciliationController : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new ReconListViewModel { Runs = await Api.ReconRunsAsync(Wh.Id, Ct) });

    [HttpGet("new")]
    public async Task<IActionResult> Create()
    {
        var today = Today;
        return View("Index", await WithFormAsync(new ReconCreateForm { From = Fmt.AddDays(today, -6), To = today }, null));
    }

    [HttpPost("new")]
    public async Task<IActionResult> Create(ReconCreateForm form)
    {
        if (!Fmt.IsDay(form.From) || !Fmt.IsDay(form.To)) return View("Index", await WithFormAsync(form, "Chọn ngày bắt đầu và ngày kết thúc."));
        if (string.CompareOrdinal(form.To, form.From) < 0) return View("Index", await WithFormAsync(form, "Ngày kết thúc phải sau ngày bắt đầu."));
        try
        {
            var run = await Api.CreateReconAsync(Wh.Id, new ReconciliationRequest(form.From, form.To, form.LocationId, form.ProductId, null), Ct);
            return Redirect($"/reconciliation/{run.Id}");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            return View("Index", await WithFormAsync(form, e.SaveMessage));
        }
    }

    private async Task<ReconListViewModel> WithFormAsync(ReconCreateForm form, string? error) => new()
    {
        Runs = await Api.ReconRunsAsync(Wh.Id, Ct),
        Form = form,
        Products = await Api.ProductsAsync(Ct),
        Shelves = await Api.ShelvesAsync(Wh.Id, Ct),
        FormError = error,
    };

    private static string? ResultFilter(string? r) => r is "MATCHED" or "MISMATCH" or "INSUFFICIENT_DATA" ? r : null;

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, string? result) =>
        View(new ReconDetailViewModel(await Api.ReconRunAsync(id, Ct), ResultFilter(result), null));

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, ReconSaveForm form, string? result)
    {
        var run = await Api.ReconRunAsync(id, Ct);
        var open = run.Items.Where(i => i.Result != "MATCHED").Select(i => i.Id).ToHashSet();
        var notes = form.Notes
            .Where(n => open.Contains(n.ItemId))
            .Select(n => new ReconciliationNote(n.ItemId, Clean(n.Cause), Clean(n.Note), Clean(n.Resolution)))
            .ToList();
        try
        {
            await Api.SaveReconAsync(id, new SaveReconciliationRequest(form.Version, notes), Ct);
            Toast("Đã lưu ghi chú đối soát. Tồn kho không thay đổi.");
            return Redirect(Query.Build($"/reconciliation/{id}", ("result", ResultFilter(result))));
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            return View(new ReconDetailViewModel(run, ResultFilter(result), e.SaveMessage));
        }
    }

    [SkipLayoutData]
    [HttpGet("{id:guid}/export")]
    public async Task<IActionResult> Export(Guid id)
    {
        var r = await Api.ReconRunAsync(id, Ct);
        var w = Wh;
        return Csv.File($"doi-soat-{r.From}-{r.To}.csv",
            [$"Đối soát kho {w.Code} · {Fmt.Day(r.From)}–{Fmt.Day(r.To)} · mốc #{r.Watermark}"],
            ["Loại", "Box", "Vị trí", "Phiếu", "Số sổ", "Số tính", "Chênh lệch", "Kết quả", "Chi tiết", "Nguyên nhân", "Ghi chú", "Hướng xử lý"],
            r.Items.Select(i => (IReadOnlyList<object?>)[Fmt.ReconKind(i.Kind), i.BoxCode, i.LocationCode, i.ReceiptNumber, i.ReferencePcs, i.ComputedPcs,
                i.DeltaPcs, Fmt.ReconResult(i.Result).Label, i.Detail, i.Cause, i.Note, i.Resolution]));
    }
}
