using System.Globalization;
using System.Text.Json;

namespace Sanova.Core;

/// <summary>Kết quả đọc QR có kiểu. Không tự điền mọi văn bản vào một ô.</summary>
public abstract record QrParseResult;

/// <summary>Mã box thuần, ví dụ "LA040".</summary>
public sealed record QrBoxCode(BoxCode Code) : QrParseResult;

/// <summary>Nhãn cũ ba dòng (STT/mùi + mã/ngày). Chỉ là thông tin ứng viên, phải xác nhận theo danh mục.</summary>
public sealed record QrLegacyBoxLabel(string Sequence, string ScentName, BoxCode Code, DateOnly? LabelDate) : QrParseResult;

/// <summary>QR mới có phiên bản: {"v":1,"t":"BOX","w":"SANOVA","id":"uuid","c":"LA040"}.</summary>
public sealed record QrTypedBox(string? WarehouseCode, Guid? BoxId, BoxCode Code) : QrParseResult;

/// <summary>QR vị trí: chỉ chứa ID ổn định và mã chữ; không chứa tồn/chỗ trống.</summary>
public sealed record QrTypedLocation(string? WarehouseCode, Guid LocationId, string? Code) : QrParseResult;

/// <summary>QR sản phẩm: {"v":1,"t":"PRD","c":"LAVENDER"}.</summary>
public sealed record QrTypedProduct(string ProductCode) : QrParseResult;

public sealed record QrInvalid(string Reason) : QrParseResult;

public static class QrParser
{
    public const int MaxLength = 512;

    public static QrParseResult Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new QrInvalid("EMPTY");
        if (raw.Length > MaxLength) return new QrInvalid("TOO_LONG");
        foreach (var ch in raw)
        {
            if (char.IsControl(ch) && ch is not ('\n' or '\r' or '\t')) return new QrInvalid("INVALID_CHARS");
        }

        var text = raw.Trim();
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            // Không mở URL hay tải nội dung từ QR.
            return new QrInvalid("URL_NOT_ALLOWED");
        }

        if (text.StartsWith('{')) return ParseTyped(text);
        if (text.Contains('\n') || text.Contains('\r')) return ParseLegacyLabel(text);

        var code = BoxCode.Parse(text);
        return code.Ok ? new QrBoxCode(code.Code) : new QrInvalid("UNRECOGNIZED");
    }

    private static QrParseResult ParseTyped(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new QrInvalid("UNRECOGNIZED");
            if (!root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || v.GetInt32() != 1)
                return new QrInvalid("UNSUPPORTED_VERSION");
            var type = GetString(root, "t")?.ToUpperInvariant();
            var warehouse = GetString(root, "w");
            var code = GetString(root, "c");
            var idText = GetString(root, "id");
            Guid? id = Guid.TryParse(idText, out var g) ? g : null;
            switch (type)
            {
                case "BOX":
                    var bc = BoxCode.Parse(code);
                    return bc.Ok ? new QrTypedBox(warehouse, id, bc.Code) : new QrInvalid("INVALID_BOX_CODE");
                case "LOC":
                    return id is { } locationId ? new QrTypedLocation(warehouse, locationId, code) : new QrInvalid("MISSING_ID");
                case "PRD":
                    return string.IsNullOrWhiteSpace(code) ? new QrInvalid("MISSING_CODE") : new QrTypedProduct(code.Trim().ToUpperInvariant());
                default:
                    return new QrInvalid("UNKNOWN_TYPE");
            }
        }
        catch (JsonException)
        {
            return new QrInvalid("MALFORMED_JSON");
        }
        catch (InvalidOperationException)
        {
            return new QrInvalid("MALFORMED_JSON");
        }
        catch (FormatException)
        {
            return new QrInvalid("MALFORMED_JSON");
        }
    }

    private static string? GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    /// <summary>
    /// Nhãn cũ:
    /// STT: 0001
    /// LAVENDER LA001
    /// Date: 07/11/2026
    /// </summary>
    private static QrParseResult ParseLegacyLabel(string text)
    {
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2 || lines.Length > 4) return new QrInvalid("UNRECOGNIZED");

        string? sequence = null;
        string? scent = null;
        BoxCode? code = null;
        DateOnly? date = null;
        foreach (var line in lines)
        {
            if (line.StartsWith("STT", StringComparison.OrdinalIgnoreCase))
            {
                sequence = line[(line.IndexOf(':') + 1)..].Trim();
                continue;
            }
            if (line.StartsWith("Date", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Ngày", StringComparison.OrdinalIgnoreCase))
            {
                var value = line[(line.IndexOf(':') + 1)..].Trim();
                if (DateOnly.TryParseExact(value, ["dd/MM/yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                    date = d;
                else
                    return new QrInvalid("INVALID_DATE");
                continue;
            }
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                var candidate = BoxCode.Parse(parts[^1]);
                if (candidate.Ok)
                {
                    code = candidate.Code;
                    scent = string.Join(' ', parts[..^1]).ToUpperInvariant();
                    continue;
                }
            }
            return new QrInvalid("UNRECOGNIZED");
        }

        if (code is null || scent is null) return new QrInvalid("UNRECOGNIZED");
        return new QrLegacyBoxLabel(sequence ?? "", scent, code.Value, date);
    }
}

/// <summary>Ngày nghiệp vụ theo múi giờ kho (mặc định Asia/Manila), không theo máy người dùng.</summary>
public static class BusinessCalendar
{
    public const string DefaultTimeZone = "Asia/Manila";

    public static DateOnly ToBusinessDate(DateTimeOffset instant, string? timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZone : timeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }
}
