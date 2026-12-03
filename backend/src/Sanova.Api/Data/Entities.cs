namespace Sanova.Api.Data;

// Lưu ý: mọi instant lưu UTC (timestamptz); BusinessDate là ngày kho (date).
// ChangeSeq lấy từ bộ đếm theo kho, tăng theo thứ tự commit để client đồng bộ cache theo cursor.

public sealed class Warehouse
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string BusinessTimeZone { get; set; } = "Asia/Manila";
    /// <summary>Ngày bắt đầu sổ chuyển động đầy đủ (mốc cutover). Trước ngày này tồn đầu kỳ "chưa đủ dữ liệu".</summary>
    public DateOnly? LedgerStartDate { get; set; }
    public bool Active { get; set; } = true;
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AppUser
{
    public Guid Id { get; set; }
    public string Username { get; set; } = "";
    public string EmployeeCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool Active { get; set; } = true;
    /// <summary>Khóa bởi quản trị.</summary>
    public bool Locked { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutUntil { get; set; }
    public bool IsSystem { get; set; }
    /// <summary>Quản trị hệ thống (web): quản lý danh mục, tài khoản; xem mọi kho như TEAM_LEADER. Không tạo phiếu kho.</summary>
    public bool IsAdmin { get; set; }
    /// <summary>Phiên bản bản ghi cho sửa tài khoản trên web (chống ghi đè người khác).</summary>
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class UserWarehouseRole
{
    public Guid UserId { get; set; }
    public Guid WarehouseId { get; set; }
    public string Role { get; set; } = "";
}

public sealed class UserSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string DeviceId { get; set; } = "";
    public string? DeviceName { get; set; }
    public string RefreshTokenHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset RefreshExpiresAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class Product
{
    public Guid Id { get; set; }
    public string CanonicalCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string BoxPrefix { get; set; } = "";
    public string ShortCode { get; set; } = "";
    public int DefaultPackSize { get; set; }
    public bool Active { get; set; } = true;
    public int SortOrder { get; set; }
    public int Version { get; set; } = 1;
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class ProductAlias
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string Alias { get; set; } = "";
    public string Context { get; set; } = "";
}

public sealed class Department
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public bool Active { get; set; } = true;
    public long ChangeSeq { get; set; }
}

public sealed class Shelf
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public int Version { get; set; } = 1;
    public long ChangeSeq { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public sealed class Location
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ShelfId { get; set; }
    /// <summary>Mã tầng là chuỗi (1..4, K0, Backup...), không giả định bốn tầng số.</summary>
    public string TierCode { get; set; } = "";
    public string TierName { get; set; } = "";
    /// <summary>Mã vị trí ổn định trong kho, dùng trên QR (ví dụ T001-L1). Không đổi sau khi tạo.</summary>
    public string Code { get; set; } = "";
    /// <summary>Sức chứa theo số thùng vật lý (chỗ box), không phải PCS.</summary>
    public int CapacitySlots { get; set; }
    public bool Active { get; set; } = true;
    public int Version { get; set; } = 1;
    public int SortOrder { get; set; }
    public long ChangeSeq { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

/// <summary>Allowlist sản phẩm cho vị trí khi kho dùng kệ theo mùi. Không có dòng nào = cho mọi sản phẩm.</summary>
public sealed class LocationProductRule
{
    public Guid LocationId { get; set; }
    public Guid ProductId { get; set; }
}

/// <summary>Số chỗ đang dùng; khóa FOR UPDATE khi tăng/giảm để chống vượt sức chứa do nhiều máy.</summary>
public sealed class LocationOccupancy
{
    public Guid LocationId { get; set; }
    public Guid WarehouseId { get; set; }
    public int OccupiedSlots { get; set; }
    public int Version { get; set; }
    public long ChangeSeq { get; set; }
}

public sealed class Batch
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public DateOnly ReceivedDate { get; set; }
    public string? ExternalBatchCode { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string Source { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Box
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public string BoxCode { get; set; } = "";
    public Guid ProductId { get; set; }
    public Guid BatchId { get; set; }
    public int PackSizeSnapshot { get; set; }
    public DateOnly? ShelvedDate { get; set; }
    public string Origin { get; set; } = "";
    public Guid? OriginReceiptId { get; set; }
    /// <summary>Lineage: container mới tạo khi hoàn hàng lẻ liên kết về box nguồn.</summary>
    public Guid? SourceBoxId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Projection số dư từng box (tương đương InventoryBalance theo box/vị trí). Một box có tối đa một vị trí.</summary>
public sealed class BoxState
{
    public Guid BoxId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? CurrentLocationId { get; set; }
    public int OnShelfPcs { get; set; }
    public string PhysicalState { get; set; } = "";
    public int Version { get; set; }
    public Guid? LastOperationId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long ChangeSeq { get; set; }
}

public sealed class Receipt
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid ClientReceiptId { get; set; }
    public string LocalDisplayNumber { get; set; } = "";
    public string? ServerDisplayNumber { get; set; }
    public Guid WarehouseId { get; set; }
    public string Type { get; set; } = "";
    public Guid CreatorId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset ClientCreatedAt { get; set; }
    public DateTimeOffset ServerReceivedAt { get; set; }
    public DateTimeOffset? CommittedAt { get; set; }
    public string Status { get; set; } = "";
    public Guid? ReplacesOperationId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public int TotalPcs { get; set; }
    public int LineCount { get; set; }
    public string? ErrorJson { get; set; }
    /// <summary>Chỉ với phiếu REJECTED: nội dung dòng nguyên văn (không ghi vào receipt_lines vì có thể vi phạm ràng buộc).</summary>
    public string? RejectedLinesJson { get; set; }
    public string Origin { get; set; } = "APP";
    public long ChangeSeq { get; set; }
    /// <summary>
    /// Phiên đăng nhập đã gửi phiếu (qua đó biết thiết bị). Null với phiếu từ CLI/import.
    /// Phiếu trước 2026-12 được gán theo phiên mở gần nhất của người lập lúc máy chủ nhận.
    /// </summary>
    public Guid? SessionId { get; set; }
}

public sealed class ReceiptLine
{
    /// <summary>ID dòng do máy chủ cấp (dòng xuất dùng làm issueLineId khi hoàn).</summary>
    public Guid Id { get; set; }
    /// <summary>lineId ổn định do client gửi, dùng để đưa lỗi về đúng dòng.</summary>
    public Guid ClientLineId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid? GroupId { get; set; }
    public int LineNo { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public Guid? BoxId { get; set; }
    public string BoxCode { get; set; } = "";
    public Guid? BatchId { get; set; }
    public DateOnly? ReceivedDate { get; set; }
    public DateOnly? ShelvedDate { get; set; }
    public Guid? SourceLocationId { get; set; }
    public string? SourceLocationCode { get; set; }
    public Guid? DestinationLocationId { get; set; }
    public string? DestinationLocationCode { get; set; }
    public int PackSizeSnapshot { get; set; }
    public int ActualPcs { get; set; }
    public string? ReturnMode { get; set; }
    public Guid? OriginalIssueLineId { get; set; }
    public Guid? SourceBoxId { get; set; }
    public string? ContainerKind { get; set; }
    public string? Note { get; set; }
}

/// <summary>Số đã giao/đã hoàn của từng dòng xuất. Khóa FOR UPDATE khi hoàn để kiểm tra tổng.</summary>
public sealed class IssueLineBalance
{
    public Guid IssueLineId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ReceiptId { get; set; }
    public string ReceiptNumber { get; set; } = "";
    public Guid BoxId { get; set; }
    public string BoxCode { get; set; } = "";
    public Guid ProductId { get; set; }
    public Guid? DepartmentId { get; set; }
    public int PackSize { get; set; }
    public int IssuedPcs { get; set; }
    public int ReturnedPcs { get; set; }
    public DateOnly IssueDate { get; set; }
    public long ChangeSeq { get; set; }
}

public sealed class ReturnAllocation
{
    public Guid Id { get; set; }
    public Guid ReturnLineId { get; set; }
    public Guid IssueLineId { get; set; }
    public Guid SourceBoxId { get; set; }
    public Guid DestinationContainerId { get; set; }
    public int ReturnedPcs { get; set; }
}

/// <summary>Chỉ ghi nối tiếp (trigger DB chặn UPDATE/DELETE).</summary>
public sealed class StockMovement
{
    public long Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid LineId { get; set; }
    public Guid BoxId { get; set; }
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? LocationId { get; set; }
    public int DeltaPcs { get; set; }
    public int DeltaSlots { get; set; }
    public string Kind { get; set; } = "";
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset CommittedAt { get; set; }
    public long ChangeSeq { get; set; }
}

/// <summary>Kết quả bền vững của operation, dùng cho idempotency (không tự purge).</summary>
public sealed class SyncOperation
{
    public Guid OperationId { get; set; }
    public Guid OwnerId { get; set; }
    public Guid WarehouseId { get; set; }
    public string? PayloadHash { get; set; }
    public string? ReceiptType { get; set; }
    public string Result { get; set; } = "";
    public string? ResponseJson { get; set; }
    public string? PayloadJson { get; set; }
    public Guid? ReceiptId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class ReceiptEvent
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid OperationId { get; set; }
    public string EventType { get; set; } = "";
    public int StatusVersion { get; set; }
    public Guid ActorId { get; set; }
    public Guid CreatorId { get; set; }
    public string ReceiptType { get; set; } = "";
    public string ReceiptNumber { get; set; } = "";
    public string SummaryCode { get; set; } = "";
    public string Summary { get; set; } = "";
    public int TotalPcs { get; set; }
    public DateTimeOffset ServerAt { get; set; }
    /// <summary>Thời điểm thiết bị báo (không phải lúc máy chủ quan sát).</summary>
    public DateTimeOffset? ClientReportedAt { get; set; }
    public long ChangeSeq { get; set; }
}

public sealed class NotificationRead
{
    public Guid EventId { get; set; }
    public Guid ViewerId { get; set; }
    public DateTimeOffset ReadAt { get; set; }
}

public sealed class WarehouseChangeCounter
{
    public Guid WarehouseId { get; set; }
    public long LastSeq { get; set; }
    /// <summary>Mốc dọn sạch dữ liệu kho: thiết bị có cursor trong (0, ResetBeforeSeq) phải xóa cache của kho và tải lại.</summary>
    public long ResetBeforeSeq { get; set; }
}

public sealed class ReceiptNumberCounter
{
    public Guid WarehouseId { get; set; }
    public string Type { get; set; } = "";
    public int Year { get; set; }
    public int LastValue { get; set; }
}

/// <summary>
/// Dấu xóa danh mục (kệ/vị trí đã xóa cứng). Luồng thay đổi gửi kèm để thiết bị gỡ khỏi cache; ChangeSeq theo bộ đếm của kho.
/// </summary>
public sealed class CatalogTombstone
{
    public long Id { get; set; }
    public Guid WarehouseId { get; set; }
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public long ChangeSeq { get; set; }
    public DateTimeOffset DeletedAt { get; set; }
}

public static class TombstoneTypes
{
    public const string Shelf = "SHELF";
    public const string Location = "LOCATION";
    /// <summary>Box bị xóa khi quản trị hoàn tác phiếu đã tạo ra nó.</summary>
    public const string Box = "BOX";
    /// <summary>Phiếu bị quản trị xóa (phiếu bị từ chối, hoàn tác phiếu cuối, dọn dữ liệu kho).</summary>
    public const string Receipt = "RECEIPT";
}

/// <summary>
/// Mã xác nhận 6 số gửi qua email cho thao tác nhạy cảm (đặt mật khẩu, khóa tài khoản, xóa dữ liệu).
/// Chỉ lưu HMAC của mã; dùng một lần, có hạn và giới hạn số lần nhập sai.
/// </summary>
public sealed class StepUpChallenge
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Action { get; set; } = "";
    public string TargetId { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}

public sealed class CatalogAuditLog
{
    public long Id { get; set; }
    public Guid WarehouseId { get; set; }
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public string Action { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset At { get; set; }
    public string DetailJson { get; set; } = "{}";
}

public sealed class ReconciliationRun
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public Guid? LocationId { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? BatchId { get; set; }
    public long Watermark { get; set; }
    public string Status { get; set; } = "DRAFT";
    public int Version { get; set; } = 1;
    public DateTimeOffset? SavedAt { get; set; }
    public Guid? SavedBy { get; set; }
    public int MatchedCount { get; set; }
    public int MismatchCount { get; set; }
    public int InsufficientCount { get; set; }
    public bool ScopeComplete { get; set; }
}

public sealed class ReconciliationItem
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string Kind { get; set; } = "";
    public Guid? BoxId { get; set; }
    public string? BoxCode { get; set; }
    public Guid? LocationId { get; set; }
    public string? LocationCode { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? ReceiptId { get; set; }
    public string? ReceiptNumber { get; set; }
    public int? ReferencePcs { get; set; }
    public int? ComputedPcs { get; set; }
    public int? DeltaPcs { get; set; }
    public string Result { get; set; } = "";
    public string Detail { get; set; } = "";
    public string? Cause { get; set; }
    public string? Note { get; set; }
    public string? Resolution { get; set; }
}

public sealed class ImportBatch
{
    public Guid Id { get; set; }
    public string SourceFileName { get; set; } = "";
    public string SourceChecksum { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Mode { get; set; } = "";
    public Guid? WarehouseId { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string SummaryJson { get; set; } = "{}";
    public Guid? OperationId { get; set; }
}

public sealed class ImportRow
{
    public long Id { get; set; }
    public Guid BatchId { get; set; }
    public string Sheet { get; set; } = "";
    public int RowNumber { get; set; }
    public string Classification { get; set; } = "";
    public string RawJson { get; set; } = "{}";
    public string? MappedJson { get; set; }
    public string? ErrorsJson { get; set; }
    public string Status { get; set; } = "";
}

/// <summary>
/// Nhật ký quản trị toàn hệ thống (đăng nhập, sản phẩm, tài khoản). Thay đổi kệ/tầng vẫn ghi ở <see cref="CatalogAuditLog"/>.
/// DetailJson chỉ chứa dữ liệu đã làm sạch: không bao giờ ghi mật khẩu, hash, token hay khóa ký.
/// </summary>
public sealed class AdminAuditLog
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? EntityLabel { get; set; }
    public Guid? WarehouseId { get; set; }
    public string Result { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
}
