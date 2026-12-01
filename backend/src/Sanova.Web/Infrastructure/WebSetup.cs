using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Sanova.Web.Api;
using Sanova.Web.Auth;

namespace Sanova.Web.Infrastructure;

public sealed class SanovaApiOptions
{
    /// <summary>Địa chỉ gốc của API, ví dụ http://api:8080/ (trong mạng Docker) hoặc http://localhost:8080/ khi phát triển.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080/";
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// Cookie chỉ gửi qua HTTPS (Secure). Mặc định bật ở production — web chạy sau Caddy (TLS), Caddy báo X-Forwarded-Proto=https
/// và web đọc header này (ASPNETCORE_FORWARDEDHEADERS_ENABLED=true). Tắt bằng Web__SecureCookies=false khi chạy thử bằng HTTP.
/// </summary>
public sealed record CookieSettings(bool Secure);

public static class WebSetup
{
    public static IServiceCollection AddSanovaWeb(this IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        var secureCookies = config.GetValue<bool?>("Web:SecureCookies") ?? !env.IsDevelopment();
        services.AddSingleton(new CookieSettings(secureCookies));

        services.Configure<SanovaApiOptions>(config.GetSection("SanovaApi"));
        // Giữ nguyên chữ tiếng Việt trong HTML (mặc định Razor đổi mọi ký tự ngoài ASCII thành &#x…;). Ký tự đặc biệt HTML vẫn được mã hóa.
        services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
            o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenRefreshCoordinator>();
        services.AddScoped<WebSession>();
        services.AddScoped<WebContext>();
        services.AddHttpClient<SanovaApiClient>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<SanovaApiOptions>>().Value;
            http.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/api/v1/");
            http.Timeout = TimeSpan.FromSeconds(Math.Clamp(o.TimeoutSeconds, 5, 300));
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SanovaWeb/1.0");
        });

        var dp = services.AddDataProtection().SetApplicationName("sanova-web");
        var keysPath = config["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath)) dp.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        services.AddAuthentication(WebSession.Scheme).AddCookie(WebSession.Scheme, o =>
        {
            o.Cookie.Name = "sanova.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax;
            o.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            o.LoginPath = "/login";
            o.LogoutPath = "/logout";
            o.AccessDeniedPath = "/denied";
            o.ReturnUrlParameter = "returnUrl";
            o.ExpireTimeSpan = TimeSpan.FromHours(12);
            o.SlidingExpiration = true;
        });
        services.AddAuthorization(o =>
        {
            o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            o.AddPolicy(WebSession.AdminPolicy, p => p.RequireAuthenticatedUser().RequireClaim(WebClaims.IsAdmin, "true"));
        });
        services.AddAntiforgery(o =>
        {
            o.Cookie.Name = "sanova.af";
            o.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            o.FormFieldName = "__af";
        });
        services.Configure<CookieTempDataProviderOptions>(o =>
        {
            o.Cookie.Name = "sanova.msg";
            o.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        });
        services.AddControllersWithViews(o =>
        {
            o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            o.Filters.Add<ApiExceptionFilter>();
            o.Filters.Add<LayoutDataFilter>();
        });
        return services;
    }

    public static WebApplication UseSanovaWeb(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/error");
        app.UseStatusCodePagesWithReExecute("/status/{0}");
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                // Tệp có ?v=… (asp-append-version) đổi tên mỗi lần nội dung đổi → cache lâu; còn lại cache ngắn.
                ctx.Context.Response.Headers[HeaderNames.CacheControl] = ctx.Context.Request.Query.ContainsKey("v")
                    ? "public, max-age=31536000, immutable"
                    : "public, max-age=3600";
            },
        });
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/healthz", () => Results.Text("ok")).AllowAnonymous();
        app.MapControllers();
        return app;
    }
}

/// <summary>Header bảo mật cho mọi trang: CSP chặt (chỉ script/style của chính web), không nhúng khung, không cache trang có dữ liệu.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data:; connect-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

    public Task Invoke(HttpContext ctx)
    {
        ctx.Response.OnStarting(() =>
        {
            var h = ctx.Response.Headers;
            h["Content-Security-Policy"] = Csp;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "same-origin";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            if (!h.ContainsKey(HeaderNames.CacheControl)) h[HeaderNames.CacheControl] = "no-store";
            return Task.CompletedTask;
        });
        return next(ctx);
    }
}
