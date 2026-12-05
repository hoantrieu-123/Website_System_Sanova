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
    /// <summary>Tài khoản nhân viên (khóa/mở khóa) và mã phiên xác nhận email; mã đúng là 123456.</summary>
    public static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    public static readonly Guid ChallengeId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public const string GoodCode = "123456";
    /// <summary>Box LA001 (do phiếu NK-0012 tạo) và mã tập phiếu của hộp thoại xóa nhiều phiếu.</summary>
    public static readonly Guid BoxId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    public static readonly Guid BulkSetId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    public ConcurrentQueue<string> Calls { get; } = new();
    /// <summary>Nội dung JSON của lệnh POST gần nhất theo đường dẫn (trừ đăng nhập/làm mới token).</summary>
    public ConcurrentDictionary<string, string> Bodies { get; } = new();
    /// <summary>"đường-dẫn giá-trị-X-Step-Up" của các lệnh gọi có mã xác nhận.</summary>
    public ConcurrentQueue<string> StepUps { get; } = new();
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
        var stepUp = request.Headers.TryGetValues("X-Step-Up", out var su) ? su.First() : null;
        if (stepUp is not null) StepUps.Enqueue($"{path} {stepUp}");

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
            _ when path.EndsWith("/insights/devices") => Ok(new[] { new { userId = CreatorId, username = "nv.kho01", displayName = "Nguyễn Văn A", employeeCode = "NV01", role = "EMPLOYEE", locked = false, lastOperationAt = (DateTimeOffset?)null, lastOperationResult = (string?)null, processingCount = 0, rejectedOpenCount = 1, sessions = Array.Empty<object>(),
                devices = new[] { new { deviceIdHint = "…a1b2c3", deviceName = "Galaxy A10", receiptCount = 6, lastReceiptAt = DateTimeOffset.UtcNow.AddMinutes(-30), lastSeenAt = DateTimeOffset.UtcNow.AddMinutes(-1), open = true, firstReceiptAt = DateTimeOffset.UtcNow.AddDays(-3), online = true } },
                unattributedReceipts = 0 },
                // Người thứ hai dùng chung máy Galaxy A10 (mã máy khác do cài lại app) và có thêm một máy khác.
                new { userId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), username = "nv.kho02", displayName = "Trần Thị B", employeeCode = "NV02", role = "EMPLOYEE", locked = false, lastOperationAt = (DateTimeOffset?)null, lastOperationResult = (string?)null, processingCount = 0, rejectedOpenCount = 0, sessions = Array.Empty<object>(),
                devices = new[]
                {
                    new { deviceIdHint = "…d4e5f6", deviceName = "Galaxy A10", receiptCount = 2, lastReceiptAt = DateTimeOffset.UtcNow.AddHours(-2), lastSeenAt = DateTimeOffset.UtcNow.AddHours(-1), open = true, firstReceiptAt = DateTimeOffset.UtcNow.AddDays(-10), online = false },
                    new { deviceIdHint = "…778899", deviceName = "Redmi 13", receiptCount = 1, lastReceiptAt = DateTimeOffset.UtcNow.AddDays(-1), lastSeenAt = DateTimeOffset.UtcNow.AddDays(-1), open = false, firstReceiptAt = DateTimeOffset.UtcNow.AddDays(-1), online = false },
                },
                unattributedReceipts = 0 } }),
            _ when path.EndsWith("/notifications") => Ok(Notifications()),
            ("POST", "step-up") => Ok(new { challengeId = ChallengeId, expiresAt = DateTimeOffset.UtcNow.AddMinutes(10), sentTo = "ow***er@sanova.test", codeLength = 6 }),
            ("GET", "admin/users") => Ok(new[] { User() }),
            _ when method == "POST" && path == $"admin/users/{UserId}/lock" => stepUp switch
            {
                null => Problem(403, "STEP_UP_REQUIRED", "Thao tác này cần mã xác nhận 6 số gửi qua email."),
                var v when v == $"{ChallengeId}:{GoodCode}" => Ok(User()),
                _ => Problem(403, "STEP_UP_INVALID", "Mã xác nhận không đúng. Còn 4 lần thử."),
            },
            _ when path.EndsWith("/insights/intake") => Ok(new { items = Array.Empty<object>(), nextCursor = (string?)null, summary = new { committed = 6, rejected = 0, processing = 0, rejectedOpen = 0 } }),
            ("GET", var p) when p == $"receipts/{ReceiptId}" => Ok(Receipt()),
            ("GET", var p) when p == $"receipts/{ReceiptId}/deletion" => Ok(new
            {
                receiptId = ReceiptId, number = "NK-0012", type = "INBOUND", status = "SYNCED", mode = "UNDO", allowed = true, blockers = Array.Empty<string>(),
                boxes = new[] { new { boxCode = "LA001", effect = "DELETE", detail = "Xóa box (phiếu này tạo), trả chỗ ở T001-L1" } },
            }),
            _ when path.EndsWith("/boxes") => Ok(new { items = new[] { Box() }, nextCursor = (string?)null }),
            ("POST", "receipts/bulk-deletion/preview") => Ok(BulkDeletion(body, committed: false)),
            ("POST", "receipts/bulk-deletion") => stepUp switch
            {
                null => Problem(403, "STEP_UP_REQUIRED", "Thao tác này cần mã xác nhận 6 số gửi qua email."),
                var v when v == $"{ChallengeId}:{GoodCode}" => Ok(BulkDeletion(body, committed: true)),
                _ => Problem(403, "STEP_UP_INVALID", "Mã xác nhận không đúng. Còn 4 lần thử."),
            },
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

    private static object User() => new
    {
        id = UserId, username = "nv.kho01", displayName = "Nguyễn Văn A", employeeCode = "NV01", isAdmin = false, active = true, locked = false,
        lockoutUntil = (DateTimeOffset?)null, version = 3, createdAt = DateTimeOffset.UtcNow.AddDays(-30), lastSeenAt = (DateTimeOffset?)null, openSessions = 1,
        roles = new[] { new { warehouseId = Sanova, warehouseCode = "SANOVA", role = "EMPLOYEE" } },
    };

    private static object Receipt() => new
    {
        id = ReceiptId, operationId = Guid.NewGuid(), localDisplayNumber = "NK-L-1", serverDisplayNumber = "NK-0012", warehouseId = Sanova, type = "INBOUND",
        status = "SYNCED", creatorName = "Nguyễn Văn A", creatorCode = "NV01", businessDate = "2026-11-25", clientCreatedAt = DateTimeOffset.UtcNow.AddHours(-1),
        serverReceivedAt = DateTimeOffset.UtcNow.AddMinutes(-50), committedAt = DateTimeOffset.UtcNow.AddMinutes(-50), departmentName = (string?)null,
        reason = "Nhận hàng", note = (string?)null, totalPcs = 48, lineCount = 1, replacesOperationId = (Guid?)null, errors = Array.Empty<object>(),
        lines = Array.Empty<object>(),
    };

    private static object Box() => new
    {
        id = BoxId, boxCode = "LA001", productId = ProductId, productCode = "LAVENDER", receivedDate = "2026-11-25", externalBatchCode = (string?)null,
        expiryDate = (string?)null, shelvedDate = "2026-11-25", packSize = 48, state = "ON_SHELF", locationId = (Guid?)null, onShelfPcs = 48, version = 1,
        lastOperationId = (Guid?)null, updatedAt = DateTimeOffset.UtcNow,
    };

    private sealed record FakeBoxEffect(string BoxCode, string Effect, string Detail);
    private sealed record FakeBulkItem(Guid ReceiptId, string Number, string Type, string Status, string Outcome, string[] Blockers, FakeBoxEffect[] Boxes);

    /// <summary>
    /// Xem trước / kết quả xóa nhiều phiếu: NK-0012 (đã ghi nhận) được hoàn tác, xóa box LA001; PX-0007 (bị từ chối) bị xóa; phiếu khác bị giữ lại.
    /// Chọn box LA001 = chọn phiếu NK-0012 (phiếu đã ghi nhận trên box).
    /// </summary>
    private static object BulkDeletion(string body, bool committed)
    {
        using var doc = JsonDocument.Parse(body);
        var ids = Guids(doc.RootElement, "receiptIds");
        if (Guids(doc.RootElement, "boxIds").Contains(BoxId)) ids.Add(ReceiptId);
        var items = ids.Distinct().Select(id => id switch
        {
            _ when id == ReceiptId => new FakeBulkItem(id, "NK-0012", "INBOUND", "SYNCED", "UNDO", [],
                [new FakeBoxEffect("LA001", "DELETE", "Xóa box (phiếu này tạo), trả chỗ ở T001-L1")]),
            _ when id == RejectedReceiptId => new FakeBulkItem(id, "PX-0007", "ISSUE", "REJECTED", "DELETE", [], []),
            _ => new FakeBulkItem(id, "PC-0003", "TRANSFER", "SYNCED", "KEEP", ["Box LA002 còn phiếu PX-0009 ghi nhận sau phiếu này."], []),
        }).ToList();
        var done = items.Where(i => i.Outcome != "KEEP").ToList();
        return new
        {
            setId = BulkSetId, committed, receiptIds = items.Select(i => i.ReceiptId).ToList(), deleted = done.Count, kept = items.Count - done.Count,
            boxesDeleted = done.Sum(i => i.Boxes.Count(b => b.Effect == "DELETE")), boxesRestored = 0,
            items = done.Concat(items.Where(i => i.Outcome == "KEEP")).ToList(),
        };
    }

    private static List<Guid> Guids(JsonElement root, string name) =>
        root.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? [.. a.EnumerateArray().Select(e => e.GetGuid())] : [];

    private static HttpResponseMessage Ok(object value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value, Json), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Problem(int status, string code, string message, object? details = null) =>
        new((HttpStatusCode)status)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { code, message, status, correlationId = "test-corr", details }, Json), Encoding.UTF8, "application/problem+json"),
        };
}
