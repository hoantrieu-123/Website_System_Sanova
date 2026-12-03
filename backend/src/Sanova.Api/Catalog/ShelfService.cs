using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Catalog;

public sealed record CreateShelfRequest(string Code, string Name);
public sealed record UpdateShelfRequest(string Name, bool Active, int Version);
public sealed record CreateLocationRequest(string TierCode, string TierName, int CapacitySlots, List<Guid>? AllowedProductIds, int? SortOrder);
public sealed record UpdateLocationRequest(string TierName, int CapacitySlots, bool Active, List<Guid>? AllowedProductIds, int Version);
public sealed record LocationLabelDto(Guid LocationId, string WarehouseCode, string ShelfCode, string TierName, string Code, string QrPayload);

/// <summary>
/// Quản lý kệ/tầng (UC-006, chỉ TL, chỉ khi online). Mã vị trí ổn định không đổi sau khi tạo (QR cũ không trỏ nhầm).
/// Ngưng sử dụng bị chặn khi còn hàng; chỉ xóa cứng kệ chưa từng có lịch sử (DeleteShelfAsync). Sửa có kiểm tra version (chống ghi đè người khác).
/// </summary>
public sealed partial class ShelfService(SanovaDbContext db, TimeProvider clock, ChangeFeedService feed)
{
    [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{0,31}$")]
    private static partial Regex ShelfCodePattern();

    [GeneratedRegex("^[A-Z0-9]{1,16}$")]
    private static partial Regex TierCodePattern();

    public async Task<ShelfDto> CreateShelfAsync(UserContext user, Guid wid, CreateShelfRequest req, CancellationToken ct)
    {
        RequireTl(user, wid);
        var code = (req.Code ?? "").Trim().ToUpperInvariant();
        var name = (req.Name ?? "").Trim();
        var fields = new List<string>();
        if (!ShelfCodePattern().IsMatch(code)) fields.Add("code");
        if (name.Length is 0 or > 128) fields.Add("name");
        if (fields.Count > 0) throw ApiException.Validation("Mã kệ (chữ/số, tối đa 32) và tên kệ là bắt buộc.", new { fields });

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        if (await db.Shelves.AnyAsync(s => s.WarehouseId == wid && s.Code == code, ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã kệ {code} đã tồn tại trong kho.", new { field = "code" });
        var now = clock.GetUtcNow();
        var seq = await NextSeqAsync(wid, ct);
        var shelf = new Shelf
        {
            Id = Guid.NewGuid(), WarehouseId = wid, Code = code, Name = name, Active = true, Version = 1,
            ChangeSeq = seq, CreatedAt = now, UpdatedAt = now, UpdatedBy = user.UserId,
        };
        db.Shelves.Add(shelf);
        Audit(wid, "SHELF", shelf.Id, "CREATE", user, now, new { code, name });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Mã kệ {code} đã tồn tại trong kho.", new { field = "code" });
        }
        await tx.CommitAsync(ct);
        return ToDto(shelf);
    }

    public async Task<ShelfDto> UpdateShelfAsync(UserContext user, Guid shelfId, UpdateShelfRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var shelf = await db.Shelves.FromSqlInterpolated($"SELECT * FROM shelves WHERE id = {shelfId} FOR UPDATE").FirstOrDefaultAsync(ct)
                    ?? throw ApiException.NotFound("Không tìm thấy kệ.");
        RequireTl(user, shelf.WarehouseId);
        if (shelf.Version != req.Version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Kệ vừa được người khác sửa. Tải bản mới để đối chiếu.", new { current = ToDto(shelf) });
        var name = (req.Name ?? "").Trim();
        if (name.Length is 0 or > 128) throw ApiException.Validation("Tên kệ là bắt buộc.", new { fields = new[] { "name" } });
        var now = clock.GetUtcNow();
        var locations = await db.Locations.Where(l => l.ShelfId == shelf.Id).ToListAsync(ct);
        if (shelf.Active && !req.Active)
        {
            var ids = locations.Select(l => l.Id).ToArray();
            var occupied = await LockOccupancyAsync(ids, ct);
            var busy = occupied.Where(o => o.OccupiedSlots > 0).Select(o => locations.First(l => l.Id == o.LocationId).Code).ToList();
            if (busy.Count > 0)
                throw ApiException.Conflict(ErrorCodes.LocationOccupied, "Kệ còn hàng ở các vị trí; xử lý hàng trước khi ngưng sử dụng.", new { locations = busy });
        }
        var seq = await NextSeqAsync(shelf.WarehouseId, ct);
        if (shelf.Active && !req.Active)
        {
            foreach (var l in locations.Where(l => l.Active))
            {
                l.Active = false;
                l.Version++;
                l.ChangeSeq = seq;
                l.UpdatedAt = now;
                l.UpdatedBy = user.UserId;
            }
        }
        shelf.Name = name;
        shelf.Active = req.Active;
        shelf.Version++;
        shelf.ChangeSeq = seq;
        shelf.UpdatedAt = now;
        shelf.UpdatedBy = user.UserId;
        Audit(shelf.WarehouseId, "SHELF", shelf.Id, "UPDATE", user, now, new { name, active = req.Active });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(shelf);
    }

    /// <summary>
    /// Xóa kệ cùng các tầng (TL, online). Chỉ xóa được khi kệ không còn hàng và các vị trí của kệ chưa từng xuất hiện trong phiếu,
    /// biến động tồn hay kiểm kê; kệ đã có lịch sử thì chỉ ngưng sử dụng để tra cứu lịch sử vẫn đúng. Thiết bị nhận dấu xóa
    /// (catalog_tombstones) qua luồng thay đổi và gỡ kệ/vị trí khỏi cache. Mã kệ được dùng lại được sau khi xóa.
    /// </summary>
    public async Task DeleteShelfAsync(UserContext user, Guid shelfId, int version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var shelf = await db.Shelves.FromSqlInterpolated($"SELECT * FROM shelves WHERE id = {shelfId} FOR UPDATE").FirstOrDefaultAsync(ct)
                    ?? throw ApiException.NotFound("Không tìm thấy kệ.");
        RequireTl(user, shelf.WarehouseId);
        if (shelf.Version != version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Kệ vừa được người khác sửa. Tải bản mới để đối chiếu.", new { current = ToDto(shelf) });
        var locations = await db.Locations.Where(l => l.ShelfId == shelf.Id).ToListAsync(ct);
        var ids = locations.Select(l => l.Id).ToArray();
        var occupancy = await LockOccupancyAsync(ids, ct);
        var busy = occupancy.Where(o => o.OccupiedSlots > 0).Select(o => locations.First(l => l.Id == o.LocationId).Code).ToList();
        if (busy.Count > 0)
            throw ApiException.Conflict(ErrorCodes.LocationOccupied, "Kệ còn hàng ở các vị trí; xử lý hàng trước khi xóa kệ.", new { locations = busy });
        if (ids.Length > 0 && await HasHistoryAsync(ids, ct))
            throw ApiException.Conflict(ErrorCodes.ShelfInUse,
                "Kệ đã có phiếu hoặc lịch sử tồn kho nên không xóa được. Hãy chuyển kệ sang Ngừng sử dụng.", new { shelf = shelf.Code });

        var now = clock.GetUtcNow();
        var seq = await NextSeqAsync(shelf.WarehouseId, ct);
        foreach (var l in locations)
            db.CatalogTombstones.Add(new CatalogTombstone { WarehouseId = shelf.WarehouseId, EntityType = TombstoneTypes.Location, EntityId = l.Id, ChangeSeq = seq, DeletedAt = now });
        db.CatalogTombstones.Add(new CatalogTombstone { WarehouseId = shelf.WarehouseId, EntityType = TombstoneTypes.Shelf, EntityId = shelf.Id, ChangeSeq = seq, DeletedAt = now });
        db.LocationProductRules.RemoveRange(await db.LocationProductRules.Where(r => ids.Contains(r.LocationId)).ToListAsync(ct));
        db.LocationOccupancies.RemoveRange(occupancy);
        db.Locations.RemoveRange(locations);
        db.Shelves.Remove(shelf);
        Audit(shelf.WarehouseId, "SHELF", shelf.Id, "DELETE", user, now, new { shelf.Code, shelf.Name, locations = locations.Select(l => l.Code).ToList() });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Kiểm tra trước khi xin/dùng mã xác nhận xóa kệ (không khóa; DeleteShelfAsync kiểm tra lại trong giao dịch).</summary>
    public async Task EnsureDeletableAsync(UserContext user, Guid shelfId, int version, CancellationToken ct)
    {
        var shelf = await db.Shelves.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shelfId, ct) ?? throw ApiException.NotFound("Không tìm thấy kệ.");
        RequireTl(user, shelf.WarehouseId);
        if (shelf.Version != version)
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Kệ vừa được người khác sửa. Tải bản mới để đối chiếu.", new { current = ToDto(shelf) });
        var ids = await db.Locations.Where(l => l.ShelfId == shelf.Id).Select(l => l.Id).ToArrayAsync(ct);
        if (await db.LocationOccupancies.AnyAsync(o => ids.Contains(o.LocationId) && o.OccupiedSlots > 0, ct))
            throw ApiException.Conflict(ErrorCodes.LocationOccupied, "Kệ còn hàng ở các vị trí; xử lý hàng trước khi xóa kệ.");
        if (ids.Length > 0 && await HasHistoryAsync(ids, ct))
            throw ApiException.Conflict(ErrorCodes.ShelfInUse,
                "Kệ đã có phiếu hoặc lịch sử tồn kho nên không xóa được. Hãy chuyển kệ sang Ngừng sử dụng.", new { shelf = shelf.Code });
    }

    private async Task<bool> HasHistoryAsync(Guid[] ids, CancellationToken ct) =>
        await db.BoxStates.AnyAsync(x => x.CurrentLocationId != null && ids.Contains(x.CurrentLocationId.Value), ct) ||
        await db.ReceiptLines.AnyAsync(x => (x.SourceLocationId != null && ids.Contains(x.SourceLocationId.Value)) ||
                                            (x.DestinationLocationId != null && ids.Contains(x.DestinationLocationId.Value)), ct) ||
        await db.StockMovements.AnyAsync(x => x.LocationId != null && ids.Contains(x.LocationId.Value), ct) ||
        await db.ReconciliationRuns.AnyAsync(x => x.LocationId != null && ids.Contains(x.LocationId.Value), ct) ||
        await db.ReconciliationItems.AnyAsync(x => x.LocationId != null && ids.Contains(x.LocationId.Value), ct);

    public async Task<LocationDto> CreateLocationAsync(UserContext user, Guid shelfId, CreateLocationRequest req, CancellationToken ct)
    {
        var shelf = await db.Shelves.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shelfId, ct) ?? throw ApiException.NotFound("Không tìm thấy kệ.");
        RequireTl(user, shelf.WarehouseId);
        if (!shelf.Active) throw ApiException.Conflict(ErrorCodes.LocationInactive, "Kệ đang ngưng sử dụng.");
        var tierCode = (req.TierCode ?? "").Trim().ToUpperInvariant();
        var tierName = (req.TierName ?? "").Trim();
        var fields = new List<string>();
        if (!TierCodePattern().IsMatch(tierCode)) fields.Add("tierCode");
        if (tierName.Length is 0 or > 64) fields.Add("tierName");
        if (req.CapacitySlots is < 0 or > 10_000) fields.Add("capacitySlots");
        if (fields.Count > 0) throw ApiException.Validation("Kiểm tra mã tầng, tên tầng và sức chứa (số chỗ box ≥ 0).", new { fields });
        var allowed = await ValidateProductsAsync(req.AllowedProductIds, ct);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var code = $"{shelf.Code}-L{tierCode}";
        if (await db.Locations.AnyAsync(l => (l.ShelfId == shelf.Id && l.TierCode == tierCode) || (l.WarehouseId == shelf.WarehouseId && l.Code == code), ct))
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Tầng {tierCode} đã có trên kệ {shelf.Code}.", new { field = "tierCode" });
        var now = clock.GetUtcNow();
        var seq = await NextSeqAsync(shelf.WarehouseId, ct);
        var sort = req.SortOrder ?? (int.TryParse(tierCode, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 100);
        var loc = new Location
        {
            Id = Guid.NewGuid(), WarehouseId = shelf.WarehouseId, ShelfId = shelf.Id, TierCode = tierCode, TierName = tierName,
            Code = code, CapacitySlots = req.CapacitySlots, Active = true, Version = 1, SortOrder = sort, ChangeSeq = seq,
            CreatedAt = now, UpdatedAt = now, UpdatedBy = user.UserId,
        };
        db.Locations.Add(loc);
        db.LocationOccupancies.Add(new LocationOccupancy { LocationId = loc.Id, WarehouseId = loc.WarehouseId, OccupiedSlots = 0, Version = 1, ChangeSeq = seq });
        foreach (var p in allowed) db.LocationProductRules.Add(new LocationProductRule { LocationId = loc.Id, ProductId = p });
        Audit(shelf.WarehouseId, "LOCATION", loc.Id, "CREATE", user, now, new { code, tierCode, tierName, req.CapacitySlots, allowed });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            throw ApiException.Conflict(ErrorCodes.CodeExists, $"Tầng {tierCode} đã có trên kệ {shelf.Code}.", new { field = "tierCode" });
        }
        await tx.CommitAsync(ct);
        return (await feed.LoadLocationsAsync(loc.WarehouseId, seq - 1, seq, ct)).First(x => x.Id == loc.Id);
    }

    public async Task<LocationDto> UpdateLocationAsync(UserContext user, Guid locationId, UpdateLocationRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var occ = (await LockOccupancyAsync([locationId], ct)).FirstOrDefault() ?? throw ApiException.NotFound("Không tìm thấy vị trí.");
        var loc = await db.Locations.FirstAsync(l => l.Id == locationId, ct);
        RequireTl(user, loc.WarehouseId);
        if (loc.Version != req.Version)
        {
            var current = (await feed.LoadLocationsAsync(loc.WarehouseId, 0, long.MaxValue, ct)).First(x => x.Id == loc.Id);
            throw ApiException.Conflict(ErrorCodes.VersionConflict, "Vị trí vừa được người khác sửa. Tải bản mới để đối chiếu.", new { current });
        }
        var tierName = (req.TierName ?? "").Trim();
        if (tierName.Length is 0 or > 64 || req.CapacitySlots is < 0 or > 10_000)
            throw ApiException.Validation("Kiểm tra tên tầng và sức chứa (số chỗ box ≥ 0).", new { fields = new[] { "tierName", "capacitySlots" } });
        if (req.CapacitySlots < occ.OccupiedSlots)
            throw ApiException.Conflict(ErrorCodes.CapacityBelowOccupancy,
                $"Sức chứa không được thấp hơn {occ.OccupiedSlots} chỗ đang dùng.", new { field = "capacitySlots", occupiedSlots = occ.OccupiedSlots });
        if (loc.Active && !req.Active && occ.OccupiedSlots > 0)
            throw ApiException.Conflict(ErrorCodes.LocationOccupied, "Vị trí còn hàng; xử lý hàng trước khi ngưng sử dụng.", new { occupiedSlots = occ.OccupiedSlots });
        if (req.Active && !await db.Shelves.AnyAsync(s => s.Id == loc.ShelfId && s.Active, ct))
            throw ApiException.Conflict(ErrorCodes.LocationInactive, "Kệ đang ngưng sử dụng; bật lại kệ trước.");
        var allowed = await ValidateProductsAsync(req.AllowedProductIds, ct);
        if (allowed.Count > 0)
        {
            var conflicting = await (from s in db.BoxStates
                                     join b in db.Boxes on s.BoxId equals b.Id
                                     where s.CurrentLocationId == loc.Id && !allowed.Contains(b.ProductId)
                                     select b.BoxCode).Take(5).ToListAsync(ct);
            if (conflicting.Count > 0)
                throw ApiException.Conflict(ErrorCodes.ProductNotAllowed, "Vị trí đang có box của sản phẩm không nằm trong danh sách mới.", new { boxes = conflicting });
        }

        var now = clock.GetUtcNow();
        var seq = await NextSeqAsync(loc.WarehouseId, ct);
        loc.TierName = tierName;
        loc.CapacitySlots = req.CapacitySlots;
        loc.Active = req.Active;
        loc.Version++;
        loc.ChangeSeq = seq;
        loc.UpdatedAt = now;
        loc.UpdatedBy = user.UserId;
        db.LocationProductRules.RemoveRange(await db.LocationProductRules.Where(r => r.LocationId == loc.Id).ToListAsync(ct));
        foreach (var p in allowed) db.LocationProductRules.Add(new LocationProductRule { LocationId = loc.Id, ProductId = p });
        Audit(loc.WarehouseId, "LOCATION", loc.Id, "UPDATE", user, now, new { tierName, req.CapacitySlots, req.Active, allowed });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await feed.LoadLocationsAsync(loc.WarehouseId, seq - 1, seq, ct)).First(x => x.Id == loc.Id);
    }

    public async Task<LocationLabelDto> LabelAsync(UserContext user, Guid locationId, CancellationToken ct)
    {
        var row = await (from l in db.Locations.AsNoTracking()
                         join s in db.Shelves.AsNoTracking() on l.ShelfId equals s.Id
                         join w in db.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id
                         where l.Id == locationId
                         select new { l, ShelfCode = s.Code, WarehouseCode = w.Code }).FirstOrDefaultAsync(ct)
                  ?? throw ApiException.NotFound("Không tìm thấy vị trí.");
        if (!user.HasAccess(row.l.WarehouseId)) throw ApiException.Forbidden();
        // QR chỉ chứa ID ổn định và mã chữ để đối chiếu; không chứa tồn hay chỗ trống.
        var payload = Json.Serialize(new { v = 1, t = "LOC", w = row.WarehouseCode, id = row.l.Id, c = row.l.Code });
        return new LocationLabelDto(row.l.Id, row.WarehouseCode, row.ShelfCode, row.l.TierName, row.l.Code, payload);
    }

    private async Task<List<Guid>> ValidateProductsAsync(List<Guid>? ids, CancellationToken ct)
    {
        var list = (ids ?? []).Distinct().ToList();
        if (list.Count == 0) return list;
        var found = await db.Products.CountAsync(p => list.Contains(p.Id), ct);
        if (found != list.Count) throw ApiException.Validation("Danh sách sản phẩm được phép không hợp lệ.", new { fields = new[] { "allowedProductIds" } });
        return list;
    }

    private static void RequireTl(UserContext user, Guid wid)
    {
        if (!user.IsTeamLeader(wid)) throw ApiException.Forbidden();
    }

    private async Task<List<LocationOccupancy>> LockOccupancyAsync(Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        return await db.LocationOccupancies
            .FromSqlInterpolated($"SELECT * FROM location_occupancy WHERE location_id = ANY({ids}) ORDER BY location_id FOR UPDATE")
            .ToListAsync(ct);
    }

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

    private void Audit(Guid wid, string type, Guid id, string action, UserContext user, DateTimeOffset at, object detail) =>
        db.CatalogAuditLogs.Add(new CatalogAuditLog
        {
            WarehouseId = wid, EntityType = type, EntityId = id, Action = action, ActorId = user.UserId, At = at, DetailJson = Json.Serialize(detail),
        });

    private static ShelfDto ToDto(Shelf s) => new(s.Id, s.Code, s.Name, s.Active, s.Version, s.ChangeSeq);
}
