namespace Sanova.Web.Infrastructure;

/// <summary>Tạo đường dẫn giữ nguyên bộ lọc hiện tại và thay vài tham số (tab, trang tiếp theo…).</summary>
public static class Links
{
    public static string With(HttpRequest request, params (string Key, string? Value)[] changes) =>
        With(request.Path.Value ?? "/", request.Query.ToDictionary(k => k.Key, v => (string?)v.Value.ToString()), changes);

    public static string With(string path, IDictionary<string, string?> current, params (string Key, string? Value)[] changes)
    {
        var values = new Dictionary<string, string?>(current, StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in changes) values[k] = v;
        var qs = string.Join('&', values
            .Where(kv => !string.IsNullOrEmpty(kv.Value))
            .Select(kv => Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value!)));
        return qs.Length == 0 ? path : path + "?" + qs;
    }

    /// <summary>Thêm/thay tham số query vào một đường dẫn đã có (có thể đã có "?").</summary>
    public static string Append(string url, params (string Key, string? Value)[] changes)
    {
        var q = url.IndexOf('?');
        var path = q < 0 ? url : url[..q];
        var current = q < 0
            ? new Dictionary<string, string?>()
            : Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url[q..]).ToDictionary(k => k.Key, v => (string?)v.Value.ToString());
        return With(path, current, changes);
    }

    /// <summary>Đường dẫn nội bộ an toàn để quay lại sau đăng nhập/đổi kho (chặn chuyển hướng ra ngoài).</summary>
    public static string SafeLocal(string? url, string fallback = "/")
    {
        if (string.IsNullOrEmpty(url) || url[0] != '/' || url.StartsWith("//", StringComparison.Ordinal) || url.StartsWith("/\\", StringComparison.Ordinal))
            return fallback;
        return url.StartsWith("/login", StringComparison.OrdinalIgnoreCase) ? fallback : url;
    }
}
