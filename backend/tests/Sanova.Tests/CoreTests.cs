using Sanova.Api.Admin;
using Sanova.Api.DataImport;
using Sanova.Core;

namespace Sanova.Tests;

/// <summary>Ca 1, 2, 6, 26 (mục 15): thuật toán mã/dải mã, parser QR, ngày kho Manila.</summary>
public sealed class CoreTests
{
    [Fact]
    public void La040_plus_4_generates_LA040_to_LA043()
    {
        var r = BoxCodeRange.Generate(BoxCode.Parse("LA040").Code, 4, 200);
        Assert.True(r.Ok);
        Assert.Equal(["LA040", "LA041", "LA042", "LA043"], r.Codes.Select(c => c.Value));
        Assert.Equal(4 * 48, r.Codes.Count * 48);
    }

    [Fact]
    public void C020_plus_20_ends_at_C039_not_C040()
    {
        var r = BoxCodeRange.Generate(BoxCode.Parse("C020").Code, 20, 200);
        Assert.True(r.Ok);
        Assert.Equal("C020", r.First.Value);
        Assert.Equal("C039", r.Last.Value);
        Assert.Equal(20, r.Codes.Count);
    }

    [Fact]
    public void Range_crosses_999_to_1000_and_rejects_beyond_9999()
    {
        var r = BoxCodeRange.Generate(BoxCode.Parse("LA998").Code, 3, 200);
        Assert.Equal(["LA998", "LA999", "LA1000"], r.Codes.Select(c => c.Value));
        var tooFar = BoxCodeRange.Generate(BoxCode.Parse("LA9998").Code, 3, 200);
        Assert.False(tooFar.Ok);
        Assert.Equal(ErrorCodes.BoxNumberOutOfRange, tooFar.ErrorCode);
        Assert.Equal(ErrorCodes.BoxNumberOutOfRange, BoxCode.Parse("LA10000").ErrorCode);
        Assert.Equal(ErrorCodes.BoxNumberOutOfRange, BoxCode.Parse("LA000").ErrorCode);
    }

    [Fact]
    public void Range_rejects_zero_and_too_many_lines()
    {
        Assert.Equal(ErrorCodes.InvalidQuantity, BoxCodeRange.Generate(BoxCode.Parse("LA001").Code, 0, 200).ErrorCode);
        Assert.Equal(ErrorCodes.TooManyLines, BoxCodeRange.Generate(BoxCode.Parse("LA001").Code, 201, 200).ErrorCode);
    }

    [Theory]
    [InlineData("LA0001", "LA001")]
    [InlineData("la 001", "LA001")]
    [InlineData(" LA040 ", "LA040")]
    [InlineData("LA1000", "LA1000")]
    public void Different_padding_is_the_same_box(string raw, string expected)
    {
        var r = BoxCode.Parse(raw);
        Assert.True(r.Ok);
        Assert.Equal(expected, r.Code.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("OLD GOODS")]
    [InlineData("040LA")]
    [InlineData("LA-040")]
    public void Invalid_box_codes_are_rejected(string raw) => Assert.False(BoxCode.Parse(raw).Ok);

    [Fact]
    public void Qr_bare_box_code() => Assert.Equal("LA040", Assert.IsType<QrBoxCode>(QrParser.Parse("LA040")).Code.Value);

    [Fact]
    public void Qr_legacy_three_line_label_is_candidate_information()
    {
        var r = Assert.IsType<QrLegacyBoxLabel>(QrParser.Parse("STT: 0001\nLAVENDER LA001\nDate: 07/11/2026"));
        Assert.Equal("0001", r.Sequence);
        Assert.Equal("LAVENDER", r.ScentName);
        Assert.Equal("LA001", r.Code.Value);
        Assert.Equal(new DateOnly(2026, 11, 7), r.LabelDate);
    }

    [Fact]
    public void Qr_typed_location_and_box_and_product()
    {
        var id = Guid.NewGuid();
        var loc = Assert.IsType<QrTypedLocation>(QrParser.Parse($$"""{"v":1,"t":"LOC","w":"SANOVA","id":"{{id}}","c":"T001-L1"}"""));
        Assert.Equal(id, loc.LocationId);
        Assert.Equal("T001-L1", loc.Code);
        var box = Assert.IsType<QrTypedBox>(QrParser.Parse("""{"v":1,"t":"BOX","w":"SANOVA","c":"la040"}"""));
        Assert.Equal("LA040", box.Code.Value);
        Assert.Equal("LAVENDER", Assert.IsType<QrTypedProduct>(QrParser.Parse("""{"v":1,"t":"PRD","c":"lavender"}""")).ProductCode);
    }

    [Theory]
    [InlineData("https://example.com/qr?x=1", "URL_NOT_ALLOWED")]
    [InlineData("{\"v\":2,\"t\":\"BOX\",\"c\":\"LA001\"}", "UNSUPPORTED_VERSION")]
    [InlineData("{\"v\":1,\"t\":\"XYZ\"}", "UNKNOWN_TYPE")]
    [InlineData("{not json", "MALFORMED_JSON")]
    [InlineData("hello world", "UNRECOGNIZED")]
    [InlineData("STT: 0001\nLAVENDER LA001\nDate: 31/02/2026", "INVALID_DATE")]
    public void Qr_invalid_inputs_are_typed_as_invalid(string raw, string reason) =>
        Assert.Equal(reason, Assert.IsType<QrInvalid>(QrParser.Parse(raw)).Reason);

    [Fact]
    public void Qr_rejects_oversized_and_control_characters()
    {
        Assert.Equal("TOO_LONG", Assert.IsType<QrInvalid>(QrParser.Parse(new string('A', 600))).Reason);
        Assert.Equal("INVALID_CHARS", Assert.IsType<QrInvalid>(QrParser.Parse("LA\u0000040")).Reason);
    }

    [Fact]
    public void Business_date_follows_manila_not_utc_or_saigon()
    {
        // 2026-11-13 16:30 UTC = 2026-11-14 00:30 tại Manila (UTC+8) nhưng vẫn là 23:30 ngày 13 tại Sài Gòn (UTC+7).
        var instant = new DateTimeOffset(2026, 11, 13, 16, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 11, 14), BusinessCalendar.ToBusinessDate(instant, "Asia/Manila"));
        Assert.Equal(new DateOnly(2026, 11, 13), BusinessCalendar.ToBusinessDate(instant, "Asia/Ho_Chi_Minh"));
        Assert.Equal(new DateOnly(2026, 11, 13), DateOnly.FromDateTime(instant.UtcDateTime));
    }

    [Fact]
    public void Csv_parser_handles_quotes_and_commas()
    {
        var rows = CsvImporter.ParseCsv("a,b,c\n\"x, y\",\"he said \"\"hi\"\"\",3\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal("x, y", rows[1][0]);
        Assert.Equal("he said \"hi\"", rows[1][1]);
    }

    [Fact]
    public void Receipt_set_id_ignores_order_and_duplicates_but_changes_with_the_set()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        var id = ReceiptSets.IdOf([a, b, c]);
        Assert.Equal(id, ReceiptSets.IdOf([c, a, b, a]));
        Assert.NotEqual(id, ReceiptSets.IdOf([a, b]));
        Assert.NotEqual(id, ReceiptSets.IdOf([a, b, Guid.NewGuid()]));
    }
}
