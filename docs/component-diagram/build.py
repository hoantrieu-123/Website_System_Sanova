"""Sơ đồ thành phần SANOVA WMS (UML component).

Chạy:  python docs/component-diagram/build.py
Ra (cùng thư mục):
  sanova-android-overview.svg  tổng thể app Android: thành phần chính và liên kết
  sanova-components.svg        chi tiết toàn hệ thống: app, máy chủ, dịch vụ ngoài
Ảnh PNG dựng từ SVG bằng trình duyệt, xem README.md. Sửa nội dung: đổi chữ/tọa độ trong hàm tương ứng rồi chạy lại.
"""
from html import escape
from pathlib import Path

FONT = "'Segoe UI', 'Helvetica Neue', Arial, sans-serif"
INK, INK2, INK3 = "#1d1d1f", "#424245", "#6e6e73"
STYLE = {  # nền, viền
    "client": ("#f5f5f7", "#86868b"),
    "part": ("#ffffff", "#c7c7cc"),
    "core": ("#eaf3ff", "#0071e3"),
    "module": ("#ffffff", "#9cc3f5"),
    "ops": ("#ecf7ef", "#1a7f37"),
    "ext": ("#fdf3e2", "#c98a2b"),
}
out: list[str] = []


def t(x, y, s, size=12.0, weight=400, fill=INK2, anchor="start", italic=False, halo=False):
    extra = ' stroke="#ffffff" stroke-width="4" stroke-linejoin="round" paint-order="stroke"' if halo else ""
    style = ' font-style="italic"' if italic else ""
    out.append(f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{weight}" fill="{fill}" text-anchor="{anchor}"{style}{extra}>{escape(s)}</text>')


def rect(x, y, w, h, fill, stroke, rx=10, sw=1.3, dash=None):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    out.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"{d}/>')


def icon(x, y, stroke):
    """Biểu tượng UML component: hình chữ nhật có hai mấu bên trái."""
    rect(x, y, 15, 19, "#ffffff", stroke, rx=1.5, sw=1.2)
    rect(x - 5, y + 4, 10, 4, "#ffffff", stroke, rx=1, sw=1.2)
    rect(x - 5, y + 11, 10, 4, "#ffffff", stroke, rx=1, sw=1.2)


def component(x, y, w, h, title, lines=(), kind="core", stereo="«component»"):
    fill, stroke = STYLE[kind]
    rect(x, y, w, h, fill, stroke)
    icon(x + w - 26, y + 10, stroke)
    t(x + 14, y + 20, stereo, 11, fill=INK3, italic=True)
    t(x + 14, y + 39, title, 15, 700, INK)
    for i, s in enumerate(lines):
        t(x + 14, y + 58 + i * 17, s, 12, fill=INK2)


def part(x, y, w, h, title, sub, kind="part"):
    fill, stroke = STYLE[kind]
    rect(x, y, w, h, fill, stroke, rx=7, sw=1.1)
    t(x + 10, y + 18, title, 12.5, 600, INK)
    t(x + 10, y + 34, sub, 11, fill=INK3)


def node(x, y, w, h, stereo, name, detail=""):
    """UML node/device: khối hộp 3D."""
    d = 10
    out.append(f'<path d="M{x},{y} L{x + d},{y - d} L{x + w + d},{y - d} L{x + w + d},{y + h - d} L{x + w},{y + h} Z" '
               f'fill="#ececf0" stroke="#6e6e73" stroke-width="1.2"/>')
    out.append(f'<path d="M{x + w},{y} L{x + w + d},{y - d}" stroke="#6e6e73" stroke-width="1.2"/>')
    rect(x, y, w, h, "#fbfbfd", "#6e6e73", rx=0, sw=1.2)
    t(x + 14, y + 22, stereo, 11, fill=INK3, italic=True)
    t(x + 14 + len(stereo) * 6.2 + 6, y + 22, name, 14, 700, INK)
    if detail:
        t(x + 14, y + 40, detail, 12, fill=INK3)


def cylinder(x, y, w, h, title, lines):
    fill, stroke = STYLE["core"]
    ry = 14
    out.append(f'<path d="M{x},{y + ry} A{w / 2},{ry} 0 0 1 {x + w},{y + ry} L{x + w},{y + h - ry} '
               f'A{w / 2},{ry} 0 0 1 {x},{y + h - ry} Z" fill="{fill}" stroke="{stroke}" stroke-width="1.3"/>')
    out.append(f'<path d="M{x},{y + ry} A{w / 2},{ry} 0 0 0 {x + w},{y + ry}" fill="none" stroke="{stroke}" stroke-width="1.3"/>')
    t(x + w / 2, y + ry + 34, title, 15, 700, INK, "middle")
    for i, s in enumerate(lines):
        t(x + w / 2, y + ry + 54 + i * 17, s, 12, fill=INK2, anchor="middle")


def arrow(points, dashed=False):
    color = INK3 if dashed else INK
    pts = " ".join(f"{px},{py}" for px, py in points)
    d = ' stroke-dasharray="6 5"' if dashed else ""
    marker = "arrow-ops" if dashed else "arrow"
    out.append(f'<polyline points="{pts}" fill="none" stroke="{color}" stroke-width="1.6"{d} marker-end="url(#{marker})"/>')


def actor(cx, top, lines):
    s = f'stroke="{INK2}" stroke-width="1.6" fill="none"'
    out.append(f'<circle cx="{cx}" cy="{top + 10}" r="10" {s}/>')
    out.append(f'<path d="M{cx},{top + 20} V{top + 48} M{cx - 16},{top + 30} H{cx + 16} '
               f'M{cx},{top + 48} L{cx - 13},{top + 68} M{cx},{top + 48} L{cx + 13},{top + 68}" {s}/>')
    for i, s2 in enumerate(lines):
        t(cx, top + 88 + i * 16, s2, 12, 600, INK, "middle")


def save(name, w, h):
    defs = (
        f'<marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="9" markerHeight="9" orient="auto-start-reverse">'
        f'<path d="M0,0 L10,5 L0,10 z" fill="{INK}"/></marker>'
        f'<marker id="arrow-ops" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="9" markerHeight="9" orient="auto-start-reverse">'
        f'<path d="M0,0 L10,5 L0,10 z" fill="{INK3}"/></marker>')
    svg = "\n".join([
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" font-family="{FONT}">',
        f'<defs>{defs}</defs>',
        f'<rect width="{w}" height="{h}" fill="#ffffff"/>',
        *out,
        '</svg>',
    ]) + "\n"
    target = Path(__file__).with_name(name)
    target.write_text(svg, encoding="utf-8")
    out.clear()
    print(f"Đã ghi {target}")


# ------------------------------------------------------------------ Sơ đồ chi tiết (toàn hệ thống)
def detailed():
    t(30, 46, "SANOVA WMS — Sơ đồ thành phần", 26, 700, INK)
    t(30, 72, "Các thành phần chính của hệ thống và cách chúng liên kết với nhau · cập nhật 12/2026", 14, fill=INK3)

    # Người dùng và thiết bị
    actor(55, 140, ["Quản trị /", "Team Leader"])
    node(110, 118, 260, 122, "«device»", "Máy tính")
    component(130, 150, 220, 75, "Trình duyệt web", ["Chrome, Edge…"], kind="client")

    actor(55, 420, ["Nhân viên kho /", "Team Leader"])
    node(110, 290, 260, 550, "«device»", "Điện thoại Android")
    component(125, 322, 230, 500, "App SANOVA Kho", ["Kotlin · Android"], kind="client")
    app_parts = [
        ("Giao diện + ViewModel", "Jetpack Compose, MVVM"),
        ("Repository", "phiếu, danh mục, đồng bộ"),
        ("Room DB", "dữ liệu offline + hàng đợi gửi"),
        ("SyncWorker", "gửi phiếu nền (WorkManager)"),
        ("Quét QR", "CameraX + ML Kit"),
        ("SessionManager", "JWT, PIN offline, heartbeat"),
        ("Retrofit / OkHttp", "gọi REST API"),
        ("AppUpdater", "tải bản mới, kiểm SHA-256"),
    ]
    for i, (a, b) in enumerate(app_parts):
        part(140, 392 + i * 52, 200, 44, a, b)

    # Máy chủ
    node(420, 110, 910, 800, "«node»", "Máy chủ AWS EC2", "Ubuntu 24.04 · Docker Compose · mỗi thành phần là một container")
    component(450, 420, 180, 160, "Caddy", ["Reverse proxy", "HTTPS (Let's Encrypt)", "sanova-wms.duckdns.org"])
    component(720, 160, 390, 420, "API nghiệp vụ", ["Sanova.Api · ASP.NET Core · .NET 10", "REST /api/v1 · JWT"])
    modules = [
        ("Xác thực & phiên", "JWT, refresh, trực tuyến"),
        ("Phiếu kho", "commit nguyên khối"),
        ("Change feed", "đồng bộ dữ liệu về máy"),
        ("Danh mục", "kho, kệ, vị trí, sản phẩm"),
        ("Báo cáo & đối soát", "tồn, nhập–xuất"),
        ("Thông báo", "diễn biến phiếu"),
        ("Quản trị", "tài khoản, xóa, mã xác nhận"),
        ("Nhập dữ liệu", "Excel/CSV, chạy thử"),
    ]
    for i, (a, b) in enumerate(modules):
        part(735 + (i % 2) * 185, 245 + (i // 2) * 58, 175, 48, a, b, kind="module")
    part(735, 485, 360, 48, "Sanova.Core (thư viện dùng chung)", "đọc QR, mã box, quy tắc nghiệp vụ", kind="module")
    cylinder(1160, 250, 140, 170, "PostgreSQL 17", ["31 bảng", "Docker volume"])
    component(1160, 470, 140, 110, "migrate / CLI", ["migrate, seed,", "import, create-user"])
    component(720, 630, 390, 110, "Web quản trị", ["Sanova.Web · ASP.NET Core MVC · Razor", "đăng nhập bằng cookie, gọi API thay người dùng"])
    component(720, 785, 185, 95, "Tự triển khai", ["systemd, mỗi phút: kéo", "image, sao lưu, chạy lại"], kind="ops")
    component(925, 785, 185, 95, "Sao lưu", ["cron hằng ngày:", "pg_dump → S3"], kind="ops")
    component(1130, 785, 170, 95, "Cập nhật DNS", ["cron: báo IP mới", "cho DuckDNS"], kind="ops")

    # Dịch vụ bên ngoài
    ext = "«dịch vụ ngoài»"
    component(1375, 140, 235, 100, "Amazon SES", ["gửi email qua SMTP"], kind="ext", stereo=ext)
    component(1375, 300, 235, 90, "Hộp thư quản trị", ["nhận mã xác nhận 6 số"], kind="ext", stereo=ext)
    component(110, 970, 260, 115, "GitHub · App_Sanova", ["Actions: build, ký APK", "Releases: APK + version.json"], kind="ext", stereo=ext)
    component(640, 970, 330, 115, "GitHub · Website_System_Sanova", ["push main → Actions: test, build", "GHCR: image API + Web"], kind="ext", stereo=ext)
    component(990, 970, 160, 115, "Amazon S3", ["bản sao lưu DB"], kind="ext", stereo=ext)
    component(1170, 970, 160, 115, "DuckDNS", ["DNS động cho", "sanova-wms.duckdns.org"], kind="ext", stereo=ext)

    # Liên kết khi hệ thống chạy (nét liền)
    out.append(f'<path d="M77,175 H130 M77,455 H125" stroke="{INK2}" stroke-width="1.3"/>')  # người dùng — thiết bị
    arrow([(350, 188), (540, 188), (540, 420)])
    t(448, 180, "HTTPS · trang web, cookie", 12, 600, INK, halo=True)
    arrow([(340, 730), (618, 730), (618, 580)])
    t(430, 722, "HTTPS · REST/JSON /api/v1 · JWT", 12, 600, INK, halo=True)
    t(430, 750, "phiếu, change feed, heartbeat", 11.5, fill=INK3, halo=True)
    arrow([(630, 470), (720, 470)])
    t(638, 462, "/api/*", 11.5, 600, INK, halo=True)
    arrow([(630, 540), (675, 540), (675, 685), (720, 685)])
    t(638, 532, "còn lại", 11.5, 600, INK, halo=True)
    arrow([(915, 630), (915, 580)])
    t(924, 610, "REST nội bộ (http://api:8080)", 11.5, fill=INK2, halo=True)
    arrow([(1110, 335), (1160, 335)])
    t(1114, 327, "SQL", 11.5, 600, INK, halo=True)
    arrow([(1230, 470), (1230, 420)])
    arrow([(1110, 190), (1375, 190)])
    t(1124, 182, "SMTP 587 · mã xác nhận khi xóa, khóa", 11.5, fill=INK2, halo=True)
    arrow([(1492, 240), (1492, 300)])
    t(1500, 275, "email", 11.5, fill=INK2, halo=True)
    arrow([(240, 803), (240, 970)])
    t(248, 905, "HTTPS · version.json + APK", 11.5, fill=INK2, halo=True)

    # Vận hành (nét đứt)
    arrow([(812, 880), (812, 970)], dashed=True)
    t(820, 930, "kéo image mới", 11.5, fill=INK3, halo=True)
    arrow([(1017, 880), (1017, 970)], dashed=True)
    t(1025, 930, "tải bản sao lưu", 11.5, fill=INK3, halo=True)
    arrow([(1215, 880), (1215, 970)], dashed=True)
    t(1223, 930, "cập nhật IP", 11.5, fill=INK3, halo=True)

    # Chú giải
    rect(1375, 440, 235, 250, "#ffffff", "#d2d2d7")
    t(1391, 465, "Chú giải", 14, 700, INK)
    legend = [("client", "Thành phần trên thiết bị"), ("core", "Thành phần trên máy chủ"),
              ("ops", "Tác vụ vận hành trên máy chủ"), ("ext", "Dịch vụ bên ngoài")]
    for i, (k, label) in enumerate(legend):
        fill, stroke = STYLE[k]
        rect(1391, 480 + i * 30, 26, 18, fill, stroke, rx=4)
        t(1427, 494 + i * 30, label, 12)
    arrow([(1391, 609), (1430, 609)])
    t(1440, 613, "Gọi / gửi dữ liệu khi chạy", 12)
    arrow([(1391, 637), (1430, 637)], dashed=True)
    t(1440, 641, "Vận hành: triển khai, sao lưu", 12)
    t(1391, 670, "«node», «device»: máy chủ, thiết bị", 12, fill=INK3)

    rect(1375, 715, 235, 190, "#ffffff", "#d2d2d7")
    t(1391, 740, "Luồng chính", 14, 700, INK)
    flow = ["① App lưu phiếu offline (Room),", "    gửi lên API khi có mạng.", "② API kiểm tra, ghi phiếu vào", "    PostgreSQL; app kéo change",
            "    feed để cập nhật tồn trên máy.", "③ Web quản trị gọi cùng API.", "④ Xóa dữ liệu, khóa tài khoản", "    cần mã 6 số gửi qua email."]
    for i, s in enumerate(flow):
        t(1391 + (17 if s.startswith(" ") else 0), 763 + i * 17, s.strip(), 12)  # SVG gộp khoảng trắng đầu dòng: thụt bằng tọa độ

    save("sanova-components.svg", 1640, 1125)


# ------------------------------------------------------------------ Sơ đồ tổng thể app Android
def android_overview():
    t(30, 46, "App SANOVA Kho (Android) — Sơ đồ thành phần tổng thể", 26, 700, INK)
    t(30, 72, "Các thành phần chính của app và cách chúng liên kết với nhau", 14, fill=INK3)

    actor(90, 205, ["Nhân viên kho /", "Team Leader"])
    node(200, 115, 950, 625, "«device»", "Điện thoại Android")
    rect(215, 150, 920, 575, "#fbfbfd", "#86868b", rx=10, sw=1.3)
    icon(1105, 160, "#86868b")
    t(231, 172, "«component»", 11, fill=INK3, italic=True)
    t(231, 192, "App SANOVA Kho", 16, 700, INK)
    t(392, 192, "Kotlin · kiến trúc MVVM · dùng được khi mất mạng", 12, fill=INK3)

    a, b, c = 240, 560, 880          # ba cột
    r1, r2, r3 = 225, 410, 600       # ba hàng, mỗi ô cao 105
    bw, bh = 230, 105
    component(b, r1, bw, bh, "Giao diện", ["Jetpack Compose + ViewModel", "màn hình, trạng thái, VI/EN"], kind="client")
    component(c, r1, bw, bh, "Quét QR", ["CameraX + ML Kit", "đọc mã box, vị trí kệ"], kind="client")
    component(a, r2, bw, bh, "Đồng bộ nền", ["WorkManager", "gửi phiếu khi có mạng"], kind="client")
    component(b, r2, bw, bh, "Nghiệp vụ & dữ liệu", ["Repository", "phiếu, tồn, danh mục, thông báo"], kind="core")
    component(c, r2, bw, bh, "Tự cập nhật", ["AppUpdater", "tải và cài bản mới"], kind="client")
    component(a, r3, bw, bh, "CSDL cục bộ", ["Room (SQLite)", "dữ liệu offline, phiếu chờ gửi"], kind="client")
    component(b, r3, bw, bh, "Kết nối máy chủ", ["Retrofit / OkHttp", "phiên đăng nhập (JWT)"], kind="client")

    ext = "«hệ thống ngoài»"
    component(1215, r2, 225, bh, "GitHub Releases", ["bản app mới (APK)", "+ version.json"], kind="ext", stereo=ext)
    component(1215, r3, 225, bh, "Máy chủ SANOVA", ["API /api/v1", "nguồn dữ liệu chính thức"], kind="ext", stereo=ext)

    mid1, mid2, mid3 = r1 + bh // 2, r2 + bh // 2, r3 + bh // 2
    arrow([(115, mid1), (b, mid1)])
    t(122, mid1 - 8, "thao tác", 12, 600, INK, halo=True)
    arrow([(b + bw, mid1), (c, mid1)])
    t(b + bw + 8, mid1 - 8, "mở camera", 11.5, fill=INK2, halo=True)
    arrow([(b + bw // 2, r1 + bh), (b + bw // 2, r2)])
    t(b + bw // 2 + 8, (r1 + bh + r2) // 2 + 4, "gọi chức năng, nhận dữ liệu", 11.5, fill=INK2, halo=True)
    arrow([(a + bw, mid2), (b, mid2)])
    t(a + bw + 6, mid2 - 8, "chạy gửi phiếu", 11.5, fill=INK2, halo=True)
    y_mid = (r2 + bh + r3) // 2
    arrow([(b + 50, r2 + bh), (b + 50, y_mid), (a + bw // 2, y_mid), (a + bw // 2, r3)])
    t(a + bw // 2 + 12, y_mid - 8, "đọc / ghi dữ liệu", 11.5, fill=INK2, halo=True)
    arrow([(b + 170, r2 + bh), (b + 170, r3)])
    t(b + 178, y_mid + 4, "gọi API", 11.5, fill=INK2, halo=True)
    arrow([(b + bw, mid3), (1215, mid3)])
    t(b + bw + 40, mid3 - 8, "Internet · HTTPS · REST API · JWT", 12, 600, INK, halo=True)
    t(b + bw + 40, mid3 + 18, "gửi phiếu, nhận thay đổi, đăng nhập", 11.5, fill=INK3, halo=True)
    arrow([(c + bw, mid2), (1215, mid2)])
    t(1157, mid2 - 8, "HTTPS", 11.5, fill=INK2, halo=True)

    rect(1215, r1, 225, 130, "#ffffff", "#d2d2d7")
    t(1231, r1 + 24, "Ghi chú", 14, 700, INK)
    note = ["• Màn hình đọc từ CSDL cục bộ", "  nên vẫn dùng khi mất mạng.", "• Phiếu lưu trên máy trước,", "  đồng bộ nền khi có mạng.",
            "• Tồn chính thức do máy chủ giữ."]
    for i, s in enumerate(note):
        t(1231 + (11 if s.startswith(" ") else 0), r1 + 46 + i * 17, s.strip(), 12)
    save("sanova-android-overview.svg", 1470, 770)


if __name__ == "__main__":
    android_overview()
    detailed()
