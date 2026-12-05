using Microsoft.EntityFrameworkCore;
using Sanova.Api.Admin;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Inventory;
using Sanova.Api.Notifications;
using Sanova.Api.Receipts;
using Sanova.Api.Reconciliation;
using Sanova.Api.Reports;
using Sanova.Api.Security;
using Sanova.Core;

namespace Sanova.Api;

public sealed record CancelOperationRequest(Guid WarehouseId);

public static class Endpoints
{
    public static void MapSanovaEndpoints(this WebApplication app)
    {
        app.MapGet("/health/live", () => Results.Ok(new { status = "live" })).AllowAnonymous().WithTags("Health");
        app.MapGet("/health/ready", async (SanovaDbContext db, CancellationToken ct) =>
            await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
            .AllowAnonymous().WithTags("Health");

        app.MapAuth();
        var api = app.MapGroup("/api/v1").RequireAuthorization();

        // ---- Catalog / cache
        api.MapGet("/warehouses/{wid:guid}/changes", async (Guid wid, long? since, CurrentUser cu, ChangeFeedService feed, CancellationToken ct) =>
            Results.Ok(await feed.GetAsync(await cu.GetAsync(ct), wid, since ?? 0, ct)))
            .WithTags("Catalog").WithSummary("Trang thay đổi cache theo cursor (ranh giới commit nhất quán).");
        api.MapGet("/products", async (ChangeFeedService feed, CancellationToken ct) => Results.Ok(await feed.LoadProductsAsync(ct))).WithTags("Catalog");

        // ---- Shelves (TL)
        api.MapPost("/warehouses/{wid:guid}/shelves", async (Guid wid, CreateShelfRequest req, CurrentUser cu, ShelfService s, CancellationToken ct) =>
            Results.Ok(await s.CreateShelfAsync(await cu.GetAsync(ct), wid, req, ct))).WithTags("Shelves");
        api.MapPut("/shelves/{id:guid}", async (Guid id, UpdateShelfRequest req, CurrentUser cu, ShelfService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateShelfAsync(await cu.GetAsync(ct), id, req, ct))).WithTags("Shelves");
        api.MapDelete("/shelves/{id:guid}", async (Guid id, int version, HttpContext http, CurrentUser cu, ShelfService s, StepUpService stepUp,
                CancellationToken ct) =>
            {
                var user = await cu.GetAsync(ct);
                await s.EnsureDeletableAsync(user, id, version, ct);
                await stepUp.VerifyAsync(user, StepUpActions.ShelfDelete, id, http.StepUpProof(), ct);
                await s.DeleteShelfAsync(user, id, version, ct);
                return Results.NoContent();
            })
            .WithTags("Shelves")
            .WithSummary("Xóa kệ chưa từng có lịch sử (kèm các tầng; cần mã xác nhận email); kệ còn hàng hoặc đã có phiếu trả 409.");
        api.MapPost("/shelves/{id:guid}/locations", async (Guid id, CreateLocationRequest req, CurrentUser cu, ShelfService s, CancellationToken ct) =>
            Results.Ok(await s.CreateLocationAsync(await cu.GetAsync(ct), id, req, ct))).WithTags("Shelves");
        api.MapPut("/locations/{id:guid}", async (Guid id, UpdateLocationRequest req, CurrentUser cu, ShelfService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateLocationAsync(await cu.GetAsync(ct), id, req, ct))).WithTags("Shelves");
        api.MapGet("/locations/{id:guid}/label", async (Guid id, CurrentUser cu, ShelfService s, CancellationToken ct) =>
            Results.Ok(await s.LabelAsync(await cu.GetAsync(ct), id, ct))).WithTags("Shelves");

        // ---- Lookup
        api.MapGet("/warehouses/{wid:guid}/boxes", async (Guid wid, string? q, Guid? productId, Guid? locationId, Guid? shelfId, string? state,
                string? cursor, int? limit, CurrentUser cu, LookupService s, CancellationToken ct) =>
            Results.Ok(await s.SearchAsync(await cu.GetAsync(ct), wid, q, productId, locationId, shelfId, state, cursor, limit, ct))).WithTags("Lookup");
        api.MapGet("/boxes/{id:guid}", async (Guid id, CurrentUser cu, LookupService s, CancellationToken ct) =>
            Results.Ok(await s.GetBoxAsync(await cu.GetAsync(ct), id, ct))).WithTags("Lookup");
        api.MapGet("/warehouses/{wid:guid}/returnable-issue-lines", async (Guid wid, string? boxCode, Guid? boxId, CurrentUser cu, LookupService s,
                CancellationToken ct) =>
            Results.Ok(await s.ReturnableAsync(await cu.GetAsync(ct), wid, boxCode, boxId, ct))).WithTags("Returns");

        // ---- Receipt operations (sync)
        api.MapPost("/receipt-operations", async (ReceiptOperationRequest req, CurrentUser cu, ReceiptCommitService s, CancellationToken ct) =>
            {
                var outcome = await s.CommitAsync(await cu.GetAsync(ct), req, ct);
                return outcome.Response is { } r ? Results.Ok(r) : throw outcome.Error!;
            })
            .WithTags("Receipts").WithSummary("Commit operation bất biến; idempotent theo operationId + payload.");
        api.MapGet("/receipt-operations/{id:guid}", async (Guid id, CurrentUser cu, ReceiptCommitService s, CancellationToken ct) =>
            {
                var r = await s.GetResultAsync(await cu.GetAsync(ct), id, ct);
                return r is null
                    ? throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound,
                        "Máy chủ chưa có kết quả cho operation này. Gửi lại đúng nội dung cũ hoặc kiểm tra lại sau.")
                    : Results.Ok(r);
            })
            .WithTags("Receipts");
        api.MapPost("/receipt-operations/{id:guid}/cancel", async (Guid id, CancelOperationRequest req, CurrentUser cu, ReceiptCommitService s,
                CancellationToken ct) => Results.Ok(await s.CancelAsync(await cu.GetAsync(ct), id, req.WarehouseId, ct)))
            .WithTags("Receipts").WithSummary("Hủy có bảo đảm (chỉ khi chưa có kết quả); trả kết quả hiện có nếu đã xử lý.");
        api.MapGet("/warehouses/{wid:guid}/receipts", async (Guid wid, DateOnly? from, DateOnly? to, string? type, string? status, Guid? productId,
                Guid? creatorId, string? cursor, int? limit, string? device, CurrentUser cu, ReceiptQueries q, CancellationToken ct) =>
            {
                var user = await cu.GetAsync(ct);
                if (!user.HasAccess(wid)) throw ApiException.Forbidden();
                return Results.Ok(await q.ListAsync(user, wid,
                    new ReceiptFilter(from, to, type, status, productId, creatorId, cursor, limit, device), ct));
            }).WithTags("Receipts");
        api.MapGet("/receipts/{id:guid}", async (Guid id, CurrentUser cu, ReceiptQueries q, CancellationToken ct) =>
            Results.Ok(await q.GetAsync(await cu.GetAsync(ct), id, ct))).WithTags("Receipts");
        // Xóa phiếu (quản trị/TL của kho, cần mã xác nhận email): bị từ chối → xóa; đã ghi nhận → hoàn tác nếu là phiếu cuối của mọi box.
        api.MapGet("/receipts/{id:guid}/deletion", async (Guid id, CurrentUser cu, Admin.DeletionService d, CancellationToken ct) =>
            Results.Ok(await d.PreviewReceiptAsync(await cu.GetAsync(ct), id, ct))).WithTags("Receipts");
        api.MapDelete("/receipts/{id:guid}", async (Guid id, HttpContext http, CurrentUser cu, Admin.DeletionService d, StepUpService stepUp,
                CancellationToken ct) =>
            {
                var user = await cu.GetAsync(ct);
                var plan = await d.PreviewReceiptAsync(user, id, ct);
                if (!plan.Allowed)
                    throw ApiException.Conflict(ErrorCodes.NotDeletable, string.Join(" ", plan.Blockers), new { blockers = plan.Blockers });
                await stepUp.VerifyAsync(user, StepUpActions.ReceiptDelete, id, http.StepUpProof(), ct);
                await d.DeleteReceiptAsync(user, id, ct);
                return Results.NoContent();
            }).WithTags("Receipts").WithSummary("Xóa phiếu bị từ chối hoặc hoàn tác phiếu cuối cùng của các box (cần mã xác nhận email).");
        // Xóa nhiều phiếu (và xóa box qua các phiếu đã ghi nhận trên box): xem trước bằng cách chạy thử rồi hoàn lại; xóa thật cần mã cho đúng tập phiếu.
        api.MapPost("/receipts/bulk-deletion/preview", async (Admin.BulkReceiptDeletionRequest req, CurrentUser cu, Admin.DeletionService d,
                CancellationToken ct) =>
            Results.Ok(await d.DeleteManyAsync(await cu.GetAsync(ct), req.ReceiptIds ?? [], req.BoxIds ?? [], commit: false, ct)))
            .WithTags("Receipts").WithSummary("Xem trước xóa nhiều phiếu: phiếu nào xóa/hoàn tác, box nào bị xóa/khôi phục, phiếu nào giữ lại và vì sao.");
        api.MapPost("/receipts/bulk-deletion", async (Admin.BulkReceiptDeletionRequest req, HttpContext http, CurrentUser cu, Admin.DeletionService d,
                StepUpService stepUp, CancellationToken ct) =>
            {
                var user = await cu.GetAsync(ct);
                if (req.BoxIds is { Count: > 0 })
                    throw ApiException.Validation("Gửi danh sách phiếu đã xem trước (receiptIds), không gửi box.");
                var ids = req.ReceiptIds ?? [];
                var preview = await d.DeleteManyAsync(user, ids, [], commit: false, ct);
                if (preview.Deleted == 0)
                    throw ApiException.Conflict(ErrorCodes.NotDeletable, "Không phiếu nào trong danh sách xóa được.",
                        new { blockers = preview.Items.SelectMany(i => i.Blockers).Distinct().ToList() });
                await stepUp.VerifyAsync(user, StepUpActions.ReceiptBulkDelete, preview.SetId, http.StepUpProof(), ct);
                return Results.Ok(await d.DeleteManyAsync(user, ids, [], commit: true, ct));
            }).WithTags("Receipts").WithSummary("Xóa nhiều phiếu (cần mã xác nhận email cho đúng tập phiếu): mới nhất trước, phiếu bị chặn được giữ lại.");
        api.MapGet("/receipts/{id:guid}/events", async (Guid id, CurrentUser cu, NotificationService n, CancellationToken ct) =>
            Results.Ok(await n.TimelineAsync(await cu.GetAsync(ct), id, ct))).WithTags("Notifications");

        // ---- Notifications
        api.MapGet("/warehouses/{wid:guid}/notifications", async (Guid wid, bool? unreadOnly, DateOnly? from, DateOnly? to, string? type,
                string? eventType, Guid? creatorId, string? cursor, int? limit, bool? outcomesOnly, CurrentUser cu, NotificationService n,
                CancellationToken ct) =>
            Results.Ok(await n.ListAsync(await cu.GetAsync(ct), wid, unreadOnly ?? false, from, to, type, eventType, creatorId, cursor, limit, ct,
                outcomesOnly ?? false)))
            .WithTags("Notifications");
        api.MapPost("/notifications/read", async (MarkReadRequest req, CurrentUser cu, NotificationService n, CancellationToken ct) =>
            {
                await n.MarkReadAsync(await cu.GetAsync(ct), req, ct);
                return Results.NoContent();
            }).WithTags("Notifications");
        api.MapPost("/warehouses/{wid:guid}/notifications/read-all", async (Guid wid, MarkAllReadRequest req, CurrentUser cu, NotificationService n,
                CancellationToken ct) => Results.Ok(new { marked = await n.MarkAllReadAsync(await cu.GetAsync(ct), wid, req, ct) }))
            .WithTags("Notifications");

        // ---- Reports (TL)
        api.MapGet("/warehouses/{wid:guid}/reports/shelf-stock", async (Guid wid, DateOnly from, DateOnly to, Guid? productId, CurrentUser cu,
                ReportService r, CancellationToken ct) => Results.Ok(await r.ShelfStockAsync(await cu.GetAsync(ct), wid, from, to, productId, ct)))
            .WithTags("Reports");
        api.MapGet("/warehouses/{wid:guid}/reports/shelf-stock/sources", async (Guid wid, DateOnly from, DateOnly to, Guid? productId, string? cursor,
                CurrentUser cu, ReportService r, CancellationToken ct) =>
            Results.Ok(await r.SourcesAsync(await cu.GetAsync(ct), wid, from, to, productId, cursor, ct))).WithTags("Reports");

        // ---- Reconciliation (TL)
        api.MapPost("/warehouses/{wid:guid}/reconciliations", async (Guid wid, ReconciliationRequest req, CurrentUser cu, ReconciliationService s,
                CancellationToken ct) => Results.Ok(await s.CreateAsync(await cu.GetAsync(ct), wid, req, ct))).WithTags("Reconciliation");
        api.MapGet("/warehouses/{wid:guid}/reconciliations", async (Guid wid, CurrentUser cu, ReconciliationService s, CancellationToken ct) =>
            Results.Ok(await s.ListAsync(await cu.GetAsync(ct), wid, ct))).WithTags("Reconciliation");
        api.MapGet("/reconciliations/{id:guid}", async (Guid id, CurrentUser cu, ReconciliationService s, CancellationToken ct) =>
            Results.Ok(await s.GetAsync(await cu.GetAsync(ct), id, ct))).WithTags("Reconciliation");
        api.MapPost("/reconciliations/{id:guid}/save", async (Guid id, SaveReconciliationRequest req, CurrentUser cu, ReconciliationService s,
                CancellationToken ct) => Results.Ok(await s.SaveAsync(await cu.GetAsync(ct), id, req, ct))).WithTags("Reconciliation");
        api.MapGet("/warehouses/{wid:guid}/reconciliations/server-pending", async (Guid wid, DateOnly from, DateOnly to, CurrentUser cu,
                ReconciliationService s, CancellationToken ct) => Results.Ok(await s.ServerPendingAsync(await cu.GetAsync(ct), wid, from, to, ct)))
            .WithTags("Reconciliation");

        api.MapAdminEndpoints();
        api.MapStepUpEndpoints();
    }
}
