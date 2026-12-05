using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Admin;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Security;

/// <summary>
/// Gửi email (mã xác nhận). Mode: "smtp" gửi thật (ví dụ Amazon SES SMTP, cổng 587 STARTTLS); "log" chỉ ghi mã ra log, dùng khi
/// phát triển; "disabled" là mặc định: không gửi được nên mọi thao tác cần mã bị chặn. Mật khẩu SMTP chỉ đặt qua biến môi trường.
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";
    public string Mode { get; set; } = "disabled";
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    /// <summary>Địa chỉ gửi, phải là danh tính đã xác minh trên SES. Ví dụ "SANOVA &lt;ten@gmail.com&gt;".</summary>
    public string? From { get; set; }
}

public sealed class StepUpOptions
{
    public const string Section = "StepUp";
    /// <summary>Địa chỉ nhận mã (chủ hệ thống). Đặt trong .env của máy chủ, không commit.</summary>
    public string? Recipient { get; set; }
    public int CodeMinutes { get; set; } = 10;
    public int MaxAttempts { get; set; } = 5;
    public int MaxRequestsPer15Minutes { get; set; } = 5;
}

public interface IEmailSender
{
    bool Configured { get; }
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> log) : IEmailSender
{
    public bool Configured
    {
        get
        {
            var o = options.Value;
            return o.Mode switch
            {
                "smtp" => !string.IsNullOrWhiteSpace(o.SmtpHost) && !string.IsNullOrWhiteSpace(o.From),
                "log" => true,
                _ => false,
            };
        }
    }

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var o = options.Value;
        if (o.Mode == "log")
        {
            log.LogWarning("EMAIL (chế độ log, không gửi thật) tới {To}: {Subject}{NewLine}{Body}", to, subject, Environment.NewLine, body);
            return;
        }
        using var client = new SmtpClient(o.SmtpHost, o.SmtpPort)
        {
            EnableSsl = true, // cổng 587: STARTTLS
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Credentials = new NetworkCredential(o.Username, o.Password),
            Timeout = 15_000,
        };
        using var message = new MailMessage(o.From!, to, subject, body)
        {
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8,
        };
        await client.SendMailAsync(message, ct);
    }
}

/// <summary>Các thao tác cần mã xác nhận email.</summary>
public static class StepUpActions
{
    public const string UserPassword = "USER_PASSWORD";
    public const string UserLock = "USER_LOCK";
    public const string ProductDelete = "PRODUCT_DELETE";
    public const string ShelfDelete = "SHELF_DELETE";
    public const string ReceiptDelete = "RECEIPT_DELETE";
    /// <summary>Xóa nhiều phiếu một lần: đối tượng là mã của đúng tập phiếu (ReceiptSets.IdOf), danh sách phiếu gửi kèm TargetIds.</summary>
    public const string ReceiptBulkDelete = "RECEIPT_BULK_DELETE";
    public const string WarehouseDelete = "WAREHOUSE_DELETE";
    public const string WarehousePurge = "WAREHOUSE_PURGE";

    public static string Describe(string action) => action switch
    {
        UserPassword => "Đặt mật khẩu tài khoản",
        UserLock => "Khóa / mở khóa tài khoản",
        ProductDelete => "Xóa sản phẩm",
        ShelfDelete => "Xóa kệ",
        ReceiptDelete => "Xóa phiếu",
        ReceiptBulkDelete => "Xóa nhiều phiếu",
        WarehouseDelete => "Xóa kho",
        WarehousePurge => "Dọn sạch dữ liệu kho",
        _ => action,
    };
}

/// <summary>TargetIds: chỉ dùng cho RECEIPT_BULK_DELETE (danh sách phiếu; TargetId phải là ReceiptSets.IdOf của danh sách).</summary>
public sealed record StepUpRequest(string Action, string TargetId, List<Guid>? TargetIds = null);
public sealed record StepUpChallengeDto(Guid ChallengeId, DateTimeOffset ExpiresAt, string SentTo, int CodeLength);

/// <summary>
/// Xác thực tăng cường cho thao tác nhạy cảm. Người dùng xin mã (POST /step-up) → máy chủ gửi 6 chữ số tới email chủ hệ thống →
/// gửi lại thao tác kèm header "X-Step-Up: {challengeId}:{mã}". Chỉ lưu HMAC của mã (khóa suy từ khóa ký của máy chủ),
/// mỗi mã gắn với đúng người dùng, thao tác và đối tượng; hết hạn sau CodeMinutes, sai quá MaxAttempts lần thì hủy.
/// </summary>
public sealed class StepUpService(SanovaDbContext db, IEmailSender email, IOptions<StepUpOptions> options, IOptions<AuthOptions> auth,
    TimeProvider clock, ILogger<StepUpService> log)
{
    public const string Header = "X-Step-Up";
    private const int CodeLength = 6;

    public async Task<StepUpChallengeDto> RequestAsync(UserContext user, StepUpRequest req, CancellationToken ct)
    {
        var o = options.Value;
        var label = await AuthorizeAsync(user, req, ct);
        if (string.IsNullOrWhiteSpace(o.Recipient) || !email.Configured)
            throw new ApiException(StatusCodes.Status503ServiceUnavailable, ErrorCodes.StepUpUnavailable,
                "Máy chủ chưa cấu hình gửi email nên chưa gửi được mã xác nhận (docs/runbook-email-ses.md).");

        var now = clock.GetUtcNow();
        var recent = await db.StepUpChallenges.CountAsync(c => c.UserId == user.UserId && c.CreatedAt > now.AddMinutes(-15), ct);
        if (recent >= o.MaxRequestsPer15Minutes)
            throw new ApiException(StatusCodes.Status429TooManyRequests, ErrorCodes.RateLimited, "Đã xin nhiều mã trong 15 phút qua. Thử lại sau ít phút.");
        var lastAt = await db.StepUpChallenges
            .Where(c => c.UserId == user.UserId && c.Action == req.Action && c.TargetId == req.TargetId)
            .MaxAsync(c => (DateTimeOffset?)c.CreatedAt, ct);
        if (lastAt is { } t && now - t < TimeSpan.FromSeconds(30))
            throw new ApiException(StatusCodes.Status429TooManyRequests, ErrorCodes.RateLimited, "Vừa gửi mã. Đợi 30 giây rồi gửi lại.");

        // Mã cũ chưa dùng của cùng thao tác hết hiệu lực khi xin mã mới.
        await db.StepUpChallenges
            .Where(c => c.UserId == user.UserId && c.Action == req.Action && c.TargetId == req.TargetId && c.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsumedAt, now), ct);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var challenge = new StepUpChallenge
        {
            Id = Guid.NewGuid(), UserId = user.UserId, Action = req.Action, TargetId = req.TargetId,
            CreatedAt = now, ExpiresAt = now.AddMinutes(o.CodeMinutes),
        };
        challenge.CodeHash = Hash(challenge.Id, code);
        db.StepUpChallenges.Add(challenge);
        Audit(user, "STEP_UP_SENT", req, label, "OK");
        await db.SaveChangesAsync(ct);

        var body = $"""
            Mã xác nhận SANOVA: {code}

            Thao tác: {StepUpActions.Describe(req.Action)} · {label}
            Người yêu cầu: {user.DisplayName} ({user.Username})
            Hiệu lực {o.CodeMinutes} phút, dùng một lần.

            Nếu bạn không yêu cầu thao tác này, đừng chia sẻ mã và hãy xem Nhật ký hệ thống trên web quản trị.
            """;
        try
        {
            await email.SendAsync(o.Recipient!, $"SANOVA: mã xác nhận {code}", body, ct);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or FormatException)
        {
            log.LogError(ex, "Không gửi được email mã xác nhận");
            await db.StepUpChallenges.Where(c => c.Id == challenge.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsumedAt, now), CancellationToken.None);
            throw new ApiException(StatusCodes.Status502BadGateway, ErrorCodes.StepUpUnavailable,
                "Không gửi được email mã xác nhận. Thử lại sau hoặc kiểm tra cấu hình email của máy chủ.");
        }
        return new StepUpChallengeDto(challenge.Id, challenge.ExpiresAt, Mask(o.Recipient!), CodeLength);
    }

    /// <summary>
    /// Kiểm tra mã trước khi thực hiện thao tác. Đúng thì đánh dấu đã dùng ngay (một lần); sai thì tăng số lần thử.
    /// Gọi sau khi đã kiểm tra điều kiện của thao tác (không đốt mã vì lỗi nghiệp vụ biết trước) và ngoài giao dịch của thao tác.
    /// </summary>
    public async Task VerifyAsync(UserContext user, string action, Guid targetId, string? proof, CancellationToken ct)
    {
        if (!TryParse(proof, out var challengeId, out var code))
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.StepUpRequired,
                "Thao tác này cần mã xác nhận 6 số gửi qua email.");
        var target = targetId.ToString();
        var c = await db.StepUpChallenges.AsNoTracking().FirstOrDefaultAsync(x => x.Id == challengeId, ct);
        var now = clock.GetUtcNow();
        if (c is null || c.UserId != user.UserId || c.Action != action || c.TargetId != target)
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.StepUpInvalid, "Mã xác nhận không dùng cho thao tác này. Xin mã mới.");
        var max = options.Value.MaxAttempts;
        if (c.ConsumedAt is not null || c.ExpiresAt <= now || c.Attempts >= max)
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.StepUpExpired, "Mã xác nhận đã hết hiệu lực. Xin mã mới.");
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(c.CodeHash), Encoding.ASCII.GetBytes(Hash(c.Id, code))))
        {
            await db.StepUpChallenges.Where(x => x.Id == c.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Attempts, x => x.Attempts + 1), ct);
            var left = max - c.Attempts - 1;
            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                At = now, ActorId = user.UserId, ActorName = user.DisplayName, Action = "STEP_UP_FAILED", EntityType = "STEP_UP",
                EntityId = target, Result = "FAILED", DetailJson = Json.Serialize(new { action, attemptsLeft = Math.Max(left, 0) }),
            });
            await db.SaveChangesAsync(ct);
            throw new ApiException(StatusCodes.Status403Forbidden, left > 0 ? ErrorCodes.StepUpInvalid : ErrorCodes.StepUpExpired,
                left > 0 ? $"Mã xác nhận không đúng. Còn {left} lần thử." : "Nhập sai quá số lần cho phép. Xin mã mới.",
                new { attemptsLeft = Math.Max(left, 0) });
        }
        var consumed = await db.StepUpChallenges.Where(x => x.Id == c.Id && x.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), ct);
        if (consumed == 0)
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.StepUpExpired, "Mã xác nhận đã được dùng. Xin mã mới.");
    }

    /// <summary>Quyền xin mã giống quyền làm thao tác; trả về tên đối tượng để ghi vào email và nhật ký.</summary>
    private async Task<string> AuthorizeAsync(UserContext user, StepUpRequest req, CancellationToken ct)
    {
        if (!Guid.TryParse(req.TargetId, out var id)) throw ApiException.Validation("Đối tượng không hợp lệ.");
        switch (req.Action)
        {
            case StepUpActions.UserPassword or StepUpActions.UserLock:
                RequireAdmin(user);
                return await db.Users.Where(u => u.Id == id).Select(u => "Tài khoản " + u.Username).FirstOrDefaultAsync(ct)
                       ?? throw ApiException.NotFound("Không tìm thấy tài khoản.");
            case StepUpActions.ProductDelete:
                RequireAdmin(user);
                return await db.Products.Where(p => p.Id == id).Select(p => "Sản phẩm " + p.CanonicalCode).FirstOrDefaultAsync(ct)
                       ?? throw ApiException.NotFound("Không tìm thấy sản phẩm.");
            case StepUpActions.WarehouseDelete or StepUpActions.WarehousePurge:
                RequireAdmin(user);
                return await db.Warehouses.Where(w => w.Id == id).Select(w => "Kho " + w.Code).FirstOrDefaultAsync(ct)
                       ?? throw ApiException.NotFound("Không tìm thấy kho.");
            case StepUpActions.ShelfDelete:
                var shelf = await db.Shelves.AsNoTracking().Where(s => s.Id == id).Select(s => new { s.Code, s.WarehouseId }).FirstOrDefaultAsync(ct)
                            ?? throw ApiException.NotFound("Không tìm thấy kệ.");
                if (!user.CanManage(shelf.WarehouseId)) throw ApiException.Forbidden();
                return "Kệ " + shelf.Code;
            case StepUpActions.ReceiptDelete:
                var receipt = await db.Receipts.AsNoTracking().Where(r => r.Id == id)
                                  .Select(r => new { Number = r.ServerDisplayNumber ?? r.LocalDisplayNumber, r.WarehouseId }).FirstOrDefaultAsync(ct)
                              ?? throw ApiException.NotFound("Không tìm thấy phiếu.");
                if (!user.CanManage(receipt.WarehouseId)) throw ApiException.Forbidden();
                return "Phiếu " + receipt.Number;
            case StepUpActions.ReceiptBulkDelete:
                return await ReceiptSetLabelAsync(user, id, req.TargetIds, ct);
            default:
                throw ApiException.Validation("Thao tác không cần hoặc không hỗ trợ mã xác nhận.");
        }
    }

    /// <summary>Tập phiếu của lần xóa nhiều phiếu: đúng mã tập, phiếu còn trên máy chủ, người xin mã quản lý được mọi kho của chúng.</summary>
    private async Task<string> ReceiptSetLabelAsync(UserContext user, Guid setId, List<Guid>? targetIds, CancellationToken ct)
    {
        var set = (targetIds ?? []).Distinct().ToList();
        if (set.Count == 0 || set.Count > ReceiptSets.MaxCount)
            throw ApiException.Validation($"Chọn từ 1 đến {ReceiptSets.MaxCount} phiếu để xóa.");
        if (ReceiptSets.IdOf(set) != setId)
            throw ApiException.Validation("Danh sách phiếu không khớp với hộp thoại xóa. Mở lại hộp thoại rồi xin mã mới.");
        var found = await db.Receipts.AsNoTracking().Where(r => set.Contains(r.Id))
            .Select(r => new { Number = r.ServerDisplayNumber ?? r.LocalDisplayNumber, r.WarehouseId }).ToListAsync(ct);
        if (found.Count < set.Count)
            throw ApiException.NotFound("Có phiếu đã chọn không còn trên máy chủ (có thể vừa bị xóa). Tải lại danh sách rồi chọn lại.");
        if (found.Exists(r => !user.CanManage(r.WarehouseId))) throw ApiException.Forbidden();
        var shown = found.Select(r => r.Number).Order(StringComparer.Ordinal).Take(5).ToList();
        var more = set.Count - shown.Count;
        return $"{set.Count} phiếu: {string.Join(", ", shown)}" + (more > 0 ? $" và {more} phiếu khác" : "");
    }

    private static void RequireAdmin(UserContext user)
    {
        if (!user.IsAdmin) throw ApiException.Forbidden("Chỉ quản trị hệ thống thực hiện được thao tác này.");
    }

    private void Audit(UserContext user, string action, StepUpRequest req, string label, string result) =>
        db.AdminAuditLogs.Add(new AdminAuditLog
        {
            At = clock.GetUtcNow(), ActorId = user.UserId, ActorName = user.DisplayName, Action = action, EntityType = "STEP_UP",
            EntityId = req.TargetId, EntityLabel = label, Result = result, DetailJson = Json.Serialize(new { action = req.Action }),
        });

    private string Hash(Guid challengeId, string code)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes("sanova-step-up:" + auth.Value.SigningKey));
        return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{challengeId:N}:{code}")));
    }

    private static bool TryParse(string? proof, out Guid id, out string code)
    {
        id = Guid.Empty;
        code = "";
        var parts = (proof ?? "").Trim().Split(':');
        if (parts.Length != 2 || !Guid.TryParse(parts[0], out id)) return false;
        code = parts[1].Trim();
        return code.Length == CodeLength && code.All(char.IsAsciiDigit);
    }

    /// <summary>"hoang@gmail.com" → "ho***ng@gmail.com".</summary>
    public static string Mask(string address)
    {
        var at = address.LastIndexOf('@');
        if (at <= 0) return "***";
        var local = address[..at];
        var shown = local.Length <= 4 ? local[..1] + "***" : local[..2] + "***" + local[^2..];
        return shown + address[at..];
    }
}

public static class StepUpEndpoints
{
    public static void MapStepUpEndpoints(this RouteGroupBuilder api) =>
        api.MapPost("/step-up", async (StepUpRequest req, CurrentUser cu, StepUpService s, CancellationToken ct) =>
                Results.Ok(await s.RequestAsync(await cu.GetAsync(ct), req, ct)))
            .WithTags("Security")
            .WithSummary("Gửi mã xác nhận 6 số tới email chủ hệ thống cho một thao tác nhạy cảm; thao tác gửi kèm header X-Step-Up.");

    /// <summary>Header X-Step-Up của request hiện tại.</summary>
    public static string? StepUpProof(this HttpContext http) => http.Request.Headers[StepUpService.Header].FirstOrDefault();
}
