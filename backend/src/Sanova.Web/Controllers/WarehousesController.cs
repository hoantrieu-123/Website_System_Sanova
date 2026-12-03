using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// Quản lý kho (chỉ quản trị): số kệ, box, phiếu của từng kho. Xóa kho chưa từng có box/phiếu; dọn sạch dữ liệu kho (phiếu, box,
/// lịch sử) trước khi dùng thật. Cả hai cần mã xác nhận email; dọn dữ liệu còn phải gõ lại mã kho.
/// </summary>
[Authorize(Policy = WebSession.AdminPolicy)]
[Route("warehouses")]
public sealed class WarehousesController : AppController
{
    private async Task<WarehousesViewModel> LoadAsync() => new() { Warehouses = await Api.AdminWarehousesAsync(Ct) };

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await LoadAsync());

    // ------------------------------------------------------------------ xóa kho
    private StepUpViewModel DeleteStepUp(AdminWarehouse w, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/warehouses/{w.Id}/delete/code", "Xóa kho", "/warehouses", challenge, to, exp, error, canConfirm: w.Deletable);

    [HttpGet("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? challenge, string? to, string? exp)
    {
        var vm = await LoadAsync();
        vm.Deleting = vm.Warehouses.FirstOrDefault(w => w.Id == id);
        if (vm.Deleting is null) return NotFound();
        vm.StepUp = DeleteStepUp(vm.Deleting, challenge, to, exp);
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/delete/code")]
    public Task<IActionResult> DeleteCode(Guid id) => RequestStepUpAsync(StepUpActions.WarehouseDelete, id, $"/warehouses/{id}/delete");

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? challenge, string? to, string? exp, string? code)
    {
        var vm = await LoadAsync();
        var w = vm.Warehouses.FirstOrDefault(x => x.Id == id);
        if (w is null) return NotFound();
        try
        {
            await Api.DeleteWarehouseAsync(id, StepUpProof(challenge, code), Ct);
            Toast($"Đã xóa kho {w.Code}.");
            return Redirect("/warehouses");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Deleting = w;
            if (IsStepUpError(e, out var keep))
            {
                vm.StepUp = keep ? DeleteStepUp(w, challenge, to, exp, e.Message) : DeleteStepUp(w, null, null, null, e.Message);
            }
            else
            {
                vm.FormError = e.SaveMessage;
                vm.StepUp = DeleteStepUp(w, null, null, null);
            }
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ dọn sạch dữ liệu kho
    private StepUpViewModel PurgeStepUp(AdminWarehouse w, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/warehouses/{w.Id}/purge/code", "Dọn sạch dữ liệu", "/warehouses", challenge, to, exp, error);

    [HttpGet("{id:guid}/purge")]
    public async Task<IActionResult> Purge(Guid id, string? challenge, string? to, string? exp)
    {
        var vm = await LoadAsync();
        vm.Purging = vm.Warehouses.FirstOrDefault(w => w.Id == id);
        if (vm.Purging is null) return NotFound();
        vm.StepUp = PurgeStepUp(vm.Purging, challenge, to, exp);
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/purge/code")]
    public Task<IActionResult> PurgeCode(Guid id) => RequestStepUpAsync(StepUpActions.WarehousePurge, id, $"/warehouses/{id}/purge");

    [HttpPost("{id:guid}/purge")]
    public async Task<IActionResult> Purge(Guid id, string? confirmCode, string? challenge, string? to, string? exp, string? code)
    {
        var vm = await LoadAsync();
        var w = vm.Warehouses.FirstOrDefault(x => x.Id == id);
        if (w is null) return NotFound();
        try
        {
            var r = await Api.PurgeWarehouseAsync(id, confirmCode ?? "", StepUpProof(challenge, code), Ct);
            Toast($"Đã dọn sạch kho {w.Code}: {r.Receipts} phiếu, {r.Boxes} box. Điện thoại tự tải lại dữ liệu ở lần đồng bộ kế tiếp.");
            return Redirect("/warehouses");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Purging = w;
            vm.ConfirmCode = confirmCode;
            if (IsStepUpError(e, out var keep))
            {
                vm.StepUp = keep ? PurgeStepUp(w, challenge, to, exp, e.Message) : PurgeStepUp(w, null, null, null, e.Message);
            }
            else
            {
                // Gõ sai mã kho: máy chủ kiểm tra trước mã xác nhận nên mã vẫn dùng được.
                vm.FormError = e.SaveMessage;
                vm.StepUp = e.Code == "CONFIRMATION_MISMATCH" ? PurgeStepUp(w, challenge, to, exp) : PurgeStepUp(w, null, null, null);
            }
            return View("Index", vm);
        }
    }
}
