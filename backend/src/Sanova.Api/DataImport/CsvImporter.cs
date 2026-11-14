using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Api.DataImport;

/// <summary>
/// Nhập CSV đã được người phụ trách xác nhận (không phải số tổng Excel):
/// - import-locations: kệ/tầng/sức chứa theo chỗ box;
/// - import-opening: danh sách box thực tại mốc cutover (mã, sản phẩm, vị trí, quy cách, PCS thực).
/// Mỗi file chỉ nạp một lần (checksum); chạy lại không cộng tồn hai lần (operationId xác định từ checksum).
/// </summary>
public sealed class CsvImporter(
    SanovaDbContext db,
    IServiceProvider services,
    TimeProvider clock,
    IOptions<SanovaOptions> options)
{
    public async Task<int> ImportLocationsAsync(string file, string warehouseCode, string mode, CancellationToken ct)
    {
        if (mode is not ("dry-run" or "commit")) throw new ArgumentException("--mode must be dry-run or commit");
        var (rows, checksum) = await ReadCsvAsync(file, ct);
        var w = await db.Warehouses.FirstOrDefaultAsync(x => x.Code == warehouseCode.ToUpper(), ct)
                ?? throw new InvalidOperationException($"Warehouse {warehouseCode} not found.");
        var products = await ProductLookupAsync(ct);
        var errors = new List<string>();
        var plan = new List<(string Shelf, string ShelfName, string Tier, string TierName, int Capacity, List<Guid> Allowed)>();
        foreach (var (row, n) in rows.Select((r, i) => (r, i + 2)))
        {
            var shelf = Get(row, "shelfCode").ToUpperInvariant();
            var tier = Get(row, "tierCode").ToUpperInvariant();
            if (shelf.Length == 0 || tier.Length == 0) { errors.Add($"Dòng {n}: thiếu shelfCode/tierCode"); continue; }
            if (!int.TryParse(Get(row, "capacitySlots"), NumberStyles.None, CultureInfo.InvariantCulture, out var cap))
            { errors.Add($"Dòng {n}: capacitySlots phải là số nguyên ≥ 0 (số chỗ box, không phải PCS)"); continue; }
            if (Get(row, "needsConfirmation").Equals("YES", StringComparison.OrdinalIgnoreCase))
            { errors.Add($"Dòng {n}: dòng gợi ý chưa được xác nhận (needsConfirmation=YES)"); continue; }
            var allowed = new List<Guid>();
            foreach (var a in Get(row, "allowedProducts").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (products.TryGetValue(a.ToUpperInvariant(), out var pid)) allowed.Add(pid);
                else errors.Add($"Dòng {n}: sản phẩm '{a}' không có trong danh mục");
            }
            plan.Add((shelf, Get(row, "shelfName") is { Length: > 0 } sn ? sn : $"Kệ {shelf}", tier,
                Get(row, "tierName") is { Length: > 0 } tn ? tn : $"Tầng {tier}", cap, allowed));
        }
        Console.WriteLine($"{plan.Count} vị trí hợp lệ, {errors.Count} lỗi.");
        foreach (var e in errors.Take(50)) Console.WriteLine("  - " + e);
        if (mode == "dry-run" || errors.Count > 0) return errors.Count > 0 ? 3 : 0;

        if (await db.ImportBatches.AnyAsync(b => b.SourceChecksum == checksum && b.Kind == "LOCATIONS" && b.WarehouseId == w.Id && b.Mode == "COMMIT", ct))
        {
            Console.WriteLine("File này đã được nạp (cùng checksum); không ghi lại.");
            return 0;
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var seq = await db.Database.SqlQuery<long>($"""
            INSERT INTO warehouse_change_counters (warehouse_id, last_seq) VALUES ({w.Id}, 1)
            ON CONFLICT (warehouse_id) DO UPDATE SET last_seq = warehouse_change_counters.last_seq + 1 RETURNING last_seq AS "Value"
            """).ToListAsync(ct);
        var changeSeq = seq.Single();
        var created = 0;
        foreach (var g in plan.GroupBy(p => p.Shelf))
        {
            var shelf = await db.Shelves.FirstOrDefaultAsync(s => s.WarehouseId == w.Id && s.Code == g.Key, ct);
            if (shelf is null)
            {
                shelf = new Shelf
                {
                    Id = Guid.NewGuid(), WarehouseId = w.Id, Code = g.Key, Name = g.First().ShelfName, Active = true, Version = 1, ChangeSeq = changeSeq,
                    CreatedAt = now, UpdatedAt = now,
                };
                db.Shelves.Add(shelf);
            }
            foreach (var p in g)
            {
                var code = $"{g.Key}-L{p.Tier}";
                if (await db.Locations.AnyAsync(l => l.WarehouseId == w.Id && l.Code == code, ct)) continue;
                var loc = new Location
                {
                    Id = Guid.NewGuid(), WarehouseId = w.Id, ShelfId = shelf.Id, TierCode = p.Tier, TierName = p.TierName, Code = code,
                    CapacitySlots = p.Capacity, Active = true, Version = 1, ChangeSeq = changeSeq, CreatedAt = now, UpdatedAt = now,
                    SortOrder = int.TryParse(p.Tier, out var so) ? so : 100,
                };
                db.Locations.Add(loc);
                db.LocationOccupancies.Add(new LocationOccupancy { LocationId = loc.Id, WarehouseId = w.Id, Version = 1, ChangeSeq = changeSeq });
                foreach (var a in p.Allowed) db.LocationProductRules.Add(new LocationProductRule { LocationId = loc.Id, ProductId = a });
                created++;
            }
        }
        db.ImportBatches.Add(new ImportBatch
        {
            Id = Guid.NewGuid(), SourceFileName = Path.GetFileName(file), SourceChecksum = checksum, Kind = "LOCATIONS", Mode = "COMMIT",
            WarehouseId = w.Id, Status = "COMMITTED", StartedAt = now, CompletedAt = now, SummaryJson = Json.Serialize(new { created }),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        Console.WriteLine($"Đã tạo {created} vị trí mới.");
        return 0;
    }

    public async Task<int> ImportOpeningAsync(string file, string warehouseCode, string mode, DateOnly businessDate, CancellationToken ct)
    {
        if (mode is not ("dry-run" or "commit")) throw new ArgumentException("--mode must be dry-run or commit");
        var (rows, checksum) = await ReadCsvAsync(file, ct);
        var w = await db.Warehouses.FirstOrDefaultAsync(x => x.Code == warehouseCode.ToUpper(), ct)
                ?? throw new InvalidOperationException($"Warehouse {warehouseCode} not found.");
        var today = BusinessCalendar.ToBusinessDate(clock.GetUtcNow(), w.BusinessTimeZone);
        if (businessDate > today) throw new ArgumentException("--business-date must not be in the future");
        if (w.LedgerStartDate is { } ledger && ledger != businessDate)
            throw new InvalidOperationException($"Kho đã có mốc tồn đầu {ledger:yyyy-MM-dd}; không nạp mốc opening thứ hai.");
        if (await db.ImportBatches.AnyAsync(b => b.SourceChecksum == checksum && b.Kind == "OPENING" && b.WarehouseId == w.Id &&
                                                 b.Mode == "COMMIT" && b.Status == "COMMITTED", ct))
        {
            Console.WriteLine("File tồn đầu này (cùng checksum) đã được nạp đầy đủ; không ghi lại.");
            return 0;
        }

        var products = await db.Products.AsNoTracking().ToListAsync(ct);
        var productLookup = await ProductLookupAsync(ct);
        var locations = await db.Locations.AsNoTracking().Where(l => l.WarehouseId == w.Id).ToDictionaryAsync(l => l.Code, StringComparer.OrdinalIgnoreCase, ct);
        var occupancy = await db.LocationOccupancies.AsNoTracking().Where(o => o.WarehouseId == w.Id).ToDictionaryAsync(o => o.LocationId, o => o.OccupiedSlots, ct);
        // Box đã do chính một lần nạp tồn đầu trước tạo (lần chạy dở dang) không bị coi là trùng: lô tương ứng sẽ được phát lại idempotent.
        var allBoxes = await db.Boxes.AsNoTracking().Where(b => b.WarehouseId == w.Id).Select(b => new { b.BoxCode, b.Id }).ToListAsync(ct);
        var resumed = allBoxes.Where(b => b.Id == DeterministicGuid.From($"opening-box:{w.Code}:{b.BoxCode}")).Select(b => b.BoxCode).ToHashSet();
        var existingCodes = allBoxes.Select(b => b.BoxCode).Where(c => !resumed.Contains(c)).ToHashSet();
        var errors = new List<string>();
        var seen = new HashSet<string>();
        var lines = new List<ReceiptLineRequest>();
        var perLocation = new Dictionary<Guid, int>();
        foreach (var (row, n) in rows.Select((r, i) => (r, i + 2)))
        {
            var parsed = BoxCode.Parse(Get(row, "boxCode"));
            if (!parsed.Ok) { errors.Add($"Dòng {n}: mã box '{Get(row, "boxCode")}' không hợp lệ"); continue; }
            var code = parsed.Code.Value;
            if (!seen.Add(code)) { errors.Add($"Dòng {n}: mã {code} trùng trong file"); continue; }
            if (existingCodes.Contains(code)) { errors.Add($"Dòng {n}: mã {code} đã tồn tại trong kho"); continue; }
            if (!productLookup.TryGetValue(Get(row, "product").ToUpperInvariant(), out var pid)) { errors.Add($"Dòng {n}: sản phẩm '{Get(row, "product")}' không có trong danh mục"); continue; }
            var product = products.First(p => p.Id == pid);
            if (parsed.Code.Prefix != product.BoxPrefix) { errors.Add($"Dòng {n}: mã {code} không đúng tiền tố {product.BoxPrefix}"); continue; }
            if (!locations.TryGetValue(Get(row, "locationCode"), out var loc)) { errors.Add($"Dòng {n}: vị trí '{Get(row, "locationCode")}' không có trong danh mục"); continue; }
            if (!int.TryParse(Get(row, "packSize"), NumberStyles.None, CultureInfo.InvariantCulture, out var pack) || pack <= 0)
            { errors.Add($"Dòng {n}: packSize phải là số nguyên > 0 (không tự áp 48)"); continue; }
            if (!int.TryParse(Get(row, "actualPcs"), NumberStyles.None, CultureInfo.InvariantCulture, out var pcs) || pcs <= 0 || pcs > pack)
            { errors.Add($"Dòng {n}: actualPcs phải là số nguyên 1..{pack}"); continue; }
            if (!DateOnly.TryParseExact(Get(row, "receivedDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var received))
            { errors.Add($"Dòng {n}: receivedDate phải theo yyyy-MM-dd"); continue; }
            var shelved = DateOnly.TryParseExact(Get(row, "shelvedDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var sd) ? sd : businessDate;
            if (received > businessDate || shelved > businessDate || shelved < received) { errors.Add($"Dòng {n}: ngày nhập lô/lên kệ không hợp lệ"); continue; }
            if (!resumed.Contains(code)) perLocation[loc.Id] = perLocation.GetValueOrDefault(loc.Id) + 1;
            var batchKey = $"opening:{w.Code}:{product.CanonicalCode}:{received:yyyyMMdd}:{Get(row, "externalBatchCode")}";
            lines.Add(new ReceiptLineRequest
            {
                LineId = DeterministicGuid.From($"opening-line:{checksum}:{code}"), ProductId = pid, BoxId = DeterministicGuid.From($"opening-box:{w.Code}:{code}"),
                BoxCode = code, PackSize = pack, ActualPcs = pcs, ShelvedDate = shelved, DestinationLocationId = loc.Id,
                Batch = new BatchRequest
                {
                    BatchId = DeterministicGuid.From(batchKey), ReceivedDate = received,
                    ExternalBatchCode = Get(row, "externalBatchCode") is { Length: > 0 } ext ? ext : null,
                },
            });
        }
        foreach (var (locId, count) in perLocation)
        {
            var loc = locations.Values.First(l => l.Id == locId);
            if (occupancy.GetValueOrDefault(locId) + count > loc.CapacitySlots)
                errors.Add($"Vị trí {loc.Code}: cần {count} chỗ, sức chứa {loc.CapacitySlots}, đang dùng {occupancy.GetValueOrDefault(locId)}");
        }
        Console.WriteLine($"{lines.Count} box hợp lệ, tổng {lines.Sum(l => l.ActualPcs)} PCS, {errors.Count} lỗi.");
        foreach (var e in errors.Take(100)) Console.WriteLine("  - " + e);
        foreach (var g in lines.GroupBy(l => products.First(p => p.Id == l.ProductId).CanonicalCode))
            Console.WriteLine($"  {g.Key}: {g.Count()} box · {g.Sum(l => l.ActualPcs)} PCS");
        if (mode == "dry-run" || errors.Count > 0) return errors.Count > 0 ? 3 : 0;

        var importUser = await EnsureImportUserAsync(w, ct);
        if (w.LedgerStartDate is null)
        {
            w.LedgerStartDate = businessDate;
            w.Version++;
            await db.SaveChangesAsync(ct);
        }
        var commit = services.GetRequiredService<ReceiptCommitService>();
        var chunk = 0;
        var failed = 0;
        foreach (var part in lines.Chunk(options.Value.MaxLinesPerReceipt))
        {
            chunk++;
            var op = new ReceiptOperationRequest
            {
                OperationId = DeterministicGuid.From($"opening-op:{w.Code}:{checksum}:{chunk}"), WarehouseId = w.Id,
                ClientReceiptId = DeterministicGuid.From($"opening-receipt:{w.Code}:{checksum}:{chunk}"),
                LocalDisplayNumber = $"OPENING-{checksum[..6]}-{chunk:D2}", Type = ReceiptTypes.Inbound, BusinessDate = businessDate,
                ClientCreatedAt = clock.GetUtcNow(), Reason = $"Tồn đầu chuyển đổi (cutover) từ {Path.GetFileName(file)}", Lines = part.ToList(),
            };
            var outcome = await commit.CommitAsync(importUser, op, ct, ReceiptCommitService.OriginImport);
            var result = outcome.Response?.Result ?? outcome.Error?.Code;
            Console.WriteLine($"  Lô {chunk}: {result} {outcome.Response?.ServerDisplayNumber}");
            if (outcome.Response?.Result != OperationResults.Committed)
            {
                failed++;
                foreach (var e in outcome.Response?.Errors ?? []) Console.WriteLine($"    {e.Code}: {e.Message}");
            }
        }
        db.ChangeTracker.Clear();
        if (!await db.ImportBatches.AnyAsync(b => b.SourceChecksum == checksum && b.Kind == "OPENING" && b.WarehouseId == w.Id && b.Mode == "COMMIT", ct))
        {
            db.ImportBatches.Add(new ImportBatch
            {
                Id = Guid.NewGuid(), SourceFileName = Path.GetFileName(file), SourceChecksum = checksum, Kind = "OPENING", Mode = "COMMIT", WarehouseId = w.Id,
                Status = failed == 0 ? "COMMITTED" : "PARTIAL_NEEDS_REVIEW", StartedAt = clock.GetUtcNow(), CompletedAt = clock.GetUtcNow(),
                SummaryJson = Json.Serialize(new { boxes = lines.Count, pcs = lines.Sum(l => l.ActualPcs), chunks = chunk, failed }),
            });
            await db.SaveChangesAsync(ct);
        }
        return failed == 0 ? 0 : 4;
    }

    private async Task<UserContext> EnsureImportUserAsync(Warehouse w, CancellationToken ct)
    {
        var admin = services.GetRequiredService<AdminCommands>();
        var user = await admin.CreateUserAsync("system.import", "Hệ thống import", "SYS-IMPORT", Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)),
            w.Code, Roles.Employee, ct, isSystem: true);
        return new UserContext(user.Id, Guid.Empty, user.Username, user.DisplayName, user.EmployeeCode, new Dictionary<Guid, string> { [w.Id] = Roles.Employee });
    }

    private async Task<Dictionary<string, Guid>> ProductLookupAsync(CancellationToken ct)
    {
        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in await db.Products.AsNoTracking().ToListAsync(ct)) map[p.CanonicalCode] = p.Id;
        foreach (var a in await db.ProductAliases.AsNoTracking().Where(a => a.Context != AliasContexts.ShortCode).ToListAsync(ct)) map[a.Alias] = a.ProductId;
        return map;
    }

    private static string Get(Dictionary<string, string> row, string key) => row.TryGetValue(key, out var v) ? v.Trim() : "";

    private static async Task<(List<Dictionary<string, string>> Rows, string Checksum)> ReadCsvAsync(string file, CancellationToken ct)
    {
        var bytes = await File.ReadAllBytesAsync(file, ct);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿');
        var records = ParseCsv(text);
        if (records.Count == 0) return ([], checksum);
        var header = records[0].Select(h => h.Trim()).ToArray();
        var rows = records.Skip(1).Where(r => r.Any(c => c.Trim().Length > 0))
            .Select(r => header.Select((h, i) => (h, v: i < r.Count ? r[i] : "")).ToDictionary(x => x.h, x => x.v, StringComparer.OrdinalIgnoreCase))
            .ToList();
        return (rows, checksum);
    }

    /// <summary>CSV RFC 4180 tối giản (dấu phẩy, ngoặc kép, xuống dòng trong ngoặc).</summary>
    internal static List<List<string>> ParseCsv(string text)
    {
        var result = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n': row.Add(field.ToString()); field.Clear(); result.Add(row); row = []; break;
                default: field.Append(c); break;
            }
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); result.Add(row); }
        return result;
    }
}
