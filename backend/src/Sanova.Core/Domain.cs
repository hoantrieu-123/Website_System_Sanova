namespace Sanova.Core;

/// <summary>Loại phiếu. Giá trị wire là chuỗi ổn định, không dịch.</summary>
public static class ReceiptTypes
{
    public const string Inbound = "INBOUND";
    public const string Issue = "ISSUE";
    public const string Transfer = "TRANSFER";
    public const string Return = "RETURN";

    public static readonly IReadOnlyList<string> All = [Inbound, Issue, Transfer, Return];

    public static bool IsValid(string? type) => type is Inbound or Issue or Transfer or Return;

    /// <summary>Tiền tố hiển thị mã phiếu: NK/XK/DC/HH.</summary>
    public static string DisplayPrefix(string type) => type switch
    {
        Inbound => "NK",
        Issue => "XK",
        Transfer => "DC",
        Return => "HH",
        _ => "PH",
    };
}

/// <summary>Vai trò theo kho. Mặc định hai vai trò loại trừ trong một kho.</summary>
public static class Roles
{
    public const string Employee = "EMPLOYEE";
    public const string TeamLeader = "TEAM_LEADER";
    public static bool IsValid(string? role) => role is Employee or TeamLeader;
}

/// <summary>Trạng thái vật lý của box theo dữ liệu máy chủ.</summary>
public static class BoxStates
{
    /// <summary>Box đang ở một vị trí trên kệ.</summary>
    public const string OnShelf = "ON_SHELF";
    /// <summary>Đã giao cho bộ phận (Pre-Packing/đóng gói lẻ); không còn là hàng trên kệ.</summary>
    public const string Issued = "ISSUED";
}

public static class MovementKinds
{
    public const string Receive = "RECEIVE";
    public const string Opening = "OPENING";
    public const string Issue = "ISSUE";
    public const string TransferOut = "TRANSFER_OUT";
    public const string TransferIn = "TRANSFER_IN";
    public const string Return = "RETURN";
}

/// <summary>Kết quả bền vững của một operation (idempotency).</summary>
public static class OperationResults
{
    public const string Committed = "COMMITTED";
    public const string Rejected = "REJECTED";
    public const string Processing = "PROCESSING";
}

/// <summary>Trạng thái phiếu máy chủ đã nhận. Phiếu REJECTED hiển thị "Cần xử lý" trên thiết bị.</summary>
public static class ReceiptStatuses
{
    public const string Synced = "SYNCED";
    public const string Rejected = "REJECTED";
}

public static class ReturnModes
{
    public const string FullBox = "FULL_BOX";
    public const string Loose = "LOOSE";
}

/// <summary>Container nhận hàng hoàn (D04).</summary>
public static class ContainerKinds
{
    /// <summary>Thùng gốc đang không ở vị trí nào trên kệ.</summary>
    public const string Original = "ORIGINAL";
    /// <summary>Gộp vào một thùng đang ở trên kệ (cùng sản phẩm/lô), không tăng chỗ.</summary>
    public const string Existing = "EXISTING";
    /// <summary>Thùng vật lý mới có mã riêng, liên kết nguồn.</summary>
    public const string New = "NEW";
}

public static class EventTypes
{
    public const string SavedOnDevice = "SAVED_ON_DEVICE";
    public const string Synced = "SYNCED";
    public const string Rejected = "REJECTED";
    public const string Cancelled = "CANCELLED";
}

public static class DepartmentKinds
{
    public const string PrePacking = "PRE_PACKING";
    public const string LoosePacking = "LOOSE_PACKING";
    public const string Other = "OTHER";
}

public static class AliasContexts
{
    public const string BoxPrefix = "BOX_PREFIX";
    public const string ShortCode = "SHORT_CODE";
    public const string LegacyName = "LEGACY_NAME";
}

/// <summary>Mã lỗi ổn định cho API và client; thông điệp được dịch theo mã.</summary>
public static class ErrorCodes
{
    public const string BoxCodeExists = "BOX_CODE_EXISTS";
    public const string BoxNotFound = "BOX_NOT_FOUND";
    public const string WrongWarehouse = "WRONG_WAREHOUSE";
    public const string SourceChanged = "SOURCE_CHANGED";
    public const string InsufficientStock = "INSUFFICIENT_STOCK";
    public const string LocationFull = "LOCATION_FULL";
    public const string LocationInactive = "LOCATION_INACTIVE";
    public const string LocationNotFound = "LOCATION_NOT_FOUND";
    public const string ProductNotAllowed = "PRODUCT_NOT_ALLOWED";
    public const string ProductNotFound = "PRODUCT_NOT_FOUND";
    public const string ProductMismatch = "PRODUCT_MISMATCH";
    public const string ReturnExceedsIssued = "RETURN_EXCEEDS_ISSUED";
    public const string OriginalIssueRequired = "ORIGINAL_ISSUE_REQUIRED";
    public const string IssueLineNotFound = "ISSUE_LINE_NOT_FOUND";
    public const string VersionConflict = "VERSION_CONFLICT";
    public const string DependencyNotCommitted = "DEPENDENCY_NOT_COMMITTED";
    public const string DependencyRejected = "DEPENDENCY_REJECTED";
    public const string IdempotencyPayloadMismatch = "IDEMPOTENCY_PAYLOAD_MISMATCH";
    public const string Forbidden = "FORBIDDEN";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string SessionExpired = "SESSION_EXPIRED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string AccountTemporarilyLocked = "ACCOUNT_TEMPORARILY_LOCKED";
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string InvalidBoxCode = "INVALID_BOX_CODE";
    public const string BoxPrefixMismatch = "BOX_PREFIX_MISMATCH";
    public const string BoxNumberOutOfRange = "BOX_NUMBER_OUT_OF_RANGE";
    public const string DuplicateBoxInReceipt = "DUPLICATE_BOX_IN_RECEIPT";
    public const string TooManyLines = "TOO_MANY_LINES";
    public const string LinesRequired = "LINES_REQUIRED";
    public const string InvalidQuantity = "INVALID_QUANTITY";
    public const string PcsExceedsPackSize = "PCS_EXCEEDS_PACK_SIZE";
    public const string InvalidDate = "INVALID_DATE";
    public const string ReasonRequired = "REASON_REQUIRED";
    public const string DepartmentRequired = "DEPARTMENT_REQUIRED";
    public const string SameLocation = "SAME_LOCATION";
    public const string BoxNotOnShelf = "BOX_NOT_ON_SHELF";
    public const string FullBoxNotAvailable = "FULL_BOX_NOT_AVAILABLE";
    public const string ContainerOnShelf = "CONTAINER_ON_SHELF";
    public const string ContainerMismatch = "CONTAINER_MISMATCH";
    public const string ContainerOverflow = "CONTAINER_OVERFLOW";
    public const string ContainerLocationMismatch = "CONTAINER_LOCATION_MISMATCH";
    public const string QualityConfirmationRequired = "QUALITY_CONFIRMATION_REQUIRED";
    public const string ReplacementNotAllowed = "REPLACEMENT_NOT_ALLOWED";
    public const string OriginalAlreadyReplaced = "ORIGINAL_ALREADY_REPLACED";
    public const string CancelledByOwner = "CANCELLED_BY_OWNER";
    public const string NotFound = "NOT_FOUND";
    public const string SnapshotChanged = "SNAPSHOT_CHANGED";
    public const string CodeExists = "CODE_EXISTS";
    public const string CapacityBelowOccupancy = "CAPACITY_BELOW_OCCUPANCY";
    public const string LocationOccupied = "LOCATION_OCCUPIED";
    public const string ShelfInUse = "SHELF_IN_USE";
    public const string BatchMismatch = "BATCH_MISMATCH";
    public const string UnsupportedSchemaVersion = "UNSUPPORTED_SCHEMA_VERSION";
    public const string InvalidBusinessDate = "INVALID_BUSINESS_DATE";
    public const string RateLimited = "RATE_LIMITED";
    public const string InsufficientData = "INSUFFICIENT_DATA";
    public const string OperationInProgress = "OPERATION_IN_PROGRESS";
    public const string BoxMismatch = "BOX_MISMATCH";
    public const string InternalError = "INTERNAL_ERROR";
    /// <summary>Không bỏ/khóa quản trị hệ thống đang hoạt động cuối cùng.</summary>
    public const string LastAdmin = "LAST_ADMIN";
    /// <summary>Thao tác không được tự áp dụng lên chính tài khoản đang đăng nhập.</summary>
    public const string SelfActionNotAllowed = "SELF_ACTION_NOT_ALLOWED";
    /// <summary>Thao tác nhạy cảm cần mã xác nhận 6 số gửi qua email (header X-Step-Up).</summary>
    public const string StepUpRequired = "STEP_UP_REQUIRED";
    public const string StepUpInvalid = "STEP_UP_INVALID";
    public const string StepUpExpired = "STEP_UP_EXPIRED";
    /// <summary>Máy chủ chưa cấu hình hoặc không gửi được email mã xác nhận.</summary>
    public const string StepUpUnavailable = "STEP_UP_UNAVAILABLE";
    /// <summary>Dữ liệu đã được dùng (có box, phiếu...) nên không xóa được.</summary>
    public const string InUse = "IN_USE";
    /// <summary>Không xóa/hoàn tác được phiếu: đã có phiếu sau, đã có phiếu hoàn, vị trí đầy...</summary>
    public const string NotDeletable = "NOT_DELETABLE";
    /// <summary>Mã kho gõ lại để xác nhận không khớp.</summary>
    public const string ConfirmationMismatch = "CONFIRMATION_MISMATCH";
}
