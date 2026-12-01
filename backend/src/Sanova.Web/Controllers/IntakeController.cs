using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>
/// W12 — Tiếp nhận thiết bị: operation máy chủ đã nhận và kết quả nghiệp vụ, tra cứu theo mã operation,
/// người dùng và phiên đăng nhập của kho. Không suy ra "điện thoại đang online".
/// </summary>
[Route("intake")]
public sealed class IntakeController : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? from, string? to, string? result, string? userId, string? operationId, string? cursor)
    {
        var w = Wh;
        var t = Fmt.DayOr(to, Today);
        var f0 = Fmt.DayOr(from, Fmt.AddDays(t, -6));
        var opInput = Clean(operationId);
        string? opError = null;
        Guid? op = null;
        if (opInput is not null)
        {
            if (Guid.TryParseExact(opInput, "D", out var g)) op = g;
            else opError = "Mã operation có dạng 8-4-4-4-12 ký tự (UUID).";
        }
        var filter = new IntakeFilter(f0, t, result is "COMMITTED" or "REJECTED" or "PROCESSING" ? result : null, G(userId), op);
        var devices = await Api.DevicesAsync(w.Id, Ct);
        IntakePage? data = null;
        if (opError is null) data = await Api.IntakeAsync(w.Id, filter, Clean(cursor), SanovaApiClient.PageSize, Ct);
        var pager = new PagerModel(
            data?.NextCursor is null || op is not null ? null : Links.With(Request, ("cursor", data.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        return View(new IntakeViewModel(data, pager, filter, opInput, opError, devices));
    }
}
