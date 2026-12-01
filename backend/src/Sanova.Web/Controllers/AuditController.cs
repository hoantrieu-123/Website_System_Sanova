using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Infrastructure;
using Sanova.Web.Models;

namespace Sanova.Web.Controllers;

/// <summary>W14 — Nhật ký hệ thống (chỉ quản trị): ai, khi nào, làm gì, trên đối tượng nào. Chi tiết đã làm sạch, không có mật khẩu hay token.</summary>
[Authorize(Policy = WebSession.AdminPolicy)]
[Route("audit")]
public sealed class AuditController : AppController
{
    private AuditFilter Filter(string? from, string? to, string? entityType, string? action, string? result, string? warehouseId, string? q)
    {
        var t = Fmt.DayOr(to, Today);
        var f = Fmt.DayOr(from, Fmt.AddDays(t, -6));
        return new AuditFilter(f, t,
            Fmt.AuditEntities.Any(x => x.Value == entityType) ? entityType : null,
            Fmt.AuditActions.Any(x => x.Value == action) ? action : null,
            result is "OK" or "FAILED" ? result : null,
            G(warehouseId), Clean(q));
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? from, string? to, string? entityType, string? action, string? result, string? warehouseId, string? q, string? cursor)
    {
        var f = Filter(from, to, entityType, action, result, warehouseId, q);
        var page = await Api.AuditAsync(f, Clean(cursor), SanovaApiClient.PageSize, Ct);
        var pager = new PagerModel(
            page.NextCursor is null ? null : Links.With(Request, ("cursor", page.NextCursor)),
            Clean(cursor) is null ? null : Links.With(Request, ("cursor", null)));
        return View(new AuditViewModel(page.Items, pager, f, Web.Warehouses));
    }

    [SkipLayoutData]
    [HttpGet("export")]
    public async Task<IActionResult> Export(string? from, string? to, string? entityType, string? action, string? result, string? warehouseId, string? q)
    {
        var f = Filter(from, to, entityType, action, result, warehouseId, q);
        var (all, truncated) = await SanovaApiClient.FetchAllAsync(c => Api.AuditAsync(f, c, SanovaApiClient.ExportPageSize, Ct));
        var tz = Web.TimeZone;
        return Csv.File($"nhat-ky-{f.From}-{f.To}.csv",
            [$"Nhật ký hệ thống {f.From} – {f.To}{Csv.TruncatedNote(truncated)}"],
            ["Thời điểm", "Người thực hiện", "Hành động", "Đối tượng", "Định danh", "Kho", "Kết quả", "Chi tiết"],
            all.Select(a => (IReadOnlyList<object?>)[Fmt.DateTime(a.At, tz), a.ActorName, Fmt.AuditAction(a.Action), Fmt.AuditEntity(a.EntityType),
                a.EntityLabel ?? a.EntityId, a.WarehouseCode, a.Result, a.DetailJson]));
    }
}
