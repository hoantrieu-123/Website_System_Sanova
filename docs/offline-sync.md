# Ngoại tuyến, xác thực, đồng bộ và bản thay thế

Mô tả hành vi **đã hiện thực** trong app Android và API. Phần nào chưa đo hoặc chưa thử trên thiết bị thật được ghi rõ ở cuối tài liệu.

## 1. Xác thực và phiên

| Vấn đề | Cách làm |
|---|---|
| Đăng nhập lần đầu | Bắt buộc có mạng. Máy chủ trả access token ngắn hạn, refresh token xoay vòng và `offlineGrantExpiresAt`. |
| Lưu token | `SecureStore`: mã hóa AES-GCM bằng khóa trong Android Keystore. Không ghi log token hay mật khẩu (OkHttp chỉ log BASIC, header Authorization bị che). `allowBackup=false`. |
| Hết hạn access token | Interceptor gắn token. Authenticator gặp 401 thì gọi refresh **một lần**, có mutex để nhiều request không cùng refresh. Refresh thất bại thì phiên chuyển sang `Expired`. |
| Mở app khi mất mạng | Cần PIN 6–8 số (băm PBKDF2, có muối) đã đặt khi còn phiên hợp lệ, và còn trong hạn `offlineGrantExpiresAt`. Sai PIN 5 lần thì khóa 5 phút. |
| Phiên hết hạn hoặc bị thu hồi | Màn "Cần đăng nhập lại". Phiếu trên máy **được giữ nguyên**. Worker không gửi được vì không có token của đúng tài khoản. |
| Nhiều người dùng chung máy | Phiếu cục bộ, outbox, thông báo và nhật ký được phân vùng theo `ownerAccountId`. `SessionManager.canSendFor(accountId)` bảo đảm worker không bao giờ gửi phiếu của tài khoản A bằng phiên của tài khoản B. Đăng xuất hủy công việc nền `account:<id>`. |

## 2. Hai lớp trạng thái của phiếu

Trạng thái **nghiệp vụ** và trạng thái **truyền gửi** được tách riêng, để "chưa gửi được" không bị hiểu là "bị từ chối":

| Nghiệp vụ (`BusinessStatus`) | Ý nghĩa với người dùng |
|---|---|
| `DRAFT` | Nháp, sửa được, không ảnh hưởng tồn |
| `PENDING_SYNC` | Đã lưu trên máy, chờ gửi. Tính vào *projection* (dự kiến), chưa phải tồn chính thức. |
| `SYNCED` | Máy chủ đã áp dụng (COMMITTED) |
| `NEEDS_ACTION` | Máy chủ từ chối (REJECTED) hoặc đã hủy. Tồn không đổi, cần bản thay thế. |

| Truyền gửi (`TransportState`) | Ý nghĩa |
|---|---|
| `NONE` / `READY` | Chưa gửi / đã chọn để gửi |
| `SENDING` | Ghi bền **trước** khi gọi mạng |
| `UNKNOWN_RESULT` | "Chờ xác minh": không biết máy chủ đã nhận chưa. **Không phải thất bại.** |
| `RETRY_WAIT` | Lỗi mạng chắc chắn chưa tới máy chủ (DNS, từ chối kết nối…). Sẽ thử lại. |
| `BLOCKED` | Đang chờ phiếu cha hoặc chờ đăng nhập lại |
| `DONE` | Đã có kết quả cuối cùng |

## 3. Outbox và SyncWorker

1. **Hoàn tất phiếu** = một transaction Room. Trong đó, phiếu chuyển sang `PENDING_SYNC`, các dòng được đông cứng, outbox nhận payload JSON bất biến cùng hash SHA-256 và `operationId` mới, và nhật ký cục bộ ghi "Đã lưu trên máy".
2. Người dùng chọn phiếu ở màn Đồng bộ, rồi **Gửi ngay** (cần mạng) hoặc **Gửi khi có mạng**.
3. Mỗi cặp tài khoản + kho có đúng một `SyncWorker` (unique work `sync:<account>:<warehouse>`). Worker chạy với ràng buộc có mạng, backoff mũ, tối đa 6 lần.
4. Gửi theo thứ tự lưu. Phiếu có `dependsOn` chỉ gửi sau khi phiếu cha có kết quả.
5. Phân loại lỗi mạng (`apiCall`):
   * `NotSent` (UnknownHost, Connect, NoRoute, TLS): chắc chắn chưa tới máy chủ, chuyển `RETRY_WAIT`.
   * `MaybeSent` (timeout, IO giữa chừng): chuyển `UNKNOWN_RESULT`, sau đó xác minh bằng `GET /receipt-operations/{id}` (404 thì gửi lại đúng payload).
6. COMMITTED: cập nhật ngay box và chỗ trong cache từ `affectedBoxes`, sau đó kéo change feed. Nếu kéo feed thất bại, phiếu vẫn là SYNCED và hiện banner "Đã đồng bộ nhưng chưa tải được tồn mới".
7. REJECTED: lỗi được gắn về từng dòng (`lineId`, `field`). Phiếu chuyển `NEEDS_ACTION`, màn hình hiển thị: đã xảy ra gì, ảnh hưởng gì (tồn không đổi), làm gì tiếp (`errorFix`).

## 4. Projection (tồn dự kiến trên máy)

`ProjectionEngine.compute(cache đã xác nhận, vị trí, phiếu PENDING_SYNC theo thứ tự lưu)`:

* **Nhập:** thêm box dự kiến và cộng 1 chỗ ở vị trí đích.
* **Xuất:** box chuyển ISSUED, trừ 1 chỗ, và box bị **khóa** (không chọn được ở phiếu khác).
* **Điều chuyển:** box đổi vị trí, chỗ ở nguồn −1 và ở đích +1, box bị khóa.
* **Hoàn:** cộng PCS chờ hoàn vào dòng xuất. Thùng gốc/thùng mới dùng 1 chỗ, gộp vào thùng có sẵn thì không dùng thêm chỗ.
* Nếu cache đã phản ánh operation (`lastOperationId` trùng), bước đó được bỏ qua để không áp dụng hai lần.

Chọn một box chỉ tồn tại *sau* phiếu chờ (ví dụ vừa nhập offline rồi xuất ngay) sẽ tạo phụ thuộc: dòng mang `afterOperationId`, phiếu mang `dependsOnOperationIds`. Máy chủ chỉ áp dụng phiếu con sau khi phiếu cha COMMITTED.

## 5. Sửa phiếu sau khi lưu

* **Chưa từng gửi** (outbox `attemptCount = 0`, đang `NONE`/`READY`): được "Chuyển về nháp". Operation cũ bị xóa và có ghi vết.
* **Đã gửi** hoặc đang chờ xác minh: không sửa được. Phiếu không bao giờ bị đổi nội dung dưới cùng `operationId`.
* **Bị từ chối:** "Tạo bản thay thế" sao chép thành nháp mới, có `operationId` mới và `replacesOperationId` trỏ về bản gốc. Box nhập và thùng mới được cấp ID mới. Mỗi bản gốc có tối đa một bản thay thế.
* **Hủy có bảo đảm** (phiếu đang chờ xác minh mà người dùng không muốn áp dụng nữa): `POST …/cancel`. Nếu máy chủ đã áp dụng trước đó, app hiển thị kết quả thật của máy chủ.

## 6. Giới hạn đã biết (ghi rõ cho người vận hành)

* **TL không thấy phiếu còn nằm trên điện thoại khác chưa gửi.** Báo cáo, đối soát và danh sách "Phiếu bị từ chối" chỉ phản ánh những gì máy chủ đã nhận. Trước khi chốt số liệu cuối ngày, nhân viên cần đồng bộ hết. Màn Đồng bộ và trang chủ có đếm phiếu chờ trên từng máy.
* Phiếu nằm trên một máy bị mất hoặc hỏng mà chưa gửi thì **không khôi phục được** từ máy chủ.
* Cache có thể cũ. Mọi màn tra cứu hiển thị mốc "dữ liệu tải lúc…". Máy chủ luôn kiểm tra lại khi commit.
* Thông báo (UC-014) được cập nhật khi mở app, khi mở màn Thông báo và khi về Trang chủ (tối đa 30 giây một lần, cần mạng). Số trên chuông là số chưa đọc trong cache; bản v1 **không có push notification**.
* Kệ bị xóa trên máy chủ được gỡ khỏi cache ở lần tải thay đổi kế tiếp (`deletedShelfIds`/`deletedLocationIds` của `/changes`). Phiếu chờ trên máy trỏ tới tầng của kệ đã xóa sẽ bị từ chối khi gửi (`LOCATION_NOT_FOUND`) và cần chọn vị trí khác. Thực tế hiếm gặp vì chỉ kệ chưa từng có hàng mới xóa được.

## 7. Chưa đo / chưa thử trên thiết bị thật

Các nội dung sau **chưa được kiểm chứng** trong lần triển khai này và cần thử nghiệm hiện trường:

* Quét QR bằng camera thật: tốc độ, ánh sáng yếu, nhãn cũ bị mờ.
* Đồng bộ trên mạng yếu hoặc chập chờn trong kho thật, và hành vi khi Android dừng WorkManager do tiết kiệm pin.
* Hiệu năng với dữ liệu lớn (hàng chục nghìn box) trên máy cấu hình thấp.
