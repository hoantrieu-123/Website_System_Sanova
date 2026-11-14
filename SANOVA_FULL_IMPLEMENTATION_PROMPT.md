# PROMPT TRIỂN KHAI PHẦN MỀM KHO SANOVA

> Cách dùng: gửi toàn bộ nội dung từ mục 1 trở đi cho AI lập trình, kèm mockup PDF, kịch bản use case, bộ Material và các file dữ liệu. Nếu có code Android/backend đang làm, gửi cả repository. Đây là đặc tả triển khai đề xuất sau rà soát ngày 14/11/2026; các mặc định bổ sung được đánh dấu, không phải mọi mục đều đã có sẵn trong tài liệu gốc.
>
> Phạm vi hoàn chỉnh của prompt: **Android + backend API + PostgreSQL + chuyển đổi dữ liệu + kiểm thử + tài liệu chạy thử**, bám các màn hình và 13 use case hiện hành, bổ sung chức năng thông báo đã có mockup. Website chưa có mockup/đặc tả riêng trong bộ tài liệu này; không tự mở rộng thành một dự án web mới. API phải dùng được cho một website sau này.

## 1. Vai trò, mục tiêu và cách làm việc

Bạn là kỹ sư phụ trách triển khai toàn bộ phần mềm quản lý kho SANOVA. Hãy xây dựng một ứng dụng có thể build, cài đặt, chạy với backend thật và dữ liệu được lưu bền vững. Bám sát phong cách mockup hiện có; sửa các điểm nghiệp vụ mâu thuẫn theo quy tắc bên dưới.

Không dừng ở kế hoạch, scaffold, ảnh giao diện, dữ liệu giả hoặc các hàm TODO. Triển khai theo từng phần chạy được, nối giao diện tới logic, cơ sở dữ liệu và API thật, chạy kiểm tra phù hợp rồi tiếp tục đến hết phạm vi.

Trước khi sửa code:

1. Đọc toàn bộ tài liệu đầu vào và hướng dẫn repository.
2. Kiểm tra công nghệ, module, luồng đang chạy, schema, build và test hiện có.
3. Giữ phần đã đúng. Nếu repository đang dùng Android Views/XML hoặc backend khác vẫn phù hợp, không tự viết lại toàn bộ chỉ để theo một stack mới.
4. Lập danh sách ngắn mâu thuẫn, mặc định sẽ áp dụng và ảnh hưởng. Ghi trong `docs/decisions.md`, không trình bày giả định như yêu cầu đã được chủ dự án phê duyệt.
5. Không sửa/xóa các file gốc Excel, Word, PDF; sử dụng bản sao/staging để xử lý dữ liệu.
6. Báo tiến độ theo kết quả đã kiểm tra, giới hạn còn lại và việc tiếp theo. Không tuyên bố camera, đồng bộ hay hiệu năng đã đạt khi chưa thử.

Không thao tác trên Figma. Tài liệu thiết kế dùng để triển khai trong code.

## 2. Đầu vào và thứ tự ưu tiên

Đọc các file sau khi chúng được cung cấp:

- `Sanova Final MockUp.pdf`.
- `Kich_ban_Use_Case_SANOVA_New(2).docx`.
- `SANOVA_MATERIAL_DESIGN_GUIDELINES.md` hoặc bản cùng nội dung có hậu tố `(3)`.
- `SANOVA_MOCKUP_REVIEW.md` và `SANOVA_SCREEN_COVERAGE.csv` nếu có trong gói bàn giao.
- `Sanova_QuanLy_Ke_TonKho_v4(8).xlsx`.
- `FBBranding_QuanLy_Ke_TonKho_v4(1).xlsx`.
- `PRE_PACKING_MANAGEMENT(1).xlsx`.
- `CHECK_PRE_PACKING(1).xlsx`.
- `Quản lý- WMS - Khảo sát(1).xlsx`.
- `SANOVA_Nhan_Box.xlsx`.

Ưu tiên tính đúng nghiệp vụ và quyền, tiếp đến khả năng đọc/thao tác, hành vi Material rồi bố cục thương hiệu. Bố cục PDF là nguồn tham chiếu hình ảnh; không copy các số liệu minh họa thành quy tắc hoặc dữ liệu thật.

Kịch bản New(2) thay cho New(1). Bộ Material có vài điểm nghiệp vụ còn mở; dùng các mặc định rõ ràng ở mục 4, ghi lại để xác nhận trước vận hành thật. Nếu thiếu một tài liệu, ghi rõ phần nào chưa đối chiếu được, tiếp tục phần độc lập; không bịa nội dung của file chưa đọc.

Mã M001–M122/D01–D08 là mã đánh dấu trong bản đánh giá và phụ lục, không phải Figma node ID. Nếu không có phụ lục, nhận diện bằng tên màn hình, vai trò và nhóm chức năng trong PDF.

## 3. Phạm vi nghiệp vụ và các nguyên tắc không được làm sai

### 3.1. Bối cảnh

- Kho SANOVA quản lý nước hoa theo box, sản phẩm, lô/đợt nhận, kệ và tầng/vị trí.
- Có tám mùi: LEMONGRASS, PEACH, OCEAN, LAVENDER, VANI, MELON, GENTLEMAN, MOTION.
- SANOVA và FB Branding là hai kho logic; có thể cùng không gian vật lý nhưng tách kệ, quyền và số liệu.
- Thiết kế để dùng nhiều điện thoại Android với mạng chập chờn. Khảo sát hiện có tám điện thoại, không lấy số này làm giới hạn cứng số tài khoản.
- Kho vận hành ở Manila: business timezone mặc định `Asia/Manila`. Giao diện hỗ trợ tiếng Việt và tiếng Anh; mã sản phẩm/box không dịch.

### 3.2. Định nghĩa

| Khái niệm | Quy tắc |
| --- | --- |
| Box | Một thùng/bao gói vật lý có định danh; số đuôi mã là thứ tự, không phải số PCS |
| Quy cách | Số PCS chuẩn của box tại lần nhận/đóng gói, lưu snapshot; mặc định sản phẩm chỉ hỗ trợ nhập |
| PCS thực tế | Lượng thực sự được nhận/giao/trả; không luôn bằng quy cách nếu thùng không đầy |
| Chỗ box | Sức chứa theo số thùng vật lý ở vị trí; không phải PCS/box |
| Nhập kho | Xác nhận hàng đã được đưa lên kệ, tạo box mới và lượng thực nhập |
| Xuất kho | Giao hàng từ kệ cho Pre-Packing hoặc bộ phận đóng gói lẻ được cấu hình; chưa phải giao khách/courier |
| Điều chuyển | Đổi vị trí giữa hai vị trí trong cùng kho logic; không đổi tổng PCS của kho |
| Hoàn hàng | Nhận lại hàng đã giao cho bộ phận, có liên kết lần xuất và lượng còn được hoàn |
| Đối soát | So sánh số dư, phiếu và lịch sử cập nhật; lưu nguyên nhân/ghi chú; không nhập số đếm kiểm kê để ghi đè tồn |
| Tồn trên kệ | Số lượng từ các nghiệp vụ đã được máy chủ chấp nhận tại các vị trí trên kệ |
| Phiếu trên thiết bị | Nháp/phiếu chưa có xác nhận, gắn tài khoản và thiết bị; không tự là dữ liệu mọi người đã thấy |

Không thêm vào bản đầu: duyệt phiếu bởi quản lý, kiểm kê vật lý, IQC/quarantine, bán hàng, đơn sàn, thanh toán, quản lý tài xế, cross-warehouse transfer, BOM/đóng combo và giao courier. Những phần này chỉ có điểm mở rộng trong model/API khi hợp lý, không hiện nút chức năng chưa triển khai.

### 3.3. Quy tắc số lượng

- Số box/PCS là số nguyên. Không chấp nhận âm, số thập phân hoặc quá giới hạn dữ liệu.
- Một dòng đầy: `actualPcs = packSizeSnapshot`.
- Nhóm N box đầy: `totalPcs = N × packSizeSnapshot`.
- Có nhiều quy cách: `totalPcs = SUM(actualPcs của các dòng)`, không dùng một quy cách mới nhân cho toàn bộ lịch sử.
- Dòng lẻ là một dòng riêng có lượng PCS thực tế. Không nhân PCS lẻ của nhóm vào mỗi box.
- Sức chứa tính bằng số container vật lý riêng biệt đang trên kệ. Box có 12/48 PCS vẫn chiếm một chỗ.
- Gộp thêm PCS vào một container đã có không tăng số chỗ, nhưng phải cùng sản phẩm/lô phù hợp và không vượt sức chứa vật lý đã quy định.
- Tồn chính thức không đổi khi mới quét, xem trước, sinh dòng, lưu nháp hoặc lưu phiếu chờ.

## 4. Các mâu thuẫn đã nhận diện và mặc định triển khai

Các mục Dxx dưới đây là quyết định đề xuất để code có hành vi nhất quán. Ghi vào tài liệu quyết định và cho cấu hình khi cần; xác nhận với chủ dự án trước dùng dữ liệu thật.

| ID | Mặc định áp dụng |
| --- | --- |
| D01 | Theo UC-013 mới: **nhân viên kho tự chọn và đồng bộ phiếu của mình**. TL không duyệt hay gửi thay mặc định |
| D02 | Luồng hoàn thông thường chỉ nhận hàng đã kiểm tra đủ điều kiện lên kệ. Bỏ “Chờ kiểm tra” khỏi các phiếu hoàn thông thường, kể cả chi tiết đã đồng bộ; không tạo một quy trình QC không có use case |
| D03 | Hoàn phải tham chiếu dòng xuất. Tổng hoàn của dòng không vượt lượng đã giao; dùng mã box thực, không sinh box nguyên giả định bằng một khoảng số |
| D04 | Hàng lẻ cần xác định container nhận. Mặc định dùng thùng gốc nếu thùng đó chưa đang ở một vị trí khác; nếu nhập vào thùng khác thì thùng nhận có mã riêng và liên kết nguồn. Cách tách/gộp phải được xác nhận vận hành trước dùng thật |
| D05 | Ghi chú hỏng chỉ là ghi chú; không phân tích số trong câu để tự trừ tồn. Lượng đủ điều kiện nhập do nhân viên nhập/xác nhận bằng trường actualPcs; hàng không đủ điều kiện phải được tách xử lý trước khi vào luồng nhập/hoàn thông thường |
| D06 | Tồn/báo cáo trong bản đầu là **tồn trên kệ**, không tuyên bố thay thế toàn bộ tồn Pre-Packing/đơn sàn/POS |
| D07 | NV chỉ xem phiếu riêng. TL xem phiếu/sự kiện máy chủ đã nhận trong kho được cấp; không nhìn thấy nháp chưa rời máy người khác |
| D08 | Vị trí cấu hình danh sách mùi được phép khi kho sử dụng kệ theo mùi. Không hardcode mỗi kệ bốn tầng; lấy danh mục thực tế |
| D09 | Chờ xác minh là trạng thái truyền gửi chưa rõ kết quả, không phải bằng chứng thất bại hay một lần nhập/xuất mới |
| D10 | Nền tảng offline dùng phiên đã cấp hợp lệ; thời hạn mặc định đề xuất 24 giờ, cấu hình được. Hết hạn phải online; không cho đăng nhập offline lần đầu |
| D11 | Alias VANI/VANILLA và GENTLEMAN/GENTLEMENT được map rõ bằng danh mục. Tiền tố box và mã gõ nhanh là hai bộ mã khác nhau |
| D12 | Thông báo là phần mở rộng được đặc tả thành UC-014, giữ nguyên số UC-001–013 hiện có |

Nếu nghiệp vụ thực tế yêu cầu hàng hoàn chưa kiểm tra hoặc tách một box thành nhiều container, cập nhật đặc tả và các ca kiểm thử liên quan. Không âm thầm coi badge là đủ để giải quyết quy trình.

## 5. Stack và kiến trúc

Nếu có repository, ưu tiên bảo toàn stack đang hoạt động và chứng minh nó đáp ứng offline, giao dịch và mockup. Nếu bắt đầu mới, dùng phương án mặc định:

### Android

- Kotlin, Jetpack Compose Material 3.
- MVVM, state một chiều, Repository; domain use case riêng cho luật có giá trị, tránh tách lớp hình thức.
- Room cho cache, nháp, phiếu và outbox; Coroutines/Flow.
- WorkManager cho công việc bền vững đã được người dùng cho phép gửi.
- CameraX và **ML Kit barcode bản bundled** để model có sẵn khi quét offline; cấu hình quét QR phù hợp, không phải tải model lần đầu tại kho.
- Retrofit/OkHttp hoặc client tương đương trong repository.
- DataStore cho thiết lập nhỏ; Android Keystore cho khóa bảo vệ thông tin nhạy cảm.
- Dependency injection bằng Hilt nếu bắt đầu mới; giữ giải pháp DI hiện có nếu phù hợp.
- Navigation theo quyền, thư viện phiên bản ổn định tương thích; dùng version catalog/lock khi phù hợp.
- Nếu code hiện tại là Views/XML, sử dụng Material Components và ViewModel/Room với cùng nghiệp vụ; không trộn thêm Compose chỉ để đổi hình thức.

### Backend

- Nếu tạo mới: ASP.NET Core Web API trên **.NET 10 LTS**, EF Core và PostgreSQL qua provider tương thích.
- Kiến trúc ứng dụng một khối theo module: Identity, Catalog, Inventory, Receipts/Sync, Notifications, Reconciliation/Reports, Migration.
- PostgreSQL phiên bản còn hỗ trợ, pin tag cụ thể sau kiểm tra tương thích. Không dùng tag `latest` trôi nổi.
- OpenAPI mô tả DTO, enum, lỗi, phân trang và idempotency.
- Docker Compose cho API + database trong môi trường phát triển/chạy thử; migration có version, seed riêng cho demo.
- Background outbox trong cùng database nếu cần xuất sự kiện sau commit. Không cần microservices, Kafka, Redis hay Kubernetes cho phạm vi này.

### Quy tắc kiến trúc

- UI không gọi DAO/API trực tiếp và không tự tính lại quy tắc tồn ở nhiều màn.
- Repository đưa dữ liệu đọc từ Room tới ViewModel; kết quả máy chủ cập nhật cache rồi UI phản ứng.
- **Máy chủ là nguồn xác nhận tồn chính thức**. Room là nguồn đọc của UI và lưu cục bộ, không có nghĩa điện thoại tự quyết định tồn chính thức.
- Tách cache đã xác nhận và phiếu/dự kiến cục bộ.
- Không cho client ghi thẳng bảng stock hoặc gọi một API “set tồn” để sửa chênh lệch.
- Cấu hình base URL theo môi trường; không hardcode IP cá nhân, mật khẩu hoặc token.
- Chọn minSdk/targetSdk sau khi kiểm tra thiết bị và công cụ build. Mặc định đề xuất minSdk 24 nếu không có ràng buộc khác; targetSdk theo yêu cầu phát hành hiện hành. Không đoán phiên bản AGP/Kotlin/SDK rồi tuyên bố đã build.

## 6. Vai trò, phạm vi dữ liệu và bảo mật

| Chức năng | Nhân viên kho | Team Leader |
| --- | --- | --- |
| Đăng nhập, tài khoản, chọn kho được cấp | Có | Có |
| Tra cứu box/sản phẩm/vị trí | Trong kho được cấp | Trong kho phụ trách |
| Quét QR và nhập mã | Trong nghiệp vụ được cấp | Cho chức năng đọc/tra cứu được cấp |
| Nhập/xuất/điều chuyển/hoàn | Có | Không mặc định |
| Lưu nháp, quản lý phiếu trên máy | Của tài khoản đang mở | Không xem nháp riêng NV |
| Đồng bộ cập nhật tồn | Phiếu của chính mình | Không gửi thay mặc định |
| Lịch sử và thông báo | Phiếu/sự kiện riêng | Tất cả nhân viên trong kho được cấp, với dữ liệu máy chủ biết |
| Quản lý kệ/tầng | Không | Có, sửa khi online |
| Đối soát, báo cáo tồn | Không | Có |
| Chỉnh sửa phiếu đã được chấp nhận | Không trực tiếp | Không trực tiếp |

Thực hiện kiểm tra quyền tại API, kể cả truy cập trực tiếp bằng ID, link từ thông báo, tìm kiếm, xuất dữ liệu và file nhãn. Ẩn nút không thay kiểm tra server.

Chi tiết:

- User, quyền và kho lấy từ phiên máy chủ; không tin actorId hay role do client gửi.
- Một tài khoản có thể được gán nhiều kho; nếu chỉ một kho thì vào thẳng, nếu nhiều kho có lựa chọn rõ và đổi kho không làm lẫn queue/cache.
- Mặc định hai vai trò loại trừ theo phiên; nếu repository có đa vai trò thì chuyển vai trò rõ và tính lại quyền.
- Box là dữ liệu chung trong kho, nhưng link vào phiếu của NV khác vẫn phải tuân theo quyền phiếu. Có thể hiện sự kiện kho cần thiết mà không cấp toàn bộ chi tiết riêng.
- Dữ liệu nháp/outbox/cache nhạy cảm phân vùng theo accountId + warehouseId; không hiển thị chéo sau đăng xuất.
- Đăng xuất hủy quyền truy cập phiên hiện tại và công việc gửi dưới phiên đó; giữ bản chưa đồng bộ an toàn cho đúng người đăng nhập lại.
- Không lưu mật khẩu đăng nhập máy chủ hoặc PIN mở khóa dưới dạng đọc được. Bảo vệ token/khóa bằng cơ chế nền tảng; không ghi chúng vào log.
- Lần đầu phải online. Mở ngoại tuyến cần grant còn hiệu lực và mở khóa cục bộ hợp lệ.
- Bổ sung màn thiết lập/đổi mã mở khóa sau đăng nhập online; có xác nhận mã. Có thể dùng xác thực thiết bị khi phù hợp. Không dùng một mật khẩu giả cố định trong code.
- Hạn chế thử mở khóa sai theo cấu hình; không xóa nháp chỉ vì nhập sai.
- Quyền thu hồi ở server được áp dụng ngay khi có mạng; offline không thể bảo đảm biết ngay thay đổi từ server. Ghi đúng giới hạn này.
- Phiên hết hạn giữa lúc đồng bộ: giữ queue, yêu cầu xác thực lại; không biến mọi lỗi 401 thành lỗi hàng hóa.
- HTTPS cho môi trường thật; không tắt kiểm tra chứng chỉ. Cấu hình backup Android để tránh lộ/khôi phục nhầm database chứa nháp và token.

## 7. Cấu trúc dữ liệu tối thiểu

Thiết kế ERD, migration, ràng buộc và index trước khi triển khai giao dịch. Có thể đổi tên theo convention repository nhưng phải giữ ý nghĩa sau.

| Entity | Dữ liệu chính và ràng buộc |
| --- | --- |
| User/Employee | id UUID, employeeCode, displayName, active, thông tin xác thực riêng; mã không dùng làm mật khẩu |
| UserWarehouseRole | userId, warehouseId, role/permission; unique theo phạm vi được chọn |
| Warehouse | id, code unique, name, businessTimeZone, active, version |
| Product | id, canonicalCode, name, boxPrefix, defaultPackSize, active; alias lưu bảng riêng |
| ProductAlias | alias chuẩn hóa, ngữ cảnh BOX_PREFIX/SHORT_CODE/LEGACY_NAME, productId; chống mapping mơ hồ |
| Shelf | id, warehouseId, code, name, active, version; unique warehouseId+code |
| Location | id, shelfId, tierCode/name, displayCode, capacitySlots, active, version; unique shelfId+tierCode |
| LocationProductRule | locationId, productId; allowlist khi được cấu hình; không suy diễn từ một dòng minh họa |
| Batch/Lot | id, warehouseId, productId, receivedDate, externalBatchCode nullable, expiryDate nullable, source; cùng ngày chưa chắc cùng lô |
| Box/Container | id UUID, warehouseId, boxCode, productId, batchId, packSizeSnapshot, origin/reference, active; code không dùng lại cho thùng mới |
| BoxState | boxId unique, currentLocationId nullable, onShelfPcs, physicalState/area, version, lastMovementOperationId; một box có tối đa một vị trí hiện tại |
| Receipt | id UUID, clientReceiptId, serverDisplayNumber, localDisplayNumber, warehouseId, type, creatorId, businessDate, clientCreatedAt, serverReceivedAt, committedAt, businessStatus, replacesReceiptId nullable, reason |
| ReceiptLine | id UUID, receiptId, groupId, productId, boxId/newBoxIdentity, batchId, sourceLocationId/destinationLocationId nullable, packSizeSnapshot, actualPcs, originalIssueLineId nullable, sourceBoxReferenceId nullable, note |
| ReturnAllocation | returnLineId, issueLineId, sourceBoxId, destinationContainerId, returnedPcs; số hoàn được khóa và kiểm tra tổng tại server |
| StockMovement | id, operationId, receiptId, lineId, boxId, locationId, deltaPcs, kind, businessDate, committedAt, warehouseId; chỉ ghi nối tiếp, không sửa lịch sử |
| InventoryBalance | boxId/locationId hoặc projection tương đương, qtyPcs, version; cập nhật cùng transaction với movement; không nhập tay |
| LocationOccupancy | locationId, occupiedSlots, version; khóa khi tăng/giảm chỗ để chống vượt sức chứa do nhiều máy |
| SyncOperation | operationId UUID unique, ownerId, warehouseId, payloadHash, immutablePayload/references, result COMMITTED/REJECTED, response, server times; kết quả dùng cho idempotency |
| ClientOutbox (Room) | operationId, receiptId, payload JSON/version/hash, transportState, selectedForSync, attemptCount, lastAttemptAt, lastError, dependsOnOperationIds; lưu bền vững |
| SyncBatch/Attempt | đợt gửi, danh sách operation, kết quả từng phiếu và thời gian; đợt không thay thế transaction của từng phiếu |
| ReceiptEvent/Notification | eventId, receiptId/operationId, eventType, statusVersion, actorId, serverAt/clientReportedAt, mô tả; unique để chống trùng |
| NotificationRead | eventId+viewerId unique, readAt; người này đọc không làm người kia thành đã đọc |
| ReconciliationRun/Item | phạm vi, snapshot/version, tồn tham chiếu, tồn tính, kết luận, dòng nguồn; ghi chú nguyên nhân, người lưu, thời điểm; không cập nhật tồn |
| ImportBatch/ImportRow | checksum nguồn, sheet/cell/row, raw values, mapping, errors, accepted status, idempotency key và chứng cứ cutover |

Lưu ý bắt buộc:

- Room cần thêm Draft/ReceiptGroup, danh mục/cache và sync cursor theo từng phạm vi. Không chỉ lưu form trong remember/SavedStateHandle.
- Mọi khóa giao dịch dùng UUID hoặc định danh chống trùng tương đương, không dùng `NK-1311-004` làm khóa duy nhất.
- Mã hiển thị phiếu phải không trùng khi nhiều người tạo offline; dùng số tạm gắn thiết bị/ngẫu nhiên, sau đó số máy chủ có kho/năm/sequence. Giữ liên kết số tạm để tra cứu.
- Mã box unique theo kho logic và không tái sử dụng trong vòng đời. Nếu chuyển kho tương lai, cần quy tắc global identity riêng; không làm như một điều chuyển kệ.
- Không dùng receivedDate làm khóa lô duy nhất; ngày nhập lô, ngày lên kệ, ngày lập phiếu và ngày đồng bộ là các trường khác nhau.
- Lưu instants UTC; businessDate là ngày kho. Xử lý Excel 1900/1904 date system có kiểm tra, không xem số serial là Unix timestamp.
- Không hardcode tồn vào thuộc tính Product; Product không có một con số tồn cập nhật tùy ý.
- Đặt check constraints/index/FK cho qty không âm, packSize > 0, capacity >= 0 và code uniqueness. Capacity race cần khóa giao dịch; một check constraint đơn giản không thay thế kiểm tra tổng nhiều dòng.
- Snapshot tên/mã/vị trí/quy cách cần giữ để phiếu cũ không bị thay nội dung khi sửa danh mục. ID vẫn là liên kết chính.
- Nếu expiry chưa có dữ liệu, để nullable và báo thiếu; không tự tạo hạn dùng hoặc gọi sắp xếp theo ngày nhận là FEFO.

## 8. Mã sản phẩm, QR và sinh dải box

### 8.1. Danh mục mã

| Sản phẩm chuẩn | Tiền tố box | Mã gõ nhanh |
| --- | --- | --- |
| LEMONGRASS | LE | G |
| PEACH | PE | P |
| OCEAN | OC | O |
| LAVENDER | LA | L |
| VANI | VA | V |
| MELON | ME | M |
| GENTLEMAN | GE | GT |
| MOTION | MO | MT |

Alias tên: Vanilla → VANI; Gentlement → GENTLEMAN; các alias khác chỉ thêm khi có mapping nguồn rõ. Không dùng mã gõ nhanh G để suy ra box G001 khi tiền tố thật là LE.

### 8.2. Parser QR

Hỗ trợ tối thiểu:

1. Mã box thuần như `LA040`.
2. QR cũ dạng ba dòng:

```text
STT: 0001
LAVENDER LA001
Date: 07/11/2026
```

3. QR mới có phiên bản/type rõ, ví dụ JSON nhỏ chứa `v`, `type`, `warehouseId`, `boxId`, `code` hoặc `locationId`.

Quy tắc:

- Có kết quả typed: ProductIdentity, BoxCode, BoxIdentity, LocationIdentity, LegacyBoxLabel, Invalid; không tự điền mọi văn bản vào một ô.
- Trường Sản phẩm có thể nhận QR sản phẩm hoặc suy ra sản phẩm từ nhãn box đã được kiểm tra; mã box đầu nhận nhãn box; trường Vị trí chỉ nhận mã vị trí. Định nghĩa bảng loại mã được chấp nhận cho từng trường, tránh từ chối nhãn box hợp lệ khi mục đích là lấy sản phẩm của box.
- QR vị trí tham chiếu ID vị trí ổn định; không nhét tồn hiện tại/chỗ trống vào QR in.
- Nội dung từ nhãn cũ chỉ là thông tin ứng viên. Xác nhận theo danh mục/cache/DB và kho hiện tại, không tin vị trí/quantity do nhãn tự khai.
- Không mở URL, tải script hay chạy nội dung trong QR. Giới hạn độ dài, kiểm tra ký tự, xử lý whitespace/case an toàn.
- Mã mơ hồ hoặc trùng giữa các lô/nguồn phải yêu cầu đối chiếu; không tự chọn một box đầu tiên.
- Quét mới khi nhập không đòi box đã có trong cache. Xuất/điều chuyển đòi box tồn tại và đúng trạng thái; hoàn tra về issue line.
- Một mã trong nhiều frame camera chỉ thêm một lần. Rung/âm tùy cấu hình; luôn có phản hồi nhìn thấy.
- Camera thiếu quyền vẫn nhập tay; chỉ xin quyền khi mở quét.
- Có đèn pin bật/tắt, trạng thái thiết bị không có flash, camera lỗi; dừng analyzer khi mở dialog/sheet.
- Tạo QR/nhãn bằng thư viện cục bộ, không phụ thuộc công thức IMAGE hay dịch vụ QR ngoài mạng.

### 8.3. Sinh chi tiết nhập

Input nhóm: product, batch/receivedDate, shelvedDate, packSize, location, firstBoxCode, boxCount và lý do.

- Tách prefix và số thứ tự; prefix phải đúng sản phẩm.
- BoxCount > 0; giới hạn số dòng mỗi phiếu theo cấu hình.
- Mã cuối = số đầu + boxCount − 1.
- Giữ tối thiểu độ đệm ba chữ số theo danh mục; hỗ trợ chuyển từ 999 sang 1000 trong phạm vi 1–9999 của quy tắc hiện tại.
- Chuẩn hóa số đệm để không cho LA0001 và LA001 âm thầm trở thành hai thùng mới khác nhau; lưu alias mã in nếu cần.
- Ví dụ `LA040 + 4` tạo LA040, LA041, LA042, LA043; mỗi dòng một box đầy 48 PCS → 192 PCS.
- Ví dụ tổng quát `C020 + 20` kết thúc C039, không phải C040. Prefix C chỉ là ví dụ tính, không nằm trong danh mục SANOVA hiện hành.
- Preview dải mã, số dòng, tổng PCS và chỗ dự kiến trước Sinh chi tiết.
- Kiểm tra toàn dải với cache, nháp/phiếu chờ cùng máy và máy chủ khi online; server kiểm tra lại lúc commit.
- Nếu trùng một mã, thông báo mã nào và chặn nhóm; không lặng lẽ bỏ mã, tăng N, ghi đè hoặc đổi sản phẩm.
- Sinh lại phải thay thế nhóm tương ứng sau xác nhận khi cần, không nhân đôi nhóm đã tạo.
- Chỉ sao chép thuộc tính thực sự chung. Một dòng ngoại lệ có actualPcs riêng.
- Xuất/điều chuyển/hoàn tạo chi tiết từ box/issue line thực đã chọn. Nếu có nhập dải mã để hỗ trợ chọn, phải resolve và kiểm tra từng mã tồn tại; không tạo box mới.

## 9. Trạng thái phiếu và quy tắc đồng bộ

### 9.1. Tách trạng thái nghiệp vụ và truyền gửi

| Trạng thái nghiệp vụ | Hiển thị | Ảnh hưởng tồn |
| --- | --- | --- |
| DRAFT | Nháp | Không đổi |
| PENDING_SYNC | Chờ đồng bộ | Chưa có xác nhận áp dụng |
| SYNCED | Đã đồng bộ | Máy chủ đã commit toàn phiếu |
| NEEDS_ACTION | Cần xử lý | Máy chủ đã kết luận từ chối phiếu này; không áp dụng dòng nào |

Trạng thái truyền gửi riêng: READY, SENDING, UNKNOWN_RESULT, RETRY_WAIT nếu cần. UNKNOWN_RESULT hiển thị “Chờ xác minh”; tồn chính thức của lần gửi **chưa kết luận trên thiết bị**, không tự khẳng định chưa thay đổi ở server.

- Nháp sửa được; lưu nháp chịu được app bị đóng.
- Phiếu hoàn tất lưu PENDING_SYNC trong Room bằng một transaction cùng các dòng và outbox.
- Chưa từng gửi: có thể chuyển về nháp theo quyền, bỏ lịch gửi, tạo operation mới khi hoàn tất lại; lưu vết việc thu hồi local operation.
- Đã bắt đầu gửi: khóa payload của operation. Không sửa rồi gửi lại bằng cùng operationId.
- SYNCED chỉ đọc. Không xóa/sửa trực tiếp tồn hay nội dung phiếu.
- NEEDS_ACTION giữ lỗi/dòng nguyên nhân. Muốn đổi nội dung, tạo phiếu mới liên kết phiếu bị từ chối, operationId mới.
- Chỉ tạo bản thay thế để áp dụng lại khi bản gốc đã được xác nhận **REJECTED hoặc đã hủy có bảo đảm không thể commit về sau**. Biết bản gốc COMMITTED không có nghĩa được gửi thêm một phiếu tương đương. Sửa phiếu đã commit cần quy trình điều chỉnh/reversal riêng ngoài phạm vi bản đầu.
- UNKNOWN_RESULT không được xóa, đổi payload hay tạo bản sao để gửi lại.

### 9.2. Idempotency và transaction phía server

Mỗi lần gửi dùng operationId UUID ổn định và payloadHash của payload chuẩn hóa. Khóa idempotency không phải số phiếu hiển thị.

Trình tự:

1. Xác thực tài khoản, quyền thao tác và kho.
2. Kiểm tra operationId thuộc đúng chủ thể; cùng ID + cùng payload trả kết quả đã có, không cập nhật tồn lần nữa.
3. Cùng ID nhưng payload khác trả lỗi `IDEMPOTENCY_PAYLOAD_MISMATCH`.
4. Bắt đầu transaction; khóa các box, dòng xuất có hoàn và location cần thay đổi theo thứ tự ổn định.
5. Kiểm tra mọi dòng, số lượng, quyền, nguồn/đích, phiên bản, capacity và phụ thuộc.
6. Ghi receipt/lines, movements, balances, occupancy, idempotency result và sự kiện/outbox trong cùng ranh giới commit phù hợp.
7. Toàn bộ một phiếu thành công hoặc không dòng nào đổi tồn. Trả kết quả cuối cùng và committedAt/version.
8. Phiếu bị từ chối cũng cần có kết quả bền vững cho cùng operationId; rollback biến động tồn nhưng không làm mất khả năng xác định kết quả REJECTED.

Chống race: hai máy xuất cùng box, nhận vào chỗ cuối cùng của tầng hoặc hoàn cùng phần còn lại đều không được vượt tồn/capacity/return allowance. Không dùng kiểm tra trước ngoài transaction rồi tin rằng dữ liệu chưa đổi. Không dùng last-write-wins để giải quyết tồn.

Một đợt nhiều phiếu có thể có kết quả khác nhau. Không commit một nửa dòng trong cùng phiếu và gọi là thành công.

### 9.3. Timeout, retry và xác minh

- Mất mạng trước gửi: giữ READY/PENDING, không nói máy chủ từ chối.
- Mất phản hồi sau gửi: UNKNOWN_RESULT, giữ nguyên ID/hash/payload.
- Kiểm tra `GET operation result`; nếu COMMITTED, cập nhật local SYNCED và cache; nếu REJECTED, NEEDS_ACTION.
- Nếu kết quả NOT_FOUND/đang xử lý, chưa đủ căn cứ để tạo thay thế: request cũ có thể đang chạy. Gửi lại đúng ID/payload hoặc tiếp tục xác minh theo contract.
- Retry lỗi tạm thời với backoff, có giới hạn hợp lý; lỗi nghiệp vụ không retry vô hạn.
- Chỉ có một worker gửi cho cùng account/warehouse; enqueue unique work và khóa outbox bền vững.
- Tiến trình bị kill ở SENDING phải được phục hồi theo hướng xác minh, không giả định request chưa gửi.
- Không xóa outbox trước khi có kết quả cuối cùng. Lưu audit/idempotency đủ lâu để thiết bị offline quay lại không tạo giao dịch lặp; bản đầu không tự purge operation đã commit.
- Cache tải lỗi sau commit không đảo SYNCED về lỗi phiếu. Hiện “Đã đồng bộ; chưa tải được tồn mới”.
- Progress đếm số phiếu có kết quả; không dùng phần trăm giả theo thời gian.

### 9.4. Chọn phiếu và phụ thuộc khi offline

- Tải mới dữ liệu và đồng bộ cập nhật tồn là hai hành động khác nhau.
- Nhân viên chọn phiếu và nhấn Đồng bộ; WorkManager chỉ tiếp tục các operation được chọn/ủy quyền gửi, không tự gửi mọi bản nháp/phiếu chờ.
- Nếu chọn một phiếu phụ thuộc phiếu khác chưa gửi, thông báo và cho chọn cả chuỗi phụ thuộc; không gửi thiếu thứ tự.
- Cho tạo tiếp thao tác trên box do phiếu cục bộ trước tạo/điều chuyển bằng **projection dự kiến riêng**, gắn dependsOnOperationId; không sửa cache tồn chính thức để giả vờ đã commit.
- UI phải ghi “Dự kiến sau các phiếu chờ” và tên phiếu phụ thuộc. Không hiển thị số dự kiến ở báo cáo tồn chính thức.
- Chống chọn cùng box cho hai phiếu xuất/điều chuyển xung đột trên cùng máy.
- Server chỉ xử lý operation con sau khi cha COMMITTED. Nếu cha chưa rõ hoặc REJECTED, giữ con chờ phụ thuộc và nêu nguyên nhân.
- Precondition có thể là expectedVersion của snapshot hoặc expectedAfterOperationId của thay đổi cha. Thiết kế contract rõ để không phải sửa payload đã gửi sau khi biết version mới.
- Dữ liệu từ điện thoại khác có thể làm local projection không còn hợp lệ; server phải từ chối rõ và yêu cầu đối chiếu.

## 10. Đặc tả từng chức năng và màn hình

Tái sử dụng component và route theo ngữ cảnh. Không tạo 122 class màn hình độc lập chỉ vì PDF có 122 khung.

### UC-001 — Đăng nhập, phiên, trang chủ, tài khoản

Tham chiếu M001–M013.

- Form tài khoản/mật khẩu, ẩn/hiện mật khẩu, lỗi từng trường, loading, sai thông tin, tài khoản khóa, mất mạng.
- Đăng nhập online thành công nhận quyền/kho/grant, tải danh mục cần thiết. Cache cũ còn hợp lệ không bị xóa khi refresh lỗi.
- Mở phiên offline chỉ khi đã được cấp và còn hiệu lực; hết hạn chuyển màn đăng nhập lại, giữ phiếu.
- Trang chủ NV: Nhập kho, Xuất kho, Điều chuyển, Hoàn hàng, Tra cứu, số nháp/chờ/cần xử lý của tài khoản trên thiết bị.
- Trang chủ TL: Đối soát, Quản lý kệ, Báo cáo tồn, Tra cứu, tên kho và phạm vi Tồn trên kệ.
- Tài khoản chỉ đọc người/vai trò/kho; chọn ngôn ngữ; quản lý phiên và đăng xuất.
- Khi đổi kho/tài khoản, route back stack, bộ lọc và dữ liệu phải đổi đúng phạm vi.

### UC-002 — Lịch sử phiếu

Tham chiếu M107–M112 và biến thể TL cần bổ sung.

- NV có nhãn “Phiếu của tôi”; TL “Tất cả nhân viên trong kho …”.
- Lọc khoảng ngày, nghiệp vụ, trạng thái, sản phẩm; TL thêm người lập.
- Phân biệt phiếu local và server đã nhận, có mốc tải/cache.
- Danh sách và chi tiết thống nhất mã, trạng thái, người lập, ngày nghiệp vụ, lưu máy, thời điểm server xác nhận, tổng PCS, các dòng.
- Phiếu điều chuyển hiển thị cả nguồn/đích tại thời điểm giao dịch; box hiện tại ở đâu là dữ liệu khác có nhãn rõ.
- Link phiếu liên quan/bản thay thế kiểm tra quyền; không cấp quyền rộng hơn vì có link.
- Quay lại giữ bộ lọc, tab và vị trí cuộn.
- Có loading, không kết quả vì bộ lọc, chưa có phiếu, chưa có cache và refresh lỗi giữ dữ liệu cũ.
- Không cho sửa phiếu SYNCED trong màn lịch sử.

### UC-003 — Tra cứu hàng và theo dõi box

Tham chiếu M060–M069, M097–M106.

- Tìm theo mã box, sản phẩm, kệ/tầng; quét QR; chuyển lưới sản phẩm/vị trí và danh sách box theo nhu cầu.
- Bộ lọc đúng loại: sản phẩm, vị trí, lô/ngày nhận, quy cách khi cần. “Xuất kho” là nghiệp vụ, không phải giá trị Loại hàng.
- Phần tổng tách số box, số chỗ, tổng PCS và mốc dữ liệu.
- “Tổng số box” dùng đơn vị box, không dùng PCS.
- Nhiều quy cách ở một vị trí: tổng PCS cộng từng box; không viết N box × 48 nếu không đồng nhất.
- Box cho thấy mã, mùi, quy cách gốc, PCS đang trên kệ, vị trí, ngày nhận/ngày lên kệ và lịch sử đã xác nhận.
- Box đã xuất vẫn tìm được lịch sử; không xuất hiện như hàng sẵn sàng trên kệ. Nhãn phù hợp “Đã giao cho bộ phận”.
- Lịch sử có người thực hiện/mã phiếu theo phạm vi quyền; không có “Chờ kiểm tra” trong luồng thông thường.
- TL dùng nav Trang chủ–Tra cứu–Lịch sử–Tài khoản; NV dùng nav của NV. Không copy nav Đồng bộ sang TL.
- Offline đọc cache, giữ timestamp; không có cache không hiển thị tồn 0.

### UC-004 — Báo cáo tồn trên kệ

Tham chiếu M048–M050.

- TL chọn kho, khoảng ngày, sản phẩm; có tổng hợp và drill-down phiếu nguồn.
- Với phạm vi toàn kho: tồn cuối = tồn đầu + nhập đã commit + hoàn đã commit − xuất cho bộ phận đã commit.
- Điều chuyển cùng kho không đổi tổng; tại riêng vị trí có chuyển vào/chuyển ra.
- Mọi số liệu gắn businessDate, snapshot/version và lastUpdatedAt của server.
- Không có giao dịch trong kỳ vẫn trả số dư có căn cứ nếu có tồn đầu. Tồn 0 chỉ khi thực sự có đủ dữ liệu chứng minh.
- Thiếu số dư đầu/movement cần thiết trả “Chưa đủ dữ liệu”, không biến null thành 0.
- Phiếu chờ không cộng vào tồn chính thức; hiển thị riêng nếu đã biết.
- Không tính toàn bộ kho vật lý bằng cách chỉ dùng phiếu xuất cho Pre-Packing.
- Có offline read-only cache báo cáo đã tải; lọc phạm vi chưa có cache phải nói chưa có dữ liệu cho phạm vi đó.
- Nếu xuất báo cáo được yêu cầu, xuất read-only có phạm vi, thời điểm và quyền; không thêm nút xuất không chạy.

### UC-005 — Đối soát

Tham chiếu M030–M035, M121.

- Chỉ TL; bắt đầu/tải mốc mới khi online; offline xem kết quả đã lưu/cache, không tạo kết luận từ một mốc chưa xác thực.
- Chọn khoảng ngày, kho, vị trí, sản phẩm, lô.
- Tính từ mốc đầu + movements đã commit, so với projection/số dư lưu; kiểm tra phiếu commit có movements đúng và ngược lại.
- Phân loại MATCHED, MISMATCH, INSUFFICIENT_DATA; phiếu pending/unknown nằm riêng.
- Chênh lệch có số tham chiếu, số tính, delta PCS, box/vị trí, phiếu/movement nguồn và snapshot. Nếu chưa đủ dữ liệu không hiển thị delta giả.
- TL thêm nguyên nhân/ghi chú/hướng xử lý rồi lưu kết quả. Không sửa tồn.
- Snapshot thay đổi trước lưu: báo có dữ liệu mới, tải lại phần liên quan hoặc tạo snapshot mới; không lưu âm thầm trên dữ liệu cũ.
- Tab phiếu chờ chỉ gồm dữ liệu server đã nhận hoặc local trong phạm vi cho phép; nêu giới hạn không biết những phiếu còn trên máy khác.
- Bản đầu đối soát dữ liệu kệ/phiếu/lịch sử. Đối soát thực tế xuất đơn/POS cần thêm integration riêng, không giả lập số POS bằng số xuất cho bộ phận.

### UC-006 — Quản lý kệ, tầng, vị trí và nhãn QR

Tham chiếu M020–M025, thêm trạng thái sửa/ngưng và lỗi.

- TL xem/tìm kệ, tầng, sức chứa, chỗ đang dùng/còn trống và trạng thái.
- Tạo kệ; thêm tầng; sửa thông tin hợp lệ; ngưng sử dụng theo ràng buộc.
- Màn Thêm tầng dùng “Tạo tầng”; màn Sửa tầng dùng “Lưu thay đổi”.
- Không sửa mã vị trí ổn định một cách làm QR cũ trỏ nhầm; đổi tên hiển thị khác đổi identity.
- Chặn trùng mã trong kho, sức chứa dưới occupancy hiện tại và thay đổi cấu hình trong lúc người khác đã sửa.
- Vị trí có hàng không được ngưng. Kiểm tra cả phiếu chờ server biết; phiếu chưa upload ở máy khác không thể được biết, nên commit sau phải revalidate và báo lỗi rõ.
- Không xóa cứng vị trí/danh mục có lịch sử.
- Có cấu hình sản phẩm được phép nếu kho dùng phân mùi; nguồn dữ liệu thực phải được xác nhận.
- Offline chỉ xem cache; nút thêm/sửa/ngưng disabled có lý do.
- Nhãn QR chứa locationId ổn định và mã chữ để đối chiếu, có In/lưu qua Android share/print phù hợp. QR không chứa số tồn/chỗ trống thay đổi.
- Kệ/tầng có số lượng động, không hardcode bốn tầng hoặc cùng sức chứa mọi tầng.

### UC-007/008 — Quét QR và nhập thủ công

Tham chiếu nhóm quét, M029 và M082–M083.

- Dùng chung validator với các form nghiệp vụ; nhập tay không được bỏ qua trùng mã, quyền hay kho.
- Product/box/location scan có expectedType và context; sai loại có thông điệp cụ thể.
- Vị trí chọn từ danh mục hoặc resolve QR vào danh mục; không tự tạo vị trí từ văn bản tùy ý.
- NV dùng trong nghiệp vụ của mình; TL dùng trong tra cứu/kiểm tra dữ liệu được cấp.
- Quét một box có kết quả đối chiếu rồi “Dùng box”; quét nhiều có selection set, loại bỏ, số box/PCS đã chọn.
- Không tự lưu/commit tồn chỉ vì đọc được QR.

### UC-009 — Nhập kho

Tham chiếu M036–M047.

1. Người lập tự lấy từ phiên, chỉ đọc.
2. Chọn/quét sản phẩm; đọc nhãn đầu để lấy code/receivedDate nếu hợp lệ; hiển thị nguồn thông tin.
3. Chọn ngày nhận lô/ngày lên kệ, quy cách, số box, box đầu, kệ/tầng và lý do.
4. Kiểm tra sản phẩm ở vị trí được phép, capacity theo chỗ, ngày hợp lý và dải mã.
5. Xem trước rồi Sinh chi tiết. Mỗi box mới một line và identity ổn định, nhóm giữ thuộc tính chung.
6. Có thể thêm nhóm khác mùi/quy cách/vị trí trong cùng phiếu. Phần đối chiếu hiển thị theo nhóm và tổng toàn phiếu, không giữ một nhãn sản phẩm duy nhất gây hiểu sai.
7. Dòng không đầy có actualPcs riêng; xác định container/mã box, không nhập lại như một box đầy.
8. Ghi chú hỏng không tự trừ quantity. Nếu sau khi loại hàng không đủ điều kiện còn 46 PCS thì nhập actualPcs 46, packSize 48, một chỗ box; không lưu 48 rồi tự diễn giải “2 hỏng”.
9. Lưu nháp hoặc hoàn tất lưu chờ. Có kết quả “Đã lưu trên thiết bị, tồn chính thức chưa thay đổi”.
10. Đồng bộ chấp nhận toàn phiếu mới tạo box, movements, balances và occupancy.

Lỗi: thiếu trường, số không nguyên, mã sai prefix, trùng bất kỳ mã trong dải, capacity thiếu, vị trí ngưng, dữ liệu đổi, QR không hợp lệ, quá giới hạn mã. Giữ dữ liệu hợp lệ và đưa lỗi đến đúng dòng/trường.

### UC-010 — Xuất kho cho bộ phận

Tham chiếu M051–M059.

1. Chọn/quét box thực đang ở vị trí nguồn, hỗ trợ chọn nhiều.
2. Hiển thị tổng số box và SUM actualPcs; không suy ra mọi box có cùng quy cách.
3. Nhập bộ phận nhận, ngày giao, lý do; bộ phận từ danh mục được cấu hình.
4. Đối chiếu danh sách cụ thể và vị trí.
5. Lưu nháp hoặc phiếu chờ; tồn chính thức chưa đổi.
6. Commit server kiểm tra source/quantity/version rồi giảm tồn trên kệ, giải phóng chỗ của container đã ra hết và lưu căn cứ giao cho bộ phận.
7. Không đánh dấu hàng đã ship ra khỏi kho vật lý/courier chỉ bởi operation này.

Mặc định giao toàn bộ lượng thực tế đang có trong mỗi box được chọn, kể cả box không đầy. Xuất một phần PCS giữ lại cùng thùng chưa được mockup đặc tả: không tự tạo trường chia thùng chưa có quy tắc; ghi rõ phạm vi nếu không hỗ trợ.

### UC-011 — Điều chuyển

Tham chiếu M070–M081.

1. Chọn nguồn, các box thực hoặc projection phụ thuộc rõ ràng.
2. Chọn/quét đích trong cùng warehouse; không trùng nguồn, không ngưng, đủ chỗ, đúng sản phẩm.
3. Đối chiếu nguồn/đích, số box/PCS, occupancy hiện tại và dự kiến có nhãn.
4. Lưu nháp/chờ; không sửa vị trí chính thức khi mới xác nhận trên máy.
5. Commit nguyên vẹn: debit nguồn, credit đích, đổi vị trí box và occupancy; total warehouse PCS không đổi.
6. Lỗi capacity/source/version trả NEEDS_ACTION; giữ lựa chọn để lập bản thay thế khi bản cũ đã REJECTED. Không tự retry payload đã đổi bằng ID cũ.

Không coi chuyển từ SANOVA sang FB Branding là chuyển tầng trong cùng kho.

### UC-012 — Hoàn hàng từ bộ phận

Tham chiếu M084–M096; bổ sung chọn dòng xuất và container nhận.

1. Chọn/quét tham chiếu box; resolve lần xuất còn được hoàn. Nếu nhiều lần xuất cùng box, chọn đúng dòng xuất.
2. Hiển thị ngày giao, bộ phận nhận gốc, sản phẩm, quy cách, số đã giao, số đã hoàn và còn được hoàn.
3. Chọn Nguyên box hoặc Hàng lẻ. Nguyên box chọn các mã thực đã giao và đủ điều kiện hoàn nguyên; không tự sinh khoảng mã mới.
4. Hàng lẻ nhập PCS thực trả. Chọn container nhận: mặc định thùng gốc khi hợp lệ; nếu thùng đang ở kệ và thực sự gộp vào thùng đó, xác nhận cùng thùng/vị trí; nếu dùng thùng vật lý mới thì cấp mã mới liên kết nguồn.
5. Không cho một box tồn ở hai vị trí. Không cho gộp khác sản phẩm/lô hoặc vượt lượng chứa đã quy định.
6. Chọn vị trí nhận đủ chỗ và đúng sản phẩm; mã tham chiếu xuất và mã container nhận có nhãn riêng nếu khác nhau.
7. Xác nhận hàng đã đủ điều kiện đưa lên kệ và lý do hoàn. Không có trạng thái mặc định “Chờ kiểm tra” trong luồng bình thường.
8. Đối chiếu quantity thực, phiếu/dòng xuất, nguyên box/lẻ và vị trí; lưu nháp/chờ.
9. Commit kiểm tra tổng hoàn đồng thời, tăng đúng quantity và số chỗ thực tăng.
10. Sau commit truy được từ dòng hoàn về dòng xuất và từ container mới về nguồn gốc.

Cho phép nhiều lần hoàn hợp lệ đến giới hạn dòng xuất; không chặn mọi lần hoàn thứ hai. Chặn vượt tổng còn được hoàn hoặc gửi lặp cùng operation. Còn được hoàn là giới hạn từ chứng từ, không phải chứng minh hàng vật lý còn nguyên tại Pre-Packing.

Nếu dữ liệu cũ không biết issue line, không tự tạo một phiếu xuất giả để hợp thức hóa. Xử lý mapping/cutover ngoại lệ có căn cứ; giao dịch vận hành mới phải có liên kết.

### UC-013 — Đồng bộ dữ liệu

Tham chiếu M113–M120, M122.

- Tab chờ/cần xử lý; unknown có nhãn riêng và hành động Kiểm tra lại.
- Checkbox chọn phiếu; số trên nút lấy từ selection thật.
- Online mới gửi; offline giữ lựa chọn và giải thích cần mạng. Tùy chọn gửi khi có mạng chỉ sau thao tác ủy quyền rõ.
- Nếu có phụ thuộc, hiện chuỗi và thứ tự.
- Màn tiến trình không khóa toàn app; đi ra rồi quay lại vẫn xem được kết quả.
- Kết quả từng phiếu, tổng đã commit/cần xử lý/chờ xác minh. Số tổng phải khớp danh sách.
- Chi tiết lỗi có mã lỗi, dòng/box/vị trí, ảnh hưởng tồn và cách xử lý.
- Bản thay thế giữ liên kết với phiếu REJECTED; bản đã commit không được nhân đôi.
- Đã commit nhưng refresh cache lỗi có thông báo riêng, không “gửi lại cho chắc”.
- Worker/account đổi hoặc hết phiên không gửi bằng danh tính khác.

### UC-014 — Thông báo và lịch sử cập nhật phiếu

Tham chiếu M014–M019; đây là mở rộng đặc tả cho UI đã có.

- NV xem sự kiện phiếu của mình; TL xem các sự kiện server biết trong kho được cấp.
- Tất cả/Chưa đọc, nhóm theo ngày, lọc thời gian/nghiệp vụ/trạng thái; TL thêm người lập.
- Mỗi dòng có mã phiếu, nghiệp vụ, kết quả ngắn, thời gian, đã/chưa đọc; TL có người lập.
- Local “Đã lưu trên máy” có nhãn chỉ có trên thiết bị này. Không khiến TL trên máy khác thấy được trước upload.
- Khi client gửi lịch sử local về server, ghi clientReportedAt riêng; không giả thời gian đó là lúc server quan sát sự kiện.
- Event ID/status version duy nhất; retry không sinh thông báo “Đã đồng bộ” nhiều lần.
- Đọc tất cả áp dụng trong phạm vi được phép và đến watermark rõ ràng; không đánh dấu sự kiện mới vừa tới là đã đọc ngoài ý muốn.
- Read state theo viewerId; offline read actions có queue nhẹ riêng và đồng bộ sau, không bị tính như phiếu kho.
- Mở sự kiện vào màn Cập nhật phiếu/chi tiết đúng quyền, phân biệt trạng thái lúc xảy ra sự kiện với trạng thái hiện tại.
- Bản đầu là thông báo trong app; push notification không bắt buộc để chức năng hoạt động.

## 11. Quy tắc UI, Material và ngôn ngữ

Đọc bộ SANOVA_MATERIAL_DESIGN_GUIDELINES, tạo theme/component chung. Giữ thiết kế enterprise đơn giản, không thêm gradient, hình trang trí hay dashboard lòe loẹt.

### Token mặc định

| Vai trò | Giá trị |
| --- | --- |
| primary/onPrimary | #007F79 / #FFFFFF |
| primaryContainer/onPrimaryContainer | #E3F4F1 / #005F5B |
| surface/background | #FFFFFF / #F5F7F8 |
| onSurface/onSurfaceVariant | #173542 / #5D707A |
| outline/outlineVariant | #637580 / #DCE5E8 |
| error | #BF3044 |
| Khoảng cách | 4, 8, 12, 16, 24, 32 dp |
| Thẻ/field | bo góc 12/8 dp theo component chung |
| Chữ | Noto Sans hỗ trợ VI/EN; title 22/28, body 16/24, supporting 14/20, metadata/status tối thiểu 12/16 sp |

- Nút nghiệp vụ chính tối thiểu cao 56 dp theo quy tắc dự án; điều khiển chạm tối thiểu 48 × 48 dp, không chồng.
- Vùng chạm có thể lớn hơn nét icon. Không đánh giá một icon 24 dp là sai chỉ vì nét vẽ nhỏ.
- Chữ đang hoạt động đạt 4,5:1 theo bộ quy tắc SANOVA, icon/biên thiết yếu 3:1 khi áp dụng.
- Không dùng primary #007F79 cho chữ nhỏ trên mint khi không đạt tiêu chí; dùng onPrimaryContainer.
- Một hành động chính nhấn mạnh trong một vùng; nút phụ outlined/text.
- Form dùng outlined field, nhãn rõ, lỗi sát trường, read-only vẫn đọc được.
- Không hiển thị ô số như dropdown nếu không có lựa chọn thực.
- Mỗi lần chỉ mở một selector; chọn kệ thì tầng phụ thuộc kệ, đổi kệ phải reset tầng không hợp lệ.
- Hỗ trợ tìm danh mục dài; không ép nhiều cột hẹp.
- Nội dung cuộn; app bar/bottom action dùng Scaffold/insets hợp lệ. Bàn phím, system bars và gesture bar không che trường/lỗi/hàng cuối.
- Không vẽ 09:41, lỗ camera hoặc thanh cử chỉ giả vào app thật.
- Điều hướng NV: Trang chủ–Đồng bộ–Lịch sử–Tài khoản. TL: Trang chủ–Tra cứu–Lịch sử–Tài khoản.
- Trang biểu mẫu/chi tiết có Back và xử lý chưa lưu; không cần giữ navigation bar ở mọi bước.
- Thông báo tối giản: một banner trung tính cho một tình trạng; thành công ngắn dùng Snackbar khi đủ; lỗi nghiệp vụ giữ được ở phiếu; không dùng Toast làm nơi duy nhất báo lỗi quan trọng.
- Trạng thái luôn có chữ, không chỉ màu. Selection check khác sync success check.
- Bộ lọc dùng funnel thống nhất. Sheet có tiêu đề, Đặt lại, Áp dụng; chỉnh nháp, đóng không tự áp dụng.
- Badge lọc đếm số nhóm điều kiện, không đếm kết quả. Người thực hiện là người, ngày là lịch, tầng là tầng/kệ; bỏ icon trang trí nếu khó hiểu.
- Tám icon mùi giữ dạng box có dấu nhận diện ở mặt trước; dùng asset vector thật nếu có. Không tự thay icon box thành ảnh nước hoa nhiều màu.
- Có contentDescription theo hành động; TalkBack không đọc lặp icon trang trí và nhãn.
- Kiểm tra width 320/360/411 dp, font scale tới 200%, bàn phím, chuỗi tiếng Anh dài. Mã và số lượng không bị cắt. Không thu nhỏ toàn bộ UI để ép vừa ảnh mockup.
- Dùng resource cho VI/EN, định dạng số/ngày theo lựa chọn UI; business day không đổi theo ngôn ngữ.
- Thuật ngữ thống nhất: “Đã lưu trên máy”, “Chờ đồng bộ”, “Đã đồng bộ”, “Cần xử lý”, “Chờ xác minh”, “Điều chuyển”. Không dùng “ghi sổ” hoặc “nghiệp vụ nội bộ”.

Các state loading/empty/error/offline có thể là component trong ngữ cảnh; không bắt buộc tạo trang điều hướng riêng cho mọi trạng thái PDF.

## 12. API và contract tối thiểu

Viết OpenAPI trước hoặc song song phần API, không để UI/backend tự đoán DTO.

| Nhóm | Contract cần có |
| --- | --- |
| Auth | login, refresh, logout, me/permissions, thông tin kho và offline grant |
| Catalog/cache | bootstrap có snapshot/cursor, thay đổi từ cursor, catalog products/batches/shelves/locations theo quyền |
| Lookup | tìm sản phẩm/vị trí/box, chi tiết box và movement history có phân trang |
| Receipts | commit operation bất biến, kết quả operation, danh sách/chi tiết phiếu theo quyền và filters |
| Shelves | tạo/sửa/ngưng kệ và tầng, version/If-Match, QR label payload |
| Returns | tra các dòng xuất còn khả năng hoàn và remainingReturnablePcs; validate không thay commit |
| Reports | tồn đầu/phát sinh/tồn cuối có asOf/snapshot và completeness flag |
| Reconciliation | tạo snapshot, xem chi tiết, lưu ghi chú/kết quả có version |
| Notifications | list/delta, read/unread, mark-all đến watermark, nguồn local/server rõ |

Quy ước:

- Endpoint ví dụ: `POST /api/v1/receipt-operations` và `GET /api/v1/receipt-operations/{operationId}`. Có thể theo convention repository, giữ cùng semantics.
- Payload có warehouseId, clientReceiptId, operationId, schemaVersion, businessDate, type, reason, lines và dependency/precondition. Actor do server xác định.
- Line có lineId ổn định, box identity/code, product/batch, source/dest, actualPcs, pack snapshot, originalIssueLineId khi hoàn.
- Server trả kết quả business cuối cùng, committedAt, receipt/display number, affected versions và line errors nếu reject.
- Lỗi có code, thông điệp localizable/parameters, field/lineId, currentVersion/currentLocation khi được phép, correlationId.
- Các mã tối thiểu: BOX_CODE_EXISTS, BOX_NOT_FOUND, WRONG_WAREHOUSE, SOURCE_CHANGED, INSUFFICIENT_STOCK, LOCATION_FULL, LOCATION_INACTIVE, PRODUCT_NOT_ALLOWED, RETURN_EXCEEDS_ISSUED, ORIGINAL_ISSUE_REQUIRED, VERSION_CONFLICT, DEPENDENCY_NOT_COMMITTED, IDEMPOTENCY_PAYLOAD_MISMATCH, FORBIDDEN.
- Không trả 200 kèm “success” khi database chưa commit. Nếu dùng xử lý bất đồng bộ thì 202 là đang nhận/xử lý, client phải polling và không gọi đó là SYNCED.
- Dùng cursor/pagination ổn định cho lists lớn, giới hạn page size, lọc có kiểm soát, loại bỏ thông tin nhạy cảm khỏi lỗi.
- Đồng bộ cache phân trang phải gắn snapshot nhất quán; bị ngắt không để UI trộn nửa danh mục mới với nửa số dư cũ. Stage rồi áp dụng checkpoint an toàn; cập nhật transaction cục bộ phù hợp.
- Soft-delete/tombstone danh mục không được xóa nháp hoặc phiếu chưa gửi đang tham chiếu.
- Không hỗ trợ ghi thẳng stock từ client. API validate/preview không phải giữ chỗ hay bảo đảm commit tương lai.

## 13. Tích hợp và chuyển đổi Excel

Tạo công cụ import một lần hoặc có kiểm soát, chạy dry-run và xuất báo cáo lỗi. Không bắt ứng dụng Android chạy công thức Excel.

### Mapping

| Nguồn | Hướng sử dụng |
| --- | --- |
| DANH_MUC | staging sản phẩm/alias, nhân viên, kệ/tầng/quy cách; chuẩn hóa trùng và đơn vị |
| IMPORTED/EXPORTED | lịch sử phát sinh nếu đủ căn cứ; nhận diện beginning inventory, transfer và issue dept |
| POSITION/TON… | đối chiếu tổng hợp hoặc mốc cutover được xác nhận; không cộng thêm lần nữa sau import phát sinh |
| OUT OF THE SHELF | phân loại reason OUT OF THE SHELF và RETURNED trước; không coi mọi dòng là phiếu hoàn lên kệ |
| DOI_CHIEU_XUAT/EXPORT_DON_HANG | lưu căn cứ đối chiếu lịch sử/POS ngoài phạm vi kệ; không chuyển thành xuất từ kệ trùng lần nữa |
| PRE_PACKING/CHECK_PRE_PACKING | tham chiếu danh mục/mapping và ranh giới mở rộng; không biến PACKING/PICK_LOG/SHIPPED thành phiếu XK kệ |
| SANOVA_Nhan_Box | mã/alias/receivedDate và QR cũ, đối chiếu nhãn thực tế; không dùng cache lỗi làm dữ liệu chuẩn |

### Ràng buộc import

- Đọc cả schema/header, loại ô, công thức, giá trị lưu và date system; giữ source file/sheet/cell/row.
- Bảo toàn bản nguồn; không sửa công thức rồi gán là dữ liệu doanh nghiệp đã xác nhận.
- Các dòng Sample/VD minh họa, vùng công thức điền sẵn trống và dữ liệu thật phải được phân loại. Không loại mọi dòng chỉ vì đầu sheet có chữ Sample.
- Alias Vanilla/Vani, Gentlement/Gentleman, Lemon/Lemongrass xử lý bằng bảng mapping có kiểm tra.
- PackSize lấy theo dòng lịch sử; thiếu thì đưa lỗi hoặc dùng quy tắc đã xác nhận có ghi nguồn, không tự áp 48 cho tất cả.
- capacity box phải xác nhận: DANH_MUC K12 đang lưu 1152 trong vùng tên box; không nhập thành 1152 chỗ.
- Nhập liệu nhãn B6=127, C6=1, D6=1096 là cấu hình không nhất quán. Danh sách nhãn lưu Ocean ở C129/OC001, nên phải đối chiếu công thức/cache/nhãn thật, không tự sửa theo một ô.
- IMAGE/ENCODEURL/#VALUE! và công thức DUMMYFUNCTION không phải giao dịch stock. Ô lỗi/thiếu không đổi thành 0.
- Mã box bị reset giữa các đợt in cần danh sách va chạm; không merge hay sinh box trùng tự động.
- Dòng tổng hợp không có ID thùng không đủ để bịa lịch sử của từng thùng. Nhận diện/dán nhãn các box thực còn tại mốc cutover; lịch sử thiếu chi tiết được lưu như nguồn tổng hợp riêng, không giả thành movement per-box hoàn chỉnh.
- Các kho logic tách warehouseId kể cả mã vị trí/mã thùng giống nhau.
- Mỗi import batch có checksum và idempotency: chạy lại không cộng tồn hai lần.
- Một mốc opening balance chỉ được nạp một lần; nếu replay lịch sử thì không cộng lại cùng mốc. Đối chiếu theo product/pack/location trước khi commit.
- Danh mục/balance chưa xác nhận chỉ ở staging, không âm thầm trở thành tồn khả dụng.

### Quy trình chuyển đổi

1. Chốt phạm vi SANOVA và thời điểm cắt dữ liệu.
2. Sao lưu nguồn, chạy profiling/dry-run và báo lỗi mapping.
3. Chuẩn hóa danh mục, quyền, vị trí, chỗ box và định danh thực tế.
4. Đối chiếu số dư opening với người phụ trách; dữ liệu thiếu được ghi riêng.
5. Import batch có chứng cứ và kiểm tra tổng, không sửa file gốc.
6. Chạy thử trên bản sao và một nhóm nhân viên, đối chiếu kết quả.
7. Đến cutover, dừng nhập giao dịch mới song song vào Excel trong phạm vi đã chuyển; Excel giữ để tham chiếu/xuất báo cáo.
8. Có hướng dẫn xử lý sự cố và khôi phục bản sao lưu; không nhập cả hai hệ thống rồi cộng chồng.

Không thể tuyên bố thay toàn bộ Excel nghiệp vụ doanh nghiệp nếu chưa triển khai Pre-Packing/POS/đơn sàn; bản đầu thay phần quản lý kệ và phiếu trong phạm vi đã nêu.

## 14. Yêu cầu phi chức năng và cách đo

Các số dưới đây là **mục tiêu đề xuất để nghiệm thu**, không phải kết quả đã đo từ mockup.

| Nhóm | Mục tiêu | Cách xác minh |
| --- | --- | --- |
| Lưu bền vững | Không mất nháp/phiếu chờ sau kill process hoặc khởi động lại trong các ca nghiệm thu | Tạo phiếu, tắt tiến trình, mở lại và so ID/payload/hash/dòng |
| Không cập nhật lặp | Cùng operation gửi lại ít nhất 10 lần chỉ có một lần áp dụng tồn | Integration test và kiểm tra movement/balance |
| Tính nguyên vẹn | Một dòng lỗi làm toàn phiếu không đổi tồn | Test nhiều dòng, lỗi giữa phiếu |
| Tranh chấp | Hai máy không xuất cùng lượng hoặc chiếm cùng chỗ cuối vượt mức | Test song song với database thật |
| Tìm cục bộ | P95 không quá 500 ms với 20.000 box trên thiết bị tham chiếu được ghi rõ | Benchmark nhiều lượt, báo cấu hình và dữ liệu |
| API đọc | P95 không quá 1,5 giây cho trang 50 dòng với 8 client đồng thời trong mạng thử có mô tả | Load test, không bao gồm mất mạng vật lý |
| Commit | Mục tiêu P95 không quá 3 giây cho phiếu tối đa 200 dòng trong môi trường thử mô tả | Load test gồm validation/transaction; giới hạn cấu hình được |
| QR | Sau khi decoder trả mã, phản hồi UI mục tiêu trong 300 ms | Đo decode-result-to-UI; tốc độ nhận hình phải thử riêng tại kho |
| Tiếp cận | 48 dp touch target, chữ theo token, 200% font scale không mất thông tin quyết định | UI test và kiểm tra trên thiết bị/emulator |
| Quyền | Truy cập ID/link sai account/warehouse bị từ chối | API integration tests, không chỉ kiểm tra ẩn nút |
| Khôi phục server | Mục tiêu đề xuất RPO 24 giờ, RTO 4 giờ cho bản chạy thử | Có backup hằng ngày, retention cấu hình và diễn tập restore; không chỉ viết cron |
| Theo dõi | Mỗi operation có correlationId và log kết quả, không log mật khẩu/token | So log với operation test và kiểm tra dữ liệu nhạy cảm |

Nếu môi trường chưa đủ để đo, ghi “Chưa đo” và cung cấp lệnh/kịch bản, không tự đánh dấu đạt. Các mốc thời gian chạy thực có mạng chập chờn phải tách khỏi thời gian xử lý server.

## 15. Kiểm thử bắt buộc

Viết test cho quy tắc nghiệp vụ, phân quyền, persistence và tranh chấp có rủi ro; không viết hàng loạt test chỉ chép lại getter/layout.

Tối thiểu các ca sau:

1. LA040 + 4 sinh đúng LA040–LA043; 20 mã từ C020 kết thúc C039 trong unit test thuật toán tổng quát.
2. Prefix sai sản phẩm, đuôi vượt 9999, code trùng giữa dải, code khác số đệm nhưng cùng thứ tự.
3. Hai box pack 48 và 50 tổng 98 PCS, hai chỗ; sửa default sản phẩm không sửa phiếu cũ.
4. Dòng 12 PCS trong một thùng tính đúng quantity và một chỗ; không nhân vào mọi dòng.
5. Box mới chưa có cache vẫn nhận nhãn nhập hợp lệ; box không tồn tại không xuất/điều chuyển được.
6. QR ba dòng cũ, bare code, QR typed, QR sai loại, mã mơ hồ và quét lặp nhiều frame.
7. Lưu nháp, kill process, mở lại đúng tài khoản vẫn đủ dữ liệu; tài khoản khác không thấy.
8. Phiếu pending không đổi tồn chính thức; local projection có nhãn và dependencies.
9. Commit cùng operation nhiều lần, kể cả timeout sau DB commit, không nhân movements/notifications.
10. Cùng operationId payload khác bị chặn.
11. Hai transaction xuất cùng box: chỉ một bên hợp lệ; không âm stock.
12. Hai transaction nhập/hoàn vào một chỗ cuối: không vượt capacity.
13. Một dòng sai trong phiếu nhiều dòng: không có partial commit.
14. Điều chuyển giữ total warehouse PCS, nguồn và đích cùng rollback khi lỗi.
15. Hoàn 24/48 rồi hoàn thêm 24 hợp lệ; lần vượt giới hạn bị từ chối; hai request hoàn song song cũng không vượt.
16. Mã box tham chiếu không bị tạo bản sao ở hai vị trí; container mới có lineage, gộp khác lô/sản phẩm bị chặn.
17. Hoàn không có issue line bị chặn; không lấy box đang trên kệ làm hàng đã giao để hoàn.
18. Original operation UNKNOWN không tạo replacement; original COMMITTED không gửi phiếu tương đương để áp dụng lần hai; REJECTED có thể lập thay thế liên kết.
19. Con phụ thuộc cha chưa commit bị giữ; sau cha thành công mới xử lý; cha fail không làm con tự tạo box.
20. Mất mạng trước gửi, trong gửi, sau gửi, refresh cache lỗi sau success và process kill khi SENDING.
21. Login đầu offline không được; grant hết hạn cần online; 401 không mất queue; quyền server thu hồi có xử lý.
22. NV không xem phiếu người khác bằng ID/filter/link thông báo; TL chỉ xem đúng kho, không thấy nháp chưa upload ở máy khác.
23. Read notification của NV/TL độc lập; retry không tạo event trùng; mark-all theo watermark.
24. Đối soát lưu ghi chú không đổi tồn; thiếu opening không biến thành 0; dữ liệu thay đổi trước lưu phải kiểm tra lại.
25. Không có movement trong kỳ nhưng có opening vẫn hiện closing đúng.
26. Ngày kho Manila tại thời điểm UTC/Saigon khác ngày; client time không giả thành server committedAt.
27. Import lặp cùng batch không nhân đôi opening/movement; cache formula lỗi không thành 0; alias/48–50/capacity khác đơn vị được báo.
28. UI bàn phím, Back/unsaved, 320/360/411 dp, font lớn, TalkBack, camera denied và bật/tắt flash.

Dùng PostgreSQL thật/test container cho các test transaction và concurrency; in-memory database không đủ chứng minh các khóa/ràng buộc production.

## 16. Kế hoạch triển khai theo phần chạy được

Thực hiện và tiếp tục qua từng mốc, không chỉ giao danh sách việc:

1. **Nền tảng:** kiểm tra repo, tài liệu quyết định, schema/migrations, seed demo có nhãn, auth/permissions, theme và navigation theo vai trò.
2. **Luồng nhập hoàn chỉnh:** QR parser, form dải mã, Room draft/receipt/outbox, API commit/idempotency, inventory lookup và phiếu đã sync.
3. **Xuất và điều chuyển:** selected box flow, department issue, capacity/stock/version locks, offline dependencies.
4. **Hoàn:** issue lookup, partial/full, return allocations, container identity và lineage, cumulative cap.
5. **Quản lý và đọc dữ liệu:** TL shelves, history theo vai trò, notifications/read state, reports và reconciliation snapshot.
6. **Chuyển đổi Excel:** staging/dry-run/error report/verified opening; giữ raw sources và không import trùng.
7. **Hoàn thiện:** lỗi/offline/unknown, VI/EN, accessibility/keyboard/scroll, meaningful integration/concurrency tests.
8. **Bàn giao:** build Android, API/database chạy bằng cấu hình mẫu, README, OpenAPI, bằng chứng kiểm tra và giới hạn thực tế.

Giữ module vừa đủ, tránh một Activity/ViewModel/Service chứa toàn bộ nghiệp vụ. Đồng thời không tạo một framework trừu tượng lớn hơn dự án.

## 17. Sản phẩm bàn giao và tiêu chí hoàn thành

Phải có:

- Source Android và backend đầy đủ, có lịch sử thay đổi phù hợp repository.
- File cấu hình dependency, migration database, seed demo riêng, .env.example không có bí mật.
- Docker Compose/API/database chạy thử được; lệnh chuẩn bị, chạy và dừng.
- APK debug hoặc artifact Android build được nếu môi trường có SDK; nếu chưa build được phải ghi lỗi thật và lệnh còn cần chạy, không gọi là hoàn tất.
- OpenAPI và hướng dẫn API, enum/trạng thái, error codes, ví dụ commit/unknown/retry.
- ERD, data dictionary, tài liệu QR cũ/mới và mapping alias.
- Tài liệu offline/auth/idempotency/dependencies/replacement, bao gồm giới hạn TL chưa thấy phiếu local của máy khác.
- Công cụ import, dry-run report, mapping sheet/column và quy trình cutover.
- Test và kết quả chạy, bao gồm các ca dữ liệu/concurrency thật; log không chứa thông tin bí mật.
- Ma trận UC → màn hình → endpoint → bảng dữ liệu → test, tham chiếu các M/D tương ứng.
- README cho lập trình viên và hướng dẫn tác nghiệp ngắn cho NV/TL bằng VI/EN.
- Danh sách giả định còn cần xác nhận trước dùng thật, nhất là thùng nhận hàng lẻ, cách loại hàng hỏng, cấu hình vị trí theo mùi và opening balance.
- Backup/restore runbook và bằng chứng restore nếu môi trường cho phép.

Không được coi là hoàn thành nếu chỉ có giao diện tĩnh, mọi nút gọi mock API, lưu dữ liệu trong RAM, đồng bộ chỉ đổi badge, cấp quyền chỉ bằng ẩn nút, hoặc lấy số tổng Excel làm tồn per-box mà không có căn cứ.

Trong báo cáo cuối, nêu rõ: phần đã triển khai, cách chạy, kiểm tra đã thực hiện và kết quả thật, phần chưa chạy/thiếu môi trường, rủi ro còn mở. Không bịa ảnh chụp, phép đo hoặc kết quả build.

## 18. Tài liệu kỹ thuật chính thức để đối chiếu khi triển khai

- Android offline-first: https://developer.android.com/topic/architecture/data-layer/offline-first
- Android data layer: https://developer.android.com/topic/architecture/data-layer
- Compose accessibility: https://developer.android.com/develop/ui/compose/accessibility/api-defaults
- ML Kit barcode Android: https://developers.google.com/ml-kit/vision/barcode-scanning/android
- .NET support policy: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
- EF Core transactions: https://learn.microsoft.com/en-us/ef/core/saving/transactions

Kiểm tra phiên bản tương thích tại thời điểm triển khai, pin dependency và chứng minh build bằng công cụ thực tế. Các tài liệu kỹ thuật hướng dẫn công nghệ; nghiệp vụ SANOVA vẫn theo các quy tắc trong prompt và tài liệu dự án.

