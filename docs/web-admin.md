# Web quản trị SANOVA

Web chạy trên máy tính, dành cho **quản trị hệ thống** và **Team Leader**. App Android vẫn là nơi tác nghiệp: quét QR, lưu phiếu khi mất mạng, gửi phiếu lên máy chủ.

Web và Android dùng chung một API và một cơ sở dữ liệu PostgreSQL. Web không có cơ sở dữ liệu riêng và không đọc dữ liệu Room trên điện thoại. Vì vậy phiếu còn nằm trên điện thoại, chưa gửi lên máy chủ, sẽ không xuất hiện trên web.

```
Trình duyệt ── https://<tên-miền>/        ── Web quản trị (ASP.NET Core MVC) ──┐
                                                                                 ├─ API .NET (/api/v1) ── PostgreSQL
App Android ── https://<tên-miền>/api/v1 ───────────────────────────────────────┘
```

- Mã nguồn web nằm ở `backend/src/Sanova.Web`: ASP.NET Core MVC (.NET 10), gồm Controller, View Razor và ViewModel. Trang được dựng ở máy chủ; web gọi API qua mạng nội bộ (`http://api:8080`), không truy cập CSDL. Container `web` (cổng 8080) đứng sau Caddy.
- Thư mục `web/` (bản React trước đây) không còn được build hay deploy.
- Một tên miền phục vụ cả hai. Các đường dẫn `/api/*`, `/health/*`, `/openapi/*` đi tới API, nên app Android không phải đổi gì. Mọi đường dẫn còn lại trả về web.
- Hướng dẫn deploy nằm ở [runbook-deploy-web.md](runbook-deploy-web.md).

## 1. Vai trò và quyền

| Vai trò | Dùng web | Phạm vi |
|---|---|---|
| Quản trị hệ thống (`users.is_admin`) | Có, mọi màn hình | Quản lý sản phẩm, tài khoản, quyền và nhật ký. Ở **mọi kho đang hoạt động** được xem như `TEAM_LEADER`: xem phiếu, tồn, báo cáo, đối soát, quản lý kệ. **Không tạo được phiếu kho**, vì không có quyền `EMPLOYEE`. |
| Team Leader | Có, trừ Sản phẩm, Tài khoản, Nhật ký | Chỉ các kho được cấp vai trò `TEAM_LEADER`. Có đủ quyền như trên Android: xem mọi phiếu của kho, báo cáo, đối soát, quản lý kệ. |
| Nhân viên kho | Không. Đăng nhập web sẽ thấy thông báo "chưa được cấp quyền dùng web quản trị" | Quyền trên Android giữ nguyên: chỉ thấy phiếu của mình. |

- Máy chủ kiểm tra quyền ở **mọi request**. Việc web ẩn menu chỉ để giao diện gọn hơn, không phải lớp bảo vệ.
- Đổi quyền, khóa tài khoản hay đặt lại mật khẩu đều có hiệu lực ngay ở request kế tiếp. Với khóa tài khoản và đặt lại mật khẩu, mọi phiên đang mở bị thu hồi.
- Tài khoản quản trị nên **tách riêng** với tài khoản tác nghiệp. Người vừa quản trị vừa đi quét hàng dùng thêm một tài khoản nhân viên.

**Phiên đăng nhập web:**
- Token của API (access, refresh) nằm trong cookie phiên đã mã hóa (`sanova.auth`, HttpOnly, Secure, SameSite=Lax). Chỉ máy chủ web đọc được; trình duyệt và JavaScript không thấy token.
- Đóng trình duyệt là hết phiên. Không thao tác 12 giờ thì phải đăng nhập lại. Access token sắp hết hạn được web tự làm mới; hai tab cùng làm mới không đăng xuất nhau.
- Mọi biểu mẫu gửi dữ liệu có token chống giả mạo (CSRF). Trang có CSP chặt: chỉ chạy script và style của chính web.
- Mỗi trình duyệt có `deviceId` riêng, dạng `web-…` (cookie một năm), và hiện trong danh sách phiên với tên "Web Chrome", "Web Edge", ….
- Mỗi lần đăng nhập, kể cả từ Android, được ghi vào nhật ký hệ thống.

## 2. Ánh xạ màn hình → endpoint → quyền

| Mã | Màn hình (đường dẫn) | Endpoint | Quyền | Ghi chú |
|---|---|---|---|---|
| W01 | Đăng nhập (`/login`) | `POST /auth/login`, `/auth/refresh`, `/auth/logout`, `GET /me` | Mọi tài khoản. Web chỉ cho quản trị hoặc TL vào | Có các trạng thái: sai mật khẩu, khóa, khóa tạm (`retryAfter`), quá nhiều lần thử, mất mạng, phiên hết hạn, không có quyền web |
| W02 | Tổng quan (`/`) | `GET /warehouses/{wid}/insights/overview`, `GET /warehouses/{wid}/receipts?limit=5` | TL hoặc quản trị | Có thời điểm dữ liệu (`asOf`) và mốc (`cursor`) |
| W03 | Tồn kho (`/stock`) | `GET …/insights/stock?groupBy=…`, sau đó bấm vào dòng để mở W08 | TL hoặc quản trị | Box, PCS và chỗ chứa tách riêng. Không có ô sửa tồn. Xuất CSV theo đúng bộ lọc |
| W04 | Sản phẩm (`/products`) | `GET /admin/products` | Quản trị | Số tồn chỉ để tham khảo, không sửa được ở đây |
| W05 | Thêm/sửa sản phẩm (hộp thoại) | `POST /admin/products`, `PUT /admin/products/{id}` | Quản trị | Kiểm tra trùng mã/tiền tố/mã ngắn, quy cách là số nguyên dương, `version`, chặn đóng khi chưa lưu, xác nhận khi ngưng dùng |
| W06 | Kho và kệ (`/shelves`) | `GET …/insights/shelves`, `POST /warehouses/{wid}/shelves` | TL hoặc quản trị | Đổi kho ở thanh trên cùng (SANOVA/FBB) |
| W07 | Chi tiết kệ (`/shelves/{id}`) | `PUT /shelves/{id}`, `DELETE /shelves/{id}?version`, `POST /shelves/{id}/locations`, `PUT /locations/{id}`, `GET /locations/{id}/label` | TL hoặc quản trị | Nhãn QR dùng **đúng payload máy chủ trả về**. Không giảm được sức chứa xuống dưới mức đang dùng |
| W08 | Lô hàng và box (`/boxes`, `/boxes/{id}`) | `GET /warehouses/{wid}/boxes`, `GET /boxes/{id}`; xóa box đã chọn: `POST /receipts/bulk-deletion/preview {boxIds}`, `POST /step-up`, `POST /receipts/bulk-deletion` | TL hoặc quản trị (NV chỉ trên Android) | Có lịch sử theo phiếu. Vị trí lúc giao dịch tách khỏi vị trí hiện tại. Ô đánh dấu đầu dòng để xóa nhiều box (mục 3) |
| W09 | Phiếu kho (`/receipts`) | `GET /warehouses/{wid}/receipts`; xóa phiếu đã chọn: `POST /receipts/bulk-deletion/preview {receiptIds}`, `POST /step-up`, `POST /receipts/bulk-deletion` | TL hoặc quản trị | Hai cột riêng: truyền nhận ("Máy chủ đã nhận") và nghiệp vụ (Đã ghi nhận / Cần xử lý). Chỉ phiếu máy chủ đã có. Ô đánh dấu đầu dòng để xóa nhiều phiếu (mục 3) |
| W10 | Chi tiết phiếu (`/receipts/{id}`) | `GET /receipts/{id}`, `GET /receipts/{id}/events`, `GET …/insights/intake?operationId=` | TL hoặc quản trị | Lỗi nghiệp vụ dẫn tới box liên quan. Không có nút ép ghi nhận hay sửa phiếu |
| W11 | Đối soát (`/reconciliation`) | `GET/POST /warehouses/{wid}/reconciliations`, `GET /reconciliations/{id}`, `POST /reconciliations/{id}/save` | TL hoặc quản trị | Ghi chú không đổi tồn. Thiếu tồn đầu kỳ thì báo "Chưa đủ dữ liệu", không ghi 0 |
| W12 | Tiếp nhận thiết bị (`/intake`) | `GET …/insights/intake`, `GET …/insights/devices` | TL hoặc quản trị | Có tra cứu theo mã operation. Thẻ thiết bị gộp theo tên máy, có trạng thái Trực tuyến/Ngoại tuyến (`devices[].online`) và lần hoạt động cuối; khối thẻ tự tải lại mỗi 30 giây khi tab đang hiển thị (`GET /intake/devices`) |
| W13 | Tài khoản và quyền (`/users`) | `GET/POST /admin/users`, `PUT /admin/users/{id}`, `POST …/lock`, `POST …/password` | Quản trị | Không hiển thị mật khẩu. Các thay đổi nhạy cảm đều có hộp thoại xác nhận nêu tác động |
| W14 | Nhật ký hệ thống (`/audit`) | `GET /admin/audit` | Quản trị | Hiện trước và sau đã làm sạch. Không ghi mật khẩu, khóa ký hay token |
| W15 | Báo cáo (`/reports`) | `GET …/reports/shelf-stock`, `GET …/insights/movements` | TL hoặc quản trị | Thiếu dữ liệu nền thì báo rõ, ô để trống chứ không ghi 0. Xuất CSV |
| W16 | Thông báo (chuông ở thanh trên cùng, `/notifications`) | `GET /warehouses/{wid}/notifications?outcomesOnly=true`, `POST /notifications/read`, `POST …/notifications/read-all`, `GET /receipts/{id}/events` | TL hoặc quản trị | Mỗi phiếu một thông báo (đã ghi nhận / cần xử lý), không kèm mốc "Lưu trên điện thoại". Mở thông báo thì đánh dấu đã đọc mọi sự kiện của phiếu rồi mở chi tiết phiếu. "Đọc tất cả" chỉ đến watermark lúc tải trang. Bảng chuông còn dẫn tới số phiếu bị từ chối chưa có phiếu thay thế (W12) |

## 3. Quy tắc nghiệp vụ được giữ

- **Tồn chỉ đổi qua phiếu đã commit**, và phiếu chỉ được tạo từ Android. Web không có API ghi tồn, không sửa phiếu đã ghi nhận, không ép ghi nhận phiếu bị từ chối.
- **Xóa dữ liệu** (quyết định của chủ hệ thống, 2026-12-01). Mọi thao tác dưới đây cần mã xác nhận email ([runbook-email-ses.md](runbook-email-ses.md)) và được ghi nhật ký:
  - Sản phẩm, kệ, kho: chỉ xóa khi chưa từng có box hay phiếu. Đã dùng thì vẫn dùng **Ngưng sử dụng**.
  - Phiếu bị từ chối: xóa ngay, không đổi tồn.
  - Phiếu đã ghi nhận: chỉ **hoàn tác** được khi không còn phiếu nào sau nó chạm tới box của nó. Tồn, vị trí và chỗ chứa trở lại như trước phiếu; box do phiếu tạo bị xóa. Muốn xóa một box thì hoàn tác phiếu đã tạo ra box đó.
  - **Xóa nhiều phiếu hoặc nhiều box một lần** (trang Phiếu kho, trang Lô hàng và box). Đánh dấu ô ở đầu dòng, hoặc ô ở đầu bảng để chọn cả trang, rồi bấm **Xóa phiếu đã chọn** hay **Xóa box đã chọn**.
    - Hộp thoại cho xem trước kết quả mà máy chủ đã chạy thử rồi hoàn lại: phiếu nào bị xóa hay hoàn tác, box nào bị xóa hay khôi phục, phiếu nào được giữ lại và vì sao.
    - Máy chủ xử lý từ phiếu mới nhất trở về trước, theo đúng quy tắc của xóa từng phiếu. Vì vậy, chọn cả phiếu nhập lẫn các phiếu sau nó trên cùng box thì xóa được trong một lần.
    - Phiếu vẫn bị chặn thì được giữ lại; các phiếu khác vẫn được xóa.
    - Xóa box nghĩa là hoàn tác mọi phiếu đã ghi nhận trên box đó. Hoàn tác phiếu nhập sẽ xóa mọi box do phiếu ấy tạo, kể cả box không được chọn.
    - Mỗi lần tối đa 200 phiếu, và chỉ cần một mã xác nhận cho cả tập phiếu. Mã chỉ dùng được cho đúng tập đã xem trước; tập phiếu đổi thì phải xin mã mới. Nhật ký ghi `BULK_DELETE` cho cả lần xóa và `UNDO`/`DELETE` cho từng phiếu.
  - **Dọn sạch dữ liệu một kho** (trang Quản lý kho): xóa mọi phiếu, box và lịch sử; giữ danh mục và tài khoản. Phải gõ lại mã kho.
  - Sổ chuyển động vẫn chặn sửa/xóa bằng trigger. Chỉ hai thao tác hoàn tác và dọn kho được vượt qua, trong đúng giao dịch của chúng.
  - Điện thoại tự gỡ box, phiếu và sản phẩm đã xóa ở lần đồng bộ kế tiếp; sau khi dọn kho, điện thoại tải lại toàn bộ dữ liệu kho.
- **Mã xác nhận email** còn bắt buộc khi đặt mật khẩu tạm và khi khóa/mở khóa tài khoản.
- **Quy cách sản phẩm:**
  - Sửa quy cách không làm đổi `pack_size_snapshot` của box hay phiếu cũ (có test kiểm chứng).
  - Mã sản phẩm, tiền tố box và mã ngắn không đổi được sau khi tạo, vì đã in trên QR/box và Android dùng để nhận diện.
- **Ngưng dùng sản phẩm** chỉ chặn nhập mới. Box đang tồn vẫn xuất, điều chuyển và hoàn bình thường.
- **Kệ:**
  - Kệ còn hàng không ngưng dùng được.
  - Kệ đã có phiếu không xóa được.
  - Sức chứa không giảm được xuống dưới mức đang dùng.
  - Các thay đổi kệ tới Android qua change feed ở lần đồng bộ kế tiếp.
- **Thiếu dữ liệu là `null`, không bao giờ là 0**: trong báo cáo, đối soát, các ngày trước mốc sổ và tệp CSV (ô trống).
- **Ngày nghiệp vụ** theo múi giờ của kho (`Asia/Manila`). Chân trang ghi rõ khi múi giờ máy người dùng khác múi giờ kho.
- **Xuất CSV:**
  - Lấy cùng bộ lọc và cùng quyền như màn hình. Dữ liệu tải qua API, nên máy chủ vẫn kiểm tra quyền.
  - Tối đa 5.000 dòng mỗi lần. Khi bị cắt, dòng đầu tệp ghi rõ.
  - Tệp có BOM UTF-8 để Excel đọc đúng tiếng Việt, và chặn công thức (CSV injection).

## 4. Đồng bộ với app Android

| Thay đổi trên web | Android thấy khi nào |
|---|---|
| Thêm/sửa/ngưng dùng sản phẩm | Lần đồng bộ kế tiếp: mỗi trang change feed đều kèm danh mục sản phẩm đầy đủ |
| Thêm/sửa/ngưng dùng/xóa kệ, tầng | Lần đồng bộ kế tiếp (change feed và tombstone) |
| Khóa tài khoản, đặt lại mật khẩu | Ngay lập tức: request kế tiếp trả 401. Phiếu chờ gửi trên điện thoại vẫn còn trên máy |
| Đổi vai trò theo kho | Quyền trên máy chủ đổi ngay. App hiển thị vai trò mới sau khi đăng nhập lại hoặc làm mới phiên |
| Đọc thông báo | Trạng thái đọc lưu theo từng người xem trên máy chủ. Cùng tài khoản trên app thấy đã đọc ở lần tải thông báo kế tiếp |

- APK hiện tại **không cần build lại**. API chỉ thêm endpoint và thêm trường `user.isAdmin`; app bỏ qua trường lạ (`ignoreUnknownKeys`).
- Nếu tài khoản quản trị đăng nhập app Android, app thấy mọi kho với vai trò Team Leader: xem được báo cáo và kệ, không tạo được phiếu.

## 5. Giới hạn hiện tại

- **Ảnh sản phẩm** lấy từ bộ ảnh box SANOVA đã duyệt (8 mùi, `backend/src/Sanova.Web/wwwroot/img/products`). Sản phẩm mới hiện ký hiệu chung. Chưa có chức năng tải ảnh lên.
- **Màn Tiếp nhận thiết bị:**
  - Không biết phiếu nào đang nằm trên điện thoại.
  - "Lần làm mới phiên" chỉ là thời điểm đăng nhập hoặc làm mới token gần nhất.
  - Phiếu không lưu theo thiết bị, nên web hiển thị người gửi, không hiển thị máy gửi.
- **Chưa có:**
  - Quên mật khẩu tự phục vụ: quản trị đặt mật khẩu tạm trên web, hoặc dùng CLI `reset-password`.
  - Quản lý danh sách kho: SANOVA/FBB tạo bằng CLI.
  - Tạo phiếu trên web.
  - Thông báo đẩy: chuông cập nhật khi chuyển trang (số chưa đọc giữ tối đa 30 giây), không tự làm mới khi đang đứng yên ở một trang.
- **Tìm kiếm ở thanh trên cùng** tìm theo mã box hoặc mã sản phẩm (endpoint tra cứu box).
