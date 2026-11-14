# Kết quả kiểm thử (đợt triển khai 14–15/11/2026)

Chỉ ghi những gì **đã chạy thật** trên máy phát triển (Windows 11, RAM 7,6 GB, Docker Desktop 29.8.2). Mục nào chưa chạy hoặc chưa đo được ghi rõ ở §6.

## 1. Backend — `dotnet test`

| Hạng mục | Kết quả |
|---|---|
| Môi trường | .NET SDK 10.0.404, PostgreSQL 17 qua Testcontainers (CSDL thật, không mock) |
| Kết quả | **64/64 đạt**, 0 bỏ qua, thời gian 1 phút 1 giây (15/11/2026) |
| Phạm vi | Mã box/QR/ngày nghiệp vụ, commit nhập/xuất/điều chuyển/hoàn, idempotency (10 lần gửi, gửi song song, payload lệch), tranh chấp chỗ cuối và cùng một box giữa hai thiết bị, phụ thuộc, hủy có bảo đảm, bản thay thế, sổ chuyển động append-only, phân quyền NV/TL, phiên/khóa tài khoản, đặt lại mật khẩu qua CLI, change feed, thông báo, báo cáo, đối soát, kệ/tầng, import CSV/Excel |

Lần chạy đầu sau khi thêm test `Excel_profiler_reports_unopenable_workbook_without_crashing` cho kết quả 62/63. Test mới phát hiện lỗi thật: bước đọc cờ ngày 1904 ném lỗi với file zip hỏng *trước* chỗ bắt lỗi. Lỗi đã được sửa và lần chạy lại đạt 63/63.

Test thứ 64, `Reset_password_cli_replaces_password_clears_lockout_and_revokes_sessions`, được thêm sau lần chạy đầu trên điện thoại thật (§6). Khi đó lộ ra rằng chưa có cách đặt lại mật khẩu.

Danh sách test theo use case: [traceability.md](traceability.md).

## 2. Android — unit test JVM và build

| Hạng mục | Kết quả |
|---|---|
| `./gradlew :app:testDebugUnitTest` | **18/18 đạt**: `BoxCodeTest` (5), `QrParserTest` (6), `ProjectionEngineTest` (4), `ServerTimeTest` (3) |
| `./gradlew :app:assembleDebug` | Thành công. `app-debug.apk` nặng 48.238.518 byte, gồm mô hình ML Kit barcode đóng gói sẵn. |
| Kiểm tra chuỗi | `gen_strings.py`: 709 chuỗi + 2 plurals VI/EN. Không thiếu khóa, không lệch placeholder. |

### Chạy trên điện thoại thật (15/11/2026)

Samsung SM-A105G, Android 10, cắm USB, `adb reverse tcp:8080 tcp:8080`, bản debug. Máy chủ chạy `docker compose` với dữ liệu demo.

| Bước | Kết quả |
|---|---|
| Đăng nhập `nv.kho01` | Máy chủ trả 200 |
| Tải dữ liệu ban đầu `changes?since=0`, rồi thông báo | 200, 200 |
| Trang chủ | Hiện "Kho SANOVA · Demo NV01 · Nhân viên kho", "Tải lúc 06:48 · 15/11/2026", gợi ý đặt PIN, 6 thông báo. Không crash. |

Lỗi chỉ lộ ra trên máy thật (đã sửa):

1. **Crash ngay sau khi đăng nhập thành công.** `Instant.parse` không nhận dạng `…+00:00` mà .NET trả về, vì java.time bản desugar trên Android theo JDK 11. Cùng nguyên nhân, `parseInstant` (bọc `runCatching`) lặng lẽ trả null cho **mọi** mốc thời gian từ máy chủ ở 15 chỗ dùng (đồng bộ, tra cứu, thông báo, báo cáo). Unit test chạy trên JDK 25 chấp nhận cả hai dạng nên không bắt được. Đã chuyển sang `ServerTime.parse` (`ISO_OFFSET_DATE_TIME`) và thêm test chặn mọi lệnh `Instant.parse(` trong mã app.
2. **Câu báo sai hướng.** Khi điện thoại có Wi-Fi nhưng không tới được máy chủ (APK build với `10.0.2.2`), app báo "Lần đăng nhập đầu tiên cần có mạng". Giờ app báo "Không kết nối được máy chủ", và bản debug hiện địa chỉ máy chủ trên màn đăng nhập.
3. **Mật khẩu demo lệch `.env`** (401). Xử lý bằng lệnh `reset-password` (§1, §3).

## 3. Smoke test API trên stack Docker (thủ công)

Thực hiện trên `docker compose` với dữ liệu demo (`seed-demo`). Đây là dữ liệu demo, **không phải số liệu kho thật**:

* Gửi phiếu → COMMITTED. Gửi lại cùng operationId → cùng phiếu, không áp dụng lần hai. Cùng ID mà payload khác → 409 `IDEMPOTENCY_PAYLOAD_MISMATCH`. Xác minh qua `GET /receipt-operations/{id}` → OK.
* Change feed delta trả đúng 4 box thay đổi.
* Báo cáo TL ngày 15/11/2026 (Manila): `COMPLETE`, tồn đầu 0, nhập 876, xuất 48, tồn cuối 828, 18 box.
* Đối soát: 29 khớp, 0 lệch.
* Đặt lại mật khẩu 4 tài khoản demo bằng `reset-password` (15/11/2026). Đăng nhập qua API: `nv.kho01` → 200 (EMPLOYEE, kho SANOVA), `tl.kho01` → 200 (TEAM_LEADER). Đăng xuất → 204.

## 4. Dry-run nhập liệu trên workbook thật

Lệnh `import-excel --mode dry-run` chạy trên 6 workbook gốc. Báo cáo nằm ở `import-reports/`, đã gitignore vì chứa dữ liệu kinh doanh.

| Workbook | Kết quả | Sheet | Dòng được phân tích | Lần gắn cờ vấn đề |
|---|---|---:|---:|---:|
| Sanova_QuanLy_Ke_TonKho_v4.xlsx | Đã phân tích (mã 0) | 10 | 1708 | 1470 |
| FBBranding_QuanLy_Ke_TonKho_v4.xlsx | Đã phân tích (mã 0) | 11 | 760 | 1369 |
| SANOVA_Nhan_Box.xlsx | Đã phân tích (mã 0) | 3 | 488 | 1 |
| Quản lý- WMS - Khảo sát.xlsx | Đã phân tích (mã 0), toàn bộ ngoài phạm vi tồn | 4 | 0 | 0 |
| PRE_PACKING_MANAGEMENT.xlsx | **Không mở được** (mã 2): ClosedXML ném `NullReferenceException` | — | — | — |
| CHECK_PRE_PACKING.xlsx | **Không mở được** (mã 2), cùng lỗi | — | — | — |

* SHA-256 của cả 6 file **giống hệt trước và sau** khi chạy. File gốc không bị sửa.
* Lần chạy đầu, hai file PRE_PACKING làm tiến trình crash. Đã sửa để công cụ ghi báo cáo "không mở được" kèm cách xử lý và trả mã 2. Hai file này thuộc Pre-Packing, ngoài phạm vi tồn kệ v1.
* Các vấn đề được gắn cờ: sức chứa ghi bằng PCS (`CAPACITY_UNIT_MISMATCH`), dòng tồn tổng không có mã box, mã có tiền tố ngày hoặc khoảng trắng, vị trí giả… Đây là số lần gắn cờ, **không phải** số lỗi phải sửa tay. Cần đọc theo [runbook-import-cutover.md](runbook-import-cutover.md) và [decisions.md §C](decisions.md).
* **Chưa** chạy `import-locations` hay `import-opening` bằng dữ liệu thật, vì chưa có danh sách box đã kiểm đếm và xác nhận.

## 5. Sao lưu và diễn tập khôi phục

| Bước | Kết quả |
|---|---|
| `scripts/backup.sh` | `sanova-20261114T213108Z.dump`, 92 KB (dữ liệu demo), checksum SHA-256 OK |
| `scripts/restore-drill.sh` | Khôi phục trong 1 giây. 14/14 bảng khớp số dòng. 0 box lệch sổ chuyển động, 0 vị trí lệch số chỗ. **ĐẠT** |

## 6. Chưa chạy hoặc chưa đo

| Hạng mục | Trạng thái |
|---|---|
| Chạy app trên điện thoại thật hoặc emulator (luồng đầy đủ đăng nhập → lập phiếu → đồng bộ) | **Một phần** (§2): đăng nhập, tải dữ liệu ban đầu và trang chủ đã chạy trên Samsung SM-A105G. Lập phiếu, đồng bộ phiếu, màn TL, PIN/ngoại tuyến: **chưa chạy** |
| Quét QR bằng camera thật (tốc độ, ánh sáng yếu, nhãn cũ mờ) | **Chưa đo** |
| Đồng bộ trên mạng kho thật, mạng chập chờn, máy bị Android hạn chế chạy nền | **Chưa đo** |
| Hiệu năng/tải: nhiều thiết bị đồng thời, dữ liệu hàng chục nghìn box | **Chưa đo**. Chỉ có test tranh chấp đồng thời ở mức đúng/sai. |
| UI test Compose, test tích hợp Room/WorkManager | **Chưa có** |
| Bản release đã ký, HTTPS thật qua reverse proxy | **Chưa làm**. Chưa có chứng chỉ và khóa ký. |
| Đánh giá bảo mật độc lập / pentest | **Chưa làm** |
| Khôi phục trên dữ liệu kích thước thật (RTO) | **Chưa đo** |
