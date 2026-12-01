using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Sanova.Web.Api;

namespace Sanova.Web.Infrastructure;

/// <summary>Biểu đồ SVG dựng ở máy chủ (không cần thư viện JavaScript, không dùng style nội tuyến).</summary>
public static class Charts
{
    /// <summary>
    /// Cột đôi Nhập/Xuất theo ngày (PCS đã ghi nhận). Ngày chưa đủ dữ liệu vẽ vạch đứt và ghi "chưa đủ dữ liệu",
    /// không vẽ thành cột 0.
    /// </summary>
    public static IHtmlContent InOut(IReadOnlyList<DailyMovement> days)
    {
        const int W = 760, H = 250, padL = 48, padB = 28, padT = 12;
        var max = Math.Max(20, days.SelectMany(d => new[] { d.InboundPcs ?? 0, d.IssuedPcs ?? 0 }).DefaultIfEmpty(0).Max());
        var step = NiceStep(max);
        var top = Math.Ceiling(max / step) * step;
        var plotH = H - padB - padT;
        var slot = (W - padL) / (double)Math.Max(1, days.Count);
        var bw = Math.Min(28, slot / 3.2);
        double Y(double v) => padT + plotH - v / top * plotH;

        var enc = HtmlEncoder.Default;
        var sb = new StringBuilder();
        sb.Append($"<svg class='chart' viewBox='0 0 {W} {H}' role='img' aria-label='Biểu đồ PCS nhập và xuất theo ngày'>");
        for (var t = 0.0; t <= top + 0.0001; t += step)
        {
            sb.Append($"<line class='grid' x1='{padL}' x2='{W}' y1='{F(Y(t))}' y2='{F(Y(t))}'/>");
            sb.Append($"<text x='{padL - 8}' y='{F(Y(t) + 4)}' text-anchor='end'>{enc.Encode(Fmt.Num((int)t))}</text>");
        }
        for (var i = 0; i < days.Count; i++)
        {
            var d = days[i];
            var cx = padL + slot * i + slot / 2;
            var label = enc.Encode(Fmt.ShortDay(d.Date));
            if (!d.Complete)
            {
                sb.Append($"<line class='gap' x1='{F(cx - bw)}' x2='{F(cx + bw)}' y1='{F(Y(0) - 1)}' y2='{F(Y(0) - 1)}'/>");
                sb.Append($"<text x='{F(cx)}' y='{F(Y(0) - 8)}' text-anchor='middle'>chưa đủ dữ liệu</text>");
            }
            else
            {
                var a = d.InboundPcs ?? 0;
                var b = d.IssuedPcs ?? 0;
                sb.Append($"<rect class='a' x='{F(cx - bw - 2)}' y='{F(Y(a))}' width='{F(bw)}' height='{F(Math.Max(0, Y(0) - Y(a)))}' rx='3'>" +
                          $"<title>{label} · Nhập {enc.Encode(Fmt.Num(a))} PCS</title></rect>");
                sb.Append($"<rect class='b' x='{F(cx + 2)}' y='{F(Y(b))}' width='{F(bw)}' height='{F(Math.Max(0, Y(0) - Y(b)))}' rx='3'>" +
                          $"<title>{label} · Xuất {enc.Encode(Fmt.Num(b))} PCS</title></rect>");
            }
            sb.Append($"<text x='{F(cx)}' y='{H - 8}' text-anchor='middle'>{label}</text>");
        }
        sb.Append($"<line class='base' x1='{padL}' x2='{W}' y1='{F(Y(0))}' y2='{F(Y(0))}'/>");
        sb.Append("</svg>");
        return new HtmlString(sb.ToString());
    }

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static double NiceStep(double max)
    {
        var raw = max / 4.0;
        var mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var n = raw / mag;
        return (n <= 1 ? 1 : n <= 2 ? 2 : n <= 2.5 ? 2.5 : n <= 5 ? 5 : 10) * mag;
    }
}
