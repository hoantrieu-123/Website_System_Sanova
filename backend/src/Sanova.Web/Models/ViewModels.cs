using Sanova.Web.Api;

namespace Sanova.Web.Models;

// ============================================================ dùng chung
public sealed record ProblemViewModel(string Title, string Message, string? CorrelationId, bool Offline, int Status)
{
    public static ProblemViewModel From(ApiException e) => e switch
    {
        { IsNetwork: true } => new("Không kết nối được máy chủ API", e.Message, null, true, 503),
        { Status: 403 } => new("Bạn không có quyền xem mục này", e.Message, e.CorrelationId, false, 403),
        { Status: 404 } => new("Không tìm thấy dữ liệu", "Dữ liệu không tồn tại hoặc không thuộc kho đang chọn.", e.CorrelationId, false, 404),
        _ => new("Không tải được dữ liệu", e.Message, e.CorrelationId, false, e.Status),
    };
}

public sealed record PagerModel(string? NextUrl, string? FirstUrl);
public sealed record ProductCellModel(string? Code, string? Sub, int Size = 40);
public sealed record UsageModel(int Used, int Total);

/// <summary>Lỗi theo trường của biểu mẫu (khóa = tên trường API, ví dụ canonicalCode).</summary>
public sealed class FormErrors : Dictionary<string, string>
{
    public FormErrors() : base(StringComparer.OrdinalIgnoreCase) { }
    public string? Of(string field) => TryGetValue(field, out var v) ? v : null;
    public void AddApi(ApiException e)
    {
        foreach (var f in e.Fields) this[f] = e.Message;
    }
}

// ============================================================ đăng nhập
public sealed class LoginViewModel
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
    public string? Notice { get; set; }
    public string? Error { get; set; }
    public FormErrors Errors { get; } = new();
}

// ============================================================ tổng quan, tồn kho
public sealed record OverviewViewModel(Overview Data, List<Receipt>? Recent, string? RecentError);

public sealed record StockViewModel(
    StockResponse Data, string GroupBy, string? Q, Guid? ProductId, Guid? ShelfId, List<ProductDto> Products, List<ShelfOverview> Shelves);

// ============================================================ sản phẩm
public sealed class ProductForm
{
    public string CanonicalCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string BoxPrefix { get; set; } = "";
    public string ShortCode { get; set; } = "";
    public string DefaultPackSize { get; set; } = "48";
    public string SortOrder { get; set; } = "";
    public bool Active { get; set; } = true;
    public int Version { get; set; }
    public bool Confirmed { get; set; }
}

public sealed class ProductsViewModel
{
    public required List<AdminProduct> Products { get; init; }
    public string Status { get; init; } = "all";
    public ProductForm? Form { get; set; }
    public AdminProduct? Editing { get; set; }
    public FormErrors Errors { get; } = new();
    public string? FormError { get; set; }
    public bool AskDeactivate { get; set; }
    /// <summary>Hộp thoại xóa sản phẩm: mức sử dụng (chỉ xóa được khi chưa có box/phiếu) và bước nhập mã xác nhận.</summary>
    public ProductUsage? Deleting { get; set; }
    public StepUpViewModel? StepUp { get; set; }
}

// ============================================================ kệ
public sealed class ShelfForm
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public int Version { get; set; }
}

public sealed class TierForm
{
    public string TierCode { get; set; } = "";
    public string TierName { get; set; } = "";
    public string Capacity { get; set; } = "24";
    public bool Active { get; set; } = true;
    public List<Guid> Allowed { get; set; } = [];
    public int Version { get; set; }
}

public sealed class ShelvesViewModel
{
    public required List<ShelfOverview> Shelves { get; init; }
    public required IReadOnlyList<WarehouseAccess> Warehouses { get; init; }
    public string Filter { get; init; } = "active";
    public ShelfForm? AddForm { get; set; }
    public FormErrors Errors { get; } = new();
    public string? FormError { get; set; }
}

public sealed class ShelfDetailViewModel
{
    public required ShelfOverview Shelf { get; init; }
    public required List<ProductDto> Products { get; init; }
    public ShelfForm? EditForm { get; set; }
    public TierForm? TierForm { get; set; }
    public ShelfTier? EditingTier { get; set; }
    public bool ConfirmDelete { get; set; }
    public StepUpViewModel? StepUp { get; set; }
    public FormErrors Errors { get; } = new();
    public string? FormError { get; set; }
    public string NextTierCode => (Shelf.Tiers.Select(t => int.TryParse(t.TierCode, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1).ToString();
    public string ProductCode(Guid id) => Products.FirstOrDefault(p => p.Id == id)?.CanonicalCode ?? "?";
}

public sealed record LabelItem(LocationLabel Label, string ImageDataUri);
public sealed record LabelsViewModel(ShelfOverview Shelf, List<LabelItem> Labels);

// ============================================================ box
public sealed record BoxesViewModel(
    List<BoxDto> Items, PagerModel Pager, BoxFilter Filter, List<ProductDto> Products, List<ShelfOverview> Shelves,
    IReadOnlyDictionary<Guid, string> LocationCodes, BulkDeleteViewModel? Bulk = null);

public sealed record BoxDetailViewModel(BoxDetail Data);

// ============================================================ phiếu
public sealed record ReceiptsViewModel(
    List<Receipt> Items, PagerModel Pager, ReceiptFilter Filter, List<ProductDto> Products, List<DeviceUser> People, BulkDeleteViewModel? Bulk = null);

/// <summary>
/// Tham số query của hộp thoại xóa nhiều phiếu trên danh sách phiếu/box: delete=bulk, ids/boxIds (ô đánh dấu lặp lại hoặc nối bằng dấu phẩy),
/// challenge/sentTo/exp sau khi xin mã. Gắn theo tên thuộc tính, không tiền tố.
/// </summary>
public sealed class BulkDeleteQuery
{
    public string? Delete { get; set; }
    public string[]? Ids { get; set; }
    public string[]? BoxIds { get; set; }
    public string? Challenge { get; set; }
    public string? SentTo { get; set; }
    public string? Exp { get; set; }
}

/// <summary>
/// Hộp thoại xóa nhiều phiếu (mở bằng ?delete=bulk&amp;ids=…, hoặc &amp;boxIds=… từ danh sách box). Preview null khi không xem trước được (Error).
/// BackUrl: danh sách đang xem (giữ bộ lọc), dùng cho nút Hủy và sau khi xóa. Selected: dòng đánh dấu sẵn trên danh sách phía sau.
/// </summary>
public sealed record BulkDeleteViewModel(BulkReceiptDeletion? Preview, StepUpViewModel StepUp, List<Guid> ReceiptIds, List<Guid> BoxIds, string BackUrl,
    string? Error)
{
    public bool ForBoxes => BoxIds.Count > 0;
    public IReadOnlySet<Guid> Selected => (ForBoxes ? BoxIds : ReceiptIds).ToHashSet();
}

/// <summary>Deletion/StepUp: hộp thoại xóa phiếu (xóa phiếu bị từ chối hoặc hoàn tác phiếu cuối) khi mở bằng ?delete=1.</summary>
public sealed record ReceiptDetailViewModel(Receipt Receipt, List<ReceiptEvent>? Events, bool Replaced, ReceiptDeletion? Deletion = null,
    StepUpViewModel? StepUp = null, string? DeleteError = null);

// ============================================================ thông báo
public sealed record NotificationsViewModel(NotificationPage Page, PagerModel Pager, NotificationFilter Filter, List<DeviceUser> People);

/// <summary>Một thông báo: Compact = trong bảng thông báo của chuông; còn lại = dòng ở trang /notifications.</summary>
public sealed record NotificationItemModel(ReceiptEvent Event, string TimeZone, string Today, bool Compact);

// ============================================================ đối soát
public sealed class ReconCreateForm
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public Guid? ProductId { get; set; }
    public Guid? LocationId { get; set; }
}

public sealed class ReconListViewModel
{
    public required List<ReconRun> Runs { get; init; }
    public ReconCreateForm? Form { get; set; }
    public List<ProductDto> Products { get; set; } = [];
    public List<ShelfOverview> Shelves { get; set; } = [];
    public string? FormError { get; set; }
}

public sealed class ReconNoteInput
{
    public Guid ItemId { get; set; }
    public string? Cause { get; set; }
    public string? Note { get; set; }
    public string? Resolution { get; set; }
}

public sealed class ReconSaveForm
{
    public int Version { get; set; }
    public List<ReconNoteInput> Notes { get; set; } = [];
}

public sealed record ReconDetailViewModel(ReconRun Run, string? ResultFilter, string? Error);

// ============================================================ báo cáo
public sealed record ReportsViewModel(
    string Tab, string From, string To, Guid? ProductId, string Today, List<ProductDto> Products,
    ShelfStockReport? Stock, MovementReport? Daily, bool ValidRange);

// ============================================================ tiếp nhận thiết bị
public sealed record IntakeViewModel(
    IntakePage? Data, PagerModel Pager, IntakeFilter Filter, string? OperationInput, string? OperationError, List<DeviceUser> Devices);

// ============================================================ tài khoản
public sealed class RoleInput
{
    public Guid WarehouseId { get; set; }
    public string? Role { get; set; }
}

public sealed class UserForm
{
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string EmployeeCode { get; set; } = "";
    public string Password { get; set; } = "";
    public bool IsAdmin { get; set; }
    public List<RoleInput> Roles { get; set; } = [];
    public int Version { get; set; }
    public bool Confirmed { get; set; }
}

public sealed class PasswordForm
{
    public string Password { get; set; } = "";
    public string Confirm { get; set; } = "";
    public int Version { get; set; }
}

public sealed class UsersViewModel
{
    public StepUpViewModel? StepUp { get; set; }
    public required List<AdminUser> Users { get; init; }
    public required IReadOnlyList<WarehouseAccess> Warehouses { get; init; }
    public string? Q { get; init; }
    public Guid Me { get; init; }
    public UserForm? Form { get; set; }
    public AdminUser? Editing { get; set; }
    public bool AskAdminChange { get; set; }
    public AdminUser? Locking { get; set; }
    public AdminUser? Resetting { get; set; }
    public FormErrors Errors { get; } = new();
    public string? FormError { get; set; }
}

// ============================================================ nhật ký
public sealed record AuditViewModel(List<AuditEntry> Items, PagerModel Pager, AuditFilter Filter, IReadOnlyList<WarehouseAccess> Warehouses);

// ============================================================ mã xác nhận email
/// <summary>
/// Bước nhập mã xác nhận trong hộp thoại thao tác nhạy cảm. Chưa có ChallengeId: chỉ có nút "Gửi mã xác nhận" (formaction = CodeAction).
/// Có rồi: ô nhập 6 số, nút xác nhận (mặc định khi nhấn Enter) và "Gửi lại mã".
/// </summary>
public sealed record StepUpViewModel(string CodeAction, string ConfirmText, string CancelUrl, Guid? ChallengeId = null, string? SentTo = null,
    DateTimeOffset? ExpiresAt = null, string? Error = null, bool Danger = true, bool CanConfirm = true)
{
    public bool HasChallenge => ChallengeId is not null;
}

// ============================================================ kho (quản trị)
public sealed class WarehousesViewModel
{
    public required List<AdminWarehouse> Warehouses { get; init; }
    public AdminWarehouse? Deleting { get; set; }
    public AdminWarehouse? Purging { get; set; }
    public string? ConfirmCode { get; set; }
    public StepUpViewModel? StepUp { get; set; }
    public string? FormError { get; set; }
}
