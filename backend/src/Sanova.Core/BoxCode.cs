using System.Globalization;
using System.Text.RegularExpressions;

namespace Sanova.Core;

/// <summary>
/// Mã box = tiền tố chữ + số thứ tự. Số đuôi là thứ tự, không phải số PCS.
/// Chuẩn hóa độ đệm tối thiểu 3 chữ số để LA0001 và LA001 là cùng một mã (không âm thầm tạo hai thùng).
/// </summary>
public readonly partial record struct BoxCode(string Prefix, int Number)
{
    public const int MinNumber = 1;
    public const int MaxNumber = 9999;
    public const int MinDigits = 3;
    public const int MaxRawLength = 16;

    [GeneratedRegex(@"^([A-Z]{1,4})(\d{1,6})$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    /// <summary>Dạng chuẩn hiển thị/lưu trữ, ví dụ LA040, LA1000.</summary>
    public string Value => Prefix + Number.ToString(CultureInfo.InvariantCulture).PadLeft(MinDigits, '0');

    public override string ToString() => Value;

    public BoxCode WithNumber(int number) => new(Prefix, number);

    /// <summary>Bỏ khoảng trắng và chuyển chữ hoa (an toàn cho nhập tay/nhãn cũ "LA 001").</summary>
    public static string NormalizeRaw(string raw)
    {
        var chars = raw.Where(c => !char.IsWhiteSpace(c)).ToArray();
        return new string(chars).ToUpperInvariant();
    }

    public static BoxCodeParseResult Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return BoxCodeParseResult.Fail(ErrorCodes.InvalidBoxCode);
        if (raw.Length > MaxRawLength * 2) return BoxCodeParseResult.Fail(ErrorCodes.InvalidBoxCode);
        var normalized = NormalizeRaw(raw);
        if (normalized.Length > MaxRawLength) return BoxCodeParseResult.Fail(ErrorCodes.InvalidBoxCode);
        var m = Pattern().Match(normalized);
        if (!m.Success) return BoxCodeParseResult.Fail(ErrorCodes.InvalidBoxCode);
        if (!int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            return BoxCodeParseResult.Fail(ErrorCodes.BoxNumberOutOfRange);
        if (number < MinNumber || number > MaxNumber) return BoxCodeParseResult.Fail(ErrorCodes.BoxNumberOutOfRange);
        return BoxCodeParseResult.Success(new BoxCode(m.Groups[1].Value, number));
    }

    public static bool TryParse(string? raw, out BoxCode code)
    {
        var r = Parse(raw);
        code = r.Code;
        return r.Ok;
    }
}

public readonly record struct BoxCodeParseResult(bool Ok, BoxCode Code, string? ErrorCode)
{
    public static BoxCodeParseResult Success(BoxCode code) => new(true, code, null);
    public static BoxCodeParseResult Fail(string error) => new(false, default, error);
}

/// <summary>Sinh dải mã liên tiếp: mã cuối = số đầu + N − 1 (C020 + 20 → C039).</summary>
public static class BoxCodeRange
{
    public static BoxCodeRangeResult Generate(BoxCode first, int count, int maxLines)
    {
        if (count <= 0) return BoxCodeRangeResult.Fail(ErrorCodes.InvalidQuantity);
        if (count > maxLines) return BoxCodeRangeResult.Fail(ErrorCodes.TooManyLines);
        long last = (long)first.Number + count - 1;
        if (last > BoxCode.MaxNumber) return BoxCodeRangeResult.Fail(ErrorCodes.BoxNumberOutOfRange);
        var codes = new List<BoxCode>(count);
        for (var i = 0; i < count; i++) codes.Add(first.WithNumber(first.Number + i));
        return new BoxCodeRangeResult(true, codes, null);
    }
}

public sealed record BoxCodeRangeResult(bool Ok, IReadOnlyList<BoxCode> Codes, string? ErrorCode)
{
    public static BoxCodeRangeResult Fail(string error) => new(false, [], error);
    public BoxCode First => Codes[0];
    public BoxCode Last => Codes[^1];
}
