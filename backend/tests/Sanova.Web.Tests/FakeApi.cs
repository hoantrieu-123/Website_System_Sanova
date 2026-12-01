using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Sanova.Web.Tests;

/// <summary>
/// API giả cho test web: trả JSON cố định theo đường dẫn, kiểm tra Bearer token, xoay vòng refresh token
/// giống API thật (token cũ hết hiệu lực sau khi dùng). Ghi lại mọi lệnh gọi để kiểm chứng.
/// </summary>
public sealed class FakeApi : HttpMessageHandler
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static readonly Guid Sanova = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid Fbb = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid ProductId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid CreatorId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid ReceiptId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid RejectedReceiptId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    /// <summary>Thông báo "đã ghi nhận" (chưa đọc) và mốc "Lưu trên điện thoại" cùng phiếu (chỉ có trong dòng thời gian).</summary>
    public static readonly Guid EventSynced = Guid.Parse("77777777-7777-7777-7777-777777777777");
    public static readonly Guid EventSaved = Guid.Parse("88888888-8888-8888-8888-888888888888");
    /// <summary>Thông báo "cần xử lý" đã đọc.</summary>
    public static readonly Guid EventRejected = Guid.Parse("99999999-9999-9999-9999-999999999999");

    public ConcurrentQueue<string> Calls { get; } = new();
    /// <summary>Nội dung JSON của lệnh POST gần nhất theo đường dẫn (trừ đăng nhập/làm mới token).</summary>
    public ConcurrentDictionary<string, string> Bodies { get; } = new();
    public string ValidAccess { get; set; } = "at-1";
    public string ValidRefresh { get; set; } = "rt-1";
    public int RefreshCount;
    public bool RefreshFails { get; set; }
    /// <summary>Khi true: lệnh gọi kế tiếp có token bị từ chối 401 (giả lập access token hết hạn).</summary>
    public bool ExpireAccessOnce { get; set; }
    public int CreatedProducts;

    protected override void Dispose(bool disposing)
    {
        // HttpClientFactory có thể hủy chuỗi handler khi hết hạn; API giả dùng chung cho cả test nên giữ lại.
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath.Replace("/api/v1/", "");
        var method = request.Method.Method;
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Calls.Enqueue($"{method} {path}{request.RequestUri.Query}");

        if (method == "POST" && path == "auth/login") return Login(body);
        if (method == "POST" && path == "auth/refresh") return Refresh(body);

        var token = request.Headers.Authorization?.Parameter;
        if (ExpireAccessOnce && token == ValidAccess)
        {
            ExpireAccessOnce = false;
            ValidAccess = "at-expired-" + Guid.NewGuid();
        }
        if (token != ValidAccess) return Problem(401, "UNAUTHORIZED", "Chưa đăng nhập.");
        if (method == "POST") Bodies[path] = body;

        return (method, path) switch
        {
            ("POST", "auth/logout") => new HttpResponseMessage(HttpStatusCode.NoContent),
            ("GET", "products") => Ok(new[] { new { id = ProductId, canonicalCode = "LAVENDER", name = "Lavender", boxPrefix = "LA", shortCode = "L", defaultPackSize = 48, active = true, sortOrder = 1 } }),
            ("GET", "admin/products") => Ok(new[] { new { id = ProductId, canonicalCode = "LAVENDER", name = "Lavender", boxPrefix = "LA", shortCode = "L", defaultPackSize = 48, active = true, sortOrder = 1, version = 3, updatedAt = (DateTimeOffset?)null, boxesInStock = 5, pcsInStock = 240 } }),
            ("POST", "admin/products") => CreateProduct(body),
            _ when path.EndsWith("/insights/overview") => Ok(Overview()),
            _ when path.EndsWith("/insights/stock") => Ok(new { warehouseId = Sanova, groupBy = "product", asOf = DateTimeOffset.UtcNow, cursor = 12, totals = Totals(), rows = new[] { new { key = "p1", productId = ProductId, productCode = "LAVENDER", productName = "Lavender", defaultPackSize = 48, boxes = 5, pcs = 240, looseBoxes = 0, places = new[] { "T001" }, products = Array.Empty<string>() } } }),
            _ when path.EndsWith("/insights/shelves") => Ok(Array.Empty<object>()),
            _ when path.EndsWith("/receipts") => Ok(new { items = Array.Empty<object>(), nextCursor = (string?)null }),
            _ when path.EndsWith("/insights/devices") => Ok(new[] { new { userId = CreatorId, username = "nv.kho01", displayName = "Nguyễn Văn A", employeeCode = "NV01", role = "EMPLOYEE", locked = false, lastOperationAt = (DateTimeOffset?)null, lastOperationResult = (string?)null, processingCount = 0, rejectedOpenCount = 1, sessions = Array.Empty<object>() } }),
            _ when path.EndsWith("/notifications") => Ok(Notifications()),
            ("POST", "notifications/read") => new HttpResponseMessage(HttpStatusCode.NoContent),
            _ when method == "POST" && path.EndsWith("/notifications/read-all") => Ok(new { marked = 2 }),
            _ when path == $"receipts/{ReceiptId}/events" => Ok(new[]
            {
                Event(EventSaved, ReceiptId, "SAVED_ON_DEVICE", 1, "INBOUND", "NK-0012", "SAVED_ON_DEVICE", "Đã lưu trên máy", 120, DateTimeOffset.UtcNow.AddMinutes(-5), null, 42),
                Event(EventSynced, ReceiptId, "SYNCED", 2, "INBOUND", "NK-0012", "SYNCED", "Đã đồng bộ · 120 PCS", 120, DateTimeOffset.UtcNow.AddMinutes(-5), null, 42),
            }),
            _ => Problem(404, "NOT_FOUND", "Không tìm thấy."),
        };
    }

    private HttpResponseMessage Login(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var user = doc.RootElement.GetProperty("username").GetString();
        var pw = doc.RootElement.GetProperty("password").GetString();
        if (pw != "dung-mat-khau") return Problem(401, "INVALID_CREDENTIALS", "Sai tên đăng nhập hoặc mật khẩu.");
        return user switch
        {
            "admin" => Ok(Session(isAdmin: true, [("SANOVA", Sanova, "TEAM_LEADER"), ("FBB", Fbb, "TEAM_LEADER")])),
            "tl.kho01" => Ok(Session(isAdmin: false, [("SANOVA", Sanova, "TEAM_LEADER")])),
            "nv.kho01" => Ok(Session(isAdmin: false, [("SANOVA", Sanova, "EMPLOYEE")])),
            _ => Problem(401, "INVALID_CREDENTIALS", "Sai tên đăng nhập hoặc mật khẩu."),
        };
    }

    private HttpResponseMessage Refresh(string body)
    {
        Interlocked.Increment(ref RefreshCount);
        using var doc = JsonDocument.Parse(body);
        var refresh = doc.RootElement.GetProperty("refreshToken").GetString();
        if (RefreshFails || refresh != ValidRefresh) return Problem(401, "SESSION_EXPIRED", "Phiên đã hết hạn.");
        var n = RefreshCount + 1;
        ValidAccess = $"at-{n}";
        ValidRefresh = $"rt-{n}";
        return Ok(Session(isAdmin: false, [("SANOVA", Sanova, "TEAM_LEADER")]));
    }

    private HttpResponseMessage CreateProduct(string body)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.GetProperty("boxPrefix").GetString() == "LA")
            return Problem(409, "CODE_EXISTS", "Tiền tố box đã dùng cho sản phẩm khác.", new { field = "boxPrefix" });
        Interlocked.Increment(ref CreatedProducts);
        return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
    }

    private object Session(bool isAdmin, (string Code, Guid Id, string Role)[] whs) => new
    {
        accessToken = ValidAccess,
        accessTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
        refreshToken = ValidRefresh,
        refreshTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(14),
        sessionId = Guid.NewGuid(),
        user = new { id = Guid.NewGuid(), username = isAdmin ? "admin" : "tl.kho01", employeeCode = "AD01", displayName = isAdmin ? "Quản trị hệ thống" : "Trưởng kho", isAdmin },
        warehouses = whs.Select(w => new { id = w.Id, code = w.Code, name = "Kho " + w.Code, role = w.Role, businessTimeZone = "Asia/Manila", ledgerStartDate = "2026-11-01" }),
        serverTime = DateTimeOffset.UtcNow,
    };

    private static object Totals() => new { pcs = 780, boxes = 17, productsInStock = 7, activeProducts = 8, capacitySlots = 3168, occupiedSlots = 17, locationsWithStock = 9, shelvesWithStock = 6, activeShelves = 33 };

    private static object Overview() => new
    {
        warehouseId = Sanova, warehouseCode = "SANOVA", timeZone = "Asia/Manila", businessDate = "2026-11-25", asOf = DateTimeOffset.UtcNow, cursor = 12,
        totals = Totals(), rejectedOpen = 2, processing = 0,
        daily = Enumerable.Range(0, 7).Select(i => new { date = $"2026-11-{19 + i:00}", complete = true, inboundPcs = i == 1 ? 684 : 0, issuedPcs = i == 3 ? 48 : 0, returnPcs = 0, transferPcs = 0, receipts = i == 1 ? 1 : 0 }),
        shelves = new[] { new { shelfId = Guid.NewGuid(), code = "T001", occupiedSlots = 9, capacitySlots = 96 } },
    };

    /// <summary>Trang thông báo (outcomesOnly): một phiếu nhập đã ghi nhận chưa đọc, một phiếu xuất bị từ chối đã đọc.</summary>
    private static object Notifications() => new
    {
        items = new[]
        {
            Event(EventSynced, ReceiptId, "SYNCED", 2, "INBOUND", "NK-0012", "SYNCED", "Đã đồng bộ · 120 PCS", 120, DateTimeOffset.UtcNow.AddMinutes(-5), null, 42),
            Event(EventRejected, RejectedReceiptId, "REJECTED", 2, "ISSUE", "PX-0007", "BOX_NOT_AT_LOCATION", "Cần xử lý · Box LA001 không ở vị trí T001-L1.",
                48, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddHours(-20), 40),
        },
        nextCursor = (string?)null,
        watermark = 42L,
        unreadCount = 1,
    };

    private static object Event(Guid id, Guid receiptId, string eventType, int statusVersion, string receiptType, string receiptNumber, string summaryCode,
        string summary, int totalPcs, DateTimeOffset serverAt, DateTimeOffset? readAt, long changeSeq) => new
    {
        id, receiptId, operationId = Guid.NewGuid(), eventType, statusVersion, receiptType, receiptNumber, creatorId = CreatorId, creatorName = "Nguyễn Văn A",
        summaryCode, summary, totalPcs, serverAt, clientReportedAt = (DateTimeOffset?)null, readAt, changeSeq,
    };

    private static HttpResponseMessage Ok(object value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value, Json), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Problem(int status, string code, string message, object? details = null) =>
        new((HttpStatusCode)status)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { code, message, status, correlationId = "test-corr", details }, Json), Encoding.UTF8, "application/problem+json"),
        };
}
