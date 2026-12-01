# SANOVA Web Admin - Prompt và định hướng mockup

Phạm vi đã chọn: **quản trị toàn hệ thống**, gồm sản phẩm, kho/kệ/tầng, tài khoản, phiếu và tồn kho. Đây là thiết kế đề xuất cho phần web bổ sung vào hệ thống Android SANOVA hiện có.

## 1. Mục tiêu và nền tảng

Website cung cấp một nơi làm việc trên máy tính cho quản trị hệ thống và người quản lý kho. Android tiếp tục phục vụ tác nghiệp QR và lưu phiếu offline; web phục vụ quản lý danh mục, xem tồn, kiểm tra phiếu đã gửi, đối soát, báo cáo, phân quyền và truy vết.

Web và Android cùng sử dụng API nghiệp vụ hiện có và cùng nguồn dữ liệu PostgreSQL. Web không lấy dữ liệu bằng cách mở database Room trên điện thoại. Các nháp/phiếu chưa được gửi từ điện thoại chưa có trên máy chủ và không được giả định là web đã biết.

```mermaid
flowchart TD
    W["Web quản trị SANOVA"] --> A["API nghiệp vụ hiện có"]
    M["Android SANOVA"] --> A
    A --> D["PostgreSQL"]
```

Tài liệu triển khai hiện có ghi nhận backend ASP.NET Core, PostgreSQL và Android đã đăng nhập được qua API HTTPS. Tài liệu đó không chứng minh đã có API quản trị đầy đủ. Vai trò quản trị hệ thống và các quyền CRUD mới trong thiết kế này cần được đối chiếu, bổ sung ở backend khi triển khai.

## 2. Prompt tổng thể để dùng cho Figma / công cụ tạo giao diện

Sao chép toàn bộ khối sau:

```text
Bạn là Product Designer và UX Designer cho phần mềm quản lý kho doanh nghiệp.

Hãy thiết kế website “SANOVA Web Admin” để quản trị toàn bộ dữ liệu của hệ thống SANOVA đã có ứng dụng Android. Đây là website nghiệp vụ nội bộ, không phải website bán hàng hay trang giới thiệu.

BỐI CẢNH
- Android SANOVA hỗ trợ nhập kho, xuất kho, điều chuyển, hoàn hàng, quét QR, lưu phiếu offline và gửi phiếu khi có kết nối.
- Hai phạm vi kho: SANOVA và FBB. Dữ liệu và quyền phải được phân vùng theo kho.
- Sản phẩm gồm LEMONGRASS, PEACH, OCEAN, LAVENDER, VANI, MELON, GENTLEMAN và MOTION.
- Web dùng cùng API nghiệp vụ và cùng dữ liệu máy chủ với Android.
- Tài liệu hiện có xác nhận hai vai trò EMPLOYEE và TEAM_LEADER. Thiết kế thêm ADMIN cho web là đề xuất mới, cần được thực thi quyền ở máy chủ.
- Web chỉ biết dữ liệu mà máy chủ đã có. Không hiển thị nháp chưa gửi trên các điện thoại như thể đã đồng bộ.

PHẠM VI VAI TRÒ
1. Quản trị hệ thống: quản lý danh mục sản phẩm, kho, kệ/tầng, tài khoản, vai trò, phạm vi kho; xem phiếu, tồn, báo cáo, đối soát và nhật ký theo quyền được cấp.
2. Team Leader / người quản lý kho: xem dữ liệu và phiếu của nhân viên trong kho được giao; quản lý vị trí và ghi chú đối soát theo quyền thực tế của API.
3. Nhân viên kho: giữ nguyên quyền Android hiện có, chỉ thấy phiếu của mình; không tự mở rộng quyền quản trị do có giao diện web.
4. Mọi danh sách, số đếm và báo cáo đều được lọc theo quyền, không chỉ ẩn nút ở frontend.

PHONG CÁCH
- Bố cục desktop 1600 x 1040, sáng và thoáng, phù hợp người quản lý làm việc lâu với dữ liệu.
- Nền #F5F7F9, bề mặt trắng, chữ chính #17313D, màu thương hiệu teal #007F79, đường viền #E3E9ED.
- Màu xanh nhẹ cho đã ghi nhận, vàng đất cho cần chú ý, xanh lam cho đang xử lý, đỏ dịu cho lỗi. Luôn có nhãn chữ, không chỉ dùng màu.
- Font Noto Sans hoặc font sans-serif hỗ trợ tiếng Việt. Chữ nội dung 14-16px, nhãn phụ 12-13px, tiêu đề 28-32px.
- Sidebar khoảng 238px; topbar khoảng 76px; padding nội dung 32-36px; card bo 8-12px; bóng rất nhẹ hoặc không bóng.
- Dùng ảnh box SANOVA đã được duyệt làm thumbnail sản phẩm. Các nút điều hướng dùng ký hiệu đơn giản, rõ ở kích thước nhỏ. Không dùng hình 3D lớn làm trang trí ở giữa bảng dữ liệu.
- Bảng là thành phần chính: số căn phải khi phù hợp, đơn vị hiện rõ, tiêu đề cột ngắn, thao tác theo hàng, phân trang và bộ lọc dễ tìm.
- Tất cả chữ giao diện bằng tiếng Việt; tên sản phẩm giữ nguyên.

CẤU TRÚC ĐIỀU HƯỚNG
Vận hành: Tổng quan, Tồn kho, Phiếu kho, Đối soát, Báo cáo.
Dữ liệu nền: Sản phẩm, Lô hàng và box, Kho và kệ.
Quản trị: Tiếp nhận thiết bị, Tài khoản và quyền, Nhật ký hệ thống.
Topbar: phạm vi kho đang xem, tìm kiếm, thông báo, tài khoản và vai trò hiện tại.

HÃY TẠO 15 MÀN HÌNH
W01 Đăng nhập quản trị: tên đăng nhập, mật khẩu, hiển thị mật khẩu, lỗi xác thực, phiên hết hạn, không có quyền truy cập web. Không tự cấp quyền quản trị sau đăng nhập.
W02 Tổng quan: tổng PCS thực tế, số box còn hàng, số sản phẩm, phiếu cần xử lý; biểu đồ nhập/xuất đã ghi nhận; phiếu gần đây; mức sử dụng chỗ của kệ. Hiển thị thời điểm dữ liệu được cập nhật.
W03 Tồn kho: lọc theo kho, sản phẩm, lô, box và vị trí; tách cột số box với PCS thực tế; drill-down tới box; xuất danh sách theo cùng bộ lọc. Không có ô sửa trực tiếp tổng tồn.
W04 Danh mục sản phẩm: mã, tên, ảnh, tiền tố box, quy cách mặc định, trạng thái, thêm/sửa/ngưng sử dụng. Số tồn thuộc màn Tồn kho, không phải trường CRUD sản phẩm.
W05 Thêm/sửa sản phẩm: validation mã trùng, trường bắt buộc, quy cách là số nguyên dương; xử lý dữ liệu bị người khác sửa trước; ảnh sản phẩm. Sửa quy cách không tự đổi PCS của box hoặc phiếu cũ.
W06 Kho và kệ: phân biệt SANOVA/FBB, danh sách kệ, số tầng, số chỗ đã dùng/tối đa, sản phẩm đang lưu; thêm/sửa/ngưng sử dụng theo quyền. Không xóa mất lịch sử dữ liệu đã phát sinh.
W07 Chi tiết kệ: các tầng động, sức chứa từng tầng, nhãn vị trí, xem/in QR theo định dạng thật của hệ thống; không giảm sức chứa xuống dưới mức đang dùng.
W08 Lô hàng và box: mã box thực tế, sản phẩm, lô, ngày nhập/lên kệ, vị trí hiện tại, PCS còn lại, trạng thái; chi tiết và timeline từ các phiếu liên quan. Tách vị trí hiện tại khỏi vị trí tại thời điểm giao dịch.
W09 Phiếu kho: lọc nhập/xuất/điều chuyển/hoàn hàng, người lập, ngày, kho, trạng thái; phân biệt truyền nhận với trạng thái nghiệp vụ; xem chi tiết và lịch sử xử lý. Chỉ hiển thị phiếu máy chủ đã biết.
W10 Chi tiết phiếu cần xử lý: thông tin người lập/thiết bị/thời gian, nguồn/đích, từng dòng box/PCS, lỗi nghiệp vụ và dòng thời gian. Minh họa trường hợp số lượng hoặc phiên bản box đã thay đổi. Không cho ép ghi nhận bỏ qua kiểm tra, không sửa đè phiếu đã commit.
W11 Đối soát: tồn đầu kỳ, nhập/hoàn, xuất, tồn sổ, số đếm, chênh lệch và ghi chú. Phân biệt khớp, chênh lệch và chưa đủ dữ liệu. Thiếu tồn đầu kỳ không được thay thành 0. Ghi chú đối soát không làm thay đổi tồn.
W12 Tiếp nhận từ thiết bị: phiếu máy chủ đã nhận và kết quả nghiệp vụ; lần gửi gần nhất theo dữ liệu có thật. Không kết luận điện thoại đang online chỉ từ lần gửi cũ. Không hiển thị nháp chưa upload. Kết quả chưa rõ phải được xác minh theo cùng ID trước khi tạo thay thế hoặc gửi lại.
W13 Tài khoản và quyền: tên đăng nhập, tên hiển thị, vai trò, phạm vi kho, trạng thái, cấp tài khoản, đổi quyền và tạm khóa theo quyền. Không hiển thị mật khẩu hiện có; thay đổi nhạy cảm cần xác nhận.
W14 Nhật ký: ai, khi nào, hành động, đối tượng, phạm vi và kết quả; bộ lọc, xem chi tiết thay đổi trước/sau đã làm sạch. Không ghi mật khẩu, khóa ký hoặc token vào giao diện/log.
W15 Báo cáo kho: tồn theo kho/sản phẩm/lô/vị trí, nhập-xuất-hoàn theo ngày, đối soát, xuất file theo bộ lọc. Khi thiếu dữ liệu nền phải nêu rõ, không dùng số 0 để giả kết quả đầy đủ.

QUY TẮC NGHIỆP VỤ BẮT BUỘC
- Tồn chính thức chỉ thay đổi khi API ghi nhận giao dịch thành công và commit. Phiếu đang gửi, đang xử lý, bị từ chối hoặc chưa rõ kết quả chưa được cộng/trừ như đã hoàn tất.
- Box, PCS và chỗ chứa là ba khái niệm riêng. Box lẻ có số PCS thực tế, không tính mọi box đều đủ quy cách.
- Ghi chú không phải lệnh cập nhật số lượng. actualPcs là dữ liệu định lượng riêng theo hợp đồng thực tế.
- Xuất và điều chuyển dùng những box thực được chọn. Hoàn phải tham chiếu dòng xuất còn được hoàn và số lượng hợp lệ; phân biệt box tham chiếu với container nhận.
- Đối soát là đối chiếu và ghi nhận kết quả/ghi chú, không tự điều chỉnh tồn.
- Chặn hoặc hướng dẫn đối chiếu khi dữ liệu bị thay đổi đồng thời, giữ nguyên lịch sử.
- Ngày nghiệp vụ theo múi giờ cấu hình của kho; mẫu đang dùng Asia/Manila. Hiển thị rõ khi khác múi giờ máy người dùng.
- QR chỉ được tạo theo định dạng và định danh do hợp đồng hiện có cho phép, không tự bịa payload.

TRẠNG THÁI VÀ TƯƠNG TÁC
- Tạo component cho mặc định, hover/focus, selected, disabled, loading và lỗi.
- Bảng có loading, rỗng đúng nghĩa, lỗi tải vẫn giữ dữ liệu cũ kèm thời điểm, mất mạng và không có quyền.
- Form có validation cạnh trường, báo lỗi toàn biểu mẫu khi cần, thông báo lưu thành công ngắn và chặn rời trang khi chưa lưu.
- Ngưng sử dụng/khóa tài khoản phải có xác nhận và nêu tác động; ưu tiên lưu lịch sử.
- Không đặt nút bấm có vẻ đã hoạt động thật nếu mới là mockup. Đánh dấu dữ liệu minh họa trong bản prototype.

RESPONSIVE VÀ KHẢ NĂNG SỬ DỤNG
- Desktop 1280-1600px ưu tiên bảng, tablet khoảng 1024px thu gọn sidebar.
- Ở màn nhỏ, dùng drawer và vùng bảng cuộn ngang có cột định danh cố định; không làm chữ quá nhỏ để nhét bảng.
- Có nhãn cho trường nhập, focus rõ, điều khiển được bằng bàn phím và không phân biệt trạng thái chỉ bằng màu.

ĐẦU RA
- Bộ frame và component có tên rõ ràng theo W01-W15.
- Prototype nối: đăng nhập -> tổng quan; sản phẩm -> form; kho/kệ -> chi tiết kệ; phiếu -> chi tiết cần xử lý; lỗi -> box liên quan; báo cáo -> tồn/phiếu/đối soát.
- Kèm trạng thái loading/rỗng/lỗi/không quyền và chú thích nghiệp vụ tại nơi cần thiết.
- Dùng dữ liệu giả thống nhất: 8 sản phẩm, 500 box còn hàng, 23.832 PCS thực tế, 500/780 chỗ đã dùng tại kho SANOVA. Không trình bày các số này như dữ liệu sản xuất thật.
```

## 3. Prompt triển khai sau khi chốt thiết kế

```text
Hãy triển khai phần web quản trị SANOVA theo mockup W01-W15 đã duyệt.

Trước khi sửa code, đọc cấu trúc repository, hướng dẫn dự án, hợp đồng API/OpenAPI, mô hình dữ liệu, phân quyền và cơ chế offline-sync hiện có. Lập bảng ánh xạ màn hình -> endpoint thật -> quyền cần có -> dữ liệu đầu vào/đầu ra. Đánh dấu endpoint/quyền nào còn thiếu; không giả định đã có API chỉ vì mockup có nút.

Web phải dùng lại API nghiệp vụ của Android. Trình duyệt không kết nối trực tiếp PostgreSQL và không chứa mật khẩu database hoặc khóa ký. Phần quản trị mới phải được bổ sung quyền ở backend, bảo đảm EMPLOYEE và TEAM_LEADER không bị mở rộng quyền ngoài phạm vi được phê duyệt.

Triển khai theo thứ tự: xác thực và phạm vi kho -> danh mục sản phẩm/kho/vị trí/tài khoản -> tồn và box chỉ đọc -> phiếu và kết quả tiếp nhận -> đối soát/báo cáo -> nhật ký.

Giữ nguyên mọi quy tắc ledger/transaction/commit đang bảo vệ tồn. Không tạo CRUD tổng tồn hoặc sửa đè phiếu đã ghi nhận. Dùng optimistic concurrency/phiên bản theo hợp đồng sẵn có; xử lý việc gửi lại theo ID yêu cầu để tránh ghi nhận trùng. Các thao tác mới phải giữ dấu vết trước/sau và người thực hiện.

Phân trang, tìm kiếm, bộ lọc và xuất file phải theo cùng phạm vi quyền và điều kiện lọc. Hiển thị trạng thái máy chủ thực tế; không giả dữ liệu nháp chưa upload từ điện thoại. Hành vi báo lỗi, phiên hết hạn, quyền truy cập, dữ liệu thay đổi và mất mạng phải được nối tới tình huống thật.

Viết và chạy kiểm tra có ý nghĩa: phân quyền theo vai trò/kho, lọc dữ liệu không rò kho khác, quy cách không sửa lịch sử, xuất/điều chuyển/hoàn hợp lệ, dữ liệu đồng thời, gửi lặp không đổi tồn hai lần, đối soát thiếu opening, xuất file theo bộ lọc. Kiểm tra đường đi Android cũ vẫn hoạt động sau thay đổi API/migration.

Tách cấu hình môi trường khỏi source, giữ bí mật trong cấu hình máy chủ, không log token/mật khẩu. Không thay môi trường thật hoặc chạy migration trên dữ liệu thật trước khi có bản thay đổi và kế hoạch triển khai có thể kiểm tra.
```

## 4. Danh sách màn hình và trạng thái minh họa

| Mã | Màn hình | Trọng tâm |
|---|---|---|
| W01 | Đăng nhập | Tài khoản được cấp quyền web |
| W02 | Tổng quan | Tồn chính thức, phiếu cần xử lý, sử dụng kệ |
| W03 | Tồn kho | Tách PCS / box / chỗ chứa |
| W04 | Sản phẩm | Danh mục dùng chung, 8 sản phẩm |
| W05 | Thêm / sửa sản phẩm | Quy cách, validation, dữ liệu đồng thời |
| W06 | Kho và kệ | Phạm vi SANOVA/FBB, sức chứa |
| W07 | Chi tiết kệ | Tầng động, nhãn vị trí |
| W08 | Lô và box | Số lượng còn lại, vị trí, lịch sử |
| W09 | Phiếu kho | Tách truyền nhận và nghiệp vụ |
| W10 | Chi tiết phiếu | Mẫu DC-2411-004 cần xử lý |
| W11 | Đối soát | Khớp / chênh lệch / chưa đủ dữ liệu |
| W12 | Tiếp nhận thiết bị | Chỉ dữ liệu máy chủ đã biết |
| W13 | Tài khoản và quyền | Vai trò, kho, trạng thái |
| W14 | Nhật ký | Người, thời gian, đối tượng, kết quả |
| W15 | Báo cáo | Bộ lọc, PCS thực tế, thiếu dữ liệu |

Prototype HTML kèm bộ này là bản chuyển màn và minh họa tương tác, không phải web đã kết nối API hoặc CRUD hoạt động thật. Các form và số liệu dùng tình huống mẫu; các bản SVG/PNG là tài nguyên thiết kế để chỉnh tiếp.

## 5. Những điểm cần xác nhận khi vào triển khai

1. Hợp đồng API và tên/quyền cụ thể cho vai trò ADMIN mới; cơ chế phiên đăng nhập dùng cho web.
2. Endpoint thật cho quản lý danh mục, tài khoản, nhật ký và xuất báo cáo; phần nào cần bổ sung.
3. Quy tắc mã sản phẩm, tiền tố box, lô, vị trí, payload QR và quy cách theo dữ liệu thật.
4. Trạng thái truyền nhận/nghiệp vụ thực sự được lưu hoặc suy ra ở máy chủ; có thông tin nào chỉ còn trên thiết bị.
5. Chính sách ngưng sử dụng dữ liệu đã phát sinh và phạm vi được sửa danh mục.
6. Có cho phép tác nghiệp nhập/xuất trên web hay giữ Android là nơi tạo phiếu. Bộ này ưu tiên quản trị và theo dõi phiếu, chưa mở rộng quyền tạo giao dịch trên web.

## 6. Nguồn và giới hạn

- Yêu cầu trong cuộc trò chuyện: website quản trị toàn hệ thống và bộ box/icon SANOVA đã được thiết kế.
- `SANOVA_TONG_KET_TRIEN_KHAI_AWS_2026-11-18.md`: kiến trúc API - PostgreSQL - Android, các vai trò/tài khoản demo và phạm vi đã kiểm chứng tại ngày ghi tài liệu.
- `SANOVA_SCREEN_COVERAGE.xlsx`: đối chiếu nghiệp vụ và những điểm cần giữ như tách local/server, box/PCS/chỗ, đối soát không đổi tồn và bảo toàn yêu cầu gửi lại.
- Không truy cập database hoặc API sản xuất để lấy số liệu; mọi số đếm, biểu đồ, tài khoản hiển thị và dòng giao dịch trong bộ mockup đều là dữ liệu minh họa.
