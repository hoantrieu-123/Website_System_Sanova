using Microsoft.AspNetCore.Html;

namespace Sanova.Web.Infrastructure;

/// <summary>Biểu tượng nét (SVG nội tuyến, 24×24, màu theo chữ). Không tải thư viện icon từ ngoài.</summary>
public static class Icons
{
    private static readonly Dictionary<string, string> Paths = new(StringComparer.Ordinal)
    {
        ["grid"] = "<rect x='3' y='3' width='7' height='7' rx='1.5'/><rect x='14' y='3' width='7' height='7' rx='1.5'/><rect x='3' y='14' width='7' height='7' rx='1.5'/><rect x='14' y='14' width='7' height='7' rx='1.5'/>",
        ["layers"] = "<path d='m12 3 9 5-9 5-9-5z'/><path d='m3 13 9 5 9-5'/>",
        ["file"] = "<path d='M6 3h9l4 4v14H6z'/><path d='M14 3v5h5M9 13h7M9 17h5'/>",
        ["clipboard"] = "<rect x='5' y='4' width='14' height='17' rx='2'/><path d='M9 4V3h6v1M9 12.5l2 2 4-4'/>",
        ["chart"] = "<path d='M4 20V4M4 20h16M8 16v-4M12 16V8M16 16v-6'/>",
        ["package"] = "<path d='m12 3 8 4.5v9L12 21l-8-4.5v-9z'/><path d='M4 7.5 12 12l8-4.5M12 12v9'/>",
        ["boxes"] = "<rect x='3' y='4' width='8' height='7' rx='1'/><rect x='13' y='4' width='8' height='7' rx='1'/><rect x='8' y='13' width='8' height='7' rx='1'/>",
        ["shelf"] = "<path d='M4 3v18M20 3v18M4 8h16M4 14h16M4 20h16'/><path d='M7 5.5h3V8H7zM12 11h4v3h-4zM7 17h4v3H7z'/>",
        ["refresh"] = "<path d='M20 12a8 8 0 1 1-2.3-5.6'/><path d='M20 4v4h-4'/>",
        ["users"] = "<circle cx='9' cy='8' r='3.5'/><path d='M2.5 20c.8-3.5 3.4-5.5 6.5-5.5s5.7 2 6.5 5.5M16 4.5a3.5 3.5 0 0 1 0 7M18 14.5c2 .6 3.2 2.5 3.5 5.5'/>",
        ["history"] = "<circle cx='12' cy='12' r='8.5'/><path d='M12 7v5l3 2'/>",
        ["phone"] = "<rect x='7' y='2.5' width='10' height='19' rx='2.2'/><path d='M11 18.5h2'/>",
        ["bell"] = "<path d='M6 16v-5a6 6 0 0 1 12 0v5l1.5 2h-15z'/><path d='M10 20.5a2 2 0 0 0 4 0'/>",
        ["search"] = "<circle cx='11' cy='11' r='7'/><path d='m20 20-3.5-3.5'/>",
        ["warehouse"] = "<path d='M3 21V9l9-5 9 5v12'/><path d='M7 21v-8h10v8M7 17h10'/>",
        ["chevron-down"] = "<path d='m6 9 6 6 6-6'/>",
        ["chevron-right"] = "<path d='m9 6 6 6-6 6'/>",
        ["logout"] = "<path d='M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4'/><path d='M10 16l-4-4 4-4M6 12h10'/>",
        ["plus"] = "<path d='M12 5v14M5 12h14'/>",
        ["download"] = "<path d='M12 4v11M7 10l5 5 5-5M5 20h14'/>",
        ["pencil"] = "<path d='M4 20h4L19 9l-4-4L4 16z'/><path d='m14 6 4 4'/>",
        ["trash"] = "<path d='M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13'/>",
        ["qr"] = "<rect x='4' y='4' width='6' height='6' rx='1'/><rect x='14' y='4' width='6' height='6' rx='1'/><rect x='4' y='14' width='6' height='6' rx='1'/><path d='M14 14h2v2h-2zM18 14h2M14 18h2M18 18h2v2'/>",
        ["printer"] = "<path d='M7 9V4h10v5'/><rect x='4' y='9' width='16' height='7' rx='1.5'/><path d='M7 14h10v6H7z'/>",
        ["lock"] = "<rect x='5' y='11' width='14' height='9' rx='2'/><path d='M8 11V8a4 4 0 0 1 8 0v3'/>",
        ["unlock"] = "<rect x='5' y='11' width='14' height='9' rx='2'/><path d='M8 11V8a4 4 0 0 1 7.5-2'/>",
        ["key"] = "<circle cx='8' cy='15' r='4'/><path d='m11 12 9-9M17 6l3 3M15 8l2 2'/>",
        ["arrow-left"] = "<path d='M19 12H5M11 6l-6 6 6 6'/>",
        ["alert"] = "<path d='M12 4 2.5 20h19z'/><path d='M12 10v4M12 17.5v.5'/>",
        ["info"] = "<circle cx='12' cy='12' r='8.5'/><path d='M12 11v5M12 8v.5'/>",
        ["check"] = "<path d='m5 12 5 5 9-10'/>",
        ["x"] = "<path d='M6 6l12 12M18 6 6 18'/>",
        ["menu"] = "<path d='M4 7h16M4 12h16M4 17h16'/>",
        ["eye"] = "<path d='M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z'/><circle cx='12' cy='12' r='3'/>",
        ["shield"] = "<path d='M12 3 5 6v6c0 4.5 3 7.5 7 9 4-1.5 7-4.5 7-9V6z'/><path d='m9 12 2 2 4-4'/>",
        ["wifi-off"] = "<path d='M3 3l18 18M8.5 16.5a5 5 0 0 1 7 0M5 13a10 10 0 0 1 5-2.6M19 13a10 10 0 0 0-3-2M12 20h.01'/>",
    };

    public static IHtmlContent Svg(string name, int size = 18, string? css = null)
    {
        var body = Paths.TryGetValue(name, out var p) ? p : Paths["info"];
        var cls = css is null ? "icon" : "icon " + css;
        return new HtmlString(
            $"<svg class='{cls}' width='{size}' height='{size}' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.8' " +
            $"stroke-linecap='round' stroke-linejoin='round' aria-hidden='true' focusable='false'>{body}</svg>");
    }
}
