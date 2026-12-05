# API SANOVA v1

Đặc tả máy đọc được: [openapi.json](openapi.json) (xuất từ `/openapi/v1.json`). Tài liệu này giải thích **hành vi**: quyền, idempotency, kết quả không chắc chắn, gửi lại, hủy và bản thay thế.

* Base URL lấy từ cấu hình (Android: `-PsanovaApiBaseUrl` / `-PsanovaReleaseApiBaseUrl`). Không hardcode IP.
* Mọi endpoint `/api/v1/**` cần `Authorization: Bearer <access token>`, trừ `auth/login` và `auth/refresh`.
* Client nên gửi `X-Correlation-Id`. Máy chủ trả lại header này và ghi nó vào log. Log không chứa mật khẩu hay token.
* Ngày nghiệp vụ dạng `yyyy-MM-dd` theo múi giờ của kho. Thời điểm dạng ISO-8601 UTC. Máy chủ ghi kèm độ lệch, ví dụ `2026-11-15T06:40:54.5881234+00:00`, không phải đuôi `Z`. Client phải nhận được cả hai dạng. Trên Android dùng `ServerTime.parse`, không dùng `Instant.parse`, vì java.time bản desugar không nhận `+00:00`.

## 1. Lỗi

Mọi lỗi trả về cùng một khung:

```json
{ "status": 409, "code": "LOCATION_FULL", "message": "Vị trí T001-L2 còn 1 chỗ, cần 3.",
  "correlationId": "4f0c…", "details": { "locationCode": "T001-L2", "freeSlots": 1, "requiredSlots": 3 } }
```

`code` là mã ổn định để dịch. Danh sách mã nằm ở `ErrorCodes` (`backend/src/Sanova.Core/Domain.cs`) và được ánh xạ thông điệp VI/EN trong `ui/components/Errors.kt`.

| HTTP | Khi nào |
|---|---|
| 400 | Dữ liệu không hợp lệ (`VALIDATION_FAILED`, `INVALID_DATE`, `UNSUPPORTED_SCHEMA_VERSION`) |
| 401 | Thiếu hoặc hết hạn access token (`UNAUTHENTICATED`). Client gọi refresh một lần, nếu vẫn lỗi thì phiên hết hạn. |
| 403 | Không có quyền ở kho/vai trò đó (`FORBIDDEN`). Quyền luôn kiểm tra ở API, không chỉ ẩn nút. |
| 404 | Không tìm thấy, hoặc với `GET /receipt-operations/{id}`: **máy chủ chưa có kết quả cho operation này** |
| 409 | Xung đột nghiệp vụ: `IDEMPOTENCY_PAYLOAD_MISMATCH`, `DEPENDENCY_NOT_COMMITTED`, `DEPENDENCY_REJECTED`, `VERSION_CONFLICT`, `CODE_EXISTS`, `SNAPSHOT_CHANGED`… |
| 429 | Đăng nhập quá nhanh (`RATE_LIMITED`) |

## 2. Xác thực

| Endpoint | Ghi chú |
|---|---|
| `POST /api/v1/auth/login` `{username, password, deviceId, deviceName}` | Trả về access token (ngắn hạn), refresh token (xoay vòng) và `offlineGrantExpiresAt` (hạn mở khóa ngoại tuyến bằng PIN). Kèm danh sách kho và vai trò. Sai nhiều lần thì tài khoản bị khóa tạm. |
| `POST /api/v1/auth/refresh` `{refreshToken, deviceId}` | Refresh token cũ bị thu hồi ngay. Dùng lại token cũ sẽ thu hồi cả phiên. |
| `POST /api/v1/auth/logout` | Thu hồi phiên hiện tại. |
| `POST /api/v1/auth/heartbeat` | Trả 204. App gọi mỗi 60 giây khi đang mở trên màn hình để web hiện thiết bị **Trực tuyến**. Mọi request có token đều cập nhật `lastSeenAt` của phiên (tối đa mỗi 30 giây ghi một lần); endpoint này chỉ để app báo khi không có việc gì khác. |
| `GET /api/v1/me` | Người dùng, kho, vai trò, giờ máy chủ. |

## 3. Danh mục và đồng bộ xuống

| Endpoint | Quyền | Ghi chú |
|---|---|---|
| `GET /warehouses/{wid}/changes?since=N` | NV, TL của kho | Sản phẩm, bộ phận, kệ, vị trí, box, dòng xuất, phiếu, sự kiện có `changeSeq > N`. Trả `cursor`, `hasMore`, `reset`, `businessDate`, và `deletedShelfIds`/`deletedLocationIds` (kệ/vị trí đã xóa, thiết bị gỡ khỏi cache). |
| `GET /products` | Đã đăng nhập | Danh mục sản phẩm và alias. |

## 4. Gửi phiếu (operation)

`POST /api/v1/receipt-operations`. Một request là **một phiếu hoàn chỉnh**. Máy chủ áp dụng tất cả hoặc không áp dụng gì.

```json
{
  "operationId": "0b8f…",           // client tạo, cố định cho đúng payload này
  "schemaVersion": 1,
  "warehouseId": "…", "clientReceiptId": "…", "localDisplayNumber": "XK-1511-K7Q04",
  "type": "ISSUE",                  // INBOUND | ISSUE | TRANSFER | RETURN
  "businessDate": "2026-11-15", "clientCreatedAt": "2026-11-15T01:02:03Z",
  "reason": "Xuất cho Pre-Packing", "departmentId": "…",
  "dependsOnOperationIds": [],
  "lines": [
    { "lineId": "…", "productId": "…", "boxId": "…", "boxCode": "LA021", "sourceLocationId": "…",
      "packSize": 24, "actualPcs": 24, "precondition": { "boxVersion": 3 } }
  ]
}
```

Dòng theo loại phiếu:

* **INBOUND:** `boxId` (client tạo), `boxCode`, `batch {batchId, receivedDate, externalBatchCode}`, `shelvedDate`, `destinationLocationId`, `packSize`, `actualPcs` (≤ packSize).
* **ISSUE / TRANSFER:** box thật đang trên kệ, kèm `precondition.boxVersion`. Nếu box chỉ là *dự kiến* sau một phiếu chờ khác, gửi `precondition.afterOperationId` và đưa operation đó vào `dependsOnOperationIds`. TRANSFER cần thêm `destinationLocationId`.
* **RETURN:** `originalIssueLineId`, `returnMode` (`FULL_BOX` | `LOOSE`), `container {kind: ORIGINAL|EXISTING|NEW, boxId?, newBoxCode?}`, `destinationLocationId`. Phần header cần `departmentId` và `eligibilityConfirmed: true`.

Phản hồi 200 khi đã có kết quả cuối cùng:

```json
{ "operationId": "0b8f…", "result": "COMMITTED", "receiptId": "…", "serverDisplayNumber": "XK-2026-000123",
  "committedAt": "…", "changeSeq": 812, "errors": [],
  "affectedBoxes": [ { "boxId": "…", "boxCode": "LA021", "locationId": null, "onShelfPcs": 0, "state": "ISSUED", "version": 4 } ] }
```

`result: "REJECTED"` cũng trả HTTP 200, kèm `errors[]` theo dòng (`lineId`, `field`, `params`). Phiếu không được áp dụng, tồn không đổi, và **kết quả này được lưu bền**.

### 4.1 Idempotency

| Tình huống | Máy chủ trả |
|---|---|
| Gửi lại cùng `operationId`, payload giống hệt (SHA-256 khớp) | Đúng kết quả đã lưu (COMMITTED hoặc REJECTED). Không áp dụng lần hai. |
| Cùng `operationId`, payload khác | 409 `IDEMPOTENCY_PAYLOAD_MISMATCH` |
| Hai request cùng `operationId` chạy song song | Một request xử lý, request kia nhận kết quả đó (hàng `PROCESSING` + khóa duy nhất). |

### 4.2 Kết quả không chắc chắn ("Chờ xác minh")

Nếu kết nối đứt sau khi gửi (timeout, đứt giữa chừng), client **không biết** máy chủ đã áp dụng hay chưa:

1. Đánh dấu `UNKNOWN_RESULT`. Không coi là thất bại và không tạo operation mới.
2. `GET /api/v1/receipt-operations/{operationId}`:
   * 200 → dùng kết quả đó;
   * 404 → máy chủ chưa có kết quả. Gửi lại **đúng payload cũ, cùng operationId**. An toàn nhờ idempotency.
3. Nếu app bị tắt khi đang `SENDING`, lần mở sau `recoverInterrupted()` chuyển phiếu sang `UNKNOWN_RESULT` rồi xác minh như trên.

### 4.3 Phụ thuộc

`DEPENDENCY_NOT_COMMITTED` (409) **không** được lưu thành kết quả. Phiếu vẫn chờ, client gửi lại sau khi phiếu cha có kết quả. `DEPENDENCY_REJECTED` (409) nghĩa là phiếu cha bị từ chối: người dùng phải lập bản thay thế. Màn Đồng bộ tự đề nghị gửi kèm phiếu cha còn trên máy.

### 4.4 Hủy có bảo đảm

`POST /api/v1/receipt-operations/{id}/cancel` `{warehouseId}`:

* Máy chủ chưa có kết quả → ghi REJECTED (`CANCELLED_BY_OWNER`). Nếu bản gửi cũ đến muộn, nó nhận kết quả hủy này và **không bao giờ** được áp dụng.
* Đã có kết quả (kể cả COMMITTED) → trả kết quả đó. App hiển thị đúng như máy chủ, không giả "đã hủy".

### 4.5 Bản thay thế

Phiếu REJECTED không sửa được. Người dùng tạo **bản thay thế**: một nháp mới với `operationId` mới, kèm `replacesOperationId` = operation gốc. Máy chủ chỉ chấp nhận khi bản gốc đã REJECTED. Nếu bản gốc chưa có kết quả, máy chủ trả `DEPENDENCY_NOT_COMMITTED`. Mỗi bản gốc có tối đa một bản thay thế đã đồng bộ.

## 5. Truy vấn phiếu và thông báo

| Endpoint | Quyền / phạm vi |
|---|---|
| `GET /receipt-operations/{id}` | Chủ operation |
| `GET /warehouses/{wid}/receipts?from&to&type&status&productId&creatorId&cursor&limit` | NV: phiếu của mình. TL: cả kho. |
| `GET /receipts/{id}`, `GET /receipts/{id}/events` | Như trên |
| `GET /warehouses/{wid}/notifications?unreadOnly&type&eventType&creatorId&outcomesOnly&cursor&limit` | Như trên. Trả `watermark` và `unreadCount`. `outcomesOnly=true` (web quản trị) bỏ mốc "Lưu trên điện thoại" đi kèm mỗi phiếu, áp dụng cho cả danh sách và `unreadCount`. |
| `POST /notifications/read {eventIds}` | Người xem |
| `POST /warehouses/{wid}/notifications/read-all {upToSeq}` | Chỉ đánh dấu đến watermark đang hiển thị. Sự kiện mới hơn vẫn chưa đọc. |

## 6. Tra cứu và hoàn hàng

| Endpoint | Ghi chú |
|---|---|
| `GET /warehouses/{wid}/boxes?q&productId&locationId&shelfId&state&cursor&limit` | Tìm box |
| `GET /boxes/{id}` | Box, lịch sử chuyển động, dòng xuất. Với NV, chi tiết phiếu của người khác bị ẩn (`restricted=true`). |
| `GET /warehouses/{wid}/returnable-issue-lines?boxCode=LA021` | Dòng xuất còn được hoàn (`remainingPcs`), trạng thái và vị trí hiện tại của box |

## 7. Kệ và tầng (chỉ TL)

| Endpoint | Ghi chú |
|---|---|
| `POST /warehouses/{wid}/shelves {code, name}` | Mã `^[A-Z0-9][A-Z0-9-]{0,31}$`, duy nhất trong kho |
| `PUT /shelves/{id} {name, active, version}` | `VERSION_CONFLICT` nếu `version` cũ. Không ngưng sử dụng được khi kệ còn hàng (`LOCATION_OCCUPIED`). |
| `DELETE /shelves/{id}?version=N` | Xóa kệ cùng các tầng, trả 204. Chặn khi kệ còn hàng (`LOCATION_OCCUPIED`) hoặc vị trí của kệ đã xuất hiện trong phiếu, biến động tồn hay kiểm kê (`SHELF_IN_USE`, khi đó chỉ ngưng sử dụng). `VERSION_CONFLICT` nếu `version` cũ. Mã kệ dùng lại được sau khi xóa. |
| `POST /shelves/{id}/locations {tierCode, tierName, capacitySlots, allowedProductIds}` | Mã vị trí = `{kệ}-L{tầng}`. Sức chứa tính bằng chỗ box (0–10000). |
| `PUT /locations/{id} {tierName, capacitySlots, active, allowedProductIds, version}` | Sức chứa không nhỏ hơn số box đang có (`CAPACITY_BELOW_OCCUPANCY`). Danh sách sản phẩm mới phải bao gồm sản phẩm đang có ở vị trí. |
| `GET /locations/{id}/label` | Payload QR `{"v":1,"t":"LOC","w":…,"id":…,"c":…}`. App tự vẽ QR, không gọi dịch vụ ngoài. |

Mọi thay đổi được ghi vào `catalog_audit_logs`.

## 8. Báo cáo và đối soát (chỉ TL)

| Endpoint | Ghi chú |
|---|---|
| `GET /warehouses/{wid}/reports/shelf-stock?from&to&productId` | Tính từ `stock_movements`. `completeness`: `COMPLETE` / `OPENING_UNKNOWN` / `INSUFFICIENT_DATA`. Giá trị thiếu là `null`, không bao giờ là 0. Kèm `asOf` và `cursor`. |
| `GET …/reports/shelf-stock/sources` | Các phiếu tạo nên số liệu |
| `POST /warehouses/{wid}/reconciliations {from,to,locationId?,productId?}` | Chạy đối soát chỉ đọc tại `watermark` hiện tại |
| `GET /warehouses/{wid}/reconciliations`, `GET /reconciliations/{id}` | Danh sách và chi tiết |
| `POST /reconciliations/{id}/save {version, items[{itemId,cause,note,resolution}]}` | Chỉ lưu ghi chú, **không sửa tồn**. `SNAPSHOT_CHANGED` nếu có chuyển động mới trong phạm vi kể từ watermark. |
| `GET /warehouses/{wid}/reconciliations/server-pending?from&to` | Phiếu máy chủ đã nhận nhưng từ chối và chưa có bản thay thế. **Không** gồm phiếu còn nằm trên điện thoại khác chưa gửi. |

## 9. Sức khỏe

`GET /health/live` (tiến trình sống) và `GET /health/ready` (kết nối DB). Không cần xác thực.

## 10. Web quản trị (quản trị hệ thống và Team Leader)

Vai trò **quản trị hệ thống** là cờ `users.is_admin` (không phải vai trò theo kho). Tài khoản quản trị được coi là `TEAM_LEADER` ở **mọi kho đang hoạt động** (xem phiếu, báo cáo, đối soát, quản lý kệ) nhưng **không có quyền `EMPLOYEE`**, nên không tạo được phiếu kho. `/me` và phản hồi đăng nhập có thêm `user.isAdmin`. Xem [web-admin.md](web-admin.md).

Chỉ quản trị hệ thống (`403 FORBIDDEN` với tài khoản khác):

| Endpoint | Ghi chú |
|---|---|
| `GET /admin/products` | Mọi sản phẩm (cả ngưng dùng) kèm `version`, số box/PCS đang trên kệ ở mọi kho |
| `POST /admin/products {canonicalCode, name, boxPrefix, shortCode, defaultPackSize, sortOrder?}` | Mã `^[A-Z][A-Z0-9_]{1,31}$`, tiền tố box 1–4 chữ cái, mã ngắn 1–4 ký tự; trùng → `409 CODE_EXISTS` kèm `field`. Tạo luôn alias `BOX_PREFIX`/`SHORT_CODE`. |
| `PUT /admin/products/{id} {name, defaultPackSize, active, sortOrder, version}` | Mã, tiền tố, mã ngắn không đổi được. Quy cách mới chỉ áp dụng cho box nhập sau; box/phiếu cũ giữ `packSizeSnapshot`. Ngưng dùng chỉ chặn **nhập**. `VERSION_CONFLICT` nếu `version` cũ. |
| `GET /admin/users` | Tài khoản (trừ tài khoản hệ thống), vai trò theo kho, `isAdmin`, khóa, lần làm mới phiên gần nhất, số phiên còn hiệu lực. Không bao giờ trả mật khẩu/hash. |
| `POST /admin/users {username, displayName, employeeCode, password, isAdmin, roles[{warehouseId, role}]}` | Không phải quản trị thì phải có ít nhất một kho. Mật khẩu 8–128 ký tự. |
| `PUT /admin/users/{id} {displayName, employeeCode, isAdmin, roles, version}` | Thay toàn bộ vai trò theo kho. Có hiệu lực ở request kế tiếp. Không tự bỏ quyền quản trị (`SELF_ACTION_NOT_ALLOWED`); không bỏ quản trị đang hoạt động cuối cùng (`LAST_ADMIN`). |
| `POST /admin/users/{id}/lock {locked, version}` | Khóa: thu hồi mọi phiên (Android và web). Mở khóa: xóa bộ đếm sai mật khẩu. Không tự khóa mình. |
| `POST /admin/users/{id}/password {password, version}` | Đặt mật khẩu tạm, thu hồi mọi phiên. Không áp dụng cho chính mình (dùng CLI `reset-password`). |
| `GET /admin/audit?from&to&entityType&action&result&warehouseId&q&cursor&limit` | Gộp `admin_audit_log` (đăng nhập, sản phẩm, tài khoản) và `catalog_audit_logs` (kệ/tầng), mới nhất trước. `detailJson` đã làm sạch (trước/sau), không có mật khẩu/token. |

`TEAM_LEADER` của kho `{wid}` hoặc quản trị hệ thống (nhân viên: `403`). Mọi số liệu chỉ từ dữ liệu đã commit:

| Endpoint | Ghi chú |
|---|---|
| `GET /warehouses/{wid}/insights/overview?days=7` | Tổng PCS / box / sản phẩm có hàng / chỗ chứa, `rejectedOpen` (bị từ chối chưa có bản thay thế), `processing`, nhập–xuất theo ngày, mức dùng từng kệ, `asOf` + `cursor` |
| `GET /warehouses/{wid}/insights/stock?groupBy=product\|location\|batch&productId&shelfId&locationId&batchId&q` | Tồn theo nhóm; box, PCS, box lẻ tách riêng. Sản phẩm đang dùng không có hàng hiện 0 (có căn cứ). |
| `GET /warehouses/{wid}/insights/shelves` | Mọi kệ (cả ngưng dùng) với từng tầng: sức chứa, chỗ dùng, box, PCS, sản phẩm cho phép và đang lưu, `version` để sửa |
| `GET /warehouses/{wid}/insights/movements?from&to&productId` | Nhập/xuất/hoàn/điều chuyển (PCS) theo ngày từ `stock_movements`. Ngày trước `ledgerStartDate` có giá trị `null` (`completeness` = `PARTIAL`/`INSUFFICIENT`). Tối đa 366 ngày. |
| `GET /warehouses/{wid}/insights/intake?from&to&result&userId&operationId&cursor&limit` | Operation máy chủ đã nhận: kết quả, lỗi, phiếu, `replaced`. Lọc `operationId` để xác minh kết quả chưa rõ trước khi gửi lại. |
| `POST /step-up {action, targetId, targetIds?}` | Gửi mã 6 số tới email chủ hệ thống. Thao tác nhạy cảm gửi kèm header `X-Step-Up: {challengeId}:{mã}`. Action: `USER_PASSWORD`, `USER_LOCK`, `PRODUCT_DELETE`, `SHELF_DELETE`, `RECEIPT_DELETE`, `RECEIPT_BULK_DELETE` (`targetId` = `setId` của bản xem trước, `targetIds` = danh sách phiếu), `WAREHOUSE_DELETE`, `WAREHOUSE_PURGE`. Thiếu/sai mã: 403 `STEP_UP_REQUIRED` / `STEP_UP_INVALID` / `STEP_UP_EXPIRED`; chưa cấu hình email: 503 `STEP_UP_UNAVAILABLE` |
| `GET /admin/products/{id}/usage`, `DELETE /admin/products/{id}` | Xóa sản phẩm chưa từng có box/phiếu (409 `IN_USE` nếu đã dùng) |
| `GET /admin/warehouses`, `DELETE /admin/warehouses/{id}` | Danh sách kho kèm số kệ/box/phiếu; xóa kho chưa có box/phiếu |
| `POST /admin/warehouses/{id}/purge {confirmCode}` | Dọn sạch phiếu, box, lịch sử của kho (gõ lại mã kho). Thiết bị có cursor cũ nhận `reset=true` |
| `GET /receipts/{id}/deletion`, `DELETE /receipts/{id}` | Xem trước/xóa phiếu: `REJECTED` xóa ngay; `UNDO` hoàn tác phiếu cuối (409 `NOT_DELETABLE` kèm lý do nếu đã có phiếu sau, đã có phiếu hoàn, tầng đầy) |
| `POST /receipts/bulk-deletion/preview {receiptIds, boxIds}` | Xem trước xóa nhiều phiếu (tối đa 200). `boxIds` thêm mọi phiếu có chuyển động trên các box đó. Máy chủ chạy thử trong giao dịch rồi hoàn lại. Trả về `setId`, `receiptIds`, `deleted`, `kept`, `boxesDeleted`, `boxesRestored` và `items[]` theo thứ tự xử lý (mới nhất trước), mỗi mục có `outcome` = `DELETE` / `UNDO` / `KEEP` kèm `blockers` và `boxes` |
| `POST /receipts/bulk-deletion {receiptIds}` + `X-Step-Up` | Xóa đúng tập đã xem trước, mới nhất trước; phiếu còn bị chặn được giữ lại (`kept`). Mã xác nhận phải xin cho `setId` của đúng tập này. Gửi `boxIds`: 400. Không phiếu nào xóa được: 409 `NOT_DELETABLE`, kiểm tra trước khi đòi mã |
| `GET /warehouses/{wid}/insights/devices` | Người dùng của kho, các phiên (tên thiết bị, 6 ký tự cuối deviceId, `lastSeenAt` = lần cuối máy chủ thấy phiên), lần gửi phiếu gần nhất. `devices[].online`: có phiên còn hiệu lực (chưa đăng xuất, chưa thu hồi, chưa hết hạn) được thấy trong 3 phút qua. |
