using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Admin;

public sealed record ProductUsageDto(Guid Id, string Code, int Boxes, int ReceiptLines, int Batches, bool Deletable, string? Reason);
public sealed record AdminWarehouseDto(Guid Id, string Code, string Name, bool Active, int Shelves, int Locations, int Boxes, int Receipts,
    int Users, bool Deletable, string? Reason);
public sealed record PurgeRequest(string ConfirmCode);
public sealed record PurgeResultDto(int Receipts, int Boxes, int Movements);
/// <summary>Effect: DELETE (box do phiếu này tạo, bị xóa) hoặc RESTORE (box trở lại trạng thái trước phiếu).</summary>
public sealed record BoxEffectDto(string BoxCode, string Effect, string Detail);
/// <summary>Mode: REJECTED (phiếu bị từ chối, không đổi tồn) hoặc UNDO (hoàn tác phiếu đã ghi nhận, tồn trở lại như trước phiếu).</summary>
public sealed record ReceiptDeletionDto(Guid ReceiptId, string Number, string Type, string Status, string Mode, bool Allowed,
    List<string> Blockers, List<BoxEffectDto> Boxes);

/// <summary>Xóa nhiều phiếu: ReceiptIds là phiếu chọn trực tiếp; BoxIds là box chọn để xóa (máy chủ thêm mọi phiếu đã ghi nhận trên các box đó).</summary>
public sealed record BulkReceiptDeletionRequest(List<Guid>? ReceiptIds, List<Guid>? BoxIds);
/// <summary>Kết quả của từng phiếu khi xóa nhiều phiếu.</summary>
public static class BulkOutcomes
{
    /// <summary>Phiếu bị từ chối: xóa, tồn không đổi.</summary>
    public const string Delete = "DELETE";
    /// <summary>Phiếu đã ghi nhận: hoàn tác rồi xóa.</summary>
    public const string Undo = "UNDO";
    /// <summary>Không xóa được (lý do ở Blockers); phiếu và box giữ nguyên.</summary>
    public const string Keep = "KEEP";
}

/// <summary>Outcome: xem <see cref="BulkOutcomes"/>. Boxes: box sẽ bị xóa/khôi phục khi phiếu được xóa.</summary>
public sealed record BulkReceiptItemDto(Guid ReceiptId, string Number, string Type, string Status, string Outcome, List<string> Blockers,
    List<BoxEffectDto> Boxes);
/// <summary>
/// Kết quả xóa nhiều phiếu (Committed = false: chỉ xem trước, dữ liệu không đổi). SetId định danh đúng tập phiếu ReceiptIds để gắn mã xác nhận email.
/// Items theo thứ tự xử lý (phiếu mới nhất trước). BoxesDeleted/BoxesRestored đếm mã box bị xóa / trở lại trạng thái trước phiếu.
/// </summary>
public sealed record BulkReceiptDeletionDto(Guid SetId, bool Committed, List<Guid> ReceiptIds, int Deleted, int Kept, int BoxesDeleted, int BoxesRestored,
    List<BulkReceiptItemDto> Items);

/// <summary>Tập phiếu của một lần xóa nhiều phiếu.</summary>
public static class ReceiptSets
{
    /// <summary>Số phiếu tối đa mỗi lần (mỗi phiếu được kiểm tra và hoàn tác trong cùng một giao dịch).</summary>
    public const int MaxCount = 200;

    /// <summary>Định danh cố định của một tập phiếu (không phụ thuộc thứ tự): mã xác nhận email chỉ dùng được cho đúng tập này.</summary>
    public static Guid IdOf(IEnumerable<Guid> receiptIds)
    {
        var text = string.Join(',', receiptIds.Distinct().Order().Select(id => id.ToString("N")));
        return new Guid(SHA256.HashData(Encoding.ASCII.GetBytes("sanova-receipt-set:" + text)).AsSpan(0, 16));
    }
}

/// <summary>
/// Xóa dữ liệu theo quyết định của chủ hệ thống (2026-12-01). Mọi thao tác cần mã xác nhận email (StepUpService) và ghi nhật ký quản trị.
/// - Sản phẩm, kho: chỉ xóa khi chưa từng có box hay phiếu. Đã dùng thì vẫn có "Ngưng dùng".
/// - Phiếu bị từ chối: xóa ngay (không làm đổi tồn).
/// - Phiếu đã ghi nhận: hoàn tác nếu là phiếu cuối cùng chạm tới mọi box của nó. Tồn, vị trí, chỗ chứa trở lại như trước phiếu;
///   box do phiếu tạo ra bị xóa. Sổ chuyển động của phiếu bị xóa có kiểm soát (sanova.ledger_purge).
/// - Dọn sạch dữ liệu một kho: xóa mọi phiếu, box, lịch sử; giữ sản phẩm, kệ, tầng, bộ phận, tài khoản. Thiết bị tự tải lại cache.
/// Thiết bị biết qua luồng thay đổi: tombstone BOX/RECEIPT và cờ Reset (WarehouseChangeCounter.ResetBeforeSeq).
/// </summary>
public sealed class DeletionService(SanovaDbContext db, TimeProvider clock)
{
    private const string EffectDelete = "DELETE";
    private const string EffectRestore = "RESTORE";

    // ------------------------------------------------------------------ sản phẩm
    public async Task<ProductUsageDto> ProductUsageAsync(Guid id, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Không tìm thấy sản phẩm.");
        var boxes = await db.Boxes.CountAsync(b => b.ProductId == id, ct);
        var lines = await db.ReceiptLines.CountAsync(l => l.ProductId == id, ct);
        var batches = await db.Batches.CountAsync(b => b.ProductId == id, ct);
        var deletable = boxes == 0 && lines == 0 && batches == 0;
        return new ProductUsageDto(p.Id, p.CanonicalCode, boxes, lines, batches, deletable,
            deletable ? null : $"Sản phẩm đã có {boxes} box và {lines} dòng phiếu nên không xóa được. Dùng Ngưng dùng để giữ lịch sử.");
    }

    public async Task DeleteProductAsync(UserContext actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var p = await db.Products.FromSqlInterpolated($"SELECT * FROM products WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(ct)
                ?? throw ApiException.NotFound("Không tìm thấy sản phẩm.");
        var usage = await ProductUsageAsync(id, ct);
        if (!usage.Deletable) throw ApiException.Conflict(ErrorCodes.InUse, usage.Reason!);

        // Tầng chỉ cho phép sản phẩm này: bỏ khỏi danh sách cho phép, báo thiết bị qua luồng thay đổi của từng kho.
        var rules = await db.LocationProductRules.Where(r => r.ProductId == id).ToListAsync(ct);
        var locationIds = rules.Select(r => r.LocationId).ToList();
        var locations = await db.Locations.Where(l => locationIds.Contains(l.Id)).ToListAsync(ct);
        foreach (var wh in locations.GroupBy(l => l.WarehouseId))
        {
            var seq = await NextSeqAsync(wh.Key, ct);
            foreach (var l in wh) { l.Version++; l.ChangeSeq = seq; }
        }
        db.LocationProductRules.RemoveRange(rules);
        db.ProductAliases.RemoveRange(await db.ProductAliases.Where(a => a.ProductId == id).ToListAsync(ct));
        db.Products.Remove(p);
        Audit(actor, "DELETE", "PRODUCT", p.Id.ToString(), p.CanonicalCode, null,
            new { before = new { p.CanonicalCode, p.Name, p.BoxPrefix, p.ShortCode, p.DefaultPackSize, p.Active }, rules = locations.Count });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // ------------------------------------------------------------------ kho
    public async Task<List<AdminWarehouseDto>> WarehousesAsync(CancellationToken ct)
    {
        var list = await db.Warehouses.AsNoTracking().OrderBy(w => w.Code).ToListAsync(ct);
        var result = new List<AdminWarehouseDto>();
        foreach (var w in list) result.Add(await WarehouseUsageAsync(w, ct));
        return result;
    }

    private async Task<AdminWarehouseDto> WarehouseUsageAsync(Warehouse w, CancellationToken ct)
    {
        var shelves = await db.Shelves.CountAsync(s => s.WarehouseId == w.Id, ct);
        var locations = await db.Locations.CountAsync(l => l.WarehouseId == w.Id, ct);
        var boxes = await db.Boxes.CountAsync(b => b.WarehouseId == w.Id, ct);
        var receipts = await db.Receipts.CountAsync(r => r.WarehouseId == w.Id, ct);
        var ops = await db.SyncOperations.CountAsync(o => o.WarehouseId == w.Id, ct);
        var users = await db.UserWarehouseRoles.CountAsync(r => r.WarehouseId == w.Id, ct);
        var deletable = boxes == 0 && receipts == 0 && ops == 0;
        return new AdminWarehouseDto(w.Id, w.Code, w.Name, w.Active, shelves, locations, boxes, receipts, users, deletable,
            deletable ? null : $"Kho đã có {boxes} box và {receipts} phiếu. Muốn xóa kho, dọn sạch dữ liệu kho trước.");
    }

    public async Task<AdminWarehouseDto> WarehouseUsageAsync(Guid id, CancellationToken ct) =>
        await WarehouseUsageAsync(await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct)
                                  ?? throw ApiException.NotFound("Không tìm thấy kho."), ct);

    /// <summary>Xóa kho chưa có box/phiếu cùng cấu hình của nó (kệ, tầng, bộ phận, quyền theo kho, bộ đếm).</summary>
    public async Task DeleteWarehouseAsync(UserContext actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var w = await db.Warehouses.FromSqlInterpolated($"SELECT * FROM warehouses WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(ct)
                ?? throw ApiException.NotFound("Không tìm thấy kho.");
        await NextSeqAsync(id, ct); // khóa bộ đếm của kho: chặn phiếu mới trong lúc xóa
        var usage = await WarehouseUsageAsync(w, ct);
        if (!usage.Deletable) throw ApiException.Conflict(ErrorCodes.InUse, usage.Reason!);
        await Sql($"DELETE FROM location_product_rules WHERE location_id IN (SELECT id FROM locations WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM location_occupancy WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM reconciliation_items WHERE run_id IN (SELECT id FROM reconciliation_runs WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM reconciliation_runs WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM locations WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM shelves WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM departments WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM batches WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM import_rows WHERE batch_id IN (SELECT id FROM import_batches WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM import_batches WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM catalog_tombstones WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM catalog_audit_logs WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM user_warehouse_roles WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM receipt_number_counters WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM warehouse_change_counters WHERE warehouse_id = {id}", ct);
        db.Warehouses.Remove(w);
        Audit(actor, "DELETE", "WAREHOUSE", w.Id.ToString(), w.Code, null,
            new { w.Code, w.Name, usage.Shelves, usage.Locations, usage.Users });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task EnsurePurgeConfirmationAsync(Guid id, string? confirmCode, CancellationToken ct)
    {
        var code = await db.Warehouses.AsNoTracking().Where(w => w.Id == id).Select(w => w.Code).FirstOrDefaultAsync(ct)
                   ?? throw ApiException.NotFound("Không tìm thấy kho.");
        if (!string.Equals((confirmCode ?? "").Trim(), code, StringComparison.OrdinalIgnoreCase))
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ConfirmationMismatch, $"Gõ đúng mã kho {code} để xác nhận.",
                new { fields = new[] { "confirmCode" } });
    }

    /// <summary>
    /// Dọn sạch dữ liệu nghiệp vụ của một kho (ví dụ dữ liệu demo trước khi dùng thật): mọi phiếu, box, lô, sổ chuyển động, đối soát,
    /// nhập Excel. Giữ sản phẩm, kệ, tầng (chỗ chứa về 0), bộ phận, tài khoản, nhật ký. Thiết bị có dữ liệu cũ sẽ được yêu cầu tải lại.
    /// </summary>
    public async Task<PurgeResultDto> PurgeWarehouseAsync(UserContext actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var w = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Không tìm thấy kho.");
        var seq = await NextSeqAsync(id, ct); // khóa bộ đếm của kho tới hết giao dịch: không phiếu nào ghi nhận chen vào
        var now = clock.GetUtcNow();
        var receiptIds = await db.Receipts.Where(r => r.WarehouseId == id).Select(r => r.Id).ToArrayAsync(ct);
        var boxCount = await db.Boxes.CountAsync(b => b.WarehouseId == id, ct);
        var movementCount = await db.StockMovements.CountAsync(m => m.WarehouseId == id, ct);

        await db.Database.ExecuteSqlRawAsync("SET LOCAL sanova.ledger_purge = 'on'", ct);
        await Sql($"DELETE FROM notification_reads WHERE event_id IN (SELECT id FROM receipt_events WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM receipt_events WHERE warehouse_id = {id}", ct);
        await Sql($"""
            DELETE FROM return_allocations WHERE issue_line_id IN (SELECT issue_line_id FROM issue_line_balances WHERE warehouse_id = {id})
               OR return_line_id IN (SELECT l.id FROM receipt_lines l JOIN receipts r ON r.id = l.receipt_id WHERE r.warehouse_id = {id})
            """, ct);
        await Sql($"DELETE FROM issue_line_balances WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM stock_movements WHERE warehouse_id = {id}", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL sanova.ledger_purge = 'off'", ct);
        await Sql($"DELETE FROM receipt_lines WHERE receipt_id IN (SELECT id FROM receipts WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM reconciliation_items WHERE run_id IN (SELECT id FROM reconciliation_runs WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM reconciliation_runs WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM sync_operations WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM receipts WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM box_states WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM boxes WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM batches WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM import_rows WHERE batch_id IN (SELECT id FROM import_batches WHERE warehouse_id = {id})", ct);
        await Sql($"DELETE FROM import_batches WHERE warehouse_id = {id}", ct);
        await Sql($"DELETE FROM receipt_number_counters WHERE warehouse_id = {id}", ct);
        await Sql($"UPDATE location_occupancy SET occupied_slots = 0, version = version + 1, change_seq = {seq} WHERE warehouse_id = {id}", ct);
        // Thiết bị có cursor cũ hơn mốc này phải xóa cache của kho và tải lại; phiếu đã xóa được báo qua tombstone để gỡ khỏi máy.
        await Sql($"UPDATE warehouse_change_counters SET reset_before_seq = {seq} WHERE warehouse_id = {id}", ct);
        foreach (var rid in receiptIds)
            db.CatalogTombstones.Add(new CatalogTombstone { WarehouseId = id, EntityType = TombstoneTypes.Receipt, EntityId = rid, ChangeSeq = seq, DeletedAt = now });
        Audit(actor, "PURGE", "WAREHOUSE", w.Id.ToString(), w.Code, w.Id,
            new { receipts = receiptIds.Length, boxes = boxCount, movements = movementCount });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new PurgeResultDto(receiptIds.Length, boxCount, movementCount);
    }

    // ------------------------------------------------------------------ phiếu
    public async Task<ReceiptDeletionDto> PreviewReceiptAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var r = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Không tìm thấy phiếu.");
        if (!user.CanManage(r.WarehouseId)) throw ApiException.Forbidden();
        return await PlanAsync(r, ct);
    }

    public async Task DeleteReceiptAsync(UserContext user, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var r = await db.Receipts.FromSqlInterpolated($"SELECT * FROM receipts WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(ct)
                ?? throw ApiException.NotFound("Không tìm thấy phiếu.");
        if (!user.CanManage(r.WarehouseId)) throw ApiException.Forbidden();
        var seq = await NextSeqAsync(r.WarehouseId, ct); // khóa bộ đếm của kho: kiểm tra và hoàn tác không bị phiếu mới chen vào
        var plan = await PlanAsync(r, ct);
        if (!plan.Allowed)
            throw ApiException.Conflict(ErrorCodes.NotDeletable, string.Join(" ", plan.Blockers), new { blockers = plan.Blockers });
        await RemoveAsync(user, r, plan, seq, clock.GetUtcNow(), ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>
    /// Xóa nhiều phiếu trong một giao dịch, theo đúng quy tắc của xóa từng phiếu. Phiếu mới nhất xử lý trước, nên phiếu sau trên cùng box được
    /// hoàn tác trước và phiếu trước nó không còn bị chặn. Phiếu vẫn bị chặn thì giữ lại kèm lý do; phiếu khác vẫn được xóa.
    /// commit = false: chạy thử rồi hoàn lại toàn bộ (xem trước chính xác, kể cả chỗ chứa thay đổi giữa các phiếu).
    /// </summary>
    public async Task<BulkReceiptDeletionDto> DeleteManyAsync(UserContext user, IReadOnlyCollection<Guid> receiptIds, IReadOnlyCollection<Guid> boxIds,
        bool commit, CancellationToken ct)
    {
        var ids = (await ResolveAsync(receiptIds, boxIds, ct)).ToArray();
        if (ids.Length == 0)
            throw ApiException.Validation(boxIds.Count > 0 ? "Các box đã chọn chưa có phiếu nào đã ghi nhận." : "Chưa chọn phiếu nào để xóa.");
        if (ids.Length > ReceiptSets.MaxCount)
            throw ApiException.Validation($"Mỗi lần xóa tối đa {ReceiptSets.MaxCount} phiếu (đang có {ids.Length}). Chọn bớt rồi thử lại.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            // Khóa phiếu theo thứ tự id: hai lần xóa nhiều chạy cùng lúc không khóa chéo nhau.
            var receipts = await db.Receipts.FromSqlInterpolated($"SELECT * FROM receipts WHERE id = ANY({ids}) ORDER BY id FOR UPDATE").ToListAsync(ct);
            if (receipts.Count < ids.Length)
                throw ApiException.NotFound($"{ids.Length - receipts.Count} phiếu đã chọn không còn trên máy chủ (có thể vừa bị xóa). Tải lại danh sách rồi chọn lại.");
            if (receipts.Any(r => !user.CanManage(r.WarehouseId))) throw ApiException.Forbidden();
            // Khóa bộ đếm từng kho tới hết giao dịch: không phiếu mới nào được ghi nhận chen vào giữa lúc kiểm tra và hoàn tác.
            var seqs = new Dictionary<Guid, long>();
            foreach (var wid in receipts.Select(r => r.WarehouseId).Distinct().Order()) seqs[wid] = await NextSeqAsync(wid, ct);

            var (done, kept) = await RemoveNewestFirstAsync(user, receipts, seqs, clock.GetUtcNow(), ct);
            var effects = done.SelectMany(i => i.Boxes).ToList();
            var deletedBoxes = effects.Where(b => b.Effect == EffectDelete).Select(b => b.BoxCode).ToHashSet();
            var restoredBoxes = effects.Where(b => b.Effect == EffectRestore && !deletedBoxes.Contains(b.BoxCode)).Select(b => b.BoxCode).ToHashSet();
            var setId = ReceiptSets.IdOf(ids);
            if (commit && done.Count > 0)
            {
                var warehouses = receipts.Select(r => r.WarehouseId).Distinct().ToList();
                Audit(user, "BULK_DELETE", "RECEIPT", setId.ToString(), $"{done.Count} phiếu", warehouses.Count == 1 ? warehouses[0] : null,
                    new { deleted = done.Select(i => i.Number).ToList(), kept = kept.Select(i => i.Number).ToList(),
                          boxesDeleted = deletedBoxes.Count, boxesRestored = restoredBoxes.Count });
                await db.SaveChangesAsync(ct);
            }
            if (commit) await tx.CommitAsync(ct);
            else await tx.RollbackAsync(ct);
            return new BulkReceiptDeletionDto(setId, commit, [.. ids], done.Count, kept.Count, deletedBoxes.Count, restoredBoxes.Count, [.. done, .. kept]);
        }
        finally
        {
            // Chạy thử (hoặc lỗi giữa chừng): bỏ mọi thực thể đang theo dõi, chúng không còn khớp với cơ sở dữ liệu.
            if (!commit) db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Xóa lần lượt, phiếu mới nhất trước. Lượt sau xét lại các phiếu còn bị chặn nếu lượt trước có phiếu được xóa
    /// (phiếu chặn nó có thể vừa bị xóa). Trả về phiếu đã xóa theo thứ tự xử lý và phiếu giữ lại kèm lý do mới nhất.
    /// </summary>
    private async Task<(List<BulkReceiptItemDto> Done, List<BulkReceiptItemDto> Kept)> RemoveNewestFirstAsync(UserContext user, List<Receipt> receipts,
        Dictionary<Guid, long> seqs, DateTimeOffset now, CancellationToken ct)
    {
        var done = new List<BulkReceiptItemDto>();
        var kept = new Dictionary<Guid, BulkReceiptItemDto>();
        var pending = receipts.OrderByDescending(r => r.ChangeSeq).ThenByDescending(r => r.ServerReceivedAt).ToList();
        var progress = true;
        while (progress && pending.Count > 0)
        {
            progress = false;
            foreach (var r in pending.ToList())
            {
                var plan = await PlanAsync(r, ct);
                if (!plan.Allowed)
                {
                    kept[r.Id] = new BulkReceiptItemDto(r.Id, plan.Number, r.Type, r.Status, BulkOutcomes.Keep, plan.Blockers, plan.Boxes);
                    continue;
                }
                await RemoveAsync(user, r, plan, seqs[r.WarehouseId], now, ct);
                done.Add(new BulkReceiptItemDto(r.Id, plan.Number, r.Type, r.Status,
                    plan.Mode == "UNDO" ? BulkOutcomes.Undo : BulkOutcomes.Delete, [], plan.Boxes));
                kept.Remove(r.Id);
                pending.Remove(r);
                progress = true;
            }
        }
        return (done, [.. pending.Select(r => kept[r.Id])]);
    }

    /// <summary>Phiếu chọn trực tiếp + mọi phiếu có chuyển động trên các box đã chọn (xóa box = hoàn tác các phiếu đã ghi nhận trên box).</summary>
    private async Task<List<Guid>> ResolveAsync(IReadOnlyCollection<Guid> receiptIds, IReadOnlyCollection<Guid> boxIds, CancellationToken ct)
    {
        var ids = new HashSet<Guid>(receiptIds);
        if (boxIds.Count > 0)
        {
            var boxes = boxIds.Distinct().ToArray();
            if (boxes.Length > ReceiptSets.MaxCount)
                throw ApiException.Validation($"Mỗi lần xóa tối đa {ReceiptSets.MaxCount} box (đang chọn {boxes.Length}).");
            var found = await db.Boxes.CountAsync(b => boxes.Contains(b.Id), ct);
            if (found < boxes.Length)
                throw ApiException.NotFound($"{boxes.Length - found} box đã chọn không còn trên máy chủ (có thể vừa bị xóa). Tải lại danh sách rồi chọn lại.");
            ids.UnionWith(await db.StockMovements.AsNoTracking().Where(m => boxes.Contains(m.BoxId)).Select(m => m.ReceiptId).Distinct().ToListAsync(ct));
        }
        return [.. ids.Order()];
    }

    /// <summary>Xóa phiếu đã khóa và đã kiểm tra (Allowed): hoàn tác nếu đã ghi nhận, báo thiết bị qua tombstone, ghi nhật ký quản trị.</summary>
    private async Task RemoveAsync(UserContext user, Receipt r, ReceiptDeletionDto plan, long seq, DateTimeOffset now, CancellationToken ct)
    {
        var deletedBoxes = r.Status == ReceiptStatuses.Synced ? await UndoAsync(r, seq, now, ct) : [];

        var eventIds = await db.ReceiptEvents.Where(e => e.ReceiptId == r.Id).Select(e => e.Id).ToListAsync(ct);
        await db.NotificationReads.Where(x => eventIds.Contains(x.EventId)).ExecuteDeleteAsync(ct);
        await db.ReceiptEvents.Where(e => e.ReceiptId == r.Id).ExecuteDeleteAsync(ct);
        db.CatalogTombstones.Add(new CatalogTombstone { WarehouseId = r.WarehouseId, EntityType = TombstoneTypes.Receipt, EntityId = r.Id, ChangeSeq = seq, DeletedAt = now });
        foreach (var b in deletedBoxes)
            db.CatalogTombstones.Add(new CatalogTombstone { WarehouseId = r.WarehouseId, EntityType = TombstoneTypes.Box, EntityId = b, ChangeSeq = seq, DeletedAt = now });
        db.Receipts.Remove(r);
        Audit(user, r.Status == ReceiptStatuses.Synced ? "UNDO" : "DELETE", "RECEIPT", r.Id.ToString(), plan.Number, r.WarehouseId,
            new { r.Type, r.Status, r.TotalPcs, boxes = plan.Boxes.Select(b => new { b.BoxCode, b.Effect }).ToList() });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Đưa box, chỗ chứa, số đã giao/hoàn về trạng thái trước phiếu; trả về box do phiếu tạo (đã xóa).</summary>
    private async Task<List<Guid>> UndoAsync(Receipt r, long seq, DateTimeOffset now, CancellationToken ct)
    {
        var lines = await db.ReceiptLines.Where(l => l.ReceiptId == r.Id).OrderBy(l => l.LineNo).ToListAsync(ct);
        var lineIds = lines.Select(l => l.Id).ToArray();
        var movements = await db.StockMovements.AsNoTracking().Where(m => m.ReceiptId == r.Id).ToListAsync(ct);
        var boxIds = movements.Select(m => m.BoxId).Distinct().ToArray();
        var states = await db.BoxStates.FromSqlInterpolated($"SELECT * FROM box_states WHERE box_id = ANY({boxIds}) FOR UPDATE")
            .ToDictionaryAsync(s => s.BoxId, ct);
        var created = await db.Boxes.Where(b => boxIds.Contains(b.Id) && b.OriginReceiptId == r.Id).ToListAsync(ct);
        var createdIds = created.Select(b => b.Id).ToHashSet();
        var locIds = movements.Where(m => m.LocationId != null).Select(m => m.LocationId!.Value).Distinct().ToArray();
        var occupancy = await db.LocationOccupancies.FromSqlInterpolated($"SELECT * FROM location_occupancy WHERE location_id = ANY({locIds}) FOR UPDATE")
            .ToDictionaryAsync(o => o.LocationId, ct);

        // Chỗ chứa: đảo mọi DeltaSlots của phiếu.
        foreach (var m in movements.Where(m => m.LocationId != null && m.DeltaSlots != 0))
        {
            var o = occupancy[m.LocationId!.Value];
            o.OccupiedSlots -= m.DeltaSlots;
            o.Version++;
            o.ChangeSeq = seq;
        }

        switch (r.Type)
        {
            case ReceiptTypes.Issue:
                foreach (var l in lines)
                {
                    var s = states[l.BoxId!.Value];
                    s.PhysicalState = BoxStates.OnShelf;
                    s.CurrentLocationId = l.SourceLocationId;
                    s.OnShelfPcs = l.ActualPcs;
                }
                db.IssueLineBalances.RemoveRange(await db.IssueLineBalances.Where(i => lineIds.Contains(i.IssueLineId)).ToListAsync(ct));
                break;
            case ReceiptTypes.Transfer:
                foreach (var l in lines) states[l.BoxId!.Value].CurrentLocationId = l.SourceLocationId;
                break;
            case ReceiptTypes.Return:
                var issueIds = lines.Where(l => l.OriginalIssueLineId != null).Select(l => l.OriginalIssueLineId!.Value).Distinct().ToArray();
                var balances = await db.IssueLineBalances
                    .FromSqlInterpolated($"SELECT * FROM issue_line_balances WHERE issue_line_id = ANY({issueIds}) FOR UPDATE")
                    .ToDictionaryAsync(i => i.IssueLineId, ct);
                foreach (var l in lines)
                {
                    var b = balances[l.OriginalIssueLineId!.Value];
                    b.ReturnedPcs -= l.ActualPcs;
                    b.ChangeSeq = seq;
                    var boxId = l.BoxId!.Value;
                    if (createdIds.Contains(boxId)) continue; // thùng mới do phiếu này tạo: xóa bên dưới
                    var s = states[boxId];
                    if (l.ContainerKind == ContainerKinds.Original)
                    {
                        s.PhysicalState = BoxStates.Issued;
                        s.CurrentLocationId = null;
                        s.OnShelfPcs = 0;
                    }
                    else
                    {
                        s.OnShelfPcs -= l.ActualPcs;
                    }
                }
                db.ReturnAllocations.RemoveRange(await db.ReturnAllocations.Where(a => lineIds.Contains(a.ReturnLineId)).ToListAsync(ct));
                break;
            // Phiếu nhập (kể cả nhập tồn đầu kỳ): mọi box do phiếu tạo, xóa bên dưới.
        }

        // Sổ chuyển động chỉ ghi nối tiếp; ngoại lệ có kiểm soát cho riêng phiếu này (trigger kiểm tra sanova.ledger_purge).
        await db.Database.ExecuteSqlRawAsync("SET LOCAL sanova.ledger_purge = 'on'", ct);
        await Sql($"DELETE FROM stock_movements WHERE receipt_id = {r.Id}", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL sanova.ledger_purge = 'off'", ct);

        foreach (var s in states.Values.Where(s => !createdIds.Contains(s.BoxId)))
        {
            s.Version++;
            s.UpdatedAt = now;
            s.ChangeSeq = seq;
            s.LastOperationId = await db.StockMovements.Where(m => m.BoxId == s.BoxId)
                .OrderByDescending(m => m.ChangeSeq).ThenByDescending(m => m.Id).Select(m => (Guid?)m.OperationId).FirstOrDefaultAsync(ct);
        }
        db.BoxStates.RemoveRange(states.Values.Where(s => createdIds.Contains(s.BoxId)));
        db.Boxes.RemoveRange(created);
        db.ReceiptLines.RemoveRange(lines);
        await db.SaveChangesAsync(ct);

        // Lô do phiếu nhập này tạo và không còn box nào dùng.
        var batchIds = created.Select(b => b.BatchId).Distinct().ToArray();
        if (batchIds.Length > 0)
            await Sql($"DELETE FROM batches b WHERE b.id = ANY({batchIds}) AND NOT EXISTS (SELECT 1 FROM boxes x WHERE x.batch_id = b.id)", ct);
        return [.. createdIds];
    }

    private async Task<ReceiptDeletionDto> PlanAsync(Receipt r, CancellationToken ct)
    {
        var number = r.ServerDisplayNumber ?? r.LocalDisplayNumber;
        if (r.Status == ReceiptStatuses.Rejected)
            return new ReceiptDeletionDto(r.Id, number, r.Type, r.Status, "REJECTED", true, [], []);

        var blockers = new List<string>();
        var lines = await db.ReceiptLines.AsNoTracking().Where(l => l.ReceiptId == r.Id).OrderBy(l => l.LineNo).ToListAsync(ct);
        var movements = await db.StockMovements.AsNoTracking().Where(m => m.ReceiptId == r.Id).ToListAsync(ct);
        var boxIds = movements.Select(m => m.BoxId).Distinct().ToList();
        var boxes = await db.Boxes.AsNoTracking().Where(b => boxIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        var created = boxes.Values.Where(b => b.OriginReceiptId == r.Id).Select(b => b.Id).ToHashSet();

        var later = await (from m in db.StockMovements.AsNoTracking()
                           join x in db.Receipts.AsNoTracking() on m.ReceiptId equals x.Id
                           where boxIds.Contains(m.BoxId) && m.ChangeSeq > r.ChangeSeq
                           select new { m.BoxId, Number = x.ServerDisplayNumber ?? x.LocalDisplayNumber }).Distinct().ToListAsync(ct);
        foreach (var g in later.GroupBy(x => x.BoxId))
            blockers.Add($"Box {boxes[g.Key].BoxCode} đã có phiếu {string.Join(", ", g.Select(x => x.Number).Distinct())} sau phiếu này; xóa phiếu đó trước.");

        if (r.Type == ReceiptTypes.Issue)
        {
            var lineIds = lines.Select(l => l.Id).ToList();
            var returns = await (from a in db.ReturnAllocations.AsNoTracking()
                                 join l in db.ReceiptLines.AsNoTracking() on a.ReturnLineId equals l.Id
                                 join x in db.Receipts.AsNoTracking() on l.ReceiptId equals x.Id
                                 where lineIds.Contains(a.IssueLineId)
                                 select x.ServerDisplayNumber ?? x.LocalDisplayNumber).Distinct().ToListAsync(ct);
            if (returns.Count > 0) blockers.Add($"Đã có phiếu hoàn {string.Join(", ", returns)} từ phiếu xuất này; xóa phiếu hoàn trước.");
        }
        if (created.Count > 0)
        {
            var derived = await db.Boxes.AsNoTracking().Where(b => b.SourceBoxId != null && created.Contains(b.SourceBoxId.Value) && b.OriginReceiptId != r.Id)
                .Select(b => b.BoxCode).ToListAsync(ct);
            if (derived.Count > 0) blockers.Add($"Đã có thùng {string.Join(", ", derived)} tạo từ box của phiếu này.");
        }

        // Vị trí nhận lại box khi hoàn tác: phải còn hoạt động và còn chỗ.
        var undoSlots = movements.Where(m => m.LocationId != null && m.DeltaSlots != 0).GroupBy(m => m.LocationId!.Value)
            .ToDictionary(g => g.Key, g => -g.Sum(m => m.DeltaSlots));
        var gaining = undoSlots.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
        if (gaining.Count > 0)
        {
            var locations = await (from l in db.Locations.AsNoTracking()
                                   join o in db.LocationOccupancies.AsNoTracking() on l.Id equals o.LocationId
                                   where gaining.Contains(l.Id)
                                   select new { l.Id, l.Code, l.Active, l.CapacitySlots, o.OccupiedSlots }).ToListAsync(ct);
            foreach (var l in locations)
            {
                if (!l.Active) blockers.Add($"Tầng {l.Code} đang ngưng dùng nên không trả box về được.");
                else if (l.OccupiedSlots + undoSlots[l.Id] > l.CapacitySlots)
                    blockers.Add($"Tầng {l.Code} đã đầy ({l.OccupiedSlots}/{l.CapacitySlots} chỗ) nên không trả box về được.");
            }
        }

        var effects = lines.Select(l => Effect(r.Type, l, created)).ToList();
        return new ReceiptDeletionDto(r.Id, number, r.Type, r.Status, "UNDO", blockers.Count == 0, blockers, effects);
    }

    private static BoxEffectDto Effect(string type, ReceiptLine l, HashSet<Guid> created)
    {
        var pcs = l.ActualPcs.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        if (l.BoxId is { } id && created.Contains(id))
            return new BoxEffectDto(l.BoxCode, EffectDelete, type == ReceiptTypes.Inbound
                ? $"Xóa box (phiếu này tạo), trả chỗ ở {l.DestinationLocationCode}"
                : $"Xóa thùng mới (phiếu này tạo), trả chỗ ở {l.DestinationLocationCode}");
        return new BoxEffectDto(l.BoxCode, EffectRestore, type switch
        {
            ReceiptTypes.Issue => $"Trở lại {l.SourceLocationCode} với {pcs} PCS",
            ReceiptTypes.Transfer => $"Về lại {l.SourceLocationCode}, rời {l.DestinationLocationCode}",
            _ when l.ContainerKind == ContainerKinds.Original => $"Trở lại trạng thái đã xuất, rời {l.DestinationLocationCode}",
            _ => $"Bớt {pcs} PCS đã hoàn vào thùng",
        });
    }

    // ------------------------------------------------------------------ tiện ích
    private Task<int> Sql(FormattableString sql, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(sql, ct);

    /// <summary>Lấy mốc thay đổi mới của kho (khóa dòng bộ đếm tới hết giao dịch, như khi ghi nhận phiếu).</summary>
    private async Task<long> NextSeqAsync(Guid wid, CancellationToken ct)
    {
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        var tx = db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction;
        await using var cmd = new NpgsqlCommand(
            "INSERT INTO warehouse_change_counters (warehouse_id, last_seq) VALUES (@w, 1) " +
            "ON CONFLICT (warehouse_id) DO UPDATE SET last_seq = warehouse_change_counters.last_seq + 1 RETURNING last_seq", conn, tx);
        cmd.Parameters.AddWithValue("w", wid);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
    }

    private void Audit(UserContext actor, string action, string entityType, string? entityId, string? label, Guid? warehouseId, object detail) =>
        db.AdminAuditLogs.Add(new AdminAuditLog
        {
            At = clock.GetUtcNow(), ActorId = actor.UserId, ActorName = actor.DisplayName, Action = action, EntityType = entityType,
            EntityId = entityId, EntityLabel = label, WarehouseId = warehouseId, Result = "OK", DetailJson = Json.Serialize(detail),
        });
}
