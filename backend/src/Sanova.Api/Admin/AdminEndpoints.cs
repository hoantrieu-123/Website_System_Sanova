using Sanova.Api.Identity;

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

        admin.MapGet("/users", async (CurrentUser cu, AdminService s, CancellationToken ct) =>
        {
            await cu.RequireAdminAsync(ct);
            return Results.Ok(await s.ListUsersAsync(ct));
        });
        admin.MapPost("/users", async (CreateUserRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.CreateUserAsync(await cu.RequireAdminAsync(ct), req, ct)));
        admin.MapPut("/users/{id:guid}", async (Guid id, UpdateUserRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateUserAsync(await cu.RequireAdminAsync(ct), id, req, ct)));
        admin.MapPost("/users/{id:guid}/lock", async (Guid id, SetLockRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.SetLockAsync(await cu.RequireAdminAsync(ct), id, req, ct)))
            .WithSummary("Tạm khóa (thu hồi mọi phiên) hoặc mở khóa tài khoản.");
        admin.MapPost("/users/{id:guid}/password", async (Guid id, ResetPasswordRequest req, CurrentUser cu, AdminService s, CancellationToken ct) =>
            Results.Ok(await s.ResetPasswordAsync(await cu.RequireAdminAsync(ct), id, req, ct)))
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
