using System.Security.Cryptography;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Api.DataImport;

namespace Sanova.Tests;

/// <summary>Ca 27: import lặp không nhân đôi; ô lỗi không thành 0; alias/quy cách/ngày serial được báo; file nguồn không bị sửa.</summary>
[Collection("api")]
public sealed class ImportTests(ApiFixture fx) : ApiTestBase(fx)
{
    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "sanova-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public async Task Opening_csv_commit_is_idempotent_and_dry_run_creates_nothing()
    {
        var dir = TempDir();
        var file = Path.Combine(dir, "opening.csv");
        await File.WriteAllTextAsync(file, string.Join('\n',
            "boxCode,product,locationCode,packSize,actualPcs,receivedDate,shelvedDate,externalBatchCode",
            $"LA001,Lavender,T001-L1,48,48,{W.Today.AddDays(-20):yyyy-MM-dd},{W.Today.AddDays(-15):yyyy-MM-dd},",
            $"LA002,LAVENDER,T001-L1,48,46,{W.Today.AddDays(-20):yyyy-MM-dd},{W.Today.AddDays(-15):yyyy-MM-dd},",
            $"VA001,Vanilla,T001-L3,50,50,{W.Today.AddDays(-20):yyyy-MM-dd},,LOT-7"));
        using var scope = Fx.Factory.Services.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<CsvImporter>();
        var ledger = W.Today.AddDays(-10);

        var original = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int dryRun;
        try { dryRun = await importer.ImportOpeningAsync(file, "SANOVA", "dry-run", ledger, default); }
        finally { Console.SetOut(original); }
        Assert.True(dryRun == 0, output.ToString());
        Assert.Equal(0, (await TotalsAsync()).Movements);

        Assert.Equal(0, await importer.ImportOpeningAsync(file, "SANOVA", "commit", ledger, default));
        var first = await TotalsAsync();
        Assert.Equal(3, first.Movements);
        Assert.Equal(48 + 46 + 50, first.PcsOnShelf);

        using var scope2 = Fx.Factory.Services.CreateScope();
        Assert.Equal(0, await scope2.ServiceProvider.GetRequiredService<CsvImporter>().ImportOpeningAsync(file, "SANOVA", "commit", ledger, default));
        Assert.Equal(first, await TotalsAsync());
        await using var db = Fx.NewDb();
        Assert.Equal(1, await db.ImportBatches.CountAsync(b => b.Kind == "OPENING"));
        Assert.All(await db.StockMovements.ToListAsync(), m => Assert.Equal("OPENING", m.Kind));
    }

    [Fact]
    public async Task Opening_csv_with_errors_is_refused_entirely()
    {
        var dir = TempDir();
        var file = Path.Combine(dir, "bad.csv");
        await File.WriteAllTextAsync(file, string.Join('\n',
            "boxCode,product,locationCode,packSize,actualPcs,receivedDate,shelvedDate",
            $"LA001,Lavender,T001-L1,48,48,{W.Today.AddDays(-20):yyyy-MM-dd},",
            $"PE001,Lavender,T001-L1,48,48,{W.Today.AddDays(-20):yyyy-MM-dd},",
            $"LA002,Lavender,T001-L1,,48,{W.Today.AddDays(-20):yyyy-MM-dd},",
            $"LA003,Unknown,T001-L1,48,48,{W.Today.AddDays(-20):yyyy-MM-dd},",
            $"LA004,Lavender,T001-L2,48,60,{W.Today.AddDays(-20):yyyy-MM-dd},"));
        using var scope = Fx.Factory.Services.CreateScope();
        var code = await scope.ServiceProvider.GetRequiredService<CsvImporter>().ImportOpeningAsync(file, "SANOVA", "commit", W.Today.AddDays(-10), default);
        Assert.Equal(3, code);
        Assert.Equal(0, (await TotalsAsync()).Movements);
    }

    [Fact]
    public async Task Excel_profiler_reports_unopenable_workbook_without_crashing()
    {
        var dir = Directory.CreateTempSubdirectory("sanova-bad-xlsx").FullName;
        var file = Path.Combine(dir, "broken.xlsx");
        await File.WriteAllBytesAsync(file, "PK not really a workbook"u8.ToArray());
        var before = await File.ReadAllBytesAsync(file);
        var outDir = Path.Combine(dir, "out");
        using var scope = Fx.Factory.Services.CreateScope();
        var code = await scope.ServiceProvider.GetRequiredService<ExcelProfiler>().RunAsync(file, "SANOVA", "dry-run", outDir, default);
        Assert.Equal(2, code);
        Assert.Equal(before, await File.ReadAllBytesAsync(file));
        var md = await File.ReadAllTextAsync(Directory.GetFiles(outDir, "*.report.md").Single());
        Assert.Contains("KHÔNG MỞ ĐƯỢC WORKBOOK", md);
    }

    [Fact]
    public async Task Excel_profiler_classifies_rows_flags_errors_and_never_modifies_source()
    {
        var dir = TempDir();
        var file = Path.Combine(dir, "source.xlsx");
        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("IMPORTED(Nhập Kho)");
            ws.Cell("E4").Value = "Sản phẩm\nProduct";
            void Row(int r, XLCellValue date, string product, string shelf, int tier, int pack, int boxes, string type, string? from = null, string? to = null)
            {
                ws.Cell(r, "B").Value = date;
                ws.Cell(r, "C").Value = shelf;
                ws.Cell(r, "D").Value = tier;
                ws.Cell(r, "E").Value = product;
                ws.Cell(r, "F").Value = pack;
                ws.Cell(r, "G").Value = boxes;
                ws.Cell(r, "J").Value = type;
                if (from is not null) ws.Cell(r, "N").Value = from;
                if (to is not null) ws.Cell(r, "O").Value = to;
            }
            Row(5, 46211, "Vanilla", "T001", 1, 48, 2, "NewArrival", "180826VA001", "180826VA002");
            Row(6, new DateTime(2026, 7, 8), "Peach", "T001", 2, 50, 16, "BeginingInventory");
            Row(7, new DateTime(2026, 7, 8), "Ocean", "KHONG_RO_VI_TRI", 1, 50, 1, "NewArrival", "LA 001", "LA 001");
            Row(8, new DateTime(2026, 7, 8), "Lavender", "T001", 1, 48, 1, "NewArrival");
            ws.Cell(8, "M").Value = "VD minh hoạ / Sample";
            Row(9, new DateTime(2026, 7, 8), "Melon", "T001", 1, 48, 1, "NewArrival");
            ws.Cell(9, "H").Value = XLError.DivisionByZero;
            var exp = wb.AddWorksheet("EXPORTED(Xuất kho)");
            exp.Cell("E4").Value = "Sản phẩm\nProduct";
            exp.Cell("A5").Value = new DateTime(2026, 7, 9);
            exp.Cell("C5").Value = "T001";
            exp.Cell("D5").Value = 1;
            exp.Cell("E5").Value = "Lemon";
            exp.Cell("F5").Value = 48;
            exp.Cell("G5").Value = 1;
            exp.Cell("I5").Value = "Transfer To KD";
            wb.AddWorksheet("DOI_CHIEU_XUAT");
            wb.SaveAs(file);
        }
        var hashBefore = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(file)));
        var outDir = Path.Combine(dir, "out");
        using var scope = Fx.Factory.Services.CreateScope();
        var profiler = scope.ServiceProvider.GetRequiredService<ExcelProfiler>();
        Assert.Equal(0, await profiler.RunAsync(file, "SANOVA", "stage", outDir, default));
        Assert.Equal(0, await profiler.RunAsync(file, "SANOVA", "stage", outDir, default));
        Assert.Equal(hashBefore, Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(file))));

        var json = await File.ReadAllTextAsync(Directory.GetFiles(outDir, "*.report.json").Single());
        using var doc = JsonDocument.Parse(json);
        var sheets = doc.RootElement.GetProperty("sheets").EnumerateArray().ToDictionary(s => s.GetProperty("name").GetString()!);
        var imported = sheets["IMPORTED(Nhập Kho)"];
        var issues = imported.GetProperty("issues");
        Assert.True(issues.TryGetProperty("PRODUCT_ALIAS_MAPPED", out _));
        Assert.True(issues.TryGetProperty("DATE_SERIAL_NUMBER", out _));
        Assert.True(issues.TryGetProperty("BOX_CODE_DATE_PREFIX", out _));
        Assert.True(issues.TryGetProperty("BOX_CODE_SPACES_NORMALIZED", out _));
        Assert.True(issues.TryGetProperty("UNKNOWN_LOCATION_PLACEHOLDER", out _));
        Assert.True(issues.TryGetProperty("SAMPLE_ROW", out _));
        Assert.True(issues.TryGetProperty("ERROR_CELL_NOT_ZERO", out _));
        Assert.True(issues.TryGetProperty("BOX_PREFIX_PRODUCT_MISMATCH", out _));
        var cls = imported.GetProperty("classifications");
        Assert.Equal(1, cls.GetProperty("OPENING_AGGREGATE_NO_BOX_ID").GetInt32());
        Assert.Equal(1, cls.GetProperty("SAMPLE").GetInt32());
        Assert.Equal(1, sheets["EXPORTED(Xuất kho)"].GetProperty("classifications").GetProperty("ISSUE_TO_SALES_DEPT_NEEDS_DECISION").GetInt32());
        Assert.Equal("OUT_OF_SCOPE_POS_RECONCILIATION", sheets["DOI_CHIEU_XUAT"].GetProperty("handling").GetString());

        await using var db = Fx.NewDb();
        Assert.Equal(1, await db.ImportBatches.CountAsync(b => b.Kind == "EXCEL_STAGE"));
        Assert.Equal(0, await db.Boxes.CountAsync());
    }
}
