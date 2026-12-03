# Quyết định triển khai và điểm cần xác nhận

Ngày lập: 14–15/11/2026. Phạm vi: bản đầu Android + API + PostgreSQL theo `SANOVA_FULL_IMPLEMENTATION_PROMPT.md`.

> Các mục dưới đây là **mặc định đề xuất để code chạy nhất quán**, không phải yêu cầu đã được chủ dự án phê duyệt. Trước khi dùng dữ liệu thật phải xác nhận các mục ở phần C.

## A. Mặc định nghiệp vụ D01–D12 (theo prompt) và cách đã hiện thực

| ID | Mặc định | Hiện thực trong code |
| --- | --- | --- |
| D01 | NV tự chọn và đồng bộ phiếu của mình; TL không duyệt/gửi thay | API `POST /receipt-operations` chỉ nhận vai trò `EMPLOYEE` của kho (TL nhận 403). Màn Đồng bộ chỉ có ở NV |
| D02 | Hoàn thông thường chỉ nhận hàng đã kiểm tra đủ điều kiện; bỏ "Chờ kiểm tra" | Payload hoàn bắt buộc `eligibilityConfirmed=true` (lỗi `QUALITY_CONFIRMATION_REQUIRED`). Không có trạng thái/badge "Chờ kiểm tra" ở bất kỳ màn nào |
| D03 | Hoàn phải tham chiếu dòng xuất; tổng hoàn ≤ đã giao; dùng mã box thực | Bảng `issue_line_balances` khóa `FOR UPDATE` khi hoàn; `RETURN_EXCEEDS_ISSUED`, `ORIGINAL_ISSUE_REQUIRED`. Không sinh dải mã cho hoàn |
| D04 | Hàng lẻ cần container nhận rõ | 3 lựa chọn: `ORIGINAL` (thùng gốc chưa ở kệ), `EXISTING` (gộp vào thùng đang ở kệ, cùng sản phẩm **và** cùng lô, không vượt quy cách, không tăng chỗ), `NEW` (mã mới, `source_box_id` liên kết nguồn). **Cần xác nhận vận hành** |
| D05 | Ghi chú hỏng chỉ là ghi chú | Trường `note` không bao giờ được phân tích số. PCS đủ điều kiện nhập bằng `actualPcs` ≤ quy cách |
| D06 | Báo cáo là "tồn trên kệ" | API trả `scope = ON_SHELF`; app ghi rõ "Tồn trên kệ"; không cộng Pre-Packing/POS |
| D07 | NV chỉ phiếu riêng; TL thấy dữ liệu máy chủ đã nhận trong kho | Lọc tại API cho danh sách, chi tiết theo ID, sự kiện, change feed, lịch sử box (ẩn số phiếu/người lập của NV khác) |
| D08 | Vị trí có danh sách mùi được phép; không hardcode 4 tầng | Bảng `location_product_rules` (rỗng = mọi sản phẩm); `tier_code` là chuỗi (`1..4`, `K0`, `Backup`...) |
| D09 | "Chờ xác minh" là trạng thái truyền gửi | Client: `transportState = UNKNOWN_RESULT` tách khỏi `businessStatus` |
| D10 | Phiên offline 24 giờ cấu hình được | `Auth:OfflineGrantHours` (mặc định 24). Lần đầu phải online; hết hạn phải đăng nhập lại; PIN mở khóa PBKDF2 |
| D11 | Alias VANI/VANILLA, GENTLEMAN/GENTLEMENT | Bảng `product_aliases` theo ngữ cảnh `BOX_PREFIX` / `SHORT_CODE` / `LEGACY_NAME`, unique (context, alias) |
| D12 | Thông báo là UC-014 | Bảng `receipt_events` + `notification_reads` (theo từng người xem) |

## B. Quyết định kỹ thuật

| Chủ đề | Quyết định | Lý do / ảnh hưởng |
| --- | --- | --- |
| Backend | ASP.NET Core **.NET 10 LTS** (SDK 10.0.404, runtime 10.0.15), EF Core 10.0.15, Npgsql 10.0.3 | Theo prompt. Package NuGet được pin chính xác. Máy phát triển chỉ có SDK 9 nên SDK 10 được cài vào `%LOCALAPPDATA%\Microsoft\dotnet` |
| CSDL | PostgreSQL **17.12** (`postgres:17.12-alpine`) | Phiên bản còn hỗ trợ, đã kiểm tra chạy migration + toàn bộ test tích hợp |
| Android | AGP 9.4.1, Gradle 9.6.0, Kotlin 2.3.21, KSP 2.3.12, Compose BOM 2026.06.01, Hilt 2.59.2, Room 2.8.5, WorkManager 2.11.2, CameraX 1.4.2, ML Kit barcode **bundled** 17.3.0 | Bộ AGP/Kotlin/KSP/Room/WorkManager/CameraX/ML Kit trùng với bản đã có trong Gradle cache của máy (đã từng build được). `compileSdk 37`, `targetSdk 36`, `minSdk 24` |
| Idempotency | `operationId` UUID + SHA-256 của payload chuẩn hóa; cùng ID khác payload → `409 IDEMPOTENCY_PAYLOAD_MISMATCH` | Bản ghi `sync_operations` được chèn **trước** khi xử lý trong cùng transaction → request trùng đồng thời phải chờ rồi nhận đúng kết quả đã lưu |
| Kết quả REJECTED | Lưu bền vững (phiếu `REJECTED` + sự kiện) bằng savepoint: rollback mọi thay đổi tồn nhưng giữ kết quả | Thiết bị gửi lại vẫn nhận REJECTED, TL thấy phiếu cần xử lý |
| Phụ thuộc | Cha chưa có kết quả → `409 DEPENDENCY_NOT_COMMITTED` **không lưu**; cha REJECTED → `409 DEPENDENCY_REJECTED` không lưu | Con được giữ chờ trên máy, gửi lại đúng ID/payload |
| Hủy có bảo đảm | `POST /receipt-operations/{id}/cancel`: nếu chưa có kết quả, lưu REJECTED `CANCELLED_BY_OWNER` để operation không bao giờ commit về sau; nếu đã có kết quả thì trả kết quả đó | Đáp ứng điều kiện "chỉ tạo bản thay thế khi bản gốc REJECTED hoặc đã hủy có bảo đảm" |
| Bản thay thế | `replacesOperationId`; chỉ cho bản gốc REJECTED/CANCELLED; index unique một phần đảm bảo tối đa một bản thay thế được áp dụng | Không nhân đôi phiếu đã commit |
| Khóa chống tranh chấp | Thứ tự khóa cố định: dòng xuất → box → chỗ vị trí → bộ đếm thay đổi của kho; mọi kiểm tra nằm trong transaction | Đã kiểm thử song song: xuất cùng box, chỗ cuối, hoàn cùng phần còn lại |
| Change feed | `change_seq` từ bộ đếm theo kho, cấp ở cuối transaction (khóa hàng bộ đếm) nên thứ tự seq = thứ tự commit; đọc REPEATABLE READ; trang kết thúc ở ranh giới commit | Thiết bị áp dụng từng trang trong một transaction Room, không trộn nửa giao dịch. `reset=true` khi cursor thiết bị vượt máy chủ (ví dụ sau khôi phục backup) |
| Movement | Bảng `stock_movements` append-only (trigger chặn UPDATE/DELETE) | Lịch sử không bị sửa |
| Số phiếu | Thiết bị: `NK-1311-K7Q04` (ngày + mã thiết bị + số thứ tự). Máy chủ: `NK-SANOVA-26-00004` (kho/năm/sequence) | Không trùng khi nhiều máy offline; giữ liên kết số tạm |
| Xuất kho | Giao toàn bộ PCS đang có trong mỗi box đã chọn (kể cả box không đầy) | Xuất một phần PCS giữ lại cùng thùng **chưa hỗ trợ** (chưa có quy tắc tách thùng) |
| Ngày kho | `Asia/Manila` cho businessDate; instant lưu UTC | Ngày phiếu không được sau ngày kho hiện tại |
| Mốc sổ (cutover) | `warehouses.ledger_start_date`. Báo cáo kỳ bắt đầu trước/đúng mốc: tồn đầu = `null` ("Chưa đủ dữ liệu"), tồn cuối vẫn có căn cứ; kỳ hoàn toàn trước mốc: không có số | Không biến thiếu dữ liệu thành 0 |
| Chuyển đổi Excel | Excel chỉ dry-run/stage (báo cáo theo sheet/ô). Tồn đầu nạp từ **CSV danh sách box thực** đã xác nhận (`import-opening`), idempotent theo checksum | Excel không có mã từng thùng cho đa số dòng → không bịa lịch sử per-box |
| Phiên | JWT 15 phút + refresh token xoay vòng 14 ngày; mỗi request kiểm tra phiên/tài khoản trong DB | Thu hồi có hiệu lực ngay khi có mạng. Khóa tạm 5 phút sau 5 lần sai |
| Offline grant | Máy chủ trả `offlineGrantExpiresAt`; thiết bị tự kiểm tra hạn | **Giới hạn:** client bị can thiệp có thể bỏ qua hạn này; không thay thế kiểm tra quyền của máy chủ khi đồng bộ |
| Trạng thái đọc | Đồng bộ theo người xem trên máy chủ; thao tác đọc offline xếp hàng nhẹ riêng | **Giới hạn:** máy thứ hai của cùng người chỉ thấy trạng thái đọc mới khi tải lại danh sách thông báo |
| Font | Đóng gói Noto Sans Regular (400) và Bold (700) trong `res/font` (giấy phép SIL OFL 1.1, ghi trong metadata file font) | "Sanova Final MockUp.svg" chỉ dùng hai độ đậm này (đối chiếu bề rộng glyph); giao diện Android theo đúng thang chữ của mockup |
| Kết nối Postgres trong compose | `Gss Encryption Mode=Disable` | Postgres nội bộ dùng mật khẩu, không Kerberos; tránh Npgsql cố nạp `libgssapi_krb5` (thiếu trong image). CSDL đặt ở máy khác thì bật SSL trong chuỗi kết nối |
| Workbook không mở được | `import-excel` ghi báo cáo "không mở được" và trả mã 2, không crash | Áp dụng cho 2 file PRE_PACKING (ClosedXML `NullReferenceException`), vốn ngoài phạm vi tồn kệ v1 |
| Chuỗi giao diện | Sinh `values/` (EN, mặc định) và `values-vi/` từ `android/tools/strings_catalog.txt`, có kiểm tra placeholder theo chỗ gọi | Thiếu tham số định dạng gây crash lúc chạy; script chặn trước khi build |
| Xóa kệ (yêu cầu 18/11/2026) | `DELETE /shelves/{id}` xóa cứng kệ + tầng, **chỉ** khi không còn hàng và các vị trí chưa từng có trong phiếu, biến động tồn hay kiểm kê; ngược lại trả `SHELF_IN_USE` và kệ chỉ được ngưng sử dụng. Thiết bị nhận dấu xóa (`catalog_tombstones`) qua `/changes` | Lịch sử phiếu và sổ chuyển động luôn trỏ được tới vị trí thật. Kệ tạo nhầm hoặc chưa dùng thì gỡ hẳn, mã kệ dùng lại được |
| Số trên chuông thông báo (yêu cầu 18/11/2026) | Badge đỏ trên chuông ở Trang chủ = số "Chưa đọc (n)" của màn Thông báo. Mở màn Thông báo không làm giảm; chỉ giảm khi mở từng thông báo hoặc chọn "Đọc tất cả" | Mockup không có badge; thêm theo yêu cầu của chủ hệ thống |
| Chọn box khi xuất/điều chuyển (yêu cầu 18/11/2026) | Ô chọn chỉ hiện sau khi nhấn giữ một box (hoặc khi đã có box được chọn từ quét QR); bỏ chọn hết thì ẩn lại | Giống cách chọn dòng ở màn rà soát nhập kho (M041) |
| Lý do nhập kho (yêu cầu 19/11/2026) | Không bắt buộc với phiếu nhập (app và máy chủ). Xuất, điều chuyển, hoàn vẫn bắt buộc lý do | Theo yêu cầu chủ hệ thống |
| Tầng "Tất cả" khi nhập kho (yêu cầu 19/11/2026) | Chọn được khi tổng chỗ trống của các tầng nhận được sản phẩm ≥ số box. Box xếp lần lượt tầng 1 → tầng cuối, đầy tầng này mới sang tầng sau. Kệ/tầng không đủ chỗ cho số box thì không chọn được | Mỗi dòng phiếu vẫn mang đúng vị trí đích, máy chủ kiểm tra sức chứa từng vị trí như cũ |
| Hoàn hàng (yêu cầu 19/11/2026) | Mỗi phiếu hoàn một box. Bỏ nút "Thêm dòng hoàn"; thẻ "Thông tin box" là dòng hoàn, tự lưu và cập nhật theo dữ liệu nhập; lỗi tính lại ngay khi sửa | Nút cũ để lại lỗi không mất sau khi sửa và khó biết vì sao không thêm được dòng |
| Hiệu năng giao diện (yêu cầu 19/11/2026) | Bản debug không bật debuggable (tắt bằng `-PsanovaDebuggable=true`); chuyển màn và quay lại hiện ngay màn đích, không hiệu ứng; tắt predictive back (`android:enableOnBackInvokedCallback="false"`); bấm lại tab đang đứng không làm gì; projection tính ở luồng nền và dùng chung cho mọi màn; tra box theo mã bằng chỉ mục; lưới tra cứu/nguồn điều chuyển gom box theo vị trí/sản phẩm một lần | App debug là bản đang cài cho kho; debuggable làm Compose chạy chậm hơn nhiều. R8 cho bản phân phối là bước tiếp theo, sau khi thử trên máy thật |
| Web quản trị (yêu cầu 24/11/2026, đã thay bằng dòng dưới) | React + TypeScript (Vite) trong `web/`, build ra tệp tĩnh, container `web` phục vụ sau Caddy cùng tên miền với API (`/api/*` → API, còn lại → web). Dùng lại API của Android; thêm `/admin/*` và `/warehouses/{wid}/insights/*` | Một tên miền, không cần CORS, không có bí mật trong web. Android không phải đổi URL hay build lại. Xem [web-admin.md](web-admin.md) |
| Web quản trị bằng ASP.NET Core MVC (yêu cầu 01/12/2026) | `backend/src/Sanova.Web`: Controller + View Razor + ViewModel, dựng trang ở máy chủ, gọi API qua HttpClient (`http://api:8080`). Container `web` (cổng 8080) sau Caddy; khóa cookie trong volume `web-keys`. Hệ chữ theo mockup đã duyệt. Bản React `web/` ngừng dùng | Theo yêu cầu dùng ASP.NET. Token API không xuống trình duyệt (cookie HttpOnly mã hóa); chức năng không cần JavaScript; vẫn một API nên quyền, nhật ký và Android không đổi |
| Vai trò quản trị hệ thống | Cờ `users.is_admin` (không phải vai trò theo kho). Quản trị được coi là `TEAM_LEADER` ở mọi kho đang hoạt động nhưng không có quyền `EMPLOYEE` | Tái dùng toàn bộ kiểm tra quyền TL hiện có; quản trị không tạo được phiếu kho (tách quản trị khỏi tác nghiệp). Không bỏ được quản trị đang hoạt động cuối cùng |
| Sửa danh mục sản phẩm trên web | Sửa được tên, quy cách mặc định, thứ tự, trạng thái (có `version`). Mã, tiền tố box, mã ngắn cố định sau khi tạo. Ngưng dùng chỉ chặn nhập | Mã đã in trên QR/box và Android dùng để nhận diện; box/phiếu cũ giữ quy cách đã chụp |
| Nhật ký quản trị | Bảng `admin_audit_log`: đăng nhập (thành công/thất bại), sản phẩm, tài khoản; chi tiết trước/sau đã làm sạch. Kệ/tầng vẫn ở `catalog_audit_logs`; màn Nhật ký gộp cả hai | Không ghi mật khẩu, hash, token |
| Đặt lại mật khẩu | Lệnh CLI `reset-password`, mật khẩu đọc từ biến môi trường. Lệnh xóa khóa tạm và thu hồi mọi phiên của tài khoản | v1 chưa có màn quản lý tài khoản. Thu hồi phiên để mật khẩu cũ (có thể đã lộ) hết hiệu lực ngay; phiếu chờ đồng bộ trên máy vẫn giữ |

## C. Điểm phát hiện khi đối chiếu dữ liệu thật — CẦN XÁC NHẬN trước dùng thật

| # | Phát hiện | Mặc định đang áp dụng | Cần chủ dự án quyết định |
| --- | --- | --- | --- |
| C1 | 29 dòng xuất SANOVA "Transfer To KD" (phòng kinh doanh KD01/KD02); biên bản 04/11 cũng nêu "chuyển phòng kinh doanh" | Danh mục bộ phận nhận chỉ seed `Pre-Packing` và `Đóng gói lẻ`; bộ phận khác thêm bằng danh mục, không có nút riêng | KD có phải bộ phận nhận hợp lệ của "Xuất kho" không? |
| C2 | Mã box lịch sử không chuẩn: `LA 001`, `180826PE001`, `OLD GOODS`; chỉ ~35/190 dòng nhập có mã | Import Excel chỉ báo cáo (chuẩn hóa ứng viên, không tạo box). Tồn đầu nạp từ danh sách box thực | Xác nhận quy trình dán nhãn/kiểm box tại mốc cutover |
| C3 | DANH_MUC SANOVA đến T029, mockup/Pre-Packing dùng T033; có `KHONG_RO_VI_TRI`; FB dùng `KU-xxx`, tầng `K0`/`Backup` | Vị trí nạp từ CSV đã xác nhận (`import-locations`); `KHONG_RO_VI_TRI` bị báo lỗi, không thành vị trí thật | Danh sách kệ/tầng/sức chứa (số chỗ box) thực tế |
| C4 | DANH_MUC!K12:K15 là công thức `G×24` (1152) trong cột sức chứa | Báo `CAPACITY_UNIT_MISMATCH`, không nhập 1152 chỗ | Sức chứa thật từng tầng |
| C5 | Quy cách 50/48/30 thay đổi theo đợt; có dòng quy cách 1 | Quy cách snapshot từng box; mặc định sản phẩm 48 chỉ để gợi ý nhập | Quy cách mặc định từng sản phẩm |
| C6 | Nhân viên kho là người Philippines; survey yêu cầu giao diện tiếng Anh | App có VI/EN; mặc định theo ngôn ngữ hệ thống, đổi trong Tài khoản | Ngôn ngữ mặc định cho máy kho |
| C7 | Biên bản 04/11 mong luồng "hỏi–đáp từng bước"; mockup dùng form 2–3 bước | Bám mockup (form + bước đối chiếu) | Có cần đổi UX sang wizard từng câu hỏi không? |
| C8 | File combo xếp GENTLEMAN/MOTION vào nhóm "Sữa tắm" | Vẫn là 2 trong 8 sản phẩm theo prompt | Xác nhận loại hàng và quy cách của 2 sản phẩm này |
| C9 | Khảo sát nhắc FEFO/hạn dùng nhưng dữ liệu không có HSD | `expiry_date` nullable; không gọi sắp xếp theo ngày nhận là FEFO | Có quản lý HSD ở bản sau không? |
| C10 | `SANOVA_Nhan_Box.xlsx`: B6=127, C6=1 nhưng D6=1096; mã đếm lại từ 1 mỗi danh sách in | Profiler báo `LABEL_RANGE_INCONSISTENT`; cần danh sách va chạm giữa các đợt in | Quy tắc định danh khi in lại nhãn cùng mã |
| C11 | Thùng nhận hàng hoàn lẻ (D04), cách tách hàng hỏng (D05), cấu hình vị trí theo mùi (D08) | Như bảng A | Xác nhận vận hành trước dùng thật |
| C12 | `PRE_PACKING_MANAGEMENT.xlsx`, `CHECK_PRE_PACKING.xlsx` không mở được bằng thư viện đọc Excel (ClosedXML) | Công cụ báo cáo và bỏ qua; không ảnh hưởng tồn kệ v1 | Nếu cần dữ liệu từ hai file này: lưu bản sao bằng Excel hoặc xuất CSV |
| C13 | Lịch sao lưu, nơi lưu bản sao ngoài máy chủ, RPO/RTO | Đề xuất trong runbook: sao lưu mỗi giờ trong giờ làm, giữ 14 bản ngày + 8 bản tuần | Chốt lịch, nơi lưu và người chịu trách nhiệm |
| C14 | Chưa có quy trình quên mật khẩu: chỉ người quản trị máy chủ đặt lại được, bằng CLI | Quản trị chạy `reset-password` khi được yêu cầu | Ai được yêu cầu và thực hiện đặt lại, xác minh người yêu cầu thế nào, TL có cần màn quản lý tài khoản không |
| C15 | Chủ hệ thống cần xóa dữ liệu (dữ liệu demo, phiếu sai) và một lớp xác thực thêm cho thao tác nhạy cảm | Xóa có điều kiện: sản phẩm/kệ/kho chưa dùng; phiếu bị từ chối; hoàn tác phiếu cuối; dọn sạch dữ liệu một kho. Mọi thao tác cần mã 6 số gửi email (Amazon SES) và ghi nhật ký | Chủ hệ thống (đã chọn 2026-12-01) |
| C16 | Chủ hệ thống muốn biết thiết bị nào đang trực tuyến | Trực tuyến = phiên còn hiệu lực được máy chủ thấy trong 3 phút qua. App gửi heartbeat mỗi 60 giây khi đang mở trên màn hình (tắt màn hình hoặc chuyển app khác thì sau tối đa 3 phút thành ngoại tuyến); đăng xuất thì ngoại tuyến ngay. Bản app cũ chưa có heartbeat chỉ hiện trực tuyến ngay sau khi gửi hoặc tải dữ liệu | Chủ hệ thống (yêu cầu 2026-12-03) |

## D. Ngoài phạm vi bản đầu (không có nút trên UI)

Duyệt phiếu, kiểm kê vật lý, IQC/quarantine, bán hàng/đơn sàn/POS, thanh toán, tài xế, chuyển kho giữa hai kho logic, BOM/đóng combo, giao courier, xuất một phần PCS giữ lại cùng thùng, điều chỉnh/đảo phiếu đã commit, website quản trị (API đã sẵn sàng cho web sau này).
