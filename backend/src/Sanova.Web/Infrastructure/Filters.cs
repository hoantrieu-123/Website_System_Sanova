using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Caching.Memory;
using Sanova.Web.Api;
using Sanova.Web.Auth;
using Sanova.Web.Models;

namespace Sanova.Web.Infrastructure;

/// <summary>Đánh dấu action không cần dữ liệu khung trang (chuông thông báo), ví dụ tải CSV hoặc trang in nhãn.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class SkipLayoutDataAttribute : Attribute;

/// <summary>
/// Lỗi từ API khi tải trang: mất phiên → đăng xuất và về trang đăng nhập (giữ đường dẫn để quay lại);
/// thiếu quyền, không tìm thấy, mất kết nối → trang báo lỗi trong khung quản trị.
/// </summary>
public sealed class ApiExceptionFilter(WebSession session, IModelMetadataProvider metadata, ILogger<ApiExceptionFilter> log) : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is SessionLostException lost)
        {
            await session.SignOutAsync();
            var req = context.HttpContext.Request;
            var back = HttpMethods.IsGet(req.Method) ? req.Path + req.QueryString : "/";
            context.Result = new RedirectResult($"/login?reason={lost.Reason}&returnUrl={Uri.EscapeDataString(back.ToString())}");
            context.ExceptionHandled = true;
            return;
        }
        if (context.Exception is not ApiException e) return;

        if (e.IsNetwork || e.Status >= 500) log.LogWarning("API lỗi {Status} {Code} (correlation {CorrelationId})", e.Status, e.Code, e.CorrelationId);
        var status = e.IsNetwork ? 503 : e.Status is >= 400 and < 500 ? e.Status : 502;
        context.Result = new ViewResult
        {
            ViewName = "~/Views/Shared/Problem.cshtml",
            ViewData = new ViewDataDictionary<ProblemViewModel>(metadata, context.ModelState) { Model = ProblemViewModel.From(e) },
            StatusCode = status,
        };
        context.ExceptionHandled = true;
    }
}

/// <summary>
/// Dữ liệu khung trang cho mọi trang GET: số phiếu cần xử lý (mục Tiếp nhận thiết bị, giữ 60 giây) và chuông thông báo
/// (số chưa đọc + vài thông báo mới nhất, giữ 30 giây). Giữ theo người dùng và kho; đánh dấu đã đọc thì xóa bộ nhớ đệm chuông.
/// Lỗi tải chỉ làm mất số trên chuông, không chặn trang.
/// </summary>
public sealed class LayoutDataFilter(WebContext web, SanovaApiClient api, IMemoryCache cache) : IAsyncActionFilter
{
    public const int BellItems = 6;

    public static string BellKey(Guid userId, Guid warehouseId) => $"sanova.bell:{userId}:{warehouseId}";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var skip = context.ActionDescriptor.EndpointMetadata.OfType<SkipLayoutDataAttribute>().Any();
        var isGet = HttpMethods.IsGet(context.HttpContext.Request.Method);
        var ct = context.HttpContext.RequestAborted;
        // GET: tải trước để cả trang báo lỗi (do ApiExceptionFilter dựng) cũng có chuông.
        if (!skip && isGet) await LoadAsync(ct);
        var executed = await next();
        // POST dựng lại trang (biểu mẫu lỗi): tải sau khi action chạy; POST chuyển trang thì không cần.
        if (!skip && !isGet && executed.Result is ViewResult) await LoadAsync(ct);
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        if (!web.IsSignedIn || web.Warehouse is not { } w) return;
        web.Attention = await CachedAsync($"sanova.attention:{web.UserId}:{w.Id}", TimeSpan.FromSeconds(60),
            async () => (int?)(await api.OverviewAsync(w.Id, 1, ct)).RejectedOpen);
        web.Bell = await CachedAsync(BellKey(web.UserId, w.Id), TimeSpan.FromSeconds(30), async () =>
        {
            var page = await api.NotificationsAsync(w.Id, new NotificationFilter(false, null, null, null), null, BellItems, ct);
            return new BellData(page.UnreadCount, page.Watermark, page.Items);
        });
    }

    private async Task<T?> CachedAsync<T>(string key, TimeSpan ttl, Func<Task<T?>> load)
    {
        if (cache.TryGetValue(key, out T? hit)) return hit;
        try
        {
            var value = await load();
            cache.Set(key, value, ttl);
            return value;
        }
        catch (ApiException e) when (e is not SessionLostException)
        {
            // Không chặn trang chỉ vì chuông/số đếm không tải được.
            return default;
        }
    }
}
