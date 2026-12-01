using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace Sanova.Web.Infrastructure;

/// <summary>
/// Xuất CSV: UTF-8 có BOM để Excel đọc đúng tiếng Việt, xuống dòng CRLF. Ô trống = chưa đủ dữ liệu (không ghi 0 thay).
/// Chuỗi bắt đầu bằng = + - @ (hoặc tab, CR) được thêm dấu ' để Excel không chạy công thức (chặn CSV injection).
/// </summary>
public static class Csv
{
    public static string Escape(object? value)
    {
        var s = value switch
        {
            null => "",
            bool b => b ? "Có" : "Không",
            string str => str.Length > 0 && "=+-@\t\r".Contains(str[0]) ? "'" + str : str,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };
        return s.IndexOfAny([',', '"', '\r', '\n', ';']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public static byte[] Build(IEnumerable<string> meta, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var sb = new StringBuilder();
        foreach (var m in meta.Where(m => !string.IsNullOrEmpty(m))) sb.Append(Escape(m)).Append("\r\n");
        sb.Append(string.Join(',', header.Select(Escape))).Append("\r\n");
        foreach (var r in rows) sb.Append(string.Join(',', r.Select(Escape))).Append("\r\n");
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var bom = Encoding.UTF8.GetPreamble();
        var all = new byte[bom.Length + body.Length];
        bom.CopyTo(all, 0);
        body.CopyTo(all, bom.Length);
        return all;
    }

    public static FileContentResult File(string fileName, IEnumerable<string> meta, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<object?>> rows) =>
        new(Build(meta, header, rows), "text/csv; charset=utf-8") { FileDownloadName = fileName };

    /// <summary>Dòng đầu tệp ghi rõ khi danh sách bị cắt ở giới hạn xuất.</summary>
    public static string TruncatedNote(bool truncated) => truncated ? " · ĐÃ CẮT ở 5.000 dòng, thu hẹp bộ lọc để xuất đủ" : "";
}
