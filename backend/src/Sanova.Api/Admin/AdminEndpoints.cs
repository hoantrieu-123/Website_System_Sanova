using Sanova.Api.Common;
using Sanova.Api.Identity;
using Sanova.Api.Security;
using Sanova.Core;

namespace Sanova.Api.Admin;

/// <summary>
/// API cho web quản trị. Quyền kiểm tra ở máy chủ cho từng request (không dựa vào việc ẩn nút ở frontend):
/// /admin/* chỉ quản trị hệ thống; /warehouses/{wid}/insights/* cho TEAM_LEADER của kho đó hoặc quản trị hệ thống.
/// Web không có endpoint tạo phiếu: phiếu kho vẫn chỉ tạo từ Android (tài khoản EMPLOYEE).
/// </summary>
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        // ---- Quản trị hệ thống
        var admin = api.MapGroup("/admin").WithTags("Admin");
        admin.MapGet("/products", async (CurrentUser cu, AdminService s, CancellationToken ct) =>
        {
            await cu.RequireAdminAsync(ct);
            return Results.Ok(await s.ListProductsAsync(ct));
        });
        admin.MapPost("/products", async (CreateProductRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.CreateProductAsync(await cu.RequireAdminAsync(ct), req, ct)))
            .WithSummary("Thêm sản phẩm; mã, tiền tố box và mã ngắn không đổi sau khi tạo.");
        admin.MapPut("/products/{id:guid}", async (Guid id, UpdateProductRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateProductAsync(await cu.RequireAdminAsync(ct), id, req, ct)))
            .WithSummary("Sửa tên/quy cách/thứ tự/trạng thái (kiểm tra version). Quy cách mới không đổi box hoặc phiếu cũ.");

        admin.MapGet("/products/{id:guid}/usage", async (Guid id, CurrentUser cu, DeletionService d, CancellationToken ct) =>
            {
                await cu.RequireAdminAsync(ct);
                return Results.Ok(await d.ProductUsageAsync(id, ct));
            });
        admin.MapDelete("/products/{id:guid}", async (Guid id, HttpContext http, CurrentUser cu, DeletionService d, StepUpService stepUp,
                CancellationToken ct) =>
            {
                var actor = await cu.RequireAdminAsync(ct);
                var usage = await d.ProductUsageAsync(id, ct);
                if (!usage.Deletable) throw ApiException.Conflict(ErrorCodes.InUse, usage.Reason!);
                await stepUp.VerifyAsync(actor, StepUpActions.ProductDelete, id, http.StepUpProof(), ct);
                await d.DeleteProductAsync(actor, id, ct);
                return Results.NoContent();
            }).WithSummary("Xóa sản phẩm chưa từng có box/phiếu (cần mã xác nhận email).");

        admin.MapGet("/warehouses", async (CurrentUser cu, DeletionService d, CancellationToken ct) =>
            {
                await cu.RequireAdminAsync(ct);
                return Results.Ok(await d.WarehousesAsync(ct));
            });
        admin.MapDelete("/warehouses/{id:guid}", async (Guid id, HttpContext http, CurrentUser cu, DeletionService d, StepUpService stepUp,
                CancellationToken ct) =>
            {
                var actor = await cu.RequireAdminAsync(ct);
                var usage = await d.WarehouseUsageAsync(id, ct);
                if (!usage.Deletable) throw ApiException.Conflict(ErrorCodes.InUse, usage.Reason!);
                await stepUp.VerifyAsync(actor, StepUpActions.WarehouseDelete, id, http.StepUpProof(), ct);
                await d.DeleteWarehouseAsync(actor, id, ct);
                return Results.NoContent();
            }).WithSummary("Xóa kho chưa có box/phiếu cùng kệ, tầng, bộ phận, quyền theo kho (cần mã xác nhận email).");
        admin.MapPost("/warehouses/{id:guid}/purge", async (Guid id, PurgeRequest req, HttpContext http, CurrentUser cu, DeletionService d,
                StepUpService stepUp, CancellationToken ct) =>
            {
                var actor = await cu.RequireAdminAsync(ct);
                await d.EnsurePurgeConfirmationAsync(id, req.ConfirmCode, ct);
                await stepUp.VerifyAsync(actor, StepUpActions.WarehousePurge, id, http.StepUpProof(), ct);
                return Results.Ok(await d.PurgeWarehouseAsync(actor, id, ct));
            }).WithSummary("Dọn sạch phiếu, box, lịch sử của một kho; giữ danh mục và tài khoản (gõ lại mã kho + mã xác nhận email).");

        admin.MapGet("/users", async (CurrentUser cu, AdminService s, CancellationToken ct) =>
        {
            await cu.RequireAdminAsync(ct);
            return Results.Ok(await s.ListUsersAsync(ct));
        });
        admin.MapPost("/users", async (CreateUserRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.CreateUserAsync(await cu.RequireAdminAsync(ct), req, ct)));
        admin.MapPut("/users/{id:guid}", async (Guid id, UpdateUserRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateUserAsync(await cu.RequireAdminAsync(ct), id, req, ct)));
        // Khóa/mở khóa, đặt mật khẩu, xóa: cần mã xác nhận email (header X-Step-Up). Kiểm tra điều kiện trước để không đốt mã vì lỗi biết trước.
        admin.MapPost("/users/{id:guid}/lock", async (Guid id, SetLockRequest req, HttpContext http, CurrentUser cu, AdminService s,
                StepUpService stepUp, CancellationToken ct) =>
            {
                var actor = await cu.RequireAdminAsync(ct);
                await s.EnsureUserActionAsync(actor, id, req.Version, ct);
                await stepUp.VerifyAsync(actor, StepUpActions.UserLock, id, http.StepUpProof(), ct);
                return Results.Ok(await s.SetLockAsync(actor, id, req, ct));
            })
            .WithSummary("Tạm khóa (thu hồi mọi phiên) hoặc mở khóa tài khoản.");
        admin.MapPost("/users/{id:guid}/password", async (Guid id, ResetPasswordRequest req, HttpContext http, CurrentUser cu, AdminService s,
                StepUpService stepUp, CancellationToken ct) =>
            {
                var actor = await cu.RequireAdminAsync(ct);
                AdminService.EnsureAcceptablePassword(req.Password);
                await s.EnsureUserActionAsync(actor, id, req.Version, ct);
                await stepUp.VerifyAsync(actor, StepUpActions.UserPassword, id, http.StepUpProof(), ct);
                return Results.Ok(await s.ResetPasswordAsync(actor, id, req, ct));
            })
            .WithSummary("Đặt mật khẩu tạm; thu hồi mọi phiên của tài khoản.");

        admin.MapGet("/audit", async (DateOnly? from, DateOnly? to, string? entityType, string? action, string? result, Guid? warehouseId, string? q,
            string? cursor, int? limit, CurrentUser cu, AdminService s, CancellationToken ct) =>
        {
            await cu.RequireAdminAsync(ct);
            return Results.Ok(await s.ListAuditAsync(new AuditFilter(from, to, entityType, action, result, warehouseId, q, cursor, limit), ct));
        });

        // ---- Số liệu theo kho (TEAM_LEADER hoặc quản trị)
        var ins = api.MapGroup("/warehouses/{wid:guid}/insights").WithTags("Insights");
        ins.MapGet("/overview", async (Guid wid, int? days, CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.OverviewAsync(wid, days ?? 7, ct));
        });
        ins.MapGet("/stock", async (Guid wid, string? groupBy, Guid? productId, Guid? shelfId, Guid? locationId, Guid? batchId, string? q,
            CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.StockAsync(wid, groupBy, productId, shelfId, locationId, batchId, q, ct));
        });
        ins.MapGet("/shelves", async (Guid wid, CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.ShelvesAsync(wid, ct));
        });
        ins.MapGet("/movements", async (Guid wid, DateOnly from, DateOnly to, Guid? productId, CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.MovementsAsync(wid, from, to, productId, ct));
        });
        ins.MapGet("/intake", async (Guid wid, DateOnly? from, DateOnly? to, string? result, Guid? userId, Guid? operationId, string? cursor, int? limit,
            CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.IntakeAsync(wid, new IntakeFilter(from, to, result, userId, operationId, cursor, limit), ct));
        });
        ins.MapGet("/devices", async (Guid wid, CurrentUser cu, InsightService s, CancellationToken ct) =>
        {
            await cu.RequireManagerAsync(wid, ct);
            return Results.Ok(await s.DevicesAsync(wid, ct));
        });
    }
}
