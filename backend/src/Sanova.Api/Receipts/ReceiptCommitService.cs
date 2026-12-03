using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Npgsql;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Receipts;

public sealed record CommitOutcome(int StatusCode, ReceiptOperationResponse? Response, ApiException? Error)
{
    public static CommitOutcome Final(ReceiptOperationResponse response) => new(StatusCodes.Status200OK, response, null);
    public static CommitOutcome Fail(ApiException error) => new(error.Status, null, error);
}

internal sealed class CommitContext
{
    public required UserContext User { get; init; }
    public required ReceiptOperationRequest Request { get; init; }
    public required DateTimeOffset Now { get; init; }
    public required string Origin { get; init; }
    public Warehouse Warehouse { get; set; } = null!;
    public Dictionary<Guid, Product> Products { get; set; } = [];
    public Dictionary<Guid, Location> Locations { get; } = [];
    public Dictionary<Guid, HashSet<Guid>> Rules { get; } = [];
    public ReceiptOperationResponse? Response { get; set; }
}

/// <summary>
/// Commit một phiếu nguyên vẹn trong một transaction PostgreSQL:
/// 1) khóa operationId bằng bản ghi PROCESSING (unique) → chống xử lý lặp đồng thời;
/// 2) khóa dòng xuất → box → chỗ vị trí theo thứ tự ổn định (FOR UPDATE);
/// 3) kiểm tra toàn bộ dòng; lỗi bất kỳ → rollback về savepoint, lưu kết quả REJECTED bền vững;
/// 4) ghi phiếu, dòng, movement (append-only), số dư box, chỗ, sự kiện và kết quả idempotency cùng lúc.
/// </summary>
public sealed class ReceiptCommitService(
    SanovaDbContext db,
    TimeProvider clock,
    IOptions<SanovaOptions> options,
    ILogger<ReceiptCommitService> log)
{
    public const string OriginApp = "APP";
    public const string OriginImport = "IMPORT";
    private readonly SanovaOptions _o = options.Value;

    public async Task<CommitOutcome> CommitAsync(UserContext user, ReceiptOperationRequest req, CancellationToken ct, string origin = OriginApp)
    {
        if (req.OperationId == Guid.Empty) return CommitOutcome.Fail(ApiException.Validation("operationId là bắt buộc."));
        if (req.WarehouseId == Guid.Empty) return CommitOutcome.Fail(ApiException.Validation("warehouseId là bắt buộc."));
        if (req.SchemaVersion != 1)
            return CommitOutcome.Fail(new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.UnsupportedSchemaVersion, "Phiên bản dữ liệu phiếu không được hỗ trợ."));
        if (!ReceiptTypes.IsValid(req.Type)) return CommitOutcome.Fail(ApiException.Validation("Loại phiếu không hợp lệ."));
        if (req.Lines is null || req.DependsOnOperationIds is null) return CommitOutcome.Fail(ApiException.Validation("Thiếu danh sách dòng."));
        if (!user.IsEmployee(req.WarehouseId)) return CommitOutcome.Fail(ApiException.Forbidden());

        db.ChangeTracker.Clear();
        var hash = Json.Hash(req);
        var existing = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OperationId == req.OperationId, ct);
        if (existing is not null) return Replay(user, existing, hash);

        // Phụ thuộc chưa đạt: KHÔNG lưu kết quả; thiết bị giữ phiếu chờ và gửi lại đúng ID/payload sau.
        foreach (var dep in req.DependsOnOperationIds.Distinct())
        {
            var d = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OperationId == dep, ct);
            if (d is not null && d.OwnerId != user.UserId) return CommitOutcome.Fail(ApiException.Forbidden());
            if (d is null || d.Result == OperationResults.Processing)
                return CommitOutcome.Fail(ApiException.Conflict(ErrorCodes.DependencyNotCommitted,
                    "Phiếu phụ thuộc chưa được máy chủ áp dụng. Phiếu này vẫn được giữ chờ.", new { dependsOn = dep }));
            if (d.Result == OperationResults.Rejected)
                return CommitOutcome.Fail(ApiException.Conflict(ErrorCodes.DependencyRejected,
                    "Phiếu phụ thuộc đã bị từ chối; phiếu này không thể áp dụng như đã lập.", new { dependsOn = dep }));
        }
        if (req.ReplacesOperationId is { } original)
        {
            var o = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(x => x.OperationId == original, ct);
            if (o is not null && o.OwnerId != user.UserId) return CommitOutcome.Fail(ApiException.Forbidden());
            if (o is null || o.Result == OperationResults.Processing)
                return CommitOutcome.Fail(ApiException.Conflict(ErrorCodes.DependencyNotCommitted,
                    "Bản gốc chưa có kết quả cuối cùng; chưa thể áp dụng bản thay thế.", new { replacesOperationId = original }));
        }

        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        db.SyncOperations.Add(new SyncOperation
        {
            OperationId = req.OperationId,
            OwnerId = user.UserId,
            WarehouseId = req.WarehouseId,
            PayloadHash = hash,
            ReceiptType = req.Type,
            Result = OperationResults.Processing,
            PayloadJson = Json.Serialize(req),
            ReceivedAt = now,
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // Một request khác cùng operationId vừa hoàn tất: trả đúng kết quả đã lưu.
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var again = await db.SyncOperations.AsNoTracking().FirstAsync(o => o.OperationId == req.OperationId, ct);
            return Replay(user, again, hash);
        }

        await tx.CreateSavepointAsync("work", ct);
        var c = new CommitContext { User = user, Request = req, Now = now, Origin = origin };
        List<OperationError> errors;
        try
        {
            errors = await ValidateAndApplyAsync(c, ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            errors = await DescribeUniqueViolationAsync(c, ex, ct);
        }

        ReceiptOperationResponse response;
        if (errors.Count > 0)
        {
            await tx.RollbackToSavepointAsync("work", ct);
            db.ChangeTracker.Clear();
            response = await PersistRejectionAsync(c, errors, ct);
        }
        else
        {
            response = c.Response!;
        }

        var responseJson = Json.Serialize(response);
        await db.SyncOperations.Where(o => o.OperationId == req.OperationId).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.Result, response.Result)
            .SetProperty(o => o.ResponseJson, responseJson)
            .SetProperty(o => o.ReceiptId, response.ReceiptId)
            .SetProperty(o => o.CompletedAt, now), ct);
        await tx.CommitAsync(ct);
        log.LogInformation("Operation {OperationId} {Type} by {UserId}: {Result} ({ErrorCount} errors)",
            req.OperationId, req.Type, user.UserId, response.Result, response.Errors.Count);
        return CommitOutcome.Final(response);
    }

    public async Task<ReceiptOperationResponse?> GetResultAsync(UserContext user, Guid operationId, CancellationToken ct)
    {
        var op = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OperationId == operationId, ct);
        if (op is null || op.Result == OperationResults.Processing || op.ResponseJson is null) return null;
        if (op.OwnerId != user.UserId) throw ApiException.Forbidden();
        return Json.Deserialize<ReceiptOperationResponse>(op.ResponseJson);
    }

    /// <summary>
    /// Hủy có bảo đảm: nếu máy chủ chưa có kết quả, ghi REJECTED (CANCELLED_BY_OWNER) để operationId không bao giờ commit về sau.
    /// Nếu đã có kết quả (kể cả COMMITTED), trả kết quả đó.
    /// </summary>
    public async Task<ReceiptOperationResponse> CancelAsync(UserContext user, Guid operationId, Guid warehouseId, CancellationToken ct)
    {
        if (!user.IsEmployee(warehouseId)) throw ApiException.Forbidden();
        var existing = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OperationId == operationId, ct);
        if (existing is not null) return ExistingResult(user, existing);

        var now = clock.GetUtcNow();
        var response = new ReceiptOperationResponse
        {
            OperationId = operationId,
            Result = OperationResults.Rejected,
            ServerReceivedAt = now,
            Errors = [new OperationError(ErrorCodes.CancelledByOwner, "Đã hủy có bảo đảm: operation này sẽ không được áp dụng.")],
        };
        db.SyncOperations.Add(new SyncOperation
        {
            OperationId = operationId,
            OwnerId = user.UserId,
            WarehouseId = warehouseId,
            Result = OperationResults.Rejected,
            ResponseJson = Json.Serialize(response),
            ReceivedAt = now,
            CompletedAt = now,
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return response;
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            var again = await db.SyncOperations.AsNoTracking().FirstAsync(o => o.OperationId == operationId, ct);
            return ExistingResult(user, again);
        }
    }

    private static ReceiptOperationResponse ExistingResult(UserContext user, SyncOperation op)
    {
        if (op.OwnerId != user.UserId) throw ApiException.Forbidden();
        if (op.ResponseJson is null)
            throw ApiException.Conflict(ErrorCodes.OperationInProgress, "Operation đang được xử lý. Kiểm tra lại sau.");
        return Json.Deserialize<ReceiptOperationResponse>(op.ResponseJson)!;
    }

    private static CommitOutcome Replay(UserContext user, SyncOperation op, string hash)
    {
        if (op.OwnerId != user.UserId) return CommitOutcome.Fail(ApiException.Forbidden());
        if (op.PayloadHash is not null && op.PayloadHash != hash)
            return CommitOutcome.Fail(ApiException.Conflict(ErrorCodes.IdempotencyPayloadMismatch,
                "Mã operation đã được dùng cho nội dung khác. Không gửi lại cùng mã với nội dung đã sửa."));
        if (op.ResponseJson is null || op.Result == OperationResults.Processing)
            return CommitOutcome.Fail(ApiException.Conflict(ErrorCodes.OperationInProgress, "Operation đang được xử lý. Kiểm tra lại sau."));
        return CommitOutcome.Final(Json.Deserialize<ReceiptOperationResponse>(op.ResponseJson)!);
    }

    // ------------------------------------------------------------------ validation + apply

    private async Task<List<OperationError>> ValidateAndApplyAsync(CommitContext c, CancellationToken ct)
    {
        var req = c.Request;
        var errors = new List<OperationError>();
        c.Warehouse = await db.Warehouses.AsNoTracking().FirstAsync(w => w.Id == req.WarehouseId, ct);
        var today = BusinessCalendar.ToBusinessDate(c.Now, c.Warehouse.BusinessTimeZone);

        if (req.Lines.Count == 0) errors.Add(Err(ErrorCodes.LinesRequired, "Phiếu chưa có dòng hàng."));
        if (req.Lines.Count > _o.MaxLinesPerReceipt)
            errors.Add(Err(ErrorCodes.TooManyLines, $"Phiếu vượt giới hạn {_o.MaxLinesPerReceipt} dòng.", null, "lines", ("max", _o.MaxLinesPerReceipt)));
        // Phiếu nhập: lý do không bắt buộc (yêu cầu 19/11/2026); các phiếu khác vẫn phải có lý do.
        var reasonRequired = req.Type != ReceiptTypes.Inbound;
        if ((reasonRequired && string.IsNullOrWhiteSpace(req.Reason)) || req.Reason is { Length: > 500 })
            errors.Add(Err(ErrorCodes.ReasonRequired, "Nhập lý do (tối đa 500 ký tự).", null, "reason"));
        if (req.Note is { Length: > 1000 }) errors.Add(Err(ErrorCodes.ValidationFailed, "Ghi chú quá dài.", null, "note"));
        if (req.BusinessDate == default || req.BusinessDate > today)
            errors.Add(Err(ErrorCodes.InvalidBusinessDate, "Ngày nghiệp vụ không hợp lệ (không được sau ngày kho hiện tại).", null, "businessDate",
                ("today", today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));

        if (req.ReplacesOperationId is { } original)
        {
            var o = await db.SyncOperations.AsNoTracking().FirstAsync(x => x.OperationId == original, ct);
            if (o.Result != OperationResults.Rejected)
                errors.Add(Err(ErrorCodes.ReplacementNotAllowed, "Chỉ lập bản thay thế khi bản gốc đã bị từ chối hoặc đã hủy có bảo đảm. Bản gốc đã được áp dụng."));
            else if (await db.Receipts.AnyAsync(r => r.ReplacesOperationId == original && r.Status == ReceiptStatuses.Synced, ct))
                errors.Add(Err(ErrorCodes.OriginalAlreadyReplaced, "Bản gốc đã có một bản thay thế được áp dụng."));
        }

        var lineIds = new HashSet<Guid>();
        foreach (var l in req.Lines)
        {
            if (l.LineId == Guid.Empty || !lineIds.Add(l.LineId))
                errors.Add(Err(ErrorCodes.ValidationFailed, "lineId thiếu hoặc bị trùng trong phiếu.", l.LineId == Guid.Empty ? null : l.LineId, "lineId"));
            if (l.ActualPcs <= 0 || l.ActualPcs > 100_000)
                errors.Add(Err(ErrorCodes.InvalidQuantity, "PCS phải là số nguyên lớn hơn 0.", l.LineId, "actualPcs"));
            if (l.Note is { Length: > 500 }) errors.Add(Err(ErrorCodes.ValidationFailed, "Ghi chú dòng quá dài.", l.LineId, "note"));
        }
        if (errors.Count > 0) return errors;

        var productIds = req.Lines.Select(l => l.ProductId).Distinct().ToList();
        c.Products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        return req.Type switch
        {
            ReceiptTypes.Inbound => await ApplyInboundAsync(c, errors, ct),
            ReceiptTypes.Issue => await ApplyIssueAsync(c, errors, ct),
            ReceiptTypes.Transfer => await ApplyTransferAsync(c, errors, ct),
            ReceiptTypes.Return => await ApplyReturnAsync(c, errors, ct),
            _ => [Err(ErrorCodes.ValidationFailed, "Loại phiếu không hợp lệ.")],
        };
    }

    private async Task<List<OperationError>> ApplyInboundAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        var wid = req.WarehouseId;
        var codes = new Dictionary<Guid, BoxCode>();
        var seenCodes = new HashSet<string>();
        foreach (var l in req.Lines)
        {
            if (!c.Products.TryGetValue(l.ProductId, out var p) || !p.Active)
            {
                errors.Add(Err(ErrorCodes.ProductNotFound, "Sản phẩm không có trong danh mục.", l.LineId, "productId"));
                continue;
            }
            var parsed = BoxCode.Parse(l.BoxCode);
            if (!parsed.Ok)
            {
                errors.Add(Err(parsed.ErrorCode!, $"Mã box \"{l.BoxCode}\" không hợp lệ.", l.LineId, "boxCode", ("code", l.BoxCode)));
                continue;
            }
            if (parsed.Code.Prefix != p.BoxPrefix)
            {
                errors.Add(Err(ErrorCodes.BoxPrefixMismatch, $"Mã {parsed.Code} không đúng tiền tố {p.BoxPrefix} của {p.CanonicalCode}.",
                    l.LineId, "boxCode", ("code", parsed.Code.Value), ("expectedPrefix", p.BoxPrefix)));
                continue;
            }
            if (!seenCodes.Add(parsed.Code.Value))
            {
                errors.Add(Err(ErrorCodes.DuplicateBoxInReceipt, $"Mã {parsed.Code} xuất hiện hai lần trong phiếu.", l.LineId, "boxCode", ("code", parsed.Code.Value)));
                continue;
            }
            if (l.PackSize <= 0 || l.PackSize > 10_000)
                errors.Add(Err(ErrorCodes.InvalidQuantity, "Quy cách (PCS/box) phải lớn hơn 0.", l.LineId, "packSize"));
            else if (l.ActualPcs > l.PackSize)
                errors.Add(Err(ErrorCodes.PcsExceedsPackSize, $"PCS thực nhận ({l.ActualPcs}) vượt quy cách {l.PackSize} PCS/box.", l.LineId, "actualPcs"));
            if (l.Batch is null || l.Batch.BatchId == Guid.Empty || l.Batch.ReceivedDate == default)
                errors.Add(Err(ErrorCodes.InvalidDate, "Thiếu ngày nhập lô.", l.LineId, "receivedDate"));
            else if (l.Batch.ReceivedDate > req.BusinessDate)
                errors.Add(Err(ErrorCodes.InvalidDate, "Ngày nhập lô không được sau ngày phiếu.", l.LineId, "receivedDate"));
            if (l.ShelvedDate is null)
                errors.Add(Err(ErrorCodes.InvalidDate, "Thiếu ngày lên kệ.", l.LineId, "shelvedDate"));
            else if ((l.Batch is not null && l.ShelvedDate < l.Batch.ReceivedDate) || l.ShelvedDate > req.BusinessDate)
                errors.Add(Err(ErrorCodes.InvalidDate, "Ngày lên kệ phải từ ngày nhập lô đến ngày phiếu.", l.LineId, "shelvedDate"));
            if (l.DestinationLocationId is null)
                errors.Add(Err(ErrorCodes.LocationNotFound, "Chọn kệ và tầng nhận.", l.LineId, "destinationLocationId"));
            codes[l.LineId] = parsed.Code;
        }
        if (errors.Count > 0) return errors;

        var codeValues = codes.Values.Select(v => v.Value).ToList();
        var existingCodes = await db.Boxes.AsNoTracking()
            .Where(b => b.WarehouseId == wid && codeValues.Contains(b.BoxCode))
            .Select(b => b.BoxCode).ToListAsync(ct);
        foreach (var code in existingCodes)
        {
            var line = req.Lines.First(x => codes[x.LineId].Value == code);
            errors.Add(Err(ErrorCodes.BoxCodeExists, $"Mã {code} đã tồn tại trong kho.", line.LineId, "boxCode", ("code", code)));
        }
        var newIds = req.Lines.Where(l => l.BoxId is not null).Select(l => l.BoxId!.Value).ToList();
        if (newIds.Count > 0 && await db.Boxes.AnyAsync(b => newIds.Contains(b.Id), ct))
            errors.Add(Err(ErrorCodes.BoxCodeExists, "Định danh box mới đã tồn tại."));

        var batchIds = req.Lines.Select(l => l.Batch!.BatchId).Distinct().ToList();
        var batches = await db.Batches.AsNoTracking().Where(b => batchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        foreach (var l in req.Lines)
        {
            if (batches.TryGetValue(l.Batch!.BatchId, out var existingBatch) &&
                (existingBatch.WarehouseId != wid || existingBatch.ProductId != l.ProductId || existingBatch.ReceivedDate != l.Batch.ReceivedDate))
                errors.Add(Err(ErrorCodes.BatchMismatch, "Lô đã chọn không khớp sản phẩm/kho/ngày nhập lô.", l.LineId, "batch"));
        }
        foreach (var g in req.Lines.GroupBy(l => l.Batch!.BatchId))
        {
            if (g.Select(l => (l.ProductId, l.Batch!.ReceivedDate)).Distinct().Count() > 1)
                errors.Add(Err(ErrorCodes.BatchMismatch, "Một lô chỉ thuộc một sản phẩm và một ngày nhập lô.", g.First().LineId, "batch"));
        }

        var locIds = req.Lines.Select(l => l.DestinationLocationId!.Value).Distinct().ToArray();
        var occupancy = await LockOccupancyAsync(locIds, ct);
        await LoadLocationsAsync(c, locIds, ct);
        foreach (var l in req.Lines) CheckDestination(c, errors, l, l.DestinationLocationId!.Value, l.ProductId);
        var slotDelta = req.Lines.GroupBy(l => l.DestinationLocationId!.Value).ToDictionary(g => g.Key, g => g.Count());
        CheckCapacity(c, errors, slotDelta, occupancy);
        if (errors.Count > 0) return errors;

        // ---- ghi
        var seq = await NextChangeSeqAsync(wid, ct);
        var receipt = NewReceipt(c, ReceiptStatuses.Synced, seq);
        receipt.ServerDisplayNumber = await NextDisplayNumberAsync(c, ct);
        receipt.CommittedAt = c.Now;
        db.Receipts.Add(receipt);

        foreach (var bid in batchIds.Where(id => !batches.ContainsKey(id)))
        {
            var src = req.Lines.First(l => l.Batch!.BatchId == bid).Batch!;
            var productId = req.Lines.First(l => l.Batch!.BatchId == bid).ProductId;
            db.Batches.Add(new Batch
            {
                Id = bid,
                WarehouseId = wid,
                ProductId = productId,
                ReceivedDate = src.ReceivedDate,
                ExternalBatchCode = string.IsNullOrWhiteSpace(src.ExternalBatchCode) ? null : src.ExternalBatchCode.Trim(),
                ExpiryDate = src.ExpiryDate,
                Source = c.Origin == OriginImport ? "OPENING_IMPORT" : "INBOUND",
                CreatedAt = c.Now,
            });
        }

        var touched = new List<(BoxState State, string Code)>();
        var lineNo = 0;
        foreach (var l in req.Lines)
        {
            var code = codes[l.LineId];
            var product = c.Products[l.ProductId];
            var loc = c.Locations[l.DestinationLocationId!.Value];
            var box = new Box
            {
                Id = l.BoxId ?? Guid.NewGuid(),
                WarehouseId = wid,
                BoxCode = code.Value,
                ProductId = product.Id,
                BatchId = l.Batch!.BatchId,
                PackSizeSnapshot = l.PackSize,
                ShelvedDate = l.ShelvedDate,
                Origin = c.Origin == OriginImport ? "OPENING_IMPORT" : "RECEIPT",
                OriginReceiptId = receipt.Id,
                CreatedAt = c.Now,
            };
            db.Boxes.Add(box);
            var state = new BoxState
            {
                BoxId = box.Id,
                WarehouseId = wid,
                CurrentLocationId = loc.Id,
                OnShelfPcs = l.ActualPcs,
                PhysicalState = BoxStates.OnShelf,
                Version = 1,
                LastOperationId = req.OperationId,
                UpdatedAt = c.Now,
                ChangeSeq = seq,
            };
            db.BoxStates.Add(state);
            touched.Add((state, box.BoxCode));
            var line = NewLine(receipt, l, ++lineNo, product);
            line.BoxId = box.Id;
            line.BoxCode = box.BoxCode;
            line.BatchId = box.BatchId;
            line.ReceivedDate = l.Batch.ReceivedDate;
            line.ShelvedDate = l.ShelvedDate;
            line.DestinationLocationId = loc.Id;
            line.DestinationLocationCode = loc.Code;
            line.PackSizeSnapshot = l.PackSize;
            db.ReceiptLines.Add(line);
            AddMovement(c, receipt, line, box.Id, product.Id, loc.Id, l.ActualPcs, +1,
                c.Origin == OriginImport ? MovementKinds.Opening : MovementKinds.Receive, seq);
            Occupy(occupancy[loc.Id], +1, seq);
        }

        AddEvents(c, receipt, EventTypes.Synced, EventTypes.Synced, $"Đã đồng bộ · {receipt.TotalPcs} PCS", seq);
        await db.SaveChangesAsync(ct);
        c.Response = BuildCommitted(c, receipt, seq, touched);
        return errors;
    }

    private async Task<List<OperationError>> ApplyIssueAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        var dept = await RequireDepartmentAsync(c, errors, ct);
        var boxIds = await ResolveExistingBoxesAsync(c, errors, ct);
        if (errors.Count > 0) return errors;

        var states = await LockBoxStatesAsync(boxIds.Values.ToArray(), ct);
        var boxes = await LoadBoxesAsync(c, boxIds.Values, ct);
        var sourceIds = states.Values.Where(s => s.CurrentLocationId is not null).Select(s => s.CurrentLocationId!.Value).Distinct().ToArray();
        var occupancy = await LockOccupancyAsync(sourceIds, ct);
        await LoadLocationsAsync(c, sourceIds, ct);
        foreach (var l in req.Lines) CheckBoxOnShelf(c, errors, l, boxIds[l.LineId], boxes, states, requireFullPcs: true);
        if (errors.Count > 0) return errors;

        var seq = await NextChangeSeqAsync(req.WarehouseId, ct);
        var receipt = NewReceipt(c, ReceiptStatuses.Synced, seq);
        receipt.ServerDisplayNumber = await NextDisplayNumberAsync(c, ct);
        receipt.CommittedAt = c.Now;
        receipt.DepartmentId = dept!.Id;
        db.Receipts.Add(receipt);

        var touched = new List<(BoxState, string)>();
        var lineNo = 0;
        foreach (var l in req.Lines)
        {
            var box = boxes[boxIds[l.LineId]];
            var state = states[box.Id];
            var src = c.Locations[state.CurrentLocationId!.Value];
            var pcs = state.OnShelfPcs;
            var line = NewLine(receipt, l, ++lineNo, c.Products[box.ProductId]);
            FillExistingBox(line, box);
            line.ActualPcs = pcs;
            line.SourceLocationId = src.Id;
            line.SourceLocationCode = src.Code;
            db.ReceiptLines.Add(line);
            AddMovement(c, receipt, line, box.Id, box.ProductId, src.Id, -pcs, -1, MovementKinds.Issue, seq);
            Occupy(occupancy[src.Id], -1, seq);
            state.PhysicalState = BoxStates.Issued;
            state.CurrentLocationId = null;
            state.OnShelfPcs = 0;
            Touch(c, state, seq);
            touched.Add((state, box.BoxCode));
            db.IssueLineBalances.Add(new IssueLineBalance
            {
                IssueLineId = line.Id,
                WarehouseId = req.WarehouseId,
                ReceiptId = receipt.Id,
                ReceiptNumber = receipt.ServerDisplayNumber!,
                BoxId = box.Id,
                BoxCode = box.BoxCode,
                ProductId = box.ProductId,
                DepartmentId = dept.Id,
                PackSize = box.PackSizeSnapshot,
                IssuedPcs = pcs,
                ReturnedPcs = 0,
                IssueDate = req.BusinessDate,
                ChangeSeq = seq,
            });
        }
        AddEvents(c, receipt, EventTypes.Synced, EventTypes.Synced, $"Đã đồng bộ · {receipt.TotalPcs} PCS", seq);
        await db.SaveChangesAsync(ct);
        c.Response = BuildCommitted(c, receipt, seq, touched);
        return errors;
    }

    private async Task<List<OperationError>> ApplyTransferAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        foreach (var l in req.Lines)
        {
            if (l.DestinationLocationId is null)
                errors.Add(Err(ErrorCodes.LocationNotFound, "Chọn vị trí đích.", l.LineId, "destinationLocationId"));
            else if (l.SourceLocationId == l.DestinationLocationId)
                errors.Add(Err(ErrorCodes.SameLocation, "Vị trí đích phải khác vị trí nguồn.", l.LineId, "destinationLocationId"));
        }
        var boxIds = await ResolveExistingBoxesAsync(c, errors, ct);
        if (errors.Count > 0) return errors;

        var states = await LockBoxStatesAsync(boxIds.Values.ToArray(), ct);
        var boxes = await LoadBoxesAsync(c, boxIds.Values, ct);
        var locIds = states.Values.Where(s => s.CurrentLocationId is not null).Select(s => s.CurrentLocationId!.Value)
            .Concat(req.Lines.Select(l => l.DestinationLocationId!.Value)).Distinct().ToArray();
        var occupancy = await LockOccupancyAsync(locIds, ct);
        await LoadLocationsAsync(c, locIds, ct);

        var slotDelta = new Dictionary<Guid, int>();
        foreach (var l in req.Lines)
        {
            if (!CheckBoxOnShelf(c, errors, l, boxIds[l.LineId], boxes, states, requireFullPcs: true)) continue;
            var box = boxes[boxIds[l.LineId]];
            var dest = l.DestinationLocationId!.Value;
            if (states[box.Id].CurrentLocationId == dest)
            {
                errors.Add(Err(ErrorCodes.SameLocation, $"Box {box.BoxCode} đã ở vị trí đích.", l.LineId, "destinationLocationId"));
                continue;
            }
            if (!CheckDestination(c, errors, l, dest, box.ProductId)) continue;
            slotDelta[dest] = slotDelta.GetValueOrDefault(dest) + 1;
            var src = states[box.Id].CurrentLocationId!.Value;
            slotDelta[src] = slotDelta.GetValueOrDefault(src) - 1;
        }
        CheckCapacity(c, errors, slotDelta, occupancy);
        if (errors.Count > 0) return errors;

        var seq = await NextChangeSeqAsync(req.WarehouseId, ct);
        var receipt = NewReceipt(c, ReceiptStatuses.Synced, seq);
        receipt.ServerDisplayNumber = await NextDisplayNumberAsync(c, ct);
        receipt.CommittedAt = c.Now;
        db.Receipts.Add(receipt);

        var touched = new List<(BoxState, string)>();
        var lineNo = 0;
        foreach (var l in req.Lines)
        {
            var box = boxes[boxIds[l.LineId]];
            var state = states[box.Id];
            var src = c.Locations[state.CurrentLocationId!.Value];
            var dest = c.Locations[l.DestinationLocationId!.Value];
            var pcs = state.OnShelfPcs;
            var line = NewLine(receipt, l, ++lineNo, c.Products[box.ProductId]);
            FillExistingBox(line, box);
            line.ActualPcs = pcs;
            line.SourceLocationId = src.Id;
            line.SourceLocationCode = src.Code;
            line.DestinationLocationId = dest.Id;
            line.DestinationLocationCode = dest.Code;
            db.ReceiptLines.Add(line);
            AddMovement(c, receipt, line, box.Id, box.ProductId, src.Id, -pcs, -1, MovementKinds.TransferOut, seq);
            AddMovement(c, receipt, line, box.Id, box.ProductId, dest.Id, +pcs, +1, MovementKinds.TransferIn, seq);
            Occupy(occupancy[src.Id], -1, seq);
            Occupy(occupancy[dest.Id], +1, seq);
            state.CurrentLocationId = dest.Id;
            Touch(c, state, seq);
            touched.Add((state, box.BoxCode));
        }
        AddEvents(c, receipt, EventTypes.Synced, EventTypes.Synced, $"Đã đồng bộ · {receipt.TotalPcs} PCS", seq);
        await db.SaveChangesAsync(ct);
        c.Response = BuildCommitted(c, receipt, seq, touched);
        return errors;
    }

    private async Task<List<OperationError>> ApplyReturnAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        var wid = req.WarehouseId;
        if (!req.EligibilityConfirmed)
            errors.Add(Err(ErrorCodes.QualityConfirmationRequired, "Xác nhận hàng hoàn đã được kiểm tra đủ điều kiện lên kệ.", null, "eligibilityConfirmed"));
        var dept = await RequireDepartmentAsync(c, errors, ct);
        foreach (var l in req.Lines)
        {
            if (l.OriginalIssueLineId is null)
                errors.Add(Err(ErrorCodes.OriginalIssueRequired, "Hoàn hàng phải chọn dòng xuất gốc.", l.LineId, "originalIssueLineId"));
            if (l.ReturnMode is not (ReturnModes.FullBox or ReturnModes.Loose))
                errors.Add(Err(ErrorCodes.ValidationFailed, "Chọn Nguyên box hoặc Hàng lẻ.", l.LineId, "returnMode"));
            if (l.Container is null || l.Container.Kind is not (ContainerKinds.Original or ContainerKinds.Existing or ContainerKinds.New))
                errors.Add(Err(ErrorCodes.ValidationFailed, "Chọn thùng nhận hàng hoàn.", l.LineId, "container"));
            if (l.DestinationLocationId is null)
                errors.Add(Err(ErrorCodes.LocationNotFound, "Chọn vị trí nhận.", l.LineId, "destinationLocationId"));
        }
        if (errors.Count > 0) return errors;

        var issueLines = await LockIssueLinesAsync(req.Lines.Select(l => l.OriginalIssueLineId!.Value).ToArray(), ct);
        foreach (var l in req.Lines)
        {
            if (!issueLines.TryGetValue(l.OriginalIssueLineId!.Value, out var il) || il.WarehouseId != wid)
                errors.Add(Err(ErrorCodes.IssueLineNotFound, "Không tìm thấy dòng xuất gốc trong kho này.", l.LineId, "originalIssueLineId"));
        }
        if (errors.Count > 0) return errors;

        var lockIds = issueLines.Values.Select(i => i.BoxId)
            .Concat(req.Lines.Where(l => l.Container!.Kind == ContainerKinds.Existing && l.Container.BoxId is not null).Select(l => l.Container!.BoxId!.Value))
            .Distinct().ToArray();
        var states = await LockBoxStatesAsync(lockIds, ct);
        var boxes = await LoadBoxesAsync(c, lockIds, ct);
        var locIds = req.Lines.Select(l => l.DestinationLocationId!.Value).Distinct().ToArray();
        var occupancy = await LockOccupancyAsync(locIds, ct);
        await LoadLocationsAsync(c, locIds, ct);
        var extraProducts = issueLines.Values.Select(i => i.ProductId).Where(id => !c.Products.ContainsKey(id)).Distinct().ToList();
        if (extraProducts.Count > 0)
            foreach (var p in await db.Products.AsNoTracking().Where(p => extraProducts.Contains(p.Id)).ToListAsync(ct)) c.Products[p.Id] = p;

        var returnedInReceipt = new Dictionary<Guid, int>();
        var pcsIntoExisting = new Dictionary<Guid, int>();
        var originalsPlaced = new HashSet<Guid>();
        var newCodes = new Dictionary<Guid, BoxCode>();
        var slotDelta = new Dictionary<Guid, int>();
        foreach (var l in req.Lines)
        {
            var il = issueLines[l.OriginalIssueLineId!.Value];
            if (l.BoxId is { } bid && bid != il.BoxId)
            {
                errors.Add(Err(ErrorCodes.BoxMismatch, "Mã box không khớp dòng xuất đã chọn.", l.LineId, "boxId"));
                continue;
            }
            if (l.ProductId != il.ProductId)
            {
                errors.Add(Err(ErrorCodes.ProductMismatch, "Sản phẩm không khớp dòng xuất gốc.", l.LineId, "productId"));
                continue;
            }
            var already = il.ReturnedPcs + returnedInReceipt.GetValueOrDefault(il.IssueLineId);
            var remaining = il.IssuedPcs - already;
            if (l.ActualPcs > remaining)
            {
                errors.Add(Err(ErrorCodes.ReturnExceedsIssued, $"Dòng xuất {il.ReceiptNumber} (box {il.BoxCode}) chỉ còn được hoàn {remaining} PCS.",
                    l.LineId, "actualPcs", ("remainingPcs", remaining), ("issuedPcs", il.IssuedPcs), ("returnedPcs", il.ReturnedPcs)));
                continue;
            }
            returnedInReceipt[il.IssueLineId] = returnedInReceipt.GetValueOrDefault(il.IssueLineId) + l.ActualPcs;
            if (l.ReturnMode == ReturnModes.FullBox &&
                (il.ReturnedPcs != 0 || l.ActualPcs != il.IssuedPcs || l.Container!.Kind != ContainerKinds.Original))
            {
                errors.Add(Err(ErrorCodes.FullBoxNotAvailable, "Nguyên box chỉ áp dụng khi hoàn toàn bộ lượng đã giao về thùng gốc.", l.LineId, "returnMode"));
                continue;
            }
            if (!states.TryGetValue(il.BoxId, out var sourceState) || !boxes.TryGetValue(il.BoxId, out var sourceBox))
            {
                errors.Add(Err(ErrorCodes.BoxNotFound, "Không tìm thấy box của dòng xuất.", l.LineId, "boxId"));
                continue;
            }
            var dest = l.DestinationLocationId!.Value;
            switch (l.Container!.Kind)
            {
                case ContainerKinds.Original:
                    if (sourceState.PhysicalState == BoxStates.OnShelf || !originalsPlaced.Add(il.BoxId))
                    {
                        errors.Add(Err(ErrorCodes.ContainerOnShelf, $"Thùng gốc {sourceBox.BoxCode} đang ở trên kệ. Chọn gộp vào thùng đó tại vị trí hiện tại hoặc dùng thùng mới có mã riêng.",
                            l.LineId, "container"));
                        continue;
                    }
                    if (l.ActualPcs > sourceBox.PackSizeSnapshot)
                    {
                        errors.Add(Err(ErrorCodes.ContainerOverflow, $"Thùng {sourceBox.BoxCode} chứa tối đa {sourceBox.PackSizeSnapshot} PCS.", l.LineId, "actualPcs"));
                        continue;
                    }
                    if (!CheckDestination(c, errors, l, dest, il.ProductId)) continue;
                    slotDelta[dest] = slotDelta.GetValueOrDefault(dest) + 1;
                    break;
                case ContainerKinds.Existing:
                    var cid = l.Container.BoxId;
                    if (cid is null || !states.TryGetValue(cid.Value, out var cs) || !boxes.TryGetValue(cid.Value, out var cb) || cb.WarehouseId != wid)
                    {
                        errors.Add(Err(ErrorCodes.BoxNotFound, "Không tìm thấy thùng nhận để gộp.", l.LineId, "container"));
                        continue;
                    }
                    if (cs.PhysicalState != BoxStates.OnShelf)
                    {
                        errors.Add(Err(ErrorCodes.BoxNotOnShelf, $"Thùng {cb.BoxCode} không ở trên kệ.", l.LineId, "container"));
                        continue;
                    }
                    if (cb.ProductId != sourceBox.ProductId || cb.BatchId != sourceBox.BatchId)
                    {
                        errors.Add(Err(ErrorCodes.ContainerMismatch, "Không gộp khác sản phẩm hoặc khác lô.", l.LineId, "container"));
                        continue;
                    }
                    if (cs.CurrentLocationId != dest)
                    {
                        errors.Add(Err(ErrorCodes.ContainerLocationMismatch, $"Vị trí nhận phải là vị trí hiện tại của thùng {cb.BoxCode}.", l.LineId, "destinationLocationId"));
                        continue;
                    }
                    var added = pcsIntoExisting.GetValueOrDefault(cb.Id) + l.ActualPcs;
                    if (cs.OnShelfPcs + added > cb.PackSizeSnapshot)
                    {
                        errors.Add(Err(ErrorCodes.ContainerOverflow, $"Thùng {cb.BoxCode} đang có {cs.OnShelfPcs} PCS, chứa tối đa {cb.PackSizeSnapshot} PCS.",
                            l.LineId, "actualPcs", ("currentPcs", cs.OnShelfPcs), ("packSize", cb.PackSizeSnapshot)));
                        continue;
                    }
                    if (!CheckDestination(c, errors, l, dest, il.ProductId)) continue;
                    pcsIntoExisting[cb.Id] = added;
                    break;
                case ContainerKinds.New:
                    var parsed = BoxCode.Parse(l.Container.NewBoxCode);
                    if (!parsed.Ok)
                    {
                        errors.Add(Err(parsed.ErrorCode!, "Mã thùng mới không hợp lệ.", l.LineId, "container.newBoxCode"));
                        continue;
                    }
                    var product = c.Products[il.ProductId];
                    if (parsed.Code.Prefix != product.BoxPrefix)
                    {
                        errors.Add(Err(ErrorCodes.BoxPrefixMismatch, $"Mã {parsed.Code} không đúng tiền tố {product.BoxPrefix}.", l.LineId, "container.newBoxCode"));
                        continue;
                    }
                    if (newCodes.Values.Any(v => v.Value == parsed.Code.Value))
                    {
                        errors.Add(Err(ErrorCodes.DuplicateBoxInReceipt, $"Mã {parsed.Code} xuất hiện hai lần trong phiếu.", l.LineId, "container.newBoxCode"));
                        continue;
                    }
                    var pack = l.PackSize > 0 ? l.PackSize : sourceBox.PackSizeSnapshot;
                    if (l.ActualPcs > pack)
                    {
                        errors.Add(Err(ErrorCodes.ContainerOverflow, $"PCS hoàn vượt quy cách {pack} PCS/box của thùng mới.", l.LineId, "actualPcs"));
                        continue;
                    }
                    if (!CheckDestination(c, errors, l, dest, il.ProductId)) continue;
                    newCodes[l.LineId] = parsed.Code;
                    slotDelta[dest] = slotDelta.GetValueOrDefault(dest) + 1;
                    break;
            }
        }
        if (newCodes.Count > 0)
        {
            var values = newCodes.Values.Select(v => v.Value).ToList();
            foreach (var code in await db.Boxes.AsNoTracking().Where(b => b.WarehouseId == wid && values.Contains(b.BoxCode)).Select(b => b.BoxCode).ToListAsync(ct))
            {
                var lineId = newCodes.First(kv => kv.Value.Value == code).Key;
                errors.Add(Err(ErrorCodes.BoxCodeExists, $"Mã {code} đã tồn tại; thùng mới phải có mã chưa dùng.", lineId, "container.newBoxCode", ("code", code)));
            }
        }
        CheckCapacity(c, errors, slotDelta, occupancy);
        if (errors.Count > 0) return errors;

        var seq = await NextChangeSeqAsync(wid, ct);
        var receipt = NewReceipt(c, ReceiptStatuses.Synced, seq);
        receipt.ServerDisplayNumber = await NextDisplayNumberAsync(c, ct);
        receipt.CommittedAt = c.Now;
        receipt.DepartmentId = dept!.Id;
        db.Receipts.Add(receipt);

        var touched = new Dictionary<Guid, (BoxState, string)>();
        var lineNo = 0;
        foreach (var l in req.Lines)
        {
            var il = issueLines[l.OriginalIssueLineId!.Value];
            var sourceBox = boxes[il.BoxId];
            var dest = c.Locations[l.DestinationLocationId!.Value];
            var line = NewLine(receipt, l, ++lineNo, c.Products[il.ProductId]);
            line.OriginalIssueLineId = il.IssueLineId;
            line.SourceBoxId = sourceBox.Id;
            line.ReturnMode = l.ReturnMode;
            line.ContainerKind = l.Container!.Kind;
            line.DestinationLocationId = dest.Id;
            line.DestinationLocationCode = dest.Code;
            line.BatchId = sourceBox.BatchId;
            int deltaSlots;
            BoxState containerState;
            string containerCode;
            switch (l.Container.Kind)
            {
                case ContainerKinds.Original:
                    containerState = states[sourceBox.Id];
                    containerState.PhysicalState = BoxStates.OnShelf;
                    containerState.CurrentLocationId = dest.Id;
                    containerState.OnShelfPcs = l.ActualPcs;
                    containerCode = sourceBox.BoxCode;
                    line.PackSizeSnapshot = sourceBox.PackSizeSnapshot;
                    deltaSlots = 1;
                    break;
                case ContainerKinds.Existing:
                    var cb = boxes[l.Container.BoxId!.Value];
                    containerState = states[cb.Id];
                    containerState.OnShelfPcs += l.ActualPcs;
                    containerCode = cb.BoxCode;
                    line.PackSizeSnapshot = cb.PackSizeSnapshot;
                    deltaSlots = 0;
                    break;
                default:
                    var pack = l.PackSize > 0 ? l.PackSize : sourceBox.PackSizeSnapshot;
                    var newBox = new Box
                    {
                        Id = l.Container.BoxId ?? Guid.NewGuid(),
                        WarehouseId = wid,
                        BoxCode = newCodes[l.LineId].Value,
                        ProductId = sourceBox.ProductId,
                        BatchId = sourceBox.BatchId,
                        PackSizeSnapshot = pack,
                        ShelvedDate = req.BusinessDate,
                        Origin = "RETURN_CONTAINER",
                        OriginReceiptId = receipt.Id,
                        SourceBoxId = sourceBox.Id,
                        CreatedAt = c.Now,
                    };
                    db.Boxes.Add(newBox);
                    containerState = new BoxState
                    {
                        BoxId = newBox.Id,
                        WarehouseId = wid,
                        CurrentLocationId = dest.Id,
                        OnShelfPcs = l.ActualPcs,
                        PhysicalState = BoxStates.OnShelf,
                        Version = 0,
                        UpdatedAt = c.Now,
                    };
                    db.BoxStates.Add(containerState);
                    containerCode = newBox.BoxCode;
                    line.PackSizeSnapshot = pack;
                    deltaSlots = 1;
                    break;
            }
            Touch(c, containerState, seq);
            touched[containerState.BoxId] = (containerState, containerCode);
            line.BoxId = containerState.BoxId;
            line.BoxCode = containerCode;
            line.ActualPcs = l.ActualPcs;
            db.ReceiptLines.Add(line);
            AddMovement(c, receipt, line, containerState.BoxId, il.ProductId, dest.Id, l.ActualPcs, deltaSlots, MovementKinds.Return, seq);
            if (deltaSlots != 0) Occupy(occupancy[dest.Id], deltaSlots, seq);
            il.ReturnedPcs += l.ActualPcs;
            il.ChangeSeq = seq;
            db.ReturnAllocations.Add(new ReturnAllocation
            {
                Id = Guid.NewGuid(),
                ReturnLineId = line.Id,
                IssueLineId = il.IssueLineId,
                SourceBoxId = sourceBox.Id,
                DestinationContainerId = containerState.BoxId,
                ReturnedPcs = l.ActualPcs,
            });
        }
        AddEvents(c, receipt, EventTypes.Synced, EventTypes.Synced, $"Đã đồng bộ · {receipt.TotalPcs} PCS", seq);
        await db.SaveChangesAsync(ct);
        c.Response = BuildCommitted(c, receipt, seq, touched.Values.ToList());
        return errors;
    }

    // ------------------------------------------------------------------ helpers

    private async Task<Department?> RequireDepartmentAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        if (req.DepartmentId is null)
        {
            errors.Add(Err(ErrorCodes.DepartmentRequired, req.Type == ReceiptTypes.Return ? "Chọn bộ phận trả." : "Chọn bộ phận nhận.", null, "departmentId"));
            return null;
        }
        var dept = await db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == req.DepartmentId && d.WarehouseId == req.WarehouseId && d.Active, ct);
        if (dept is null) errors.Add(Err(ErrorCodes.DepartmentRequired, "Bộ phận không có trong danh mục của kho.", null, "departmentId"));
        return dept;
    }

    /// <summary>Xuất/điều chuyển: resolve từng box thực đã chọn (theo ID hoặc mã); không tạo box mới.</summary>
    private async Task<Dictionary<Guid, Guid>> ResolveExistingBoxesAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        var result = new Dictionary<Guid, Guid>();
        var byCode = new Dictionary<Guid, string>();
        foreach (var l in req.Lines)
        {
            if (l.BoxId is { } id && id != Guid.Empty) result[l.LineId] = id;
            else
            {
                var parsed = BoxCode.Parse(l.BoxCode);
                if (!parsed.Ok) errors.Add(Err(parsed.ErrorCode!, $"Mã box \"{l.BoxCode}\" không hợp lệ.", l.LineId, "boxCode"));
                else byCode[l.LineId] = parsed.Code.Value;
            }
        }
        if (byCode.Count > 0)
        {
            var codes = byCode.Values.Distinct().ToList();
            var found = await db.Boxes.AsNoTracking().Where(b => b.WarehouseId == req.WarehouseId && codes.Contains(b.BoxCode))
                .ToDictionaryAsync(b => b.BoxCode, b => b.Id, ct);
            foreach (var (lineId, code) in byCode)
            {
                if (found.TryGetValue(code, out var id)) result[lineId] = id;
                else errors.Add(Err(ErrorCodes.BoxNotFound, $"Không tìm thấy box {code} trong kho.", lineId, "boxCode", ("code", code)));
            }
        }
        foreach (var dup in result.GroupBy(kv => kv.Value).Where(g => g.Count() > 1))
            errors.Add(Err(ErrorCodes.DuplicateBoxInReceipt, "Một box được chọn hai lần trong phiếu.", dup.Skip(1).First().Key, "boxId"));
        return result;
    }

    private bool CheckBoxOnShelf(CommitContext c, List<OperationError> errors, ReceiptLineRequest l, Guid boxId,
        Dictionary<Guid, Box> boxes, Dictionary<Guid, BoxState> states, bool requireFullPcs)
    {
        if (!boxes.TryGetValue(boxId, out var box) || !states.TryGetValue(boxId, out var s))
        {
            errors.Add(Err(ErrorCodes.BoxNotFound, "Không tìm thấy box.", l.LineId, "boxId"));
            return false;
        }
        if (box.WarehouseId != c.Request.WarehouseId)
        {
            errors.Add(Err(ErrorCodes.WrongWarehouse, $"Box {box.BoxCode} không thuộc kho này.", l.LineId, "boxId"));
            return false;
        }
        var ok = true;
        if (s.PhysicalState != BoxStates.OnShelf)
        {
            errors.Add(Err(ErrorCodes.BoxNotOnShelf, $"Box {box.BoxCode} không còn trên kệ (đã giao cho bộ phận).", l.LineId, "boxId",
                ("code", box.BoxCode), ("currentState", s.PhysicalState)));
            return false;
        }
        if (l.SourceLocationId is not null && l.SourceLocationId != s.CurrentLocationId)
        {
            var code = s.CurrentLocationId is { } cur && c.Locations.TryGetValue(cur, out var curLoc) ? curLoc.Code : "";
            errors.Add(Err(ErrorCodes.SourceChanged, $"Box {box.BoxCode} hiện không ở vị trí nguồn đã chọn.", l.LineId, "sourceLocationId",
                ("code", box.BoxCode), ("currentLocationId", s.CurrentLocationId?.ToString() ?? ""), ("currentLocationCode", code)));
            ok = false;
        }
        if (l.ProductId != Guid.Empty && l.ProductId != box.ProductId)
        {
            errors.Add(Err(ErrorCodes.ProductMismatch, $"Sản phẩm không khớp box {box.BoxCode}.", l.LineId, "productId"));
            ok = false;
        }
        if (l.Precondition is { } pre)
        {
            if ((pre.BoxVersion is { } v && v != s.Version) || (pre.AfterOperationId is { } after && s.LastOperationId != after))
            {
                errors.Add(Err(ErrorCodes.SourceChanged, $"Box {box.BoxCode} đã thay đổi trên máy chủ sau khi tải dữ liệu.", l.LineId, "boxId",
                    ("code", box.BoxCode), ("currentVersion", s.Version), ("currentPcs", s.OnShelfPcs)));
                ok = false;
            }
        }
        if (requireFullPcs && l.ActualPcs != s.OnShelfPcs)
        {
            errors.Add(Err(l.ActualPcs > s.OnShelfPcs ? ErrorCodes.InsufficientStock : ErrorCodes.SourceChanged,
                $"Box {box.BoxCode} đang có {s.OnShelfPcs} PCS trên kệ; phiếu ghi {l.ActualPcs} PCS.", l.LineId, "actualPcs",
                ("code", box.BoxCode), ("currentPcs", s.OnShelfPcs)));
            ok = false;
        }
        return ok;
    }

    private static bool CheckDestination(CommitContext c, List<OperationError> errors, ReceiptLineRequest l, Guid locationId, Guid productId)
    {
        if (!c.Locations.TryGetValue(locationId, out var loc) || loc.WarehouseId != c.Request.WarehouseId)
        {
            errors.Add(Err(ErrorCodes.LocationNotFound, "Vị trí không thuộc kho này.", l.LineId, "destinationLocationId"));
            return false;
        }
        if (!loc.Active)
        {
            errors.Add(Err(ErrorCodes.LocationInactive, $"Vị trí {loc.Code} đã ngưng sử dụng.", l.LineId, "destinationLocationId", ("locationCode", loc.Code)));
            return false;
        }
        if (c.Rules.TryGetValue(locationId, out var allowed) && allowed.Count > 0 && !allowed.Contains(productId))
        {
            errors.Add(Err(ErrorCodes.ProductNotAllowed, $"Vị trí {loc.Code} không được cấu hình cho sản phẩm này.", l.LineId, "destinationLocationId", ("locationCode", loc.Code)));
            return false;
        }
        return true;
    }

    private static void CheckCapacity(CommitContext c, List<OperationError> errors, Dictionary<Guid, int> slotDelta, Dictionary<Guid, LocationOccupancy> occupancy)
    {
        foreach (var (locationId, delta) in slotDelta)
        {
            if (delta <= 0 || !c.Locations.TryGetValue(locationId, out var loc)) continue;
            var occupied = occupancy.TryGetValue(locationId, out var o) ? o.OccupiedSlots : 0;
            if (occupied + delta > loc.CapacitySlots)
            {
                var free = Math.Max(0, loc.CapacitySlots - occupied);
                errors.Add(Err(ErrorCodes.LocationFull, $"Vị trí {loc.Code} chỉ còn {free} chỗ box, phiếu cần {delta} chỗ.", null, "destinationLocationId",
                    ("locationId", locationId), ("locationCode", loc.Code), ("freeSlots", free), ("requiredSlots", delta)));
            }
        }
    }

    private async Task<Dictionary<Guid, BoxState>> LockBoxStatesAsync(Guid[] ids, CancellationToken ct)
    {
        var sorted = ids.Distinct().ToArray();
        if (sorted.Length == 0) return [];
        var rows = await db.BoxStates
            .FromSqlInterpolated($"SELECT * FROM box_states WHERE box_id = ANY({sorted}) ORDER BY box_id FOR UPDATE")
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.BoxId);
    }

    private async Task<Dictionary<Guid, LocationOccupancy>> LockOccupancyAsync(Guid[] ids, CancellationToken ct)
    {
        var sorted = ids.Distinct().ToArray();
        if (sorted.Length == 0) return [];
        var rows = await db.LocationOccupancies
            .FromSqlInterpolated($"SELECT * FROM location_occupancy WHERE location_id = ANY({sorted}) ORDER BY location_id FOR UPDATE")
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.LocationId);
    }

    private async Task<Dictionary<Guid, IssueLineBalance>> LockIssueLinesAsync(Guid[] ids, CancellationToken ct)
    {
        var sorted = ids.Distinct().ToArray();
        if (sorted.Length == 0) return [];
        var rows = await db.IssueLineBalances
            .FromSqlInterpolated($"SELECT * FROM issue_line_balances WHERE issue_line_id = ANY({sorted}) ORDER BY issue_line_id FOR UPDATE")
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.IssueLineId);
    }

    private async Task<Dictionary<Guid, Box>> LoadBoxesAsync(CommitContext c, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var boxes = await db.Boxes.AsNoTracking().Where(b => list.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        var missingProducts = boxes.Values.Select(b => b.ProductId).Where(id => !c.Products.ContainsKey(id)).Distinct().ToList();
        if (missingProducts.Count > 0)
            foreach (var p in await db.Products.AsNoTracking().Where(p => missingProducts.Contains(p.Id)).ToListAsync(ct))
                c.Products[p.Id] = p;
        return boxes;
    }

    private async Task LoadLocationsAsync(CommitContext c, Guid[] ids, CancellationToken ct)
    {
        var missing = ids.Where(id => !c.Locations.ContainsKey(id)).Distinct().ToList();
        if (missing.Count == 0) return;
        foreach (var loc in await db.Locations.AsNoTracking().Where(l => missing.Contains(l.Id)).ToListAsync(ct)) c.Locations[loc.Id] = loc;
        foreach (var g in (await db.LocationProductRules.AsNoTracking().Where(r => missing.Contains(r.LocationId)).ToListAsync(ct)).GroupBy(r => r.LocationId))
            c.Rules[g.Key] = g.Select(r => r.ProductId).ToHashSet();
    }

    private async Task<long> NextChangeSeqAsync(Guid warehouseId, CancellationToken ct) =>
        await ScalarLongAsync(
            "INSERT INTO warehouse_change_counters (warehouse_id, last_seq) VALUES (@w, 1) " +
            "ON CONFLICT (warehouse_id) DO UPDATE SET last_seq = warehouse_change_counters.last_seq + 1 RETURNING last_seq",
            ct, ("w", warehouseId));

    private async Task<string> NextDisplayNumberAsync(CommitContext c, CancellationToken ct)
    {
        var year = c.Request.BusinessDate.Year;
        var value = await ScalarLongAsync(
            "INSERT INTO receipt_number_counters (warehouse_id, type, year, last_value) VALUES (@w, @t, @y, 1) " +
            "ON CONFLICT (warehouse_id, type, year) DO UPDATE SET last_value = receipt_number_counters.last_value + 1 RETURNING last_value",
            ct, ("w", c.Request.WarehouseId), ("t", c.Request.Type), ("y", year));
        return $"{ReceiptTypes.DisplayPrefix(c.Request.Type)}-{c.Warehouse.Code}-{year % 100:D2}-{value:D5}";
    }

    private async Task<long> ScalarLongAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        var tx = db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction;
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
    }

    private Receipt NewReceipt(CommitContext c, string status, long seq)
    {
        var req = c.Request;
        return new Receipt
        {
            Id = Guid.NewGuid(),
            OperationId = req.OperationId,
            ClientReceiptId = req.ClientReceiptId == Guid.Empty ? req.OperationId : req.ClientReceiptId,
            LocalDisplayNumber = Truncate(string.IsNullOrWhiteSpace(req.LocalDisplayNumber) ? req.OperationId.ToString("N")[..8] : req.LocalDisplayNumber.Trim(), 48),
            WarehouseId = req.WarehouseId,
            Type = req.Type,
            CreatorId = c.User.UserId,
            SessionId = c.User.SessionId == Guid.Empty ? null : c.User.SessionId, // phiên (thiết bị) đã gửi phiếu; CLI/import: không có
            BusinessDate = req.BusinessDate == default ? BusinessCalendar.ToBusinessDate(c.Now, c.Warehouse.BusinessTimeZone) : req.BusinessDate,
            ClientCreatedAt = req.ClientCreatedAt == default ? c.Now : req.ClientCreatedAt.ToUniversalTime(),
            ServerReceivedAt = c.Now,
            Status = status,
            ReplacesOperationId = req.ReplacesOperationId,
            DepartmentId = req.DepartmentId,
            Reason = Truncate(req.Reason?.Trim() ?? "", 500),
            Note = string.IsNullOrWhiteSpace(req.Note) ? null : Truncate(req.Note.Trim(), 1000),
            TotalPcs = req.Lines.Where(l => l.ActualPcs > 0).Sum(l => (long)l.ActualPcs) is var t && t < int.MaxValue ? (int)t : int.MaxValue,
            LineCount = req.Lines.Count,
            Origin = c.Origin,
            ChangeSeq = seq,
        };
    }

    private static ReceiptLine NewLine(Receipt receipt, ReceiptLineRequest l, int lineNo, Product product) => new()
    {
        Id = Guid.NewGuid(),
        ClientLineId = l.LineId,
        ReceiptId = receipt.Id,
        GroupId = l.GroupId,
        LineNo = lineNo,
        ProductId = product.Id,
        ProductCode = product.CanonicalCode,
        BoxCode = "",
        PackSizeSnapshot = l.PackSize > 0 ? l.PackSize : product.DefaultPackSize,
        ActualPcs = l.ActualPcs,
        Note = string.IsNullOrWhiteSpace(l.Note) ? null : Truncate(l.Note.Trim(), 500),
    };

    private static void FillExistingBox(ReceiptLine line, Box box)
    {
        line.BoxId = box.Id;
        line.BoxCode = box.BoxCode;
        line.BatchId = box.BatchId;
        line.ShelvedDate = box.ShelvedDate;
        line.PackSizeSnapshot = box.PackSizeSnapshot;
    }

    private void AddMovement(CommitContext c, Receipt receipt, ReceiptLine line, Guid boxId, Guid productId, Guid? locationId,
        int deltaPcs, int deltaSlots, string kind, long seq) =>
        db.StockMovements.Add(new StockMovement
        {
            OperationId = c.Request.OperationId,
            ReceiptId = receipt.Id,
            LineId = line.Id,
            BoxId = boxId,
            ProductId = productId,
            WarehouseId = c.Request.WarehouseId,
            LocationId = locationId,
            DeltaPcs = deltaPcs,
            DeltaSlots = deltaSlots,
            Kind = kind,
            BusinessDate = receipt.BusinessDate,
            CommittedAt = c.Now,
            ChangeSeq = seq,
        });

    private static void Occupy(LocationOccupancy o, int delta, long seq)
    {
        o.OccupiedSlots += delta;
        o.Version++;
        o.ChangeSeq = seq;
    }

    private static void Touch(CommitContext c, BoxState s, long seq)
    {
        s.Version++;
        s.LastOperationId = c.Request.OperationId;
        s.UpdatedAt = c.Now;
        s.ChangeSeq = seq;
    }

    private void AddEvents(CommitContext c, Receipt receipt, string eventType, string summaryCode, string summary, long seq)
    {
        db.ReceiptEvents.Add(new ReceiptEvent
        {
            Id = Guid.NewGuid(),
            WarehouseId = receipt.WarehouseId,
            ReceiptId = receipt.Id,
            OperationId = receipt.OperationId,
            EventType = EventTypes.SavedOnDevice,
            StatusVersion = 1,
            ActorId = c.User.UserId,
            CreatorId = receipt.CreatorId,
            ReceiptType = receipt.Type,
            ReceiptNumber = receipt.LocalDisplayNumber,
            SummaryCode = EventTypes.SavedOnDevice,
            Summary = "Đã lưu trên máy",
            TotalPcs = receipt.TotalPcs,
            ServerAt = c.Now,
            ClientReportedAt = receipt.ClientCreatedAt,
            ChangeSeq = seq,
        });
        db.ReceiptEvents.Add(new ReceiptEvent
        {
            Id = Guid.NewGuid(),
            WarehouseId = receipt.WarehouseId,
            ReceiptId = receipt.Id,
            OperationId = receipt.OperationId,
            EventType = eventType,
            StatusVersion = 2,
            ActorId = c.User.UserId,
            CreatorId = receipt.CreatorId,
            ReceiptType = receipt.Type,
            ReceiptNumber = receipt.ServerDisplayNumber ?? receipt.LocalDisplayNumber,
            SummaryCode = summaryCode,
            Summary = Truncate(summary, 500),
            TotalPcs = receipt.TotalPcs,
            ServerAt = c.Now,
            ChangeSeq = seq,
        });
    }

    private static ReceiptOperationResponse BuildCommitted(CommitContext c, Receipt receipt, long seq, List<(BoxState State, string Code)> touched) => new()
    {
        OperationId = receipt.OperationId,
        Result = OperationResults.Committed,
        ReceiptId = receipt.Id,
        LocalDisplayNumber = receipt.LocalDisplayNumber,
        ServerDisplayNumber = receipt.ServerDisplayNumber,
        ReceiptType = receipt.Type,
        BusinessDate = receipt.BusinessDate,
        ServerReceivedAt = c.Now,
        CommittedAt = c.Now,
        ChangeSeq = seq,
        Errors = [],
        AffectedBoxes = touched.Select(t => new AffectedBox(t.State.BoxId, t.Code, t.State.CurrentLocationId, t.State.OnShelfPcs,
            t.State.PhysicalState, t.State.Version, t.State.LastOperationId)).ToList(),
    };

    private async Task<ReceiptOperationResponse> PersistRejectionAsync(CommitContext c, List<OperationError> errors, CancellationToken ct)
    {
        var req = c.Request;
        c.Warehouse ??= await db.Warehouses.AsNoTracking().FirstAsync(w => w.Id == req.WarehouseId, ct);
        var seq = await NextChangeSeqAsync(req.WarehouseId, ct);
        var receipt = NewReceipt(c, ReceiptStatuses.Rejected, seq);
        receipt.ErrorJson = Json.Serialize(errors);
        receipt.RejectedLinesJson = Json.Serialize(req.Lines);
        receipt.DepartmentId = req.DepartmentId;
        db.Receipts.Add(receipt);
        var first = errors[0];
        AddEvents(c, receipt, EventTypes.Rejected, first.Code, $"Cần xử lý · {first.Message}", seq);
        await db.SaveChangesAsync(ct);
        return new ReceiptOperationResponse
        {
            OperationId = req.OperationId,
            Result = OperationResults.Rejected,
            ReceiptId = receipt.Id,
            LocalDisplayNumber = receipt.LocalDisplayNumber,
            ReceiptType = req.Type,
            BusinessDate = receipt.BusinessDate,
            ServerReceivedAt = c.Now,
            ChangeSeq = seq,
            Errors = errors,
        };
    }

    private async Task<List<OperationError>> DescribeUniqueViolationAsync(CommitContext c, DbUpdateException ex, CancellationToken ct)
    {
        var name = DbErrors.ConstraintName(ex) ?? "";
        log.LogInformation("Unique violation {Constraint} for operation {OperationId}", name, c.Request.OperationId);
        if (name.Contains("replacement", StringComparison.Ordinal))
            return [Err(ErrorCodes.OriginalAlreadyReplaced, "Bản gốc đã có một bản thay thế được áp dụng.")];
        if (name.Contains("box", StringComparison.Ordinal))
        {
            var candidates = c.Request.Lines
                .Select(l => (l.LineId, Code: BoxCode.Parse(c.Request.Type == ReceiptTypes.Return ? l.Container?.NewBoxCode : l.BoxCode)))
                .Where(x => x.Code.Ok).ToList();
            var values = candidates.Select(x => x.Code.Code.Value).ToList();
            var existing = await db.Boxes.AsNoTracking()
                .Where(b => b.WarehouseId == c.Request.WarehouseId && values.Contains(b.BoxCode))
                .Select(b => b.BoxCode).ToListAsync(ct);
            var list = candidates.Where(x => existing.Contains(x.Code.Code.Value))
                .Select(x => Err(ErrorCodes.BoxCodeExists, $"Mã {x.Code.Code} vừa được tạo bởi thao tác khác.", x.LineId, "boxCode", ("code", x.Code.Code.Value)))
                .ToList();
            if (list.Count > 0) return list;
        }
        return [Err(ErrorCodes.VersionConflict, "Dữ liệu vừa bị thay đổi bởi thao tác khác. Kiểm tra lại phiếu.")];
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static OperationError Err(string code, string message, Guid? lineId = null, string? field = null, params (string Key, object Value)[] ps) =>
        new(code, message, lineId, field,
            ps.Length == 0 ? null : ps.ToDictionary(p => p.Key, p => Convert.ToString(p.Value, CultureInfo.InvariantCulture) ?? ""));
}
