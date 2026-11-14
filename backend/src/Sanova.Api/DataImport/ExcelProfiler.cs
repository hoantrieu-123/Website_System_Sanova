using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Api.DataImport;

public sealed class IssueStat
{
    public int Count { get; set; }
    public List<string> Examples { get; } = [];
}

public sealed class SheetReport
{
    public string Name { get; set; } = "";
    public string Handling { get; set; } = "";
    public string? Note { get; set; }
    public int DataRows { get; set; }
    public int SkippedEmptyRows { get; set; }
    public int FormulaCells { get; set; }
    public int ErrorCells { get; set; }
    public SortedDictionary<string, int> Classifications { get; } = [];
    public SortedDictionary<string, IssueStat> Issues { get; } = [];

    public void Issue(string code, string example)
    {
        if (!Issues.TryGetValue(code, out var s)) Issues[code] = s = new IssueStat();
        s.Count++;
        if (s.Examples.Count < 5) s.Examples.Add(example);
    }

    public void Classify(string c) => Classifications[c] = Classifications.GetValueOrDefault(c) + 1;
}

public sealed class ImportReport
{
    public string File { get; set; } = "";
    public string Checksum { get; set; } = "";
    public bool Date1904 { get; set; }
    public string Mode { get; set; } = "";
    public string? Warehouse { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
    public List<SheetReport> Sheets { get; } = [];
    public List<string> Notes { get; } = [];
}

internal sealed record StagedRow(string Sheet, int Row, string Classification, Dictionary<string, string?> Raw, Dictionary<string, object?> Mapped, List<string> Errors);

/// <summary>
/// Dry-run/stage workbook nguồn (mục 13). Không bao giờ ghi file nguồn; không tạo tồn khả dụng.
/// Kết quả: báo cáo JSON/Markdown theo sheet/ô và (stage) dòng staging có checksum.
/// </summary>
public sealed partial class ExcelProfiler(SanovaDbContext db, TimeProvider clock, ILogger<ExcelProfiler> log)
{
    [GeneratedRegex(@"^(\d{6})([A-Z]{1,4}\d{1,6})$")]
    private static partial Regex DatePrefixedCode();

    public async Task<int> RunAsync(string file, string? warehouseCode, string mode, string outDir, CancellationToken ct)
    {
        if (mode is not ("dry-run" or "stage")) throw new ArgumentException("--mode must be dry-run or stage");
        var bytes = await File.ReadAllBytesAsync(file, ct);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var report = new ImportReport
        {
            File = Path.GetFileName(file), Checksum = checksum, Mode = mode, Warehouse = warehouseCode, GeneratedAt = clock.GetUtcNow(),
            Date1904 = ReadDate1904(bytes),
        };
        var aliases = await LoadAliasesAsync(ct);
        var knownLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (warehouseCode is not null)
        {
            var codes = await db.Locations.Join(db.Warehouses.Where(w => w.Code == warehouseCode.ToUpper()), l => l.WarehouseId, w => w.Id, (l, w) => l.Code)
                .ToListAsync(ct);
            foreach (var c in codes) knownLocations.Add(c);
        }
        var staged = new List<StagedRow>();
        var suggestedLocations = new List<string>();

        XLWorkbook wb;
        try
        {
            wb = new XLWorkbook(new MemoryStream(bytes, writable: false));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Một số workbook (pivot/định dạng đặc biệt) làm ClosedXML lỗi ngay khi mở: báo cáo rõ ràng, không đoán dữ liệu.
            log.LogWarning("Cannot open workbook {File}: {Error}", Path.GetFileName(file), e.GetType().Name);
            report.Notes.Add($"KHÔNG MỞ ĐƯỢC WORKBOOK ({e.GetType().Name}). Không dòng nào được phân tích và không có gì được ghi vào CSDL. " +
                             "Cách xử lý: mở bằng Excel, lưu thành bản sao .xlsx mới hoặc xuất CSV các sheet cần dùng rồi chạy lại. File gốc không bị sửa.");
            await WriteReportAsync(report, file, checksum, outDir, [], ct);
            return 2;
        }
        using (wb)
        {
            foreach (var ws in wb.Worksheets)
            {
                var sheet = new SheetReport { Name = ws.Name };
                report.Sheets.Add(sheet);
                foreach (var cell in ws.CellsUsed(XLCellsUsedOptions.Contents))
                {
                    if (cell.HasFormula) sheet.FormulaCells++;
                    if (CellValue(cell).IsError) sheet.ErrorCells++;
                }
                var name = ws.Name.Trim().ToUpperInvariant();
                if (name.StartsWith("DANH_MUC", StringComparison.Ordinal) && !name.Contains("COMBO", StringComparison.Ordinal))
                    ProfileCatalog(ws, sheet, aliases, suggestedLocations);
                else if (name.StartsWith("IMPORTED", StringComparison.Ordinal))
                    ProfileRows(ws, sheet, RowKind.Imported, report.Date1904, aliases, knownLocations, staged);
                else if (name.StartsWith("EXPORTED", StringComparison.Ordinal))
                    ProfileRows(ws, sheet, RowKind.Exported, report.Date1904, aliases, knownLocations, staged);
                else if (name.StartsWith("OUT OF THE SHELF", StringComparison.Ordinal))
                    ProfileRows(ws, sheet, RowKind.OutOfShelf, report.Date1904, aliases, knownLocations, staged);
                else if (name is "POSITION" or "TON_SAN_PHAM_THEO_NGAY")
                {
                    sheet.Handling = "SUMMARY_NOT_IMPORTED";
                    sheet.Note = "Bảng tổng hợp tính từ phát sinh: chỉ dùng đối chiếu mốc cutover, không cộng thêm sau khi nạp phát sinh.";
                }
                else if (name is "DOI_CHIEU_XUAT" or "EXPORT_DON_HANG" or "EXPORT" or "BẢN SAO CỦA EXPORT")
                {
                    sheet.Handling = "OUT_OF_SCOPE_POS_RECONCILIATION";
                    sheet.Note = "Căn cứ đối chiếu POS/đơn hàng ngoài phạm vi tồn trên kệ; không chuyển thành phiếu xuất kệ.";
                }
                else if (name == "NHẬP LIỆU" && ws.Cell("A1").GetString().Contains("NHÃN", StringComparison.OrdinalIgnoreCase))
                    ProfileLabelSetup(ws, sheet);
                else if (name == "DANH SÁCH NHÃN")
                    ProfileLabelList(ws, sheet);
                else if (name == "IN NHÃN")
                {
                    sheet.Handling = "LABEL_PRINT_FORMULAS";
                    sheet.Note = "Công thức IMAGE/ENCODEURL gọi dịch vụ QR ngoài mạng; giá trị lỗi lưu sẵn không phải giao dịch tồn. App tạo QR cục bộ.";
                }
                else
                {
                    sheet.Handling = "OUT_OF_SCOPE";
                    sheet.Note = "Không thuộc phạm vi tồn trên kệ bản đầu (Pre-Packing/combo/khác) hoặc sheet nháp.";
                }
            }
        }

        report.Notes.Add("Dry-run/stage KHÔNG tạo tồn khả dụng. Tồn đầu phải nạp từ danh sách box thực đã dán nhãn và xác nhận (import-opening).");
        report.Notes.Add("Ô lỗi/thiếu không được đổi thành 0; dòng 'Sample/VD minh hoạ' được phân loại riêng, không loại cả sheet.");

        await WriteReportAsync(report, file, checksum, outDir, suggestedLocations, ct);

        if (mode == "stage") await StageAsync(report, staged, warehouseCode, ct);
        return 0;
    }

    private static async Task WriteReportAsync(ImportReport report, string file, string checksum, string outDir, List<string> suggestedLocations,
        CancellationToken ct)
    {
        Directory.CreateDirectory(outDir);
        var stem = Path.Combine(outDir, $"{Path.GetFileNameWithoutExtension(file)}-{checksum[..8]}");
        await File.WriteAllTextAsync(stem + ".report.json", Json.Serialize(report), ct);
        await File.WriteAllTextAsync(stem + ".report.md", ToMarkdown(report), ct);
        if (suggestedLocations.Count > 1)
            await File.WriteAllLinesAsync(stem + ".suggested-locations.csv", suggestedLocations, ct);
        Console.WriteLine($"Report: {stem}.report.md");
    }

    private enum RowKind { Imported, Exported, OutOfShelf }

    private static void ProfileRows(IXLWorksheet ws, SheetReport sheet, RowKind kind, bool date1904, Dictionary<string, string> aliases,
        HashSet<string> knownLocations, List<StagedRow> staged)
    {
        sheet.Handling = "ROWS_PROFILED";
        var header = FindHeaderRow(ws);
        if (header is null)
        {
            sheet.Issue("HEADER_NOT_FOUND", $"{ws.Name}!A1:O8");
            header = 4;
        }
        var last = ws.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = header.Value + 1; r <= last; r++)
        {
            string Text(string col) => CellText(ws.Cell(r, col));
            var raw = new Dictionary<string, string?>();
            foreach (var col in new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O" })
                raw[col] = CellText(ws.Cell(r, col)) is { Length: > 0 } t ? t : null;
            var keyCols = kind == RowKind.Exported ? new[] { "A", "C", "E", "G" } : kind == RowKind.Imported ? ["B", "C", "E", "G"] : ["B", "E", "G"];
            if (keyCols.All(c => raw[c] is null))
            {
                sheet.SkippedEmptyRows++;
                continue;
            }
            sheet.DataRows++;
            var errors = new List<string>();
            var mapped = new Dictionary<string, object?>();
            var cellRef = $"{ws.Name}!R{r}";
            var rowText = string.Join(' ', raw.Values.Where(v => v is not null));
            var sample = rowText.Contains("Sample", StringComparison.OrdinalIgnoreCase) || rowText.Contains("VD minh", StringComparison.OrdinalIgnoreCase);
            if (sample) { sheet.Issue("SAMPLE_ROW", cellRef); errors.Add("SAMPLE_ROW"); }

            foreach (var col in raw.Keys)
            {
                if (CellValue(ws.Cell(r, col)).IsError)
                {
                    sheet.Issue("ERROR_CELL_NOT_ZERO", $"{ws.Name}!{col}{r}={Text(col)}");
                    errors.Add("ERROR_CELL:" + col);
                }
            }

            // Sản phẩm qua bảng alias (Vanilla→VANI, Gentlement→GENTLEMAN, Lemon→LEMONGRASS).
            var productRaw = Text("E").Trim();
            var product = aliases.GetValueOrDefault(productRaw.ToUpperInvariant());
            if (product is null) { sheet.Issue("UNKNOWN_PRODUCT", $"{ws.Name}!E{r}='{productRaw}'"); errors.Add("UNKNOWN_PRODUCT"); }
            else if (!string.Equals(product, productRaw, StringComparison.OrdinalIgnoreCase)) sheet.Issue("PRODUCT_ALIAS_MAPPED", $"'{productRaw}'→{product}");
            mapped["product"] = product;

            var dateCol = kind == RowKind.Exported ? "A" : "B";
            var (date, dateIssue) = ParseDate(ws.Cell(r, dateCol), date1904);
            if (dateIssue is not null) { sheet.Issue(dateIssue, $"{ws.Name}!{dateCol}{r}='{Text(dateCol)}'"); if (dateIssue != "DATE_SERIAL_NUMBER") errors.Add(dateIssue); }
            mapped["date"] = date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var packCol = "F";
            var qtyCol = "G";
            int? pack = ParseInt(ws.Cell(r, packCol));
            int? qty = ParseInt(ws.Cell(r, qtyCol));
            if (pack is null) { sheet.Issue("MISSING_PACK_SIZE", $"{ws.Name}!F{r}"); errors.Add("MISSING_PACK_SIZE"); }
            else if (pack == 1 && kind != RowKind.OutOfShelf) sheet.Issue("PACK_SIZE_1_LOOSE_PCS", $"{ws.Name}!F{r}");
            if (qty is null) { sheet.Issue("MISSING_QUANTITY", $"{ws.Name}!G{r}"); errors.Add("MISSING_QUANTITY"); }
            else if (qty == 0) sheet.Issue("ZERO_QUANTITY", $"{ws.Name}!G{r}");
            else if (qty < 0) { sheet.Issue("NEGATIVE_QUANTITY", $"{ws.Name}!G{r}"); errors.Add("NEGATIVE_QUANTITY"); }
            mapped["packSize"] = pack;
            mapped[kind == RowKind.OutOfShelf ? "pcs" : "boxes"] = qty;

            if (kind != RowKind.OutOfShelf)
            {
                var shelf = Text("C").Trim().ToUpperInvariant();
                var tier = Text("D").Trim().ToUpperInvariant();
                if (shelf == "KHONG_RO_VI_TRI") { sheet.Issue("UNKNOWN_LOCATION_PLACEHOLDER", $"{ws.Name}!C{r}"); errors.Add("UNKNOWN_LOCATION"); }
                else if (shelf.Length == 0 || tier.Length == 0) { sheet.Issue("MISSING_LOCATION", $"{ws.Name}!C{r}:D{r}"); errors.Add("MISSING_LOCATION"); }
                else
                {
                    var code = $"{shelf}-L{tier}";
                    mapped["locationCode"] = code;
                    if (knownLocations.Count > 0 && !knownLocations.Contains(code)) { sheet.Issue("LOCATION_NOT_IN_CATALOG", $"{ws.Name}!C{r}={code}"); errors.Add("LOCATION_NOT_IN_CATALOG"); }
                }
            }

            string classification;
            switch (kind)
            {
                case RowKind.Imported:
                    classification = Text("J").Trim() switch
                    {
                        "BeginingInventory" => "OPENING_AGGREGATE_NO_BOX_ID",
                        "NewArrival" => "INBOUND_HISTORY",
                        "Transfer The wh" => "CROSS_WAREHOUSE_TRANSFER_IN",
                        "Transfer to Other Shelf" => "SHELF_TRANSFER_IN",
                        "" => "INBOUND_UNTYPED",
                        var other => "INBOUND_TYPE_" + other.ToUpperInvariant().Replace(' ', '_'),
                    };
                    ProfileBoxRange(ws, sheet, r, product, qty, aliases, mapped, errors);
                    break;
                case RowKind.Exported:
                    classification = Text("I").Trim() switch
                    {
                        "Place the orders" => "ISSUE_TO_PACKING_HISTORY",
                        "Transfer To KD" => "ISSUE_TO_SALES_DEPT_NEEDS_DECISION",
                        "Transfer to Other Shelf" => "SHELF_TRANSFER_OUT",
                        "Transfer To SANOVA" => "CROSS_WAREHOUSE_TRANSFER_OUT",
                        var o when o.StartsWith("Place T.O", StringComparison.OrdinalIgnoreCase) => "ISSUE_TO_PACKING_HISTORY",
                        "" => "ISSUE_UNTYPED",
                        var other => "ISSUE_NOTE_" + Regex.Replace(other.ToUpperInvariant(), "[^A-Z0-9]+", "_").Trim('_'),
                    };
                    break;
                default:
                    classification = Text("I").Trim().ToUpperInvariant() switch
                    {
                        "OUT OF THE SHELF" => "BUFFER_COUNT_NOT_SHELF",
                        "RETURNED" => "BUFFER_RETURNED_NOT_SHELF_RETURN",
                        var o when o.StartsWith("BROKEN", StringComparison.Ordinal) || o.StartsWith("LOST", StringComparison.Ordinal) => "DAMAGE_OR_LOSS_RECORD",
                        _ => "OUT_OF_SHELF_OTHER",
                    };
                    break;
            }
            if (sample) classification = "SAMPLE";
            sheet.Classify(classification);
            staged.Add(new StagedRow(ws.Name, r, classification, raw, mapped, errors));
        }
    }

    /// <summary>Mã box lịch sử: chuẩn hóa ứng viên, KHÔNG tự sinh/merge box.</summary>
    private static void ProfileBoxRange(IXLWorksheet ws, SheetReport sheet, int r, string? product, int? boxes, Dictionary<string, string> aliases,
        Dictionary<string, object?> mapped, List<string> errors)
    {
        var from = CellText(ws.Cell(r, "N")).Trim();
        var to = CellText(ws.Cell(r, "O")).Trim();
        if (from.Length == 0 && to.Length == 0)
        {
            sheet.Issue("NO_BOX_IDS_AGGREGATE_ONLY", $"{ws.Name}!N{r}");
            return;
        }
        BoxCode? Normalize(string raw, string col)
        {
            if (raw.Length == 0) return null;
            var compact = BoxCode.NormalizeRaw(raw);
            var m = DatePrefixedCode().Match(compact);
            if (m.Success)
            {
                sheet.Issue("BOX_CODE_DATE_PREFIX", $"{ws.Name}!{col}{r}='{raw}'");
                compact = m.Groups[2].Value;
            }
            else if (raw.Contains(' ')) sheet.Issue("BOX_CODE_SPACES_NORMALIZED", $"{ws.Name}!{col}{r}='{raw}'");
            var parsed = BoxCode.Parse(compact);
            if (!parsed.Ok)
            {
                sheet.Issue("BOX_CODE_NOT_A_CODE", $"{ws.Name}!{col}{r}='{raw}'");
                errors.Add("BOX_CODE_INVALID");
                return null;
            }
            return parsed.Code;
        }
        var a = Normalize(from, "N");
        var b = Normalize(to, "O");
        mapped["fromBoxCode"] = a?.Value;
        mapped["toBoxCode"] = b?.Value;
        if (a is { } fa && product is not null && aliases.GetValueOrDefault(fa.Prefix) is { } prefixProduct && prefixProduct != product)
        {
            sheet.Issue("BOX_PREFIX_PRODUCT_MISMATCH", $"{ws.Name}!N{r}={fa.Value} vs {product}");
            errors.Add("BOX_PREFIX_MISMATCH");
        }
        if (a is { } x && b is { } y)
        {
            var count = y.Number - x.Number + 1;
            if (x.Prefix != y.Prefix || count <= 0) { sheet.Issue("BOX_RANGE_INVALID", $"{ws.Name}!N{r}:O{r}"); errors.Add("BOX_RANGE_INVALID"); }
            else if (boxes is { } n && n != count) sheet.Issue("BOX_RANGE_COUNT_MISMATCH", $"{ws.Name}!N{r}:O{r} {count} mã vs G{r}={n} box");
        }
    }

    private static void ProfileCatalog(IXLWorksheet ws, SheetReport sheet, Dictionary<string, string> aliases, List<string> suggested)
    {
        sheet.Handling = "CATALOG_STAGING";
        sheet.Note = "Danh mục chỉ ở staging cho đến khi xác nhận; sức chứa phải là số chỗ thùng vật lý trên từng vị trí.";
        var shelves = new List<string>();
        var last = ws.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = 6; r <= last; r++)
        {
            var shelf = CellText(ws.Cell(r, "A")).Trim().ToUpperInvariant();
            if (shelf.Length > 0)
            {
                if (shelf == "KHONG_RO_VI_TRI") sheet.Issue("PLACEHOLDER_LOCATION_NOT_REAL", $"{ws.Name}!A{r}");
                else shelves.Add(shelf);
                sheet.Classify("SHELF_CODE");
            }
            var product = CellText(ws.Cell(r, "F")).Trim();
            if (product.Length > 0)
            {
                sheet.Classify("PRODUCT_DEFAULT_PACK");
                if (!aliases.ContainsKey(product.ToUpperInvariant())) sheet.Issue("UNKNOWN_PRODUCT", $"{ws.Name}!F{r}='{product}'");
                var pack = CellText(ws.Cell(r, "G"));
                sheet.Issue("PRODUCT_PACK_VARIANT", $"{product}={pack} ({ws.Name}!G{r})");
            }
            var tierCell = ws.Cell(r, "J");
            var capCell = ws.Cell(r, "K");
            if (CellText(tierCell).Length > 0 && CellText(capCell).Length > 0)
            {
                if (capCell.HasFormula)
                    sheet.Issue("CAPACITY_UNIT_MISMATCH", $"{ws.Name}!K{r}={capCell.FormulaA1} → {CellText(capCell)} (không phải số chỗ box)");
                else sheet.Classify("TIER_CAPACITY_BOX");
            }
        }
        var tierCaps = new List<(string Tier, string Cap)>();
        for (var r = 6; r <= 9; r++)
        {
            var tier = CellText(ws.Cell(r, "J")).Trim();
            var cap = CellText(ws.Cell(r, "K")).Trim();
            if (tier.Length > 0 && cap.Length > 0 && !ws.Cell(r, "K").HasFormula) tierCaps.Add((tier, cap));
        }
        suggested.Add("shelfCode,shelfName,tierCode,tierName,capacitySlots,allowedProducts,needsConfirmation");
        foreach (var s in shelves.Distinct())
            foreach (var (tier, cap) in tierCaps)
                suggested.Add($"{s},Kệ {s},{tier},Tầng {tier},{cap},,YES");
    }

    private static void ProfileLabelSetup(IXLWorksheet ws, SheetReport sheet)
    {
        sheet.Handling = "LABEL_SETUP_CHECK";
        for (var r = 6; r <= 11; r++)
        {
            var scent = CellText(ws.Cell(r, "A")).Trim();
            var count = ParseInt(ws.Cell(r, "B"));
            var start = ParseInt(ws.Cell(r, "C"));
            var end = ParseInt(ws.Cell(r, "D"));
            if (scent.Length == 0 || count is null || start is null) continue;
            sheet.Classify("LABEL_RANGE");
            if (end is { } e && e != start + count - 1)
                sheet.Issue("LABEL_RANGE_INCONSISTENT", $"{ws.Name}!B{r}:D{r} {scent}: {count} box từ {start} nhưng kết thúc {e} (đúng là {start + count - 1})");
        }
    }

    private static void ProfileLabelList(IXLWorksheet ws, SheetReport sheet)
    {
        sheet.Handling = "LABEL_LIST_CHECK";
        sheet.Note = "Mã theo mùi được đếm lại từ 1 trong mỗi danh sách in; cần danh sách va chạm giữa các đợt in, không merge tự động.";
        var seen = new Dictionary<string, int>();
        var last = ws.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = 2; r <= last; r++)
        {
            var code = CellText(ws.Cell(r, "D")).Trim();
            if (code.Length == 0) continue;
            sheet.DataRows++;
            sheet.Classify("LABEL_" + CellText(ws.Cell(r, "C")).Trim().ToUpperInvariant());
            if (seen.TryGetValue(code, out var prev)) sheet.Issue("DUPLICATE_LABEL_CODE", $"{code} ở dòng {prev} và {r}");
            else seen[code] = r;
            if (!BoxCode.TryParse(code, out _)) sheet.Issue("LABEL_CODE_INVALID", $"{ws.Name}!D{r}='{code}'");
        }
    }

    // ------------------------------------------------------------------ cell helpers

    private static XLCellValue CellValue(IXLCell cell) => cell.HasFormula ? cell.CachedValue : cell.Value;

    private static string CellText(IXLCell cell)
    {
        var v = CellValue(cell);
        return v.Type switch
        {
            XLDataType.Blank => "",
            XLDataType.Text => v.GetText(),
            XLDataType.Number => v.GetNumber().ToString(CultureInfo.InvariantCulture),
            XLDataType.Boolean => v.GetBoolean() ? "TRUE" : "FALSE",
            XLDataType.DateTime => v.GetDateTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            XLDataType.TimeSpan => v.GetTimeSpan().ToString(),
            XLDataType.Error => "#" + v.GetError(),
            _ => v.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static int? ParseInt(IXLCell cell)
    {
        var v = CellValue(cell);
        if (v.Type == XLDataType.Number)
        {
            var d = v.GetNumber();
            return Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < int.MaxValue ? (int)Math.Round(d) : null;
        }
        if (v.Type == XLDataType.Text && int.TryParse(v.GetText().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return i;
        return null;
    }

    /// <summary>Ngày Excel: serial theo hệ 1900 (gốc 1899-12-30) hoặc 1904; không coi serial là Unix timestamp.</summary>
    private static (DateOnly? Date, string? Issue) ParseDate(IXLCell cell, bool date1904)
    {
        var v = CellValue(cell);
        switch (v.Type)
        {
            case XLDataType.Blank: return (null, "MISSING_DATE");
            case XLDataType.Error: return (null, "ERROR_CELL_NOT_ZERO");
            case XLDataType.DateTime: return (DateOnly.FromDateTime(v.GetDateTime()), null);
            case XLDataType.Number:
            {
                var serial = v.GetNumber();
                if (serial < 1 || serial > 2_958_465) return (null, "INVALID_DATE");
                var origin = date1904 ? new DateTime(1904, 1, 1) : new DateTime(1899, 12, 30);
                return (DateOnly.FromDateTime(origin.AddDays(Math.Floor(serial))), "DATE_SERIAL_NUMBER");
            }
            case XLDataType.Text:
                return DateOnly.TryParseExact(v.GetText().Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd.MM.yyyy"], CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var d) ? (d, "DATE_AS_TEXT") : (null, "INVALID_DATE");
            default: return (null, "INVALID_DATE");
        }
    }

    private static int? FindHeaderRow(IXLWorksheet ws)
    {
        for (var r = 1; r <= 8; r++)
        {
            var e = CellText(ws.Cell(r, "E"));
            if (e.Contains("Sản phẩm", StringComparison.OrdinalIgnoreCase) || e.Contains("Product", StringComparison.OrdinalIgnoreCase)) return r;
        }
        return null;
    }

    private static bool ReadDate1904(byte[] bytes)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
            var entry = zip.GetEntry("xl/workbook.xml");
            if (entry is null) return false;
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var xml = reader.ReadToEnd();
            return Regex.IsMatch(xml, "date1904=\"(1|true)\"", RegexOptions.IgnoreCase);
        }
        catch (InvalidDataException)
        {
            // Không phải gói zip hợp lệ: để bước mở workbook báo lỗi có kiểm soát (mã thoát 2).
            return false;
        }
    }

    private async Task<Dictionary<string, string>> LoadAliasesAsync(CancellationToken ct)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, _, prefix, shortCode, legacy) in CatalogSeeder.Products)
        {
            map[code] = code;
            map[prefix] = code;
            foreach (var l in legacy) map[l] = code;
            _ = shortCode; // mã gõ nhanh không dùng để suy mã box (G ≠ tiền tố LE).
        }
        try
        {
            var rows = await db.ProductAliases.Join(db.Products, a => a.ProductId, p => p.Id, (a, p) => new { a.Alias, a.Context, p.CanonicalCode })
                .Where(x => x.Context != AliasContexts.ShortCode).ToListAsync(ct);
            foreach (var r in rows) map[r.Alias] = r.CanonicalCode;
        }
        catch (Exception ex) when (ex is Npgsql.NpgsqlException or InvalidOperationException)
        {
            log.LogWarning("Database not reachable; using built-in alias table only for dry-run.");
        }
        return map;
    }

    private async Task StageAsync(ImportReport report, List<StagedRow> rows, string? warehouseCode, CancellationToken ct)
    {
        Guid? wid = warehouseCode is null ? null : await db.Warehouses.Where(w => w.Code == warehouseCode.ToUpper()).Select(w => (Guid?)w.Id).FirstOrDefaultAsync(ct);
        if (await db.ImportBatches.AnyAsync(b => b.SourceChecksum == report.Checksum && b.Kind == "EXCEL_STAGE" && b.WarehouseId == wid, ct))
        {
            Console.WriteLine("This file (same checksum) is already staged; nothing written.");
            return;
        }
        var batch = new ImportBatch
        {
            Id = Guid.NewGuid(), SourceFileName = report.File, SourceChecksum = report.Checksum, Kind = "EXCEL_STAGE", Mode = "STAGE", WarehouseId = wid,
            Status = "STAGED", StartedAt = clock.GetUtcNow(), CompletedAt = clock.GetUtcNow(), SummaryJson = Json.Serialize(report.Sheets),
        };
        db.ImportBatches.Add(batch);
        foreach (var r in rows)
        {
            db.ImportRows.Add(new ImportRow
            {
                BatchId = batch.Id, Sheet = r.Sheet, RowNumber = r.Row, Classification = r.Classification, RawJson = Json.Serialize(r.Raw),
                MappedJson = Json.Serialize(r.Mapped), ErrorsJson = r.Errors.Count == 0 ? null : Json.Serialize(r.Errors),
                Status = r.Errors.Count == 0 ? "STAGED" : "NEEDS_REVIEW",
            });
        }
        await db.SaveChangesAsync(ct);
        Console.WriteLine($"Staged {rows.Count} rows in batch {batch.Id} (no stock created).");
    }

    private static string ToMarkdown(ImportReport r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Báo cáo dry-run: {r.File}");
        sb.AppendLine();
        sb.AppendLine($"- SHA-256: `{r.Checksum}`");
        sb.AppendLine($"- Hệ ngày Excel: {(r.Date1904 ? "1904" : "1900")}");
        sb.AppendLine($"- Chế độ: {r.Mode} · Tạo lúc: {r.GeneratedAt:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine();
        foreach (var n in r.Notes) sb.AppendLine($"> {n}");
        sb.AppendLine();
        foreach (var s in r.Sheets)
        {
            sb.AppendLine($"## {s.Name} — {s.Handling}");
            if (s.Note is not null) sb.AppendLine(s.Note);
            sb.AppendLine();
            sb.AppendLine($"Dòng dữ liệu: {s.DataRows} · Dòng công thức trống bỏ qua: {s.SkippedEmptyRows} · Ô công thức: {s.FormulaCells} · Ô lỗi lưu sẵn: {s.ErrorCells}");
            if (s.Classifications.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| Phân loại | Số dòng |");
                sb.AppendLine("| --- | ---: |");
                foreach (var (k, v) in s.Classifications) sb.AppendLine($"| {k} | {v} |");
            }
            if (s.Issues.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| Vấn đề | Số lần | Ví dụ |");
                sb.AppendLine("| --- | ---: | --- |");
                foreach (var (k, v) in s.Issues) sb.AppendLine($"| {k} | {v.Count} | {string.Join("; ", v.Examples).Replace("|", "/")} |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
