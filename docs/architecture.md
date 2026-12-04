# Kiến trúc SANOVA WMS v1

Tài liệu cho lập trình viên/vận hành. Quyết định nghiệp vụ nằm ở [decisions.md](decisions.md); đặc tả API ở [api.md](api.md) và [openapi.json](openapi.json).

## 1. Thành phần

![Sơ đồ thành phần SANOVA WMS](component-diagram/sanova-components.png)

Sơ đồ UML ở mức cơ bản. Bản vector và mã dựng nằm trong [component-diagram/](component-diagram/README.md).

| Thành phần | Công nghệ | Vai trò | Liên kết với |
|---|---|---|---|
| App SANOVA Kho | Kotlin, Jetpack Compose (MVVM), Room, WorkManager, CameraX + ML Kit | NV/TL quét QR, lập phiếu kể cả khi mất mạng, gửi khi có mạng | API qua Caddy: HTTPS, REST/JSON `/api/v1`, JWT (phiếu, change feed, heartbeat). GitHub Releases: tải bản app mới |
| Trình duyệt web | Chrome, Edge… | TL và quản trị dùng web quản trị | Caddy: HTTPS, cookie đăng nhập |
| Caddy | Caddy 2 | HTTPS (Let's Encrypt), một tên miền cho cả web và API | `/api/*`, `/health/*`, `/openapi/*` → API; đường dẫn khác → Web |
| Web quản trị | ASP.NET Core MVC, Razor (`Sanova.Web`) | Trang quản trị dựng sẵn trên máy chủ | API nội bộ `http://api:8080`, dùng token của người đang đăng nhập |
| API nghiệp vụ | ASP.NET Core, .NET 10 (`Sanova.Api`) + `Sanova.Core` | Nguồn sự thật: xác thực, commit phiếu, change feed, danh mục, báo cáo, đối soát, thông báo, quản trị, nhập dữ liệu | PostgreSQL (EF Core, Npgsql). Amazon SES (SMTP 587): mã xác nhận 6 số |
| PostgreSQL 17 | Docker volume | Toàn bộ dữ liệu: 31 bảng (mục 5, 6) | — |
| migrate / CLI | Cùng image với API | Migration, seed, import Excel/CSV, tạo tài khoản | PostgreSQL |
| Tác vụ vận hành | systemd timer, cron trên máy chủ | Tự triển khai bản mới, sao lưu hằng ngày, cập nhật DNS | GHCR, Amazon S3, DuckDNS |
| GitHub | Actions, GHCR, Releases | `Website_System_Sanova`: test, build image API/Web. `App_Sanova`: build, ký APK, phát hành | Máy chủ kéo image; app tải APK |

* **Máy chủ là nguồn sự thật về tồn.** Điện thoại không bao giờ ghi tồn trực tiếp. Điện thoại gửi *operation* (phiếu hoàn chỉnh). Máy chủ kiểm tra rồi áp dụng nguyên khối hoặc từ chối nguyên khối.
* **Offline-first trên điện thoại.** UI đọc Room. Tồn hiển thị = cache đã xác nhận (kéo từ change feed) + *projection* các phiếu chờ trên máy. Mọi chỗ hiển thị projection đều ghi rõ "dự kiến".
* **Web quản trị không truy cập CSDL.** Mọi đọc/ghi đi qua API với quyền của người đang đăng nhập, như app.
* **Một image cho API và CLI.** `docker compose run --rm api <lệnh>` chạy migrate/seed/import với cùng cấu hình.

## 2. Luồng commit một phiếu

```mermaid
sequenceDiagram
  participant App as Điện thoại (outbox)
  participant API as POST /receipt-operations
  participant DB as PostgreSQL
  App->>App: Lưu phiếu → outbox (payload bất biến, SHA-256)
  App->>App: Ghi SENDING trước khi gọi mạng
  App->>API: operationId + payload
  API->>DB: INSERT sync_operations(PROCESSING) — trùng operationId?
  alt operationId đã có, hash khớp
    API-->>App: kết quả đã lưu (COMMITTED/REJECTED) — không áp dụng lần 2
  else hash khác
    API-->>App: 409 IDEMPOTENCY_PAYLOAD_MISMATCH
  else mới
    API->>DB: SAVEPOINT work; khóa issue_lines → box_states → location_occupancy → change counter
    API->>DB: kiểm tra + ghi receipts/lines/stock_movements/box_states/occupancy/events
    API-->>App: COMMITTED (affectedBoxes, changeSeq) hoặc REJECTED (errors theo dòng) — đều lưu bền
  end
  Note over App: Mất kết nối giữa chừng → UNKNOWN_RESULT ("Chờ xác minh")<br/>→ GET /receipt-operations/{id} trước khi gửi lại
```

Thứ tự khóa cố định (`issue_lines → box_states → location_occupancy → warehouse_change_counters`) tránh deadlock giữa các phiếu đồng thời. Kết quả REJECTED cũng được lưu bền. Gửi lại cùng operationId luôn nhận đúng kết quả cũ.

## 3. Change feed

* Mỗi thay đổi có `change_seq` tăng dần **theo kho** (`warehouse_change_counters`), được cấp trong cùng transaction với thay đổi.
* `GET /warehouses/{wid}/changes?since=N` đọc ở REPEATABLE READ. Trang chỉ cắt tại ranh giới commit, nên không có trang nào chứa nửa phiếu.
* Client lưu cursor sau khi áp dụng trang trong **một transaction Room**. Nếu cursor của client lớn hơn của máy chủ (DB khôi phục từ backup), máy chủ trả `reset=true` và client xóa cache rồi tải lại từ 0.

## 4. Dữ liệu trên điện thoại

| Nhóm | Bảng Room | Ghi chú |
|---|---|---|
| Tài khoản | `accounts`, `account_warehouses` | Không chứa mật khẩu/token. Token mã hóa AES-GCM bằng Android Keystore (`SecureStore`), PIN băm PBKDF2. |
| Cache đã xác nhận | `products`, `departments`, `shelves`, `locations`, `boxes`, `issue_lines`, `sync_cursors` | Chỉ ghi từ change feed / kết quả commit. |
| Phiếu cục bộ | `receipts` (phân vùng `ownerAccountId`), `receipt_lines`, `inbound_groups`, `local_events` | Người dùng khác đăng nhập trên cùng máy không thấy. |
| Gửi | `outbox`, `sync_batches`, `sync_batch_items` | Payload bất biến sau lần gửi đầu, có hash. |
| Thông báo | `notifications`, `pending_reads` | Đánh dấu đã đọc khi offline được xếp hàng. |
| Cache chỉ đọc | `kv_cache` | Báo cáo, đối soát, chi tiết box, nhãn — luôn kèm mốc thời gian tải. |

## 5. Mô hình dữ liệu máy chủ (ERD rút gọn)

```mermaid
erDiagram
  warehouses ||--o{ user_warehouse_roles : "phân quyền"
  users ||--o{ user_warehouse_roles : ""
  users ||--o{ user_sessions : "refresh token (hash)"
  warehouses ||--o{ shelves : ""
  shelves ||--o{ locations : "tầng = vị trí"
  locations ||--|| location_occupancy : "số chỗ đang dùng"
  locations ||--o{ location_product_rules : "sản phẩm được phép"
  products ||--o{ product_aliases : "tên cũ / mã ngắn"
  products ||--o{ batches : ""
  batches ||--o{ boxes : ""
  boxes ||--|| box_states : "vị trí + PCS hiện tại"
  warehouses ||--o{ receipts : ""
  receipts ||--o{ receipt_lines : ""
  receipts ||--o{ stock_movements : "sổ chuyển động (append-only)"
  receipts ||--o{ receipt_events : "thông báo / timeline"
  receipt_lines ||--o| issue_line_balances : "dòng xuất → còn được hoàn"
  issue_line_balances ||--o{ return_allocations : ""
  sync_operations ||--o| receipts : "operationId (idempotency)"
  reconciliation_runs ||--o{ reconciliation_items : ""
  import_batches ||--o{ import_rows : ""
```

## 6. Từ điển dữ liệu (bảng chính)

Tên cột theo snake_case (EFCore.NamingConventions). Bảng và cột đầy đủ có trong migration `backend/src/Sanova.Api/Data/Migrations`.

| Bảng | Mục đích | Cột / ràng buộc quan trọng |
|---|---|---|
| `warehouses` | Kho (SANOVA, FBB…) | `business_time_zone` (mặc định Asia/Manila) quyết định "ngày nghiệp vụ"; `ledger_start_date` = ngày bắt đầu sổ — trước ngày này báo cáo trả *thiếu dữ liệu*, không trả 0. |
| `users`, `user_warehouse_roles` | Tài khoản, vai trò theo kho (`EMPLOYEE` / `TEAM_LEADER`) | `password_hash` (ASP.NET Identity hasher), khóa tạm theo `failed_login_count` / `lockout_until`. |
| `user_sessions` | Phiên thiết bị | Chỉ lưu **hash** refresh token; refresh xoay vòng; `revoked_at`. |
| `products`, `product_aliases` | Danh mục mùi hương | `box_prefix` (LA, VA, C…) duy nhất; alias theo ngữ cảnh (`LEGACY_NAME`, `SHORT_CODE`…). |
| `departments` | Bộ phận nhận/hoàn (Pre-Packing…) | theo kho. |
| `shelves`, `locations` | Kệ, tầng (= vị trí chứa box) | `locations.code` = `{kệ}-L{tầng}` duy nhất trong kho; `capacity_slots` tính bằng **chỗ box**; `version` cho optimistic concurrency. |
| `location_occupancy` | Số chỗ đang dùng | Chỉ commit engine ghi; khóa `FOR UPDATE` khi commit. |
| `location_product_rules` | Sản phẩm được phép ở vị trí | Rỗng = mọi sản phẩm. |
| `batches` | Lô nhập | `received_date`, `external_batch_code`, `source`. |
| `boxes` | Box vật lý (thuộc tính bất biến) | `box_code` duy nhất trong kho; `pack_size_snapshot`; `origin` (INBOUND/OPENING/RETURN_CONTAINER); `source_box_id` khi tách hàng hoàn. |
| `box_states` | Trạng thái hiện tại của box | `physical_state` (ON_SHELF/ISSUED), `current_location_id`, `on_shelf_pcs`, `version`, `last_operation_id`. |
| `receipts`, `receipt_lines` | Phiếu đã nhận (COMMITTED/REJECTED/CANCELLED) | `operation_id` duy nhất; `server_display_number` cấp khi commit; dòng lưu snapshot mã/vị trí/PCS. |
| `stock_movements` | Sổ chuyển động | **Append-only** (trigger chặn UPDATE/DELETE). `delta_pcs`, `delta_slots`, `kind`, `business_date`, `change_seq`. Nguồn duy nhất cho báo cáo. |
| `issue_line_balances`, `return_allocations` | Dòng xuất và phần đã hoàn | `issued_pcs`, `returned_pcs`; hoàn không vượt phần còn lại. |
| `sync_operations` | Idempotency | `operation_id`, `payload_hash`, `result`, `response_json`. |
| `receipt_events`, `notification_reads` | Diễn biến phiếu / thông báo | Phạm vi xem: NV thấy phiếu của mình, TL thấy cả kho. |
| `warehouse_change_counters`, `receipt_number_counters` | Bộ đếm | `change_seq` theo kho; số phiếu theo loại + năm. |
| `catalog_audit_logs` | Nhật ký sửa kệ/tầng | Ai, khi nào, giá trị cũ/mới. |
| `reconciliation_runs`, `reconciliation_items` | Đối soát chỉ đọc | `watermark` = change_seq lúc chạy; lưu ghi chú bị chặn nếu có chuyển động mới trong phạm vi (`SNAPSHOT_CHANGED`). |
| `import_batches`, `import_rows` | Dry-run/stage/commit dữ liệu Excel/CSV | Checksum file nguồn; không bao giờ sửa file gốc. |

## 7. Bất biến được kiểm thử

* Tổng `stock_movements.delta_pcs` của một box = `box_states.on_shelf_pcs` (đối soát `BOX_BALANCE`).
* `location_occupancy.occupied_slots` = số box ON_SHELF tại vị trí, và ≤ `capacity_slots` sau mỗi commit.
* Gửi lại cùng operationId không tạo chuyển động mới. Payload khác → 409.
* Hoàn hàng không vượt `issued_pcs − returned_pcs`. Nguyên box chỉ khi hoàn đủ về thùng gốc.
* Báo cáo trước `ledger_start_date` trả `INSUFFICIENT_DATA` / `OPENING_UNKNOWN` với giá trị `null`, không trả 0.

Danh sách test cụ thể: [traceability.md](traceability.md), kết quả chạy: [test-results.md](test-results.md).
