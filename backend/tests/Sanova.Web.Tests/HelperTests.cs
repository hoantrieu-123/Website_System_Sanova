using System.Text;
using Sanova.Web.Infrastructure;

namespace Sanova.Web.Tests;

public class CsvTests
{
    [Fact]
    public void File_starts_with_utf8_bom_and_uses_crlf()
    {
        var bytes = Csv.Build(["Kho SANOVA"], ["Mã", "Tên"], [["LA001", "Lavender"]]);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Equal("Kho SANOVA\r\nMã,Tên\r\nLA001,Lavender\r\n", text);
    }

    [Theory]
    [InlineData("=SUM(A1:A3)", "'=SUM(A1:A3)")]
    [InlineData("+84 912", "'+84 912")]
    [InlineData("-cmd", "'-cmd")]
    [InlineData("@x", "'@x")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("nói \"có\"", "\"nói \"\"có\"\"\"")]
    [InlineData("dòng 1\ndòng 2", "\"dòng 1\ndòng 2\"")]
    public void Strings_are_guarded_and_quoted(string input, string expected) => Assert.Equal(expected, Csv.Escape(input));

    [Fact]
    public void Missing_values_stay_empty_and_numbers_are_not_prefixed()
    {
        Assert.Equal("", Csv.Escape(null));
        Assert.Equal("-48", Csv.Escape(-48));
        Assert.Equal("Có", Csv.Escape(true));
        Assert.Equal("Không", Csv.Escape(false));
    }
}

public class FormatTests
{
    [Fact]
    public void Numbers_use_vietnamese_grouping_and_null_is_not_zero()
    {
        Assert.Equal("3.168", Fmt.Num(3168));
        Assert.Equal("Chưa đủ dữ liệu", Fmt.Num((int?)null));
        Assert.Equal("—", Fmt.Num(null, "—"));
        Assert.Equal("+12", Fmt.Signed(12));
        Assert.Equal("-48", Fmt.Signed(-48));
    }

    [Fact]
    public void Percent_and_dates()
    {
        Assert.Equal("0,5%", Fmt.Pct(17, 3168));
        Assert.Equal("0%", Fmt.Pct(5, 0));
        Assert.Equal("25/11/2026", Fmt.Day("2026-11-25"));
        Assert.Equal("—", Fmt.Day(null));
        Assert.Equal("2026-11-19", Fmt.AddDays("2026-11-25", -6));
        Assert.True(Fmt.IsDay("2026-02-28"));
        Assert.False(Fmt.IsDay("2026-02-30"));
        Assert.False(Fmt.IsDay("25/11/2026"));
    }

    [Fact]
    public void Times_are_shown_in_the_warehouse_time_zone()
    {
        var utc = new DateTimeOffset(2026, 11, 25, 20, 30, 0, TimeSpan.Zero);
        Assert.Equal("26/11/2026 04:30", Fmt.DateTime(utc, "Asia/Manila"));
        Assert.Equal("UTC+8", Fmt.UtcOffset("Asia/Manila"));
    }
}

public class LinksTests
{
    [Theory]
    [InlineData("/stock?q=PE", "/stock?q=PE")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("/login?returnUrl=/x", "/")]
    [InlineData(null, "/")]
    public void Only_local_paths_are_allowed(string? input, string expected) => Assert.Equal(expected, Links.SafeLocal(input));

    [Fact]
    public void With_replaces_and_removes_query_values()
    {
        var current = new Dictionary<string, string?> { ["from"] = "2026-11-01", ["cursor"] = "abc" };
        Assert.Equal("/receipts?from=2026-11-01&type=ISSUE", Links.With("/receipts", current, ("cursor", null), ("type", "ISSUE")));
    }
}
