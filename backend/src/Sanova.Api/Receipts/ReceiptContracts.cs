namespace Sanova.Api.Receipts;

/// <summary>
/// Operation bất biến gửi từ thiết bị. Actor do máy chủ xác định từ phiên.
/// Cùng operationId + cùng payload = trả kết quả đã có; payload khác = IDEMPOTENCY_PAYLOAD_MISMATCH.
/// </summary>
public sealed record ReceiptOperationRequest
{
    public Guid OperationId { get; init; }
    public int SchemaVersion { get; init; } = 1;
    public Guid WarehouseId { get; init; }
    public Guid ClientReceiptId { get; init; }
    public string LocalDisplayNumber { get; init; } = "";
    public string Type { get; init; } = "";
    public DateOnly BusinessDate { get; init; }
    public DateTimeOffset ClientCreatedAt { get; init; }
    public string Reason { get; init; } = "";
    public string? Note { get; init; }
    /// <summary>Bộ phận nhận (xuất) hoặc bộ phận trả (hoàn).</summary>
    public Guid? DepartmentId { get; init; }
    /// <summary>Hoàn hàng: nhân viên xác nhận hàng đã kiểm tra đủ điều kiện lên kệ (D02).</summary>
    public bool EligibilityConfirmed { get; init; }
    /// <summary>Bản thay thế của một operation đã bị từ chối/hủy có bảo đảm.</summary>
    public Guid? ReplacesOperationId { get; init; }
    /// <summary>Operation cha phải COMMITTED trước khi xử lý phiếu này.</summary>
    public List<Guid> DependsOnOperationIds { get; init; } = [];
    public List<ReceiptLineRequest> Lines { get; init; } = [];
}

public sealed record ReceiptLineRequest
{
    public Guid LineId { get; init; }
    public Guid? GroupId { get; init; }
    public Guid ProductId { get; init; }
    /// <summary>Nhập: ID box mới do client sinh. Xuất/điều chuyển/hoàn: ID box thực.</summary>
    public Guid? BoxId { get; init; }
    public string BoxCode { get; init; } = "";
    public BatchRequest? Batch { get; init; }
    public DateOnly? ShelvedDate { get; init; }
    public Guid? SourceLocationId { get; init; }
    public Guid? DestinationLocationId { get; init; }
    /// <summary>Quy cách snapshot tại lần nhận/đóng gói.</summary>
    public int PackSize { get; init; }
    /// <summary>PCS thực tế của dòng (không nhân quy cách cho dòng lẻ).</summary>
    public int ActualPcs { get; init; }
    public LinePrecondition? Precondition { get; init; }
    public Guid? OriginalIssueLineId { get; init; }
    public string? ReturnMode { get; init; }
    public ReturnContainerRequest? Container { get; init; }
    public string? Note { get; init; }
}

public sealed record BatchRequest
{
    public Guid BatchId { get; init; }
    public DateOnly ReceivedDate { get; init; }
    public string? ExternalBatchCode { get; init; }
    public DateOnly? ExpiryDate { get; init; }
}

/// <summary>Precondition: phiên bản box theo snapshot đã tải, hoặc operation cha cuối cùng đã chạm box.</summary>
public sealed record LinePrecondition
{
    public int? BoxVersion { get; init; }
    public Guid? AfterOperationId { get; init; }
}

public sealed record ReturnContainerRequest
{
    public string Kind { get; init; } = "";
    public Guid? BoxId { get; init; }
    public string? NewBoxCode { get; init; }
}

public sealed record OperationError(
    string Code,
    string Message,
    Guid? LineId = null,
    string? Field = null,
    Dictionary<string, string>? Params = null);

public sealed record AffectedBox(Guid BoxId, string BoxCode, Guid? LocationId, int OnShelfPcs, string State, int Version, Guid? LastOperationId);

/// <summary>Kết quả cuối cùng của operation; được lưu nguyên văn để trả lại cho lần gửi lặp.</summary>
public sealed record ReceiptOperationResponse
{
    public Guid OperationId { get; init; }
    public string Result { get; init; } = "";
    public Guid? ReceiptId { get; init; }
    public string LocalDisplayNumber { get; init; } = "";
    public string? ServerDisplayNumber { get; init; }
    public string ReceiptType { get; init; } = "";
    public DateOnly? BusinessDate { get; init; }
    public DateTimeOffset ServerReceivedAt { get; init; }
    public DateTimeOffset? CommittedAt { get; init; }
    public long? ChangeSeq { get; init; }
    public List<OperationError> Errors { get; init; } = [];
    public List<AffectedBox> AffectedBoxes { get; init; } = [];
}

public sealed record ReceiptLineDto(
    Guid Id,
    Guid ClientLineId,
    Guid? GroupId,
    int LineNo,
    Guid ProductId,
    string ProductCode,
    Guid? BoxId,
    string BoxCode,
    Guid? BatchId,
    DateOnly? ReceivedDate,
    DateOnly? ShelvedDate,
    Guid? SourceLocationId,
    string? SourceLocationCode,
    Guid? DestinationLocationId,
    string? DestinationLocationCode,
    int PackSize,
    int ActualPcs,
    string? ReturnMode,
    Guid? OriginalIssueLineId,
    Guid? SourceBoxId,
    string? ContainerKind,
    string? Note);

public sealed record ReceiptDto(
    Guid Id,
    Guid OperationId,
    Guid ClientReceiptId,
    string LocalDisplayNumber,
    string? ServerDisplayNumber,
    Guid WarehouseId,
    string Type,
    string Status,
    Guid CreatorId,
    string CreatorName,
    string CreatorCode,
    DateOnly BusinessDate,
    DateTimeOffset ClientCreatedAt,
    DateTimeOffset ServerReceivedAt,
    DateTimeOffset? CommittedAt,
    Guid? DepartmentId,
    string? DepartmentName,
    string Reason,
    string? Note,
    int TotalPcs,
    int LineCount,
    Guid? ReplacesOperationId,
    List<OperationError> Errors,
    long ChangeSeq,
    List<ReceiptLineDto>? Lines);
