using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Inventory;
using Sanova.Api.DataImport;
using Sanova.Api.Notifications;
using Sanova.Api.Receipts;
using Sanova.Api.Reconciliation;
using Sanova.Api.Reports;
using Sanova.Api.Seed;
using Sanova.Core;

namespace Sanova.Api;

public static class ServiceSetup
{
    public static WebApplicationBuilder AddSanova(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Configuration;
        services.Configure<SanovaOptions>(config.GetSection(SanovaOptions.Section));
        services.Configure<AuthOptions>(config.GetSection(AuthOptions.Section));
        services.Configure<Security.EmailOptions>(config.GetSection(Security.EmailOptions.Section));
        services.Configure<Security.StepUpOptions>(config.GetSection(Security.StepUpOptions.Section));
        services.AddSingleton<Security.IEmailSender, Security.SmtpEmailSender>();
        services.AddScoped<Security.StepUpService>();
        services.AddScoped<Admin.DeletionService>();

        var auth = config.GetSection(AuthOptions.Section).Get<AuthOptions>() ?? new AuthOptions();
        if (string.IsNullOrWhiteSpace(auth.SigningKey) || Encoding.UTF8.GetByteCount(auth.SigningKey) < 32)
        {
            // Chỉ môi trường phát triển/kiểm thử mới tự sinh khóa tạm (mất phiên khi khởi động lại). Production phải cấu hình.
            if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
                throw new InvalidOperationException("Auth:SigningKey must be configured with at least 32 bytes (env Auth__SigningKey).");
            auth.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            var generated = auth.SigningKey;
            services.PostConfigure<AuthOptions>(o => o.SigningKey = generated);
        }

        var connectionString = config.GetConnectionString("Sanova")
                               ?? throw new InvalidOperationException("ConnectionStrings:Sanova is not configured (env ConnectionStrings__Sanova).");
        services.AddDbContext<SanovaDbContext>(o => o
            .UseNpgsql(connectionString, n => n.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention());

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<TokenService>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<AuthService>();
        services.AddScoped<ReceiptCommitService>();
        services.AddScoped<ReceiptQueries>();
        services.AddScoped<ChangeFeedService>();
        services.AddScoped<ShelfService>();
        services.AddScoped<LookupService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ReconciliationService>();
        services.AddScoped<Admin.AdminService>();
        services.AddScoped<Admin.InsightService>();
        services.AddScoped<CatalogSeeder>();
        services.AddScoped<DemoSeeder>();
        services.AddScoped<AdminCommands>();
        services.AddScoped<ExcelProfiler>();
        services.AddScoped<CsvImporter>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = auth.Issuer,
                ValidateAudience = true,
                ValidAudience = auth.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = TokenService.KeyFrom(auth),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            };
            o.Events = new JwtBearerEvents
            {
                // Quyền thu hồi ở máy chủ có hiệu lực ngay: mỗi request kiểm tra phiên và tài khoản.
                OnTokenValidated = async ctx =>
                {
                    var sid = ctx.Principal?.FindFirst("sid")?.Value;
                    var sub = ctx.Principal?.FindFirst("sub")?.Value;
                    if (!Guid.TryParse(sid, out var sessionId) || !Guid.TryParse(sub, out var userId))
                    {
                        ctx.Fail("INVALID_TOKEN");
                        return;
                    }
                    var db = ctx.HttpContext.RequestServices.GetRequiredService<SanovaDbContext>();
                    var lastSeen = await db.UserSessions.AsNoTracking()
                        .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedAt == null)
                        .Select(s => (DateTimeOffset?)s.LastSeenAt).FirstOrDefaultAsync();
                    var ok = lastSeen is not null && await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.Active && !u.Locked);
                    if (!ok)
                    {
                        ctx.Fail("SESSION_REVOKED");
                        return;
                    }
                    // Trạng thái trực tuyến (Presence): lần cuối máy chủ thấy phiên, ghi tối đa mỗi 30 giây một lần.
                    var now = ctx.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
                    if (now - lastSeen!.Value >= Presence.TouchEvery)
                        await db.UserSessions.Where(s => s.Id == sessionId && s.LastSeenAt < now)
                            .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, now));
                },
                OnChallenge = async ctx =>
                {
                    ctx.HandleResponse();
                    var expired = ctx.AuthenticateFailure is SecurityTokenExpiredException;
                    await ErrorHandlingMiddleware.WriteProblem(ctx.HttpContext, StatusCodes.Status401Unauthorized,
                        expired ? ErrorCodes.SessionExpired : ErrorCodes.Unauthenticated,
                        expired ? "Phiên truy cập đã hết hạn." : "Cần đăng nhập.", null);
                },
            };
        });
        services.AddAuthorization();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(1, auth.LoginPermitPerMinute), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = (ctx, _) => new ValueTask(ErrorHandlingMiddleware.WriteProblem(ctx.HttpContext, StatusCodes.Status429TooManyRequests,
                ErrorCodes.RateLimited, "Quá nhiều yêu cầu. Thử lại sau ít phút.", null));
        });
        services.AddResponseCompression(o => o.EnableForHttps = true);
        services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
        {
            doc.Info.Title = "SANOVA Warehouse API";
            doc.Info.Version = "v1";
            doc.Info.Description = "API kho SANOVA: tồn trên kệ, phiếu nhập/xuất/điều chuyển/hoàn, đồng bộ idempotent. Xem docs/api.md.";
            return Task.CompletedTask;
        }));
        if (!builder.Environment.IsDevelopment()) builder.Logging.AddJsonConsole(o => o.IncludeScopes = true);
        return builder;
    }

    public static WebApplication UseSanova(this WebApplication app)
    {
        app.UseMiddleware<CorrelationMiddleware>();
        app.UseMiddleware<ErrorHandlingMiddleware>();
        app.UseResponseCompression();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();
        app.MapSanovaEndpoints();
        return app;
    }
}
