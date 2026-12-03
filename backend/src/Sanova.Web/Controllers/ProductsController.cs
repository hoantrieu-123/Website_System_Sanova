using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W04, W05 — Danh mục sản phẩm (chỉ quản trị). Mã sản phẩm, tiền tố box, mã ngắn cố định sau khi tạo vì đã in trên QR/box.
/// Sửa quy cách chỉ áp dụng cho box nhập sau đó; ngưng dùng chỉ chặn nhập mới.
/// </summary>
[Authorize(Policy = WebSession.AdminPolicy)]
[Route("products")]
public sealed partial class ProductsController : AppController
{
    [GeneratedRegex("^[A-Z][A-Z0-9_]{1,31}$")] private static partial Regex CodeRx();
    [GeneratedRegex("^[A-Z]{1,4}$")] private static partial Regex PrefixRx();
    [GeneratedRegex("^[A-Z0-9]{1,4}$")] private static partial Regex ShortRx();

    private async Task<ProductsViewModel> LoadAsync(string? status) => new()
    {
        Products = await Api.AdminProductsAsync(Ct),
        Status = status is "active" or "inactive" ? status : "all",
    };

    [HttpGet("")]
    public async Task<IActionResult> Index(string? status) => View(await LoadAsync(status));

    [HttpGet("new")]
    public async Task<IActionResult> Create(string? status)
    {
        var vm = await LoadAsync(status);
        vm.Form = new ProductForm();
        return View("Index", vm);
    }

    [HttpPost("new")]
    public async Task<IActionResult> Create(ProductForm form, string? status)
    {
        Normalize(form);
        var vm = await LoadAsync(status);
        vm.Form = form;
        Validate(form, isNew: true, vm.Errors);
        if (vm.Errors.Count > 0) return View("Index", vm);
        try
        {
            await Api.CreateProductAsync(new CreateProductRequest(form.CanonicalCode, form.Name, form.BoxPrefix, form.ShortCode,
                int.Parse(form.DefaultPackSize), form.SortOrder.Length == 0 ? null : int.Parse(form.SortOrder)), Ct);
            Toast($"Đã thêm {form.CanonicalCode}. Điện thoại nhận danh mục mới ở lần đồng bộ kế tiếp.");
            return Redirect("/products");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            return View("Index", vm);
        }
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, string? status)
    {
        var vm = await LoadAsync(status);
        var p = vm.Products.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        vm.Editing = p;
        vm.Form = new ProductForm
        {
            CanonicalCode = p.CanonicalCode, Name = p.Name, BoxPrefix = p.BoxPrefix, ShortCode = p.ShortCode,
            DefaultPackSize = p.DefaultPackSize.ToString(), SortOrder = p.SortOrder.ToString(), Active = p.Active, Version = p.Version,
        };
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, ProductForm form, string? status)
    {
        Normalize(form);
        var vm = await LoadAsync(status);
        var p = vm.Products.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        // Trường cố định lấy từ máy chủ, không tin giá trị gửi lên.
        form.CanonicalCode = p.CanonicalCode;
        form.BoxPrefix = p.BoxPrefix;
        form.ShortCode = p.ShortCode;
        vm.Editing = p;
        vm.Form = form;
        Validate(form, isNew: false, vm.Errors);
        if (vm.Errors.Count > 0) return View("Index", vm);
        if (p.Active && !form.Active && !form.Confirmed)
        {
            vm.AskDeactivate = true;
            return View("Index", vm);
        }
        try
        {
            await Api.UpdateProductAsync(id, new UpdateProductRequest(form.Name, int.Parse(form.DefaultPackSize), form.Active,
                form.SortOrder.Length == 0 ? p.SortOrder : int.Parse(form.SortOrder), form.Version), Ct);
            Toast($"Đã lưu {p.CanonicalCode}.");
            return Redirect("/products");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            form.Confirmed = false;
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ xóa (chỉ sản phẩm chưa từng có box/phiếu; cần mã xác nhận email)
    private static string StatusQs(string? status) => string.IsNullOrEmpty(status) || status == "all" ? "" : "?status=" + Uri.EscapeDataString(status);

    private StepUpViewModel DeleteStepUp(ProductUsage u, string? status, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/products/{u.Id}/delete/code{StatusQs(status)}", "Xóa sản phẩm", $"/products{StatusQs(status)}", challenge, to, exp, error,
            canConfirm: u.Deletable);

    [HttpGet("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? status, string? challenge, string? to, string? exp)
    {
        var vm = await LoadAsync(status);
        vm.Deleting = await Api.ProductUsageAsync(id, Ct);
        vm.StepUp = DeleteStepUp(vm.Deleting, status, challenge, to, exp);
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/delete/code")]
    public Task<IActionResult> DeleteCode(Guid id, string? status) =>
        RequestStepUpAsync(StepUpActions.ProductDelete, id, $"/products/{id}/delete{StatusQs(status)}");

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? status, string? challenge, string? to, string? exp, string? code)
    {
        var vm = await LoadAsync(status);
        var usage = await Api.ProductUsageAsync(id, Ct);
        try
        {
            await Api.DeleteProductAsync(id, StepUpProof(challenge, code), Ct);
            Toast($"Đã xóa sản phẩm {usage.Code}.");
            return Redirect("/products" + StatusQs(status));
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Deleting = usage;
            if (IsStepUpError(e, out var keep))
            {
                vm.StepUp = keep ? DeleteStepUp(usage, status, challenge, to, exp, e.Message) : DeleteStepUp(usage, status, null, null, null, e.Message);
            }
            else
            {
                vm.FormError = e.SaveMessage;
                vm.StepUp = DeleteStepUp(usage, status, null, null, null);
            }
            return View("Index", vm);
        }
    }

    private static void Normalize(ProductForm f)
    {
        f.CanonicalCode = (f.CanonicalCode ?? "").Trim().ToUpperInvariant();
        f.Name = (f.Name ?? "").Trim();
        f.BoxPrefix = (f.BoxPrefix ?? "").Trim().ToUpperInvariant();
        f.ShortCode = (f.ShortCode ?? "").Trim().ToUpperInvariant();
        f.DefaultPackSize = (f.DefaultPackSize ?? "").Trim();
        f.SortOrder = (f.SortOrder ?? "").Trim();
    }

    private static void Validate(ProductForm f, bool isNew, FormErrors e)
    {
        if (isNew)
        {
            if (!CodeRx().IsMatch(f.CanonicalCode)) e["canonicalCode"] = "2–32 ký tự: chữ in hoa, số, dấu gạch dưới; bắt đầu bằng chữ.";
            if (!PrefixRx().IsMatch(f.BoxPrefix)) e["boxPrefix"] = "1–4 chữ cái (ví dụ PE). Mã box sẽ có dạng PE001.";
            if (!ShortRx().IsMatch(f.ShortCode)) e["shortCode"] = "1–4 chữ hoặc số.";
        }
        if (f.Name.Length is 0 or > 128) e["name"] = "Nhập tên sản phẩm (tối đa 128 ký tự).";
        if (!int.TryParse(f.DefaultPackSize, out var pack) || pack is <= 0 or > 10000) e["defaultPackSize"] = "Quy cách là số nguyên dương (1–10.000).";
        if (f.SortOrder.Length > 0 && (!int.TryParse(f.SortOrder, out var order) || order < 0)) e["sortOrder"] = "Số nguyên không âm.";
    }
}
