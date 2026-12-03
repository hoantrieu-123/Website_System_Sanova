using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W06, W07 — Kho và kệ, chi tiết kệ, tầng, nhãn QR. Kệ còn hàng không ngưng được; kệ đã có phiếu không xóa được;
/// sức chứa không giảm dưới mức đang dùng. Máy chủ kiểm tra lại mọi điều kiện; Android nhận thay đổi ở lần đồng bộ kế tiếp.
/// </summary>
[Route("shelves")]
public sealed partial class ShelvesController : AppController
{
    [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{0,31}$")] private static partial Regex ShelfCodeRx();
    [GeneratedRegex("^[A-Z0-9]{1,16}$")] private static partial Regex TierCodeRx();

    // ------------------------------------------------------------------ danh sách
    private async Task<ShelvesViewModel> LoadListAsync(string? filter) => new()
    {
        Shelves = await Api.ShelvesAsync(Wh.Id, Ct),
        Warehouses = Web.Warehouses,
        Filter = filter is "inactive" or "all" ? filter : "active",
    };

    [HttpGet("")]
    public async Task<IActionResult> Index(string? filter) => View(await LoadListAsync(filter));

    [HttpGet("new")]
    public async Task<IActionResult> Create(string? filter)
    {
        var vm = await LoadListAsync(filter);
        vm.AddForm = new ShelfForm();
        return View("Index", vm);
    }

    [HttpPost("new")]
    public async Task<IActionResult> Create(ShelfForm form, string? filter)
    {
        form.Code = (form.Code ?? "").Trim().ToUpperInvariant();
        form.Name = (form.Name ?? "").Trim();
        var vm = await LoadListAsync(filter);
        vm.AddForm = form;
        if (!ShelfCodeRx().IsMatch(form.Code)) vm.Errors["code"] = "Chữ in hoa, số, dấu gạch; tối đa 32 ký tự (ví dụ T034).";
        if (form.Name.Length == 0) vm.Errors["name"] = "Nhập tên kệ.";
        if (vm.Errors.Count > 0) return View("Index", vm);
        try
        {
            var created = await Api.CreateShelfAsync(Wh.Id, new CreateShelfRequest(form.Code, form.Name), Ct);
            Toast($"Đã thêm kệ {created.Code}. Thêm tầng cho kệ để app Android chọn được vị trí.");
            return Redirect($"/shelves/{created.Id}");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ chi tiết kệ
    private async Task<ShelfDetailViewModel?> LoadDetailAsync(Guid id)
    {
        var shelf = (await Api.ShelvesAsync(Wh.Id, Ct)).FirstOrDefault(s => s.Id == id);
        if (shelf is null) return null;
        return new ShelfDetailViewModel { Shelf = shelf, Products = await Api.ProductsAsync(Ct) };
    }

    private IActionResult ShelfNotFound() => View("NotInWarehouse");

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id) =>
        await LoadDetailAsync(id) is { } vm ? View("Detail", vm) : ShelfNotFound();

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        vm.EditForm = new ShelfForm { Code = vm.Shelf.Code, Name = vm.Shelf.Name, Active = vm.Shelf.Active, Version = vm.Shelf.Version };
        return View("Detail", vm);
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, ShelfForm form)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        form.Code = vm.Shelf.Code;
        form.Name = (form.Name ?? "").Trim();
        vm.EditForm = form;
        if (form.Name.Length == 0) vm.Errors["name"] = "Nhập tên kệ.";
        if (vm.Errors.Count > 0) return View("Detail", vm);
        try
        {
            await Api.UpdateShelfAsync(id, new UpdateShelfRequest(form.Name, form.Active, form.Version), Ct);
            Toast($"Đã lưu kệ {vm.Shelf.Code}.");
            return Redirect($"/shelves/{id}");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            return View("Detail", vm);
        }
    }

    // Xóa kệ: cần mã xác nhận email (gửi mã → nhập mã → xóa).
    private StepUpViewModel DeleteStepUp(Guid id, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/shelves/{id}/delete/code", "Xóa kệ", $"/shelves/{id}", challenge, to, exp, error);

    [HttpGet("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? challenge, string? to, string? exp)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        vm.ConfirmDelete = true;
        vm.StepUp = DeleteStepUp(id, challenge, to, exp);
        return View("Detail", vm);
    }

    [HttpPost("{id:guid}/delete/code")]
    public Task<IActionResult> DeleteCode(Guid id) => RequestStepUpAsync(StepUpActions.ShelfDelete, id, $"/shelves/{id}/delete");

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, int version, string? challenge, string? to, string? exp, string? code)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        try
        {
            await Api.DeleteShelfAsync(id, version, StepUpProof(challenge, code), Ct);
            Toast($"Đã xóa kệ {vm.Shelf.Code}.");
            return Redirect("/shelves");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.ConfirmDelete = true;
            if (IsStepUpError(e, out var keep))
            {
                vm.StepUp = keep ? DeleteStepUp(id, challenge, to, exp, e.Message) : DeleteStepUp(id, null, null, null, e.Message);
            }
            else
            {
                vm.FormError = e.SaveMessage;
                vm.StepUp = DeleteStepUp(id, null, null, null);
            }
            return View("Detail", vm);
        }
    }

    // ------------------------------------------------------------------ tầng
    [HttpGet("{id:guid}/tiers/new")]
    public async Task<IActionResult> CreateTier(Guid id)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        vm.TierForm = new TierForm { TierCode = vm.NextTierCode, TierName = "Tầng " + vm.NextTierCode };
        return View("Detail", vm);
    }

    [HttpPost("{id:guid}/tiers/new")]
    public async Task<IActionResult> CreateTier(Guid id, TierForm form)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        NormalizeTier(form);
        vm.TierForm = form;
        if (!TierCodeRx().IsMatch(form.TierCode)) vm.Errors["tierCode"] = "1–16 chữ in hoa hoặc số.";
        ValidateTier(form, null, vm.Errors, out var capacity);
        if (vm.Errors.Count > 0) return View("Detail", vm);
        try
        {
            await Api.CreateLocationAsync(id, new CreateLocationRequest(form.TierCode, form.TierName, capacity, form.Allowed, null), Ct);
            Toast($"Đã thêm {form.TierName} cho kệ {vm.Shelf.Code}.");
            return Redirect($"/shelves/{id}");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            return View("Detail", vm);
        }
    }

    [HttpGet("{id:guid}/tiers/{tierId:guid}/edit")]
    public async Task<IActionResult> EditTier(Guid id, Guid tierId)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        var t = vm.Shelf.Tiers.FirstOrDefault(x => x.Id == tierId);
        if (t is null) return NotFound();
        vm.EditingTier = t;
        vm.TierForm = new TierForm
        {
            TierCode = t.TierCode, TierName = t.TierName, Capacity = t.CapacitySlots.ToString(), Active = t.Active,
            Allowed = [.. t.AllowedProductIds], Version = t.Version,
        };
        return View("Detail", vm);
    }

    [HttpPost("{id:guid}/tiers/{tierId:guid}/edit")]
    public async Task<IActionResult> EditTier(Guid id, Guid tierId, TierForm form)
    {
        if (await LoadDetailAsync(id) is not { } vm) return ShelfNotFound();
        var t = vm.Shelf.Tiers.FirstOrDefault(x => x.Id == tierId);
        if (t is null) return NotFound();
        NormalizeTier(form);
        form.TierCode = t.TierCode;
        vm.EditingTier = t;
        vm.TierForm = form;
        ValidateTier(form, t, vm.Errors, out var capacity);
        if (vm.Errors.Count > 0) return View("Detail", vm);
        try
        {
            await Api.UpdateLocationAsync(tierId, new UpdateLocationRequest(form.TierName, capacity, form.Active, form.Allowed, form.Version), Ct);
            Toast($"Đã lưu {t.Code}.");
            return Redirect($"/shelves/{id}");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            return View("Detail", vm);
        }
    }

    private static void NormalizeTier(TierForm f)
    {
        f.TierCode = (f.TierCode ?? "").Trim().ToUpperInvariant();
        f.TierName = (f.TierName ?? "").Trim();
        f.Capacity = (f.Capacity ?? "").Trim();
        f.Allowed = f.Allowed?.Distinct().ToList() ?? [];
    }

    private static void ValidateTier(TierForm f, ShelfTier? existing, FormErrors e, out int capacity)
    {
        if (f.TierName.Length == 0) e["tierName"] = "Nhập tên tầng.";
        if (!int.TryParse(f.Capacity, out capacity) || capacity is < 0 or > 10000) e["capacitySlots"] = "Số nguyên 0–10.000.";
        else if (existing is not null && capacity < existing.OccupiedSlots) e["capacitySlots"] = $"Không thấp hơn {existing.OccupiedSlots} chỗ đang dùng.";
        if (existing is { Active: true, OccupiedSlots: > 0 } && !f.Active) e["active"] = "Tầng còn hàng; chuyển hết hàng trước khi ngưng.";
    }

    // ------------------------------------------------------------------ nhãn QR
    [SkipLayoutData]
    [HttpGet("{id:guid}/labels")]
    public async Task<IActionResult> Labels(Guid id, string? tier)
    {
        var shelf = (await Api.ShelvesAsync(Wh.Id, Ct)).FirstOrDefault(s => s.Id == id);
        if (shelf is null) return ShelfNotFound();
        var tiers = G(tier) is { } one ? shelf.Tiers.Where(t => t.Id == one) : shelf.Tiers.Where(t => t.Active);
        var labels = new List<LabelItem>();
        foreach (var t in tiers)
        {
            var label = await Api.LabelAsync(t.Id, Ct);
            labels.Add(new LabelItem(label, QrImages.DataUri(label.QrPayload)));
        }
        return View(new LabelsViewModel(shelf, labels));
    }
}
