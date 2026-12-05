using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Sanova.Web.Api;

namespace Sanova.Web.Tests;

/// <summary>Chạy website thật (WebApplicationFactory) với API giả: đăng nhập, phân quyền, làm mới token, CSV, header bảo mật.</summary>
public partial class WebFlowTests
{
    private sealed class App(FakeApi api) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.ConfigureTestServices(s => s.AddHttpClient<SanovaApiClient>().ConfigurePrimaryHttpMessageHandler(() => api));
    }

    private static (App App, HttpClient Client, FakeApi Api) Start()
    {
        var api = new FakeApi();
        var app = new App(api);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        return (app, client, api);
    }

    [GeneratedRegex("name=\"__af\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRx();

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var m = AntiforgeryRx().Match(html);
        Assert.True(m.Success, "Trang phải có token chống giả mạo (antiforgery).");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string user, string password = "dung-mat-khau")
    {
        var token = await TokenAsync(client, "/login");
        return await client.PostAsync("/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Username"] = user, ["Password"] = password, ["ReturnUrl"] = "/", ["__af"] = token,
        }));
    }

    [Fact]
    public async Task Anonymous_user_is_sent_to_login_page()
    {
        var (app, client, _) = Start();
        using var _app = app;
        var res = await client.GetAsync("/stock");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.StartsWith("http://localhost/login?returnUrl=%2Fstock", res.Headers.Location!.ToString());
        var login = await client.GetAsync("/login");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginHtml = await login.Content.ReadAsStringAsync();
        Assert.Contains("<h1 class=\"t-hero\">SANOVA</h1>", loginHtml);
        Assert.Contains("Tên đăng nhập", loginHtml);
        Assert.Contains("default-src 'self'", login.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", login.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task Team_leader_signs_in_and_sees_overview_without_admin_menu()
    {
        var (app, client, api) = Start();
        using var _app = app;
        var res = await LoginAsync(client, "tl.kho01");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal("/", res.Headers.Location!.ToString());

        var html = await client.GetStringAsync("/");
        Assert.Contains("Tổng quan kho", html);
        Assert.Contains("780", html);
        Assert.DoesNotContain("href=\"/products\"", html);
        Assert.DoesNotContain("href=\"/users\"", html);
        Assert.Contains(api.Calls, c => c.StartsWith("GET warehouses/" + FakeApi.Sanova + "/insights/overview?days=7"));

        var denied = await client.GetAsync("/products");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.StartsWith("http://localhost/denied", denied.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Employee_cannot_use_web_and_its_api_session_is_revoked()
    {
        var (app, client, api) = Start();
        using var _app = app;
        var res = await LoginAsync(client, "nv.kho01");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("chưa được cấp quyền dùng web quản trị", await res.Content.ReadAsStringAsync());
        Assert.Contains("POST auth/logout", api.Calls);
        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_shows_server_message()
    {
        var (app, client, _) = Start();
        using var _app = app;
        var res = await LoginAsync(client, "tl.kho01", "sai");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("Sai tên đăng nhập hoặc mật khẩu.", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Expired_access_token_is_refreshed_once_and_page_still_loads()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        api.ExpireAccessOnce = true;

        var res = await client.GetAsync("/stock");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("Tồn kho", await res.Content.ReadAsStringAsync());
        Assert.Equal(1, api.RefreshCount);

        // Cookie đã chứa token mới: trang kế tiếp không cần làm mới nữa.
        var again = await client.GetAsync("/stock");
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(1, api.RefreshCount);
    }

    [Fact]
    public async Task Failed_refresh_signs_out_and_returns_to_login()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        api.ExpireAccessOnce = true;
        api.RefreshFails = true;

        var res = await client.GetAsync("/stock?q=PE");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal("/login?reason=expired&returnUrl=%2Fstock%3Fq%3DPE", res.Headers.Location!.ToString());
        var after = await client.GetAsync("/stock");
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
    }

    [Fact]
    public async Task Admin_form_errors_from_api_are_shown_on_the_field()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "admin");
        var token = await TokenAsync(client, "/products/new");
        var res = await client.PostAsync("/products/new", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["CanonicalCode"] = "rose", ["Name"] = "Rose", ["BoxPrefix"] = "la", ["ShortCode"] = "R", ["DefaultPackSize"] = "48", ["SortOrder"] = "", ["__af"] = token,
        }));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("Tiền tố box đã dùng cho sản phẩm khác.", html);
        Assert.Contains("aria-label=\"Thông báo, 1 chưa đọc\"", html); // trang dựng lại sau POST vẫn có chuông
        Assert.Equal(0, api.CreatedProducts);
    }

    [Fact]
    public async Task Post_without_antiforgery_token_is_rejected()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "admin");
        var res = await client.PostAsync("/products/new", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["CanonicalCode"] = "ROSE", ["Name"] = "Rose", ["BoxPrefix"] = "RO", ["ShortCode"] = "R", ["DefaultPackSize"] = "48",
        }));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(0, api.CreatedProducts);
    }

    [Fact]
    public async Task Stock_export_is_csv_with_bom()
    {
        var (app, client, _) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var res = await client.GetAsync("/stock/export");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/csv", res.Content.Headers.ContentType!.MediaType);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Contains("LAVENDER", System.Text.Encoding.UTF8.GetString(bytes));
    }

    private static FormUrlEncodedContent Form(string token, params (string Key, string Value)[] fields)
    {
        var values = fields.ToDictionary(f => f.Key, f => f.Value);
        values["__af"] = token;
        return new FormUrlEncodedContent(values);
    }

    private static int BellLoads(FakeApi api) =>
        api.Calls.Count(c => c == $"GET warehouses/{FakeApi.Sanova}/notifications?outcomesOnly=true&limit=6");

    [Fact]
    public async Task Bell_panel_shows_unread_count_latest_notifications_and_receipts_needing_action()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var html = await client.GetStringAsync("/stock");

        Assert.Contains("aria-label=\"Thông báo, 1 chưa đọc\"", html);
        Assert.Contains("<span class=\"dot\" aria-hidden=\"true\">1</span>", html);
        Assert.Contains("Nhập kho NK-0012", html);
        Assert.Contains("Đã ghi nhận · 120 PCS", html);
        Assert.Contains("Cần xử lý · Box LA001 không ở vị trí T001-L1.", html);
        // Chưa đọc: nút gửi biểu mẫu (đánh dấu đã đọc rồi mở phiếu). Đã đọc: liên kết thường tới phiếu.
        Assert.Contains($"formaction=\"/notifications/{FakeApi.EventSynced}/open?receipt={FakeApi.ReceiptId}\"", html);
        Assert.Contains($"href=\"/receipts/{FakeApi.RejectedReceiptId}\"", html);
        Assert.Contains("2 phiếu cần xử lý", html);
        Assert.Contains("name=\"upTo\" value=\"42\"", html);
        Assert.Equal(1, BellLoads(api));

        await client.GetStringAsync("/stock");
        Assert.Equal(1, BellLoads(api)); // giữ trong bộ nhớ đệm giữa các trang
    }

    [Fact]
    public async Task Notifications_page_filters_and_opening_marks_the_whole_receipt_read()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var res = await client.GetAsync("/notifications?view=unread&result=SYNCED");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("<h1 class=\"t-tile\">Thông báo</h1>", html);
        Assert.Contains("Chưa đọc (1)", html);
        Assert.Contains("Đánh dấu đã đọc", html);
        Assert.Contains("Người lập Nguyễn Văn A", html);
        Assert.Contains(api.Calls, c => c == $"GET warehouses/{FakeApi.Sanova}/notifications?outcomesOnly=true&unreadOnly=true&eventType=SYNCED&limit=50");

        var token = WebUtility.HtmlDecode(AntiforgeryRx().Match(html).Groups[1].Value);
        var loadsBefore = BellLoads(api);
        var open = await client.PostAsync($"/notifications/{FakeApi.EventSynced}/open?receipt={FakeApi.ReceiptId}", Form(token));
        Assert.Equal(HttpStatusCode.Redirect, open.StatusCode);
        Assert.Equal($"/receipts/{FakeApi.ReceiptId}", open.Headers.Location!.ToString());
        var read = api.Bodies["notifications/read"];
        Assert.Contains(FakeApi.EventSynced.ToString(), read);
        Assert.Contains(FakeApi.EventSaved.ToString(), read); // mốc "Lưu trên điện thoại" của cùng phiếu, để app Android cũng thấy đã đọc
        Assert.DoesNotContain(FakeApi.EventRejected.ToString(), read);

        await client.GetStringAsync("/stock");
        Assert.Equal(loadsBefore + 1, BellLoads(api)); // đánh dấu đã đọc thì chuông tải lại, không dùng số cũ
    }

    [Fact]
    public async Task Read_all_stops_at_the_watermark_and_only_returns_to_local_pages()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var token = await TokenAsync(client, "/notifications");

        var res = await client.PostAsync("/notifications/read-all", Form(token, ("upTo", "42"), ("returnUrl", "https://evil.example/")));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal("/notifications", res.Headers.Location!.ToString());
        Assert.Contains("\"upToSeq\":42", api.Bodies[$"warehouses/{FakeApi.Sanova}/notifications/read-all"]);

        var back = await client.PostAsync("/notifications/read-all", Form(token, ("upTo", "42"), ("returnUrl", "/stock?groupBy=shelf")));
        Assert.Equal("/stock?groupBy=shelf", back.Headers.Location!.ToString());

        var mark = await client.PostAsync($"/notifications/{FakeApi.EventSynced}/read?receipt={FakeApi.ReceiptId}", Form(token, ("returnUrl", "//evil.example")));
        Assert.Equal("/notifications", mark.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Locking_a_user_needs_the_emailed_code_which_never_appears_in_urls()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "admin");
        var modal = await client.GetStringAsync($"/users/{FakeApi.UserId}/lock");
        Assert.Contains("Gửi mã xác nhận", modal);
        Assert.DoesNotContain("name=\"code\"", modal);
        var token = WebUtility.HtmlDecode(AntiforgeryRx().Match(modal).Groups[1].Value);

        var send = await client.PostAsync($"/users/{FakeApi.UserId}/lock/code", Form(token));
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);
        var back = send.Headers.Location!.ToString();
        Assert.Contains($"challenge={FakeApi.ChallengeId}", back);
        Assert.DoesNotContain(FakeApi.GoodCode, back);

        var withCode = await client.GetStringAsync(back);
        Assert.Contains("name=\"code\"", withCode);
        Assert.Contains("ow***er@sanova.test", withCode);

        (string, string)[] Fields(string code) =>
            [("locked", "true"), ("version", "3"), ("challenge", FakeApi.ChallengeId.ToString()), ("to", "ow***er@sanova.test"), ("code", code)];
        var wrong = await client.PostAsync($"/users/{FakeApi.UserId}/lock", Form(token, Fields("000000")));
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        var wrongHtml = await wrong.Content.ReadAsStringAsync();
        Assert.Contains("Mã xác nhận không đúng. Còn 4 lần thử.", wrongHtml);
        Assert.Contains("name=\"code\"", wrongHtml); // vẫn ở bước nhập mã

        var ok = await client.PostAsync($"/users/{FakeApi.UserId}/lock", Form(token, Fields(FakeApi.GoodCode)));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal("/users", ok.Headers.Location!.ToString());
        Assert.Contains($"admin/users/{FakeApi.UserId}/lock {FakeApi.ChallengeId}:{FakeApi.GoodCode}", api.StepUps);
    }

    [Fact]
    public async Task Intake_shows_one_card_per_device_with_receipt_count()
    {
        var (app, client, _) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var html = await client.GetStringAsync("/intake");
        Assert.Contains("Thiết bị theo các lần gửi đã ghi nhận", html);
        // Cùng tên máy → một thẻ: cộng số phiếu, liệt kê mọi người dùng máy đó.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "<b class=\"t-body-em\">Galaxy A10</b>"));
        Assert.Contains("Nguyễn Văn A · Trần Thị B", html);
        Assert.Contains("8 phiếu", html);
        Assert.Contains("<b class=\"t-body-em\">Redmi 13</b>", html);
        Assert.Contains("Lần gửi gần nhất:", html);
        // Bấm thẻ: danh sách phiếu máy đó đã gửi.
        Assert.Contains("href=\"/receipts?device=Galaxy%20A10&amp;from=", html);
        // Trạng thái: Galaxy A10 có một phiên vừa liên lạc → trực tuyến (xếp trước); Redmi 13 ngoại tuyến, kèm lần hoạt động cuối.
        Assert.Contains("<a class=\"device-card online\" href=\"/receipts?device=Galaxy%20A10", html);
        Assert.Contains("<a class=\"device-card\" href=\"/receipts?device=Redmi%2013", html);
        Assert.True(html.IndexOf("Galaxy A10</b>", StringComparison.Ordinal) < html.IndexOf("Redmi 13</b>", StringComparison.Ordinal));
        Assert.Contains("<span class=\"badge ok presence\">Trực tuyến</span>", html);
        Assert.Contains("<span class=\"badge mute presence\">Ngoại tuyến</span>", html);
        Assert.Contains("Hoạt động lần cuối:", html);
        Assert.Contains("1/2 trực tuyến", html);
        Assert.Contains("data-live-src=\"/intake/devices\"", html);
    }

    [Fact]
    public async Task Intake_device_section_can_be_reloaded_on_its_own()
    {
        var (app, client, _) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var res = await client.GetAsync("/intake/devices");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = (await res.Content.ReadAsStringAsync()).TrimStart();
        // Chỉ khối thiết bị (không có khung trang) để site.js thay vào chỗ cũ.
        Assert.StartsWith("<section class=\"card\" id=\"devices\"", html);
        Assert.DoesNotContain("<html", html);
        Assert.Contains("1/2 trực tuyến", html);
    }

    [Fact]
    public async Task Receipts_can_be_filtered_by_the_device_that_sent_them()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var res = await client.GetAsync("/receipts?device=Galaxy%20A10&from=2026-11-01&to=2026-11-30");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("<option value=\"Galaxy A10\" selected=\"selected\">Galaxy A10</option>", html);
        Assert.Contains(api.Calls, c => c.StartsWith($"GET warehouses/{FakeApi.Sanova}/receipts?from=2026-11-01&to=2026-11-30") && c.Contains("device=Galaxy%20A10"));
    }

    [Fact]
    public async Task Receipt_delete_dialog_previews_the_undo_before_asking_for_a_code()
    {
        var (app, client, _) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var html = await client.GetStringAsync($"/receipts/{FakeApi.ReceiptId}?delete=1");
        Assert.Contains("Hoàn tác và xóa phiếu NK-0012?", html);
        Assert.Contains("<span class=\"badge err\">Xóa box</span>", html);
        Assert.Contains($"formaction=\"/receipts/{FakeApi.ReceiptId}/delete/code\"", html);
    }

    [Fact]
    public async Task Picked_receipts_are_deleted_together_with_one_emailed_code()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        const string list = "/receipts?from=2026-11-01&to=2026-11-30";
        // Các ô đánh dấu gửi lặp lại tham số ids (biểu mẫu GET id="bulk").
        var dialog = await client.GetStringAsync($"{list}&delete=bulk&ids={FakeApi.ReceiptId}&ids={FakeApi.RejectedReceiptId}");
        Assert.Contains("Xóa 2 phiếu đã chọn?", dialog);
        Assert.Contains("<span class=\"badge err\">Hoàn tác và xóa</span>", dialog);
        Assert.Contains("<span class=\"badge err\">Xóa phiếu</span>", dialog);
        Assert.Contains("Sẽ xóa 2 phiếu và xóa 1 box.", dialog);
        Assert.Contains("Xóa 1 box: <span class=\"mono\">LA001</span>", dialog);
        Assert.Contains($"name=\"set\" value=\"{FakeApi.BulkSetId}\"", dialog);
        Assert.Contains("name=\"back\" value=\"/receipts?from=2026-11-01&amp;to=2026-11-30\"", dialog);
        Assert.Contains("formaction=\"/receipts/bulk-delete/code\"", dialog);
        Assert.DoesNotContain("name=\"code\"", dialog);
        var preview = api.Bodies["receipts/bulk-deletion/preview"];
        Assert.Contains(FakeApi.ReceiptId.ToString(), preview);
        Assert.Contains(FakeApi.RejectedReceiptId.ToString(), preview);
        var token = WebUtility.HtmlDecode(AntiforgeryRx().Match(dialog).Groups[1].Value);
        var ids = $"{FakeApi.ReceiptId},{FakeApi.RejectedReceiptId}";

        var send = await client.PostAsync("/receipts/bulk-delete/code",
            Form(token, ("ids", ids), ("boxIds", ""), ("set", FakeApi.BulkSetId.ToString()), ("back", list)));
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);
        var back = send.Headers.Location!.ToString();
        Assert.StartsWith($"{list}&delete=bulk&ids=", back);
        Assert.Contains($"challenge={FakeApi.ChallengeId}", back);
        Assert.DoesNotContain(FakeApi.GoodCode, back);
        // Mã gắn với đúng tập phiếu đã xem trước.
        var stepUp = api.Bodies["step-up"];
        Assert.Contains("\"action\":\"RECEIPT_BULK_DELETE\"", stepUp);
        Assert.Contains($"\"targetId\":\"{FakeApi.BulkSetId}\"", stepUp);
        Assert.Contains(FakeApi.RejectedReceiptId.ToString(), stepUp);

        var withCode = await client.GetStringAsync(back);
        Assert.Contains("Mã xác nhận gửi tới ow***er@sanova.test", withCode);
        Assert.Contains("name=\"code\"", withCode);
        // Địa chỉ nhận mã đi trong "sentTo": bộ lọc Đến ngày ("to") giữ nguyên.
        Assert.Contains("name=\"to\" value=\"2026-11-30\"", withCode);

        (string, string)[] Fields(string code) =>
            [("ids", ids), ("boxIds", ""), ("set", FakeApi.BulkSetId.ToString()), ("back", list), ("challenge", FakeApi.ChallengeId.ToString()),
             ("to", "ow***er@sanova.test"), ("exp", DateTimeOffset.UtcNow.AddMinutes(10).ToString("O")), ("code", code)];
        var wrong = await client.PostAsync("/receipts/bulk-delete", Form(token, Fields("000000")));
        Assert.Equal(HttpStatusCode.Redirect, wrong.StatusCode);
        var retry = await client.GetStringAsync(wrong.Headers.Location!.ToString());
        Assert.Contains("Mã xác nhận không đúng. Còn 4 lần thử.", retry);
        Assert.Contains("name=\"code\"", retry); // vẫn ở bước nhập mã

        var ok = await client.PostAsync("/receipts/bulk-delete", Form(token, Fields(FakeApi.GoodCode)));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal(list, ok.Headers.Location!.ToString());
        Assert.Contains($"receipts/bulk-deletion {FakeApi.ChallengeId}:{FakeApi.GoodCode}", api.StepUps);
        Assert.Contains("Đã xóa 2 phiếu (xóa 1 box).", await client.GetStringAsync(list));
    }

    [Fact]
    public async Task Deleting_picked_boxes_lists_the_receipts_that_will_be_undone()
    {
        var (app, client, api) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var list = await client.GetStringAsync("/boxes");
        Assert.Contains("<form id=\"bulk\" method=\"get\" action=\"/boxes\" hidden>", list);
        Assert.Contains($"<input type=\"checkbox\" form=\"bulk\" name=\"boxIds\" value=\"{FakeApi.BoxId}\" aria-label=\"Chọn box LA001\">", list);
        Assert.Contains("Xóa box đã chọn", list);

        var dialog = await client.GetStringAsync($"/boxes?state=ON_SHELF&delete=bulk&boxIds={FakeApi.BoxId}");
        Assert.Contains("Xóa 1 box đã chọn?", dialog);
        Assert.Contains("Các box đã chọn có trên 1 phiếu.", dialog);
        Assert.Contains("kể cả box không được chọn", dialog);
        // Phiếu cần hoàn tác đi trong biểu mẫu; dòng box vẫn được đánh dấu phía sau hộp thoại.
        Assert.Contains($"name=\"ids\" value=\"{FakeApi.ReceiptId}\"", dialog);
        Assert.Contains($"value=\"{FakeApi.BoxId}\" checked=\"checked\"", dialog);
        Assert.Contains(FakeApi.BoxId.ToString(), api.Bodies["receipts/bulk-deletion/preview"]);
        var token = WebUtility.HtmlDecode(AntiforgeryRx().Match(dialog).Groups[1].Value);

        var send = await client.PostAsync("/receipts/bulk-delete/code", Form(token, ("ids", FakeApi.ReceiptId.ToString()),
            ("boxIds", FakeApi.BoxId.ToString()), ("set", FakeApi.BulkSetId.ToString()), ("back", "/boxes?state=ON_SHELF")));
        var back = send.Headers.Location!.ToString();
        // Đường dẫn chỉ mang mã box (phiếu được tính lại từ box).
        Assert.StartsWith($"/boxes?state=ON_SHELF&delete=bulk&boxIds={FakeApi.BoxId}", back);
        Assert.DoesNotContain("&ids=", back);
        Assert.Contains("Mã xác nhận gửi tới ow***er@sanova.test", await client.GetStringAsync(back));
    }

    [Fact]
    public async Task Bulk_delete_with_nothing_picked_explains_and_only_returns_to_local_lists()
    {
        var (app, client, _) = Start();
        using var _app = app;
        await LoginAsync(client, "tl.kho01");
        var dialog = await client.GetStringAsync("/receipts?delete=bulk");
        Assert.Contains("Chưa chọn dòng nào.", dialog);
        Assert.DoesNotContain("Gửi mã xác nhận", dialog);
        Assert.Contains(">Đóng</a>", dialog);

        var token = WebUtility.HtmlDecode(AntiforgeryRx().Match(dialog).Groups[1].Value);
        var ok = await client.PostAsync("/receipts/bulk-delete", Form(token, ("ids", FakeApi.RejectedReceiptId.ToString()), ("back", "//evil.example/x"),
            ("challenge", FakeApi.ChallengeId.ToString()), ("code", FakeApi.GoodCode)));
        Assert.Equal("/receipts", ok.Headers.Location!.ToString());
        var settings = await client.PostAsync("/receipts/bulk-delete", Form(token, ("ids", FakeApi.RejectedReceiptId.ToString()), ("back", "/users"),
            ("challenge", FakeApi.ChallengeId.ToString()), ("code", FakeApi.GoodCode)));
        Assert.Equal("/receipts", settings.Headers.Location!.ToString());
    }
}
