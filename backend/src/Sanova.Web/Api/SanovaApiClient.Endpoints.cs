using System.Globalization;

namespace Sanova.Web.Api;

/// <summary>Bộ lọc danh sách (giữ nguyên tên tham số query của API).</summary>
/// <summary>Device: tên máy đã gửi phiếu (thẻ thiết bị ở Tiếp nhận thiết bị).</summary>
public sealed record ReceiptFilter(string? From, string? To, string? Type, string? Status, Guid? ProductId, Guid? CreatorId, string? Device = null);
public sealed record BoxFilter(string? Q, Guid? ProductId, Guid? ShelfId, Guid? LocationId, string State);
public sealed record IntakeFilter(string From, string To, string? Result, Guid? UserId, Guid? OperationId);
/// <summary>Bộ lọc thông báo. Result: SYNCED / REJECTED / CANCELLED (eventType của API).</summary>
public sealed record NotificationFilter(bool UnreadOnly, string? Type, string? Result, Guid? CreatorId);
public sealed record AuditFilter(string From, string To, string? EntityType, string? Action, string? Result, Guid? WarehouseId, string? Q);

/// <summary>Ghép query string, bỏ qua giá trị rỗng; số và ngày theo định dạng bất biến.</summary>
public static class Query
{
    public static string Build(string path, params (string Key, object? Value)[] pairs)
    {
        var parts = pairs
            .Where(p => p.Value is not null && !(p.Value is string s && string.IsNullOrWhiteSpace(s)))
            .Select(p => p.Key + "=" + Uri.EscapeDataString(Format(p.Value!)));
        var qs = string.Join('&', parts);
        return qs.Length == 0 ? path : path + "?" + qs;
    }

    private static string Format(object v) => v switch
    {
        bool b => b ? "true" : "false",
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };
}

public sealed partial class SanovaApiClient
{
    public const int PageSize = 50;
    public const int ExportPageSize = 200;
    public const int ExportMaxRows = 5000;

    // ----- danh mục, tổng quan -----
    public Task<List<ProductDto>> ProductsAsync(CancellationToken ct) => GetAsync<List<ProductDto>>("products", ct);

    public Task<Overview> OverviewAsync(Guid wid, int days, CancellationToken ct) =>
        GetAsync<Overview>(Query.Build($"warehouses/{wid}/insights/overview", ("days", days)), ct);

    public Task<StockResponse> StockAsync(Guid wid, string groupBy, string? q, Guid? productId, Guid? shelfId, CancellationToken ct) =>
        GetAsync<StockResponse>(Query.Build($"warehouses/{wid}/insights/stock", ("groupBy", groupBy), ("q", q), ("productId", productId), ("shelfId", shelfId)), ct);

    public Task<List<ShelfOverview>> ShelvesAsync(Guid wid, CancellationToken ct) =>
        GetAsync<List<ShelfOverview>>($"warehouses/{wid}/insights/shelves", ct);

    public Task<List<DeviceUser>> DevicesAsync(Guid wid, CancellationToken ct) =>
        GetAsync<List<DeviceUser>>($"warehouses/{wid}/insights/devices", ct);

    // ----- phiếu -----
    public Task<Page<Receipt>> ReceiptsAsync(Guid wid, ReceiptFilter f, string? cursor, int limit, CancellationToken ct) =>
        GetAsync<Page<Receipt>>(Query.Build($"warehouses/{wid}/receipts", ("from", f.From), ("to", f.To), ("type", f.Type), ("status", f.Status),
            ("productId", f.ProductId), ("creatorId", f.CreatorId), ("device", f.Device), ("cursor", cursor), ("limit", limit)), ct);

    public Task<Receipt> ReceiptAsync(Guid id, CancellationToken ct) => GetAsync<Receipt>($"receipts/{id}", ct);
    public Task<List<ReceiptEvent>> ReceiptEventsAsync(Guid id, CancellationToken ct) => GetAsync<List<ReceiptEvent>>($"receipts/{id}/events", ct);

    public Task<IntakePage> IntakeAsync(Guid wid, IntakeFilter f, string? cursor, int limit, CancellationToken ct) =>
        GetAsync<IntakePage>(f.OperationId is { } op
            ? Query.Build($"warehouses/{wid}/insights/intake", ("operationId", op))
            : Query.Build($"warehouses/{wid}/insights/intake", ("from", f.From), ("to", f.To), ("result", f.Result), ("userId", f.UserId),
                ("cursor", cursor), ("limit", limit)), ct);

    // ----- thông báo (UC-014) -----
    /// <summary>Chỉ sự kiện kết quả (outcomesOnly): mỗi phiếu một thông báo, không kèm mốc "Lưu trên điện thoại".</summary>
    public Task<NotificationPage> NotificationsAsync(Guid wid, NotificationFilter f, string? cursor, int limit, CancellationToken ct) =>
        GetAsync<NotificationPage>(Query.Build($"warehouses/{wid}/notifications", ("outcomesOnly", true), ("unreadOnly", f.UnreadOnly ? true : null),
            ("type", f.Type), ("eventType", f.Result), ("creatorId", f.CreatorId), ("cursor", cursor), ("limit", limit)), ct);

    public Task<NoContent> MarkReadAsync(IReadOnlyCollection<Guid> eventIds, CancellationToken ct) =>
        PostAsync<NoContent>("notifications/read", new { eventIds }, ct);

    public Task<MarkAllReadResult> MarkAllReadAsync(Guid wid, long upToSeq, CancellationToken ct) =>
        PostAsync<MarkAllReadResult>($"warehouses/{wid}/notifications/read-all", new { upToSeq }, ct);

    // ----- box -----
    public Task<Page<BoxDto>> BoxesAsync(Guid wid, BoxFilter f, string? cursor, int limit, CancellationToken ct) =>
        GetAsync<Page<BoxDto>>(Query.Build($"warehouses/{wid}/boxes", ("q", f.Q), ("productId", f.ProductId), ("shelfId", f.ShelfId),
            ("locationId", f.LocationId), ("state", f.State), ("cursor", cursor), ("limit", limit)), ct);

    public Task<BoxDetail> BoxAsync(Guid id, CancellationToken ct) => GetAsync<BoxDetail>($"boxes/{id}", ct);

    // ----- kệ, tầng -----
    public Task<CreatedRef> CreateShelfAsync(Guid wid, CreateShelfRequest r, CancellationToken ct) => PostAsync<CreatedRef>($"warehouses/{wid}/shelves", r, ct);
    public Task<NoContent> UpdateShelfAsync(Guid id, UpdateShelfRequest r, CancellationToken ct) => PutAsync<NoContent>($"shelves/{id}", r, ct);
    public Task<NoContent> DeleteShelfAsync(Guid id, int version, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Delete, Query.Build($"shelves/{id}", ("version", version)), null, stepUp, ct);
    public Task<NoContent> CreateLocationAsync(Guid shelfId, CreateLocationRequest r, CancellationToken ct) => PostAsync<NoContent>($"shelves/{shelfId}/locations", r, ct);
    public Task<NoContent> UpdateLocationAsync(Guid id, UpdateLocationRequest r, CancellationToken ct) => PutAsync<NoContent>($"locations/{id}", r, ct);
    public Task<LocationLabel> LabelAsync(Guid locationId, CancellationToken ct) => GetAsync<LocationLabel>($"locations/{locationId}/label", ct);

    // ----- báo cáo -----
    public Task<ShelfStockReport> ShelfStockReportAsync(Guid wid, string from, string to, Guid? productId, CancellationToken ct) =>
        GetAsync<ShelfStockReport>(Query.Build($"warehouses/{wid}/reports/shelf-stock", ("from", from), ("to", to), ("productId", productId)), ct);

    public Task<MovementReport> MovementsAsync(Guid wid, string from, string to, Guid? productId, CancellationToken ct) =>
        GetAsync<MovementReport>(Query.Build($"warehouses/{wid}/insights/movements", ("from", from), ("to", to), ("productId", productId)), ct);

    // ----- đối soát -----
    public Task<List<ReconRun>> ReconRunsAsync(Guid wid, CancellationToken ct) => GetAsync<List<ReconRun>>($"warehouses/{wid}/reconciliations", ct);
    public Task<ReconRun> ReconRunAsync(Guid id, CancellationToken ct) => GetAsync<ReconRun>($"reconciliations/{id}", ct);
    public Task<ReconRun> CreateReconAsync(Guid wid, ReconciliationRequest r, CancellationToken ct) => PostAsync<ReconRun>($"warehouses/{wid}/reconciliations", r, ct);
    public Task<NoContent> SaveReconAsync(Guid id, SaveReconciliationRequest r, CancellationToken ct) => PostAsync<NoContent>($"reconciliations/{id}/save", r, ct);

    // ----- quản trị -----
    public Task<List<AdminProduct>> AdminProductsAsync(CancellationToken ct) => GetAsync<List<AdminProduct>>("admin/products", ct);
    public Task<NoContent> CreateProductAsync(CreateProductRequest r, CancellationToken ct) => PostAsync<NoContent>("admin/products", r, ct);
    public Task<NoContent> UpdateProductAsync(Guid id, UpdateProductRequest r, CancellationToken ct) => PutAsync<NoContent>($"admin/products/{id}", r, ct);

    public Task<List<AdminUser>> AdminUsersAsync(CancellationToken ct) => GetAsync<List<AdminUser>>("admin/users", ct);
    public Task<NoContent> CreateUserAsync(CreateUserRequest r, CancellationToken ct) => PostAsync<NoContent>("admin/users", r, ct);
    public Task<NoContent> UpdateUserAsync(Guid id, UpdateUserRequest r, CancellationToken ct) => PutAsync<NoContent>($"admin/users/{id}", r, ct);
    public Task<NoContent> SetLockAsync(Guid id, SetLockRequest r, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Post, $"admin/users/{id}/lock", r, stepUp, ct);
    public Task<NoContent> ResetPasswordAsync(Guid id, ResetPasswordRequest r, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Post, $"admin/users/{id}/password", r, stepUp, ct);

    // ----- mã xác nhận email, xóa dữ liệu (mọi thao tác xóa cần mã) -----
    public Task<StepUpChallenge> RequestStepUpAsync(string action, Guid targetId, CancellationToken ct) =>
        PostAsync<StepUpChallenge>("step-up", new { action, targetId = targetId.ToString() }, ct);
    public Task<ProductUsage> ProductUsageAsync(Guid id, CancellationToken ct) => GetAsync<ProductUsage>($"admin/products/{id}/usage", ct);
    public Task<NoContent> DeleteProductAsync(Guid id, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Delete, $"admin/products/{id}", null, stepUp, ct);
    public Task<List<AdminWarehouse>> AdminWarehousesAsync(CancellationToken ct) => GetAsync<List<AdminWarehouse>>("admin/warehouses", ct);
    public Task<NoContent> DeleteWarehouseAsync(Guid id, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Delete, $"admin/warehouses/{id}", null, stepUp, ct);
    public Task<PurgeResult> PurgeWarehouseAsync(Guid id, string confirmCode, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<PurgeResult>(HttpMethod.Post, $"admin/warehouses/{id}/purge", new { confirmCode }, stepUp, ct);
    public Task<ReceiptDeletion> ReceiptDeletionAsync(Guid id, CancellationToken ct) => GetAsync<ReceiptDeletion>($"receipts/{id}/deletion", ct);
    public Task<NoContent> DeleteReceiptAsync(Guid id, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<NoContent>(HttpMethod.Delete, $"receipts/{id}", null, stepUp, ct);
    /// <summary>Xem trước xóa nhiều phiếu; boxIds: box chọn để xóa (máy chủ thêm các phiếu đã ghi nhận trên box).</summary>
    public Task<BulkReceiptDeletion> PreviewReceiptsDeletionAsync(IReadOnlyCollection<Guid> receiptIds, IReadOnlyCollection<Guid> boxIds, CancellationToken ct) =>
        PostAsync<BulkReceiptDeletion>("receipts/bulk-deletion/preview", new { receiptIds, boxIds }, ct);
    public Task<StepUpChallenge> RequestReceiptsStepUpAsync(Guid setId, IReadOnlyCollection<Guid> receiptIds, CancellationToken ct) =>
        PostAsync<StepUpChallenge>("step-up", new { action = StepUpActions.ReceiptBulkDelete, targetId = setId.ToString(), targetIds = receiptIds }, ct);
    public Task<BulkReceiptDeletion> DeleteReceiptsAsync(IReadOnlyCollection<Guid> receiptIds, string stepUp, CancellationToken ct) =>
        SendWithStepUpAsync<BulkReceiptDeletion>(HttpMethod.Post, "receipts/bulk-deletion", new { receiptIds }, stepUp, ct);

    public Task<Page<AuditEntry>> AuditAsync(AuditFilter f, string? cursor, int limit, CancellationToken ct) =>
        GetAsync<Page<AuditEntry>>(Query.Build("admin/audit", ("from", f.From), ("to", f.To), ("entityType", f.EntityType), ("action", f.Action),
            ("result", f.Result), ("warehouseId", f.WarehouseId), ("q", f.Q), ("cursor", cursor), ("limit", limit)), ct);

    /// <summary>Tải lần lượt mọi trang (cùng bộ lọc) để xuất file, dừng ở <see cref="ExportMaxRows"/> dòng.</summary>
    public static async Task<(List<T> Items, bool Truncated)> FetchAllAsync<T>(Func<string?, Task<Page<T>>> page)
    {
        var items = new List<T>();
        string? cursor = null;
        do
        {
            var p = await page(cursor);
            items.AddRange(p.Items);
            cursor = p.NextCursor;
        } while (cursor is not null && items.Count < ExportMaxRows);
        return (items, cursor is not null);
    }
}
