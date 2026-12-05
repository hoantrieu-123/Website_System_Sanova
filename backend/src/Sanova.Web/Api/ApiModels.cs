namespace Sanova.Web.Api;

// Hợp đồng JSON với Sanova.Api (camelCase). Chỉ khai báo các trường web dùng; trường lạ bị bỏ qua khi đọc.
// Ngày nghiệp vụ giữ dạng chuỗi "yyyy-MM-dd" (đúng như API trả) để không lệch múi giờ; thời điểm là DateTimeOffset.

public static class Roles
{
    public const string Employee = "EMPLOYEE";
    public const string TeamLeader = "TEAM_LEADER";
}

public sealed record UserDto(Guid Id, string Username, string EmployeeCode, string DisplayName, bool IsAdmin);
public sealed record WarehouseAccess(Guid Id, string Code, string Name, string Role, string BusinessTimeZone, string? LedgerStartDate);

public sealed record SessionResponse(
    string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId, UserDto User, List<WarehouseAccess> Warehouses, DateTimeOffset ServerTime);

public sealed record LoginRequest(string Username, string Password, string DeviceId, string? DeviceName);
public sealed record RefreshRequest(string RefreshToken, string DeviceId);

public sealed record Page<T>(List<T> Items, string? NextCursor);

// ----- Danh mục -----
public sealed record ProductDto(Guid Id, string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize, bool Active, int SortOrder);
public sealed record AdminProduct(
    Guid Id, string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize, bool Active, int SortOrder,
    int Version, DateTimeOffset? UpdatedAt, int BoxesInStock, int PcsInStock);
public sealed record CreateProductRequest(string CanonicalCode, string Name, string BoxPrefix, string ShortCode, int DefaultPackSize, int? SortOrder);
public sealed record UpdateProductRequest(string Name, int DefaultPackSize, bool Active, int SortOrder, int Version);

// ----- Tài khoản, nhật ký -----
public sealed record WarehouseRole(Guid WarehouseId, string WarehouseCode, string WarehouseName, string Role);
public sealed record AdminUser(
    Guid Id, string Username, string DisplayName, string EmployeeCode, bool IsAdmin, bool Active, bool Locked, DateTimeOffset? LockoutUntil,
    int Version, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt, int OpenSessions, List<WarehouseRole> Roles);
public sealed record RoleAssignment(Guid WarehouseId, string Role);
public sealed record CreateUserRequest(string Username, string DisplayName, string EmployeeCode, string Password, bool IsAdmin, List<RoleAssignment> Roles);
public sealed record UpdateUserRequest(string DisplayName, string EmployeeCode, bool IsAdmin, List<RoleAssignment> Roles, int Version);
public sealed record SetLockRequest(bool Locked, int Version);
public sealed record ResetPasswordRequest(string Password, int Version);

public sealed record AuditEntry(
    string Id, string Source, DateTimeOffset At, Guid? ActorId, string ActorName, string Action, string EntityType, string? EntityId,
    string? EntityLabel, Guid? WarehouseId, string? WarehouseCode, string Result, string DetailJson);

// ----- Số liệu tổng quan, tồn kho, kệ -----
public sealed record StockTotals(
    int Pcs, int Boxes, int ProductsInStock, int ActiveProducts, int CapacitySlots, int OccupiedSlots,
    int LocationsWithStock, int ShelvesWithStock, int ActiveShelves);
public sealed record DailyMovement(string? Date, bool Complete, int? InboundPcs, int? IssuedPcs, int? ReturnPcs, int? TransferPcs, int Receipts);
public sealed record ShelfUsage(Guid ShelfId, string Code, int OccupiedSlots, int CapacitySlots);
public sealed record Overview(
    Guid WarehouseId, string WarehouseCode, string TimeZone, string BusinessDate, DateTimeOffset AsOf, long Cursor, StockTotals Totals,
    int RejectedOpen, int Processing, List<DailyMovement> Daily, List<ShelfUsage> Shelves);

public sealed record StockRow(
    string Key, Guid? ProductId, string? ProductCode, string? ProductName, int? DefaultPackSize, Guid? LocationId, string? LocationCode,
    string? ShelfCode, string? TierName, int? CapacitySlots, int? OccupiedSlots, Guid? BatchId, string? ReceivedDate, string? ExternalBatchCode,
    int Boxes, int Pcs, int LooseBoxes, List<string> Places, List<string> Products);
public sealed record StockResponse(Guid WarehouseId, string GroupBy, DateTimeOffset AsOf, long Cursor, StockTotals Totals, List<StockRow> Rows);

public sealed record ShelfTier(
    Guid Id, string Code, string TierCode, string TierName, int CapacitySlots, int OccupiedSlots, bool Active, int Version, int SortOrder,
    List<Guid> AllowedProductIds, int Boxes, int Pcs, List<string> ProductCodes);
public sealed record ShelfOverview(
    Guid Id, string Code, string Name, bool Active, int Version, DateTimeOffset UpdatedAt, int CapacitySlots, int OccupiedSlots, int Boxes, int Pcs,
    List<string> ProductCodes, List<ShelfTier> Tiers);
public sealed record LocationLabel(Guid LocationId, string WarehouseCode, string ShelfCode, string TierName, string Code, string QrPayload);
public sealed record CreatedRef(Guid Id, string Code);

public sealed record CreateShelfRequest(string Code, string Name);
public sealed record UpdateShelfRequest(string Name, bool Active, int Version);
public sealed record CreateLocationRequest(string TierCode, string TierName, int CapacitySlots, List<Guid> AllowedProductIds, int? SortOrder);
public sealed record UpdateLocationRequest(string TierName, int CapacitySlots, bool Active, List<Guid> AllowedProductIds, int Version);

// ----- Báo cáo -----
public sealed record MovementReport(
    Guid WarehouseId, string From, string To, Guid? ProductId, string? LedgerStartDate, string Completeness, string? MissingReason,
    DateTimeOffset AsOf, List<DailyMovement> Days, DailyMovement Totals);
public sealed record ReportLine(
    Guid? ProductId, string ProductCode, int? OpeningPcs, int InboundPcs, int ReturnPcs, int IssuedPcs, int TransferredPcs,
    int? ClosingPcs, int? ClosingBoxes, bool HasMovements);
public sealed record ShelfStockReport(
    Guid WarehouseId, string From, string To, Guid? ProductId, DateTimeOffset AsOf, long Cursor, string Completeness, string? LedgerStartDate,
    string? MissingReason, ReportLine Totals, List<ReportLine> Products, int SourceReceiptCount);

// ----- Tiếp nhận thiết bị, người dùng theo kho -----
public sealed record OperationError(string Code, string Message, string? LineId, string? Field);
public sealed record IntakeItem(
    Guid OperationId, string? ReceiptType, string Result, DateTimeOffset ReceivedAt, DateTimeOffset? CompletedAt, Guid OwnerId, string OwnerName,
    string OwnerCode, Guid? ReceiptId, string? ReceiptNumber, string? ReceiptStatus, int? TotalPcs, bool Replaced, List<OperationError> Errors);
public sealed record IntakeSummary(int Committed, int Rejected, int Processing, int RejectedOpen);
public sealed record IntakePage(List<IntakeItem> Items, string? NextCursor, IntakeSummary Summary);
public sealed record DeviceSession(
    Guid SessionId, string? DeviceName, string DeviceIdHint, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, DateTimeOffset RefreshExpiresAt,
    DateTimeOffset? RevokedAt, bool Open);
/// <summary>Một máy (gom các phiên cùng mã máy) của người dùng, kèm số phiếu máy chủ đã nhận từ máy đó trong kho.</summary>
public sealed record DeviceStat(string DeviceIdHint, string? DeviceName, int ReceiptCount, DateTimeOffset? LastReceiptAt, DateTimeOffset LastSeenAt, bool Open,
    DateTimeOffset? FirstReceiptAt = null, bool Online = false);
public sealed record DeviceUser(
    Guid UserId, string Username, string DisplayName, string EmployeeCode, string Role, bool Locked, DateTimeOffset? LastOperationAt,
    string? LastOperationResult, int ProcessingCount, int RejectedOpenCount, List<DeviceSession> Sessions,
    List<DeviceStat>? Devices = null, int UnattributedReceipts = 0);

// ----- Phiếu -----
public sealed record ReceiptLine(
    string ClientLineId, int LineNo, string ProductCode, Guid? BoxId, string BoxCode, string? SourceLocationCode, string? DestinationLocationCode,
    int PackSize, int ActualPcs, string? ReturnMode, string? ContainerKind, string? Note);
public sealed record Receipt(
    Guid Id, Guid OperationId, string LocalDisplayNumber, string? ServerDisplayNumber, Guid WarehouseId, string Type, string Status,
    string CreatorName, string CreatorCode, string BusinessDate, DateTimeOffset ClientCreatedAt, DateTimeOffset ServerReceivedAt,
    DateTimeOffset? CommittedAt, string? DepartmentName, string Reason, string? Note, int TotalPcs, int LineCount, Guid? ReplacesOperationId,
    List<OperationError> Errors, List<ReceiptLine>? Lines)
{
    public string Number => ServerDisplayNumber ?? LocalDisplayNumber;
}
/// <summary>Sự kiện phiếu (dòng thời gian, thông báo). ReadAt = thời điểm người đang xem đã đọc; null = chưa đọc.</summary>
public sealed record ReceiptEvent(
    Guid Id, Guid ReceiptId, string EventType, int StatusVersion, string ReceiptType, string ReceiptNumber, Guid CreatorId, string CreatorName,
    string SummaryCode, string Summary, int TotalPcs, DateTimeOffset ServerAt, DateTimeOffset? ClientReportedAt, DateTimeOffset? ReadAt,
    long ChangeSeq)
{
    public bool Unread => ReadAt is null;
}

// ----- Thông báo -----
/// <summary>Watermark = ChangeSeq lớn nhất lúc tải; "Đọc tất cả" chỉ đánh dấu đến mốc này. UnreadCount tính trên toàn kho, không theo bộ lọc.</summary>
public sealed record NotificationPage(List<ReceiptEvent> Items, string? NextCursor, long Watermark, int UnreadCount);
public sealed record MarkAllReadResult(int Marked);

// ----- Box -----
public sealed record BoxDto(
    Guid Id, string BoxCode, Guid ProductId, string ProductCode, string ReceivedDate, string? ExternalBatchCode, string? ExpiryDate,
    string? ShelvedDate, int PackSize, string State, Guid? LocationId, int OnShelfPcs, int Version, Guid? LastOperationId, DateTimeOffset UpdatedAt);
public sealed record BoxHistoryItem(
    long MovementId, string Kind, string BusinessDate, DateTimeOffset CommittedAt, string? LocationCode, int DeltaPcs, Guid? ReceiptId,
    string? ReceiptNumber, string? CreatorName, bool Restricted);
public sealed record IssueLineDto(Guid IssueLineId, Guid ReceiptId, string ReceiptNumber, string IssueDate, int IssuedPcs, int ReturnedPcs, int RemainingPcs);
public sealed record BoxDetail(BoxDto Box, string? LocationCode, string? SourceBoxCode, List<BoxHistoryItem> History, List<IssueLineDto> IssueLines);

// ----- Đối soát -----
public sealed record ReconItem(
    Guid Id, string Kind, Guid? BoxId, string? BoxCode, string? LocationCode, Guid? ReceiptId, string? ReceiptNumber, int? ReferencePcs,
    int? ComputedPcs, int? DeltaPcs, string Result, string Detail, string? Cause, string? Note, string? Resolution);
public sealed record ReconRun(
    Guid Id, Guid WarehouseId, string From, string To, long Watermark, string Status, int Version, DateTimeOffset CreatedAt, string CreatedByName,
    DateTimeOffset? SavedAt, string? SavedByName, int MatchedCount, int MismatchCount, int InsufficientCount, bool ScopeComplete, List<ReconItem> Items);
public sealed record ReconciliationRequest(string From, string To, Guid? LocationId, Guid? ProductId, Guid? BatchId);
public sealed record ReconciliationNote(Guid ItemId, string? Cause, string? Note, string? Resolution);
public sealed record SaveReconciliationRequest(int Version, List<ReconciliationNote> Items);

// ----- Mã xác nhận email, xóa dữ liệu -----
public sealed record StepUpChallenge(Guid ChallengeId, DateTimeOffset ExpiresAt, string SentTo, int CodeLength);
public sealed record ProductUsage(Guid Id, string Code, int Boxes, int ReceiptLines, int Batches, bool Deletable, string? Reason);
public sealed record AdminWarehouse(Guid Id, string Code, string Name, bool Active, int Shelves, int Locations, int Boxes, int Receipts, int Users,
    bool Deletable, string? Reason);
public sealed record PurgeResult(int Receipts, int Boxes, int Movements);
/// <summary>Effect: DELETE (box do phiếu tạo, bị xóa) hoặc RESTORE (box trở lại trạng thái trước phiếu).</summary>
public sealed record BoxEffect(string BoxCode, string Effect, string Detail);
/// <summary>Mode: REJECTED (xóa phiếu bị từ chối) hoặc UNDO (hoàn tác phiếu đã ghi nhận).</summary>
public sealed record ReceiptDeletion(Guid ReceiptId, string Number, string Type, string Status, string Mode, bool Allowed, List<string> Blockers,
    List<BoxEffect> Boxes);
/// <summary>Outcome: DELETE (xóa phiếu bị từ chối), UNDO (hoàn tác và xóa), KEEP (giữ lại, lý do ở Blockers).</summary>
public sealed record BulkReceiptItem(Guid ReceiptId, string Number, string Type, string Status, string Outcome, List<string> Blockers, List<BoxEffect> Boxes);
/// <summary>Xem trước (Committed = false) hoặc kết quả xóa nhiều phiếu. SetId: mã của tập ReceiptIds, dùng để xin mã xác nhận.</summary>
public sealed record BulkReceiptDeletion(Guid SetId, bool Committed, List<Guid> ReceiptIds, int Deleted, int Kept, int BoxesDeleted, int BoxesRestored,
    List<BulkReceiptItem> Items);

/// <summary>Thao tác cần mã xác nhận email (khớp StepUpActions của API).</summary>
public static class StepUpActions
{
    public const string UserPassword = "USER_PASSWORD";
    public const string UserLock = "USER_LOCK";
    public const string ProductDelete = "PRODUCT_DELETE";
    public const string ShelfDelete = "SHELF_DELETE";
    public const string ReceiptDelete = "RECEIPT_DELETE";
    public const string ReceiptBulkDelete = "RECEIPT_BULK_DELETE";
    public const string WarehouseDelete = "WAREHOUSE_DELETE";
    public const string WarehousePurge = "WAREHOUSE_PURGE";
}
