using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W13 — Tài khoản và quyền (chỉ quản trị). Mật khẩu hiện có không bao giờ hiển thị. Khóa tài khoản và đặt mật khẩu tạm
/// thu hồi mọi phiên đang mở. Không tự khóa, tự đặt lại mật khẩu hay tự bỏ quyền quản trị của chính mình.
/// </summary>
[Authorize(Policy = WebSession.AdminPolicy)]
[Route("users")]
public sealed partial class UsersController : AppController
{
    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,63}$")] private static partial Regex UsernameRx();
    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{0,31}$")] private static partial Regex EmployeeCodeRx();

    private async Task<UsersViewModel> LoadAsync(string? q) => new()
    {
        Users = await Api.AdminUsersAsync(Ct),
        Warehouses = Web.Warehouses,
        Q = Clean(q),
        Me = Web.UserId,
    };

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q) => View(await LoadAsync(q));

    // ------------------------------------------------------------------ cấp / sửa tài khoản
    [HttpGet("new")]
    public async Task<IActionResult> Create(string? q)
    {
        var vm = await LoadAsync(q);
        vm.Form = new UserForm { Roles = vm.Warehouses.Select(w => new RoleInput { WarehouseId = w.Id }).ToList() };
        return View("Index", vm);
    }

    [HttpPost("new")]
    public async Task<IActionResult> Create(UserForm form, string? q)
    {
        Normalize(form);
        var vm = await LoadAsync(q);
        vm.Form = form;
        Validate(form, isNew: true, vm.Errors);
        if (vm.Errors.Count > 0) return View("Index", vm);
        try
        {
            await Api.CreateUserAsync(new CreateUserRequest(form.Username, form.DisplayName, form.EmployeeCode, form.Password, form.IsAdmin, Assignments(form)), Ct);
            Toast($"Đã cấp tài khoản {form.Username}. Gửi mật khẩu tạm cho người dùng qua kênh riêng.");
            return Redirect("/users");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            form.Password = "";
            return View("Index", vm);
        }
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, string? q)
    {
        var vm = await LoadAsync(q);
        var u = vm.Users.FirstOrDefault(x => x.Id == id);
        if (u is null) return NotFound();
        vm.Editing = u;
        vm.Form = new UserForm
        {
            Username = u.Username, DisplayName = u.DisplayName, EmployeeCode = u.EmployeeCode, IsAdmin = u.IsAdmin, Version = u.Version,
            Roles = vm.Warehouses.Select(w => new RoleInput { WarehouseId = w.Id, Role = u.Roles.FirstOrDefault(r => r.WarehouseId == w.Id)?.Role }).ToList(),
        };
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UserForm form, string? q)
    {
        Normalize(form);
        var vm = await LoadAsync(q);
        var u = vm.Users.FirstOrDefault(x => x.Id == id);
        if (u is null) return NotFound();
        form.Username = u.Username;
        if (u.Id == vm.Me) form.IsAdmin = u.IsAdmin; // không tự bỏ quyền quản trị của chính mình
        vm.Editing = u;
        vm.Form = form;
        Validate(form, isNew: false, vm.Errors);
        if (vm.Errors.Count > 0) return View("Index", vm);
        if (u.IsAdmin != form.IsAdmin && !form.Confirmed)
        {
            vm.AskAdminChange = true;
            return View("Index", vm);
        }
        try
        {
            await Api.UpdateUserAsync(id, new UpdateUserRequest(form.DisplayName, form.EmployeeCode, form.IsAdmin, Assignments(form), form.Version), Ct);
            Toast($"Đã lưu {u.Username}.");
            return Redirect("/users");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Errors.AddApi(e);
            vm.FormError = e.SaveMessage;
            form.Confirmed = false;
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ khóa / mở khóa (cần mã xác nhận email)
    private static string Qs(string? q) => Clean(q) is { } s ? "?q=" + Uri.EscapeDataString(s) : "";

    private StepUpViewModel LockStepUp(AdminUser u, string? q, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/users/{u.Id}/lock/code{Qs(q)}", u.Locked ? "Mở khóa" : "Tạm khóa", $"/users{Qs(q)}", challenge, to, exp, error, danger: !u.Locked);

    [HttpGet("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, string? q, string? challenge, string? to, string? exp)
    {
        var vm = await LoadAsync(q);
        vm.Locking = vm.Users.FirstOrDefault(x => x.Id == id && x.Id != vm.Me);
        if (vm.Locking is null) return NotFound();
        vm.StepUp = LockStepUp(vm.Locking, q, challenge, to, exp);
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/lock/code")]
    public Task<IActionResult> LockCode(Guid id, string? q) => RequestStepUpAsync(StepUpActions.UserLock, id, $"/users/{id}/lock{Qs(q)}");

    [HttpPost("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, bool locked, int version, string? q, string? challenge, string? to, string? exp, string? code)
    {
        var vm = await LoadAsync(q);
        var u = vm.Users.FirstOrDefault(x => x.Id == id && x.Id != vm.Me);
        if (u is null) return NotFound();
        try
        {
            await Api.SetLockAsync(id, new SetLockRequest(locked, version), StepUpProof(challenge, code), Ct);
            Toast(locked ? $"Đã khóa {u.Username}; mọi phiên đăng nhập đã bị thu hồi." : $"Đã mở khóa {u.Username}.");
            return Redirect("/users");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            vm.Locking = u;
            if (IsStepUpError(e, out var keep))
            {
                vm.StepUp = keep ? LockStepUp(u, q, challenge, to, exp, e.Message) : LockStepUp(u, q, null, null, null, e.Message);
            }
            else
            {
                vm.FormError = e.SaveMessage;
                vm.StepUp = LockStepUp(u, q, null, null, null);
            }
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ mật khẩu tạm (cần mã xác nhận email)
    private StepUpViewModel PasswordStepUp(AdminUser u, string? q, string? challenge, string? to, string? exp, string? error = null) =>
        StepUpState($"/users/{u.Id}/password/code{Qs(q)}", "Đặt mật khẩu", $"/users{Qs(q)}", challenge, to, exp, error, danger: false);

    [HttpGet("{id:guid}/password")]
    public async Task<IActionResult> Password(Guid id, string? q, string? challenge, string? to, string? exp)
    {
        var vm = await LoadAsync(q);
        vm.Resetting = vm.Users.FirstOrDefault(x => x.Id == id && x.Id != vm.Me);
        if (vm.Resetting is null) return NotFound();
        vm.StepUp = PasswordStepUp(vm.Resetting, q, challenge, to, exp);
        return View("Index", vm);
    }

    [HttpPost("{id:guid}/password/code")]
    public Task<IActionResult> PasswordCode(Guid id, string? q) => RequestStepUpAsync(StepUpActions.UserPassword, id, $"/users/{id}/password{Qs(q)}");

    [HttpPost("{id:guid}/password")]
    public async Task<IActionResult> Password(Guid id, PasswordForm form, string? q, string? challenge, string? to, string? exp, string? code)
    {
        var vm = await LoadAsync(q);
        var u = vm.Users.FirstOrDefault(x => x.Id == id && x.Id != vm.Me);
        if (u is null) return NotFound();
        vm.Resetting = u;
        vm.StepUp = PasswordStepUp(u, q, challenge, to, exp);
        var pw = form.Password ?? "";
        if (pw.Length is < 8 or > 128) vm.FormError = "Mật khẩu tạm 8–128 ký tự.";
        else if (pw != form.Confirm) vm.FormError = "Hai lần nhập không khớp.";
        if (vm.FormError is not null) return View("Index", vm);
        try
        {
            await Api.ResetPasswordAsync(id, new ResetPasswordRequest(pw, form.Version), StepUpProof(challenge, code), Ct);
            Toast($"Đã đặt mật khẩu tạm cho {u.Username}; các phiên cũ đã bị thu hồi.");
            return Redirect("/users");
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            if (IsStepUpError(e, out var keep))
                vm.StepUp = keep ? PasswordStepUp(u, q, challenge, to, exp, e.Message) : PasswordStepUp(u, q, null, null, null, e.Message);
            else
                vm.FormError = e.SaveMessage;
            return View("Index", vm);
        }
    }

    // ------------------------------------------------------------------ kiểm tra
    private static List<RoleAssignment> Assignments(UserForm f) =>
        f.Roles.Where(r => r.Role is Roles.Employee or Roles.TeamLeader).Select(r => new RoleAssignment(r.WarehouseId, r.Role!)).ToList();

    private static void Normalize(UserForm f)
    {
        f.Username = (f.Username ?? "").Trim().ToLowerInvariant();
        f.DisplayName = (f.DisplayName ?? "").Trim();
        f.EmployeeCode = (f.EmployeeCode ?? "").Trim().ToUpperInvariant();
        f.Password ??= "";
        f.Roles ??= [];
    }

    private static void Validate(UserForm f, bool isNew, FormErrors e)
    {
        if (isNew && !UsernameRx().IsMatch(f.Username)) e["username"] = "3–64 ký tự: chữ thường, số, dấu chấm, gạch.";
        if (f.DisplayName.Length is 0 or > 128) e["displayName"] = "Nhập tên hiển thị (tối đa 128 ký tự).";
        if (!EmployeeCodeRx().IsMatch(f.EmployeeCode)) e["employeeCode"] = "Chữ in hoa, số, gạch; tối đa 32 ký tự.";
        if (isNew && f.Password.Length is < 8 or > 128) e["password"] = "Mật khẩu tạm 8–128 ký tự.";
        if (!f.IsAdmin && Assignments(f).Count == 0) e["roles"] = "Chọn vai trò ở ít nhất một kho (hoặc cấp quyền quản trị).";
    }
}
