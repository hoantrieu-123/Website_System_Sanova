# Đánh giá toàn bộ mockup SANOVA và các điểm cần chốt trước khi lập trình

Ngày rà soát: **14/11/2026**. Phạm vi: bản **Sanova Final MockUp.pdf**, kịch bản **Kich_ban_Use_Case_SANOVA_New(2).docx**, sáu workbook nghiệp vụ và bộ **SANOVA_MATERIAL_DESIGN_GUIDELINES(3).md**.

## 1. Kết luận

**Mockup đã đủ rộng để bắt đầu triển khai các luồng chính. Không cần thiết kế lại toàn bộ diện mạo.** Các phần làm tốt nên giữ: bố cục thẻ trắng trên nền xám, chữ xanh đậm, teal cho hành động chính, icon box theo tám mùi, bước đối chiếu trước khi lưu và phân biệt lưu trên điện thoại với đồng bộ thành công.

Điểm chưa hoàn thiện chủ yếu nằm ở **quy tắc dữ liệu và sự thống nhất giữa các màn hình**, đặc biệt là hoàn hàng, quét box mới, quyền xem dữ liệu và thời điểm cập nhật tồn. Nếu chỉ chuyển từng ảnh thành màn hình mà chưa xử lý các điểm này, ứng dụng có thể giống mockup nhưng vẫn sai nghiệp vụ.

Tôi đã xem toàn bộ **122 khung màn hình/trạng thái và 8 bảng lọc/hộp thoại độc lập** được tách từ PDF. Đây không phải 122 chức năng riêng: nhiều khung là biến thể tải, rỗng, lỗi, ngoại tuyến hoặc chi tiết của cùng một chức năng. Mã `M001–M122` và `D01–D08` trong tài liệu là mã tham chiếu do lần rà soát này đặt, không phải node ID của Figma. Mở `MOCKUP_INDEX.html` trong gói ZIP để tìm đúng khung.

**Giới hạn đánh giá:** PDF cho phép đánh giá nội dung, bố cục và trạng thái đã vẽ; không chứng minh được liên kết prototype, cấu trúc component, vùng chạm thật, cuộn khi mở bàn phím, khả năng lấy nét camera hay hiệu năng Android. Các mục đó được chuyển thành tiêu chí nghiệm thu trong prompt triển khai. Không tính các số liệu minh họa chưa được sửa là lỗi của mockup; lỗi tên đơn vị, công thức và ý nghĩa trạng thái vẫn cần sửa.

## 2. Tài liệu nào quyết định điều gì?

| Nguồn | Vai trò trong đánh giá |
| --- | --- |
| Sanova Final MockUp.pdf | Căn cứ chính về bố cục, thành phần, thuật ngữ đang hiển thị |
| Kich_ban_Use_Case_SANOVA_New(2).docx | 13 use case hiện hành, quyền thực hiện nghiệp vụ, quy trình lưu và đồng bộ |
| SANOVA_MATERIAL_DESIGN_GUIDELINES(3).md, bản 1.0 | Token, cỡ chữ, vùng chạm, điều hướng, biểu mẫu và thông báo |
| Sanova_QuanLy_Ke_TonKho_v4(8).xlsx | Dữ liệu và nguyên tắc quản lý hàng trên kệ, quy cách từng dòng, phát sinh nhập/xuất |
| FBBranding_QuanLy_Ke_TonKho_v4(1).xlsx | Phân vùng kho logic FB Branding, không nhập chung số tồn với SANOVA |
| PRE_PACKING_MANAGEMENT(1).xlsx | Phân biệt nhận hàng từ kệ, đóng combo và giao đơn vị vận chuyển |
| CHECK_PRE_PACKING(1).xlsx | Cấu trúc combo và số lượng sản phẩm thành phần, dùng xác định phần mở rộng |
| Quản lý- WMS - Khảo sát(1).xlsx | Bối cảnh kho Manila, mạng yếu, thiết bị Android và phạm vi triển khai từng giai đoạn |
| SANOVA_Nhan_Box.xlsx | Định dạng nhãn/QR cũ, mapping mã box và rủi ro khi chuyển dữ liệu |

Khi có mâu thuẫn, **không tự lấy một câu trong tài liệu cũ để thêm quy trình mới**. Kịch bản mới và yêu cầu trực tiếp của bạn quyết định nghiệp vụ; mockup quyết định hình thức trình bày; bộ Material hướng dẫn cách hiện thực giao diện. Những quy tắc còn thiếu được ghi rõ là đề xuất trong tài liệu này và trong prompt.

Bộ Material hiện tham chiếu use case `New(1)`; cần cập nhật tham chiếu sang `New(2)`. Những dòng “hàng chờ kiểm tra, khi có nghiệp vụ này” trong bộ quy tắc không tự tạo ra một quy trình kiểm tra hàng cho SANOVA.

## 3. Những phần đã làm đúng, nên giữ

| Nhóm | Điểm tốt đã thấy |
| --- | --- |
| Trang chủ theo vai trò | NV có bốn nghiệp vụ nhập/xuất/điều chuyển/hoàn; TL có đối soát/kệ/báo cáo/tra cứu. M002, M010 |
| Ngoại tuyến | Có mở phiên đã lưu, hết hạn đăng nhập, dữ liệu đã tải và trường hợp chưa có cache. M003–M004, M068–M069, M105–M106 |
| Nhập kho | Có xem trước dải mã, mã cuối tự tính, số dòng và tổng PCS trước khi sinh chi tiết. M036, M040 |
| Xuất kho | Chọn những box cụ thể, xác định bộ phận nhận Pre-Packing và có bước đối chiếu. M051–M056 |
| Điều chuyển | Tách nguồn/đích, vô hiệu hóa vị trí trùng hoặc thiếu chỗ, cho xem số dự kiến. M070–M081 |
| Đồng bộ | Có chọn phiếu, kết quả từng phiếu, kết quả chưa rõ, phiếu thay thế và cảnh báo giữ nguyên định danh. M113–M120 |
| Đối soát | Phân biệt khớp/chênh lệch/chưa đủ dữ liệu, lưu ghi chú không đổi tồn, có tình huống dữ liệu đã thay đổi. M030–M035 |
| Báo cáo | Đã ghi rõ “Tồn trên kệ” và “Xuất cho bộ phận”, tránh nhầm với toàn bộ hàng vật lý. M048–M049 |
| Thông báo | Đã tách “phiếu của tôi” và “tất cả nhân viên”; hiển thị người lập, đã đọc/chưa đọc, có rỗng và lỗi tải. M014–M019 |
| Thông báo tại chỗ | Phần lớn dùng nền trung tính hoặc mint nhẹ, chữ nêu ảnh hưởng; không còn quá nhiều mảng màu cảnh báo |
| Kệ | Đã dùng “chỗ box”, có danh sách tầng và chế độ chỉ xem ngoại tuyến. M020–M025 |
| Nhận diện sản phẩm | Tám mùi dùng cùng hình box với biểu tượng riêng và tên/mã đi kèm |

## 4. Các điểm phải xử lý để tránh sai nghiệp vụ

Mức ưu tiên:

- **P0:** phải thống nhất trước khi hoàn thành model/API giao dịch vì có thể làm sai tồn, trùng hàng hoặc lộ phạm vi dữ liệu.
- **P1:** cần hoàn thiện trước nghiệm thu bản chạy thử.
- **P2:** điều chỉnh trình bày và tính nhất quán.

### F01 — P0 — Phiếu hoàn đã đồng bộ vẫn là “Chờ kiểm tra”

**Bằng chứng:** M084–M085 có trường tình trạng “Chờ kiểm tra”; M089–M090, M093–M095 và M112 tiếp tục giữ nhãn này, kể cả phiếu đã đồng bộ. UC-012 lại mô tả đồng bộ để tăng hàng khả dụng; UC-003 vẫn còn nhắc hàng chờ kiểm tra. Trước đó bạn đã xác định box được cập nhật vào kho là hàng đã ổn.

**Vấn đề:** chưa xác định ai kiểm tra, kiểm tra tại đâu, thao tác nào chuyển sang bình thường và hàng này có cộng vào tồn trên kệ hay không. Chỉ thêm một badge sẽ tạo ra một trạng thái không có đường xử lý.

**Đề xuất cho phạm vi hiện tại:** nhân viên kiểm tra lượng và tình trạng trước khi hoàn lên kệ; chỉ hàng đủ điều kiện mới được lưu phiếu hoàn. Bỏ lựa chọn mặc định “Chờ kiểm tra” và badge tương ứng khỏi luồng hoàn thông thường. Đồng bộ thành công thì cộng lượng thực trả vào tồn trên kệ. Hàng chưa đủ điều kiện xử lý ngoài luồng hoàn thông thường; không tự cộng vào số sẵn sàng trên kệ.

Nếu sau này cần khu hàng chờ kiểm tra, phải bổ sung use case, vị trí lưu, quyền, thao tác xử lý và báo cáo riêng. Đó là mở rộng nghiệp vụ, không phải chỉ sửa màu badge.

### F02 — P0 — Quét khi nhập mới đang dùng thông điệp của tra cứu box có sẵn

**Bằng chứng:** M036 sinh các box mới; M037–M039 là nhóm quét của luồng nhập. M039 báo “Chưa tìm thấy mã trên thiết bị” và yêu cầu tải dữ liệu.

**Vấn đề:** box mới hợp lệ có thể chưa tồn tại trên máy chủ lẫn điện thoại. Không tìm thấy trong danh sách box không phải lý do từ chối nhập mới.

**Cách sửa:** tách ngữ cảnh quét:

| Ngữ cảnh | Quy tắc |
| --- | --- |
| Nhập mới | Đọc mã/tiền tố/ngày trên nhãn; xác định sản phẩm; kiểm tra định dạng và trùng mã. Box chưa tồn tại là trường hợp hợp lệ để tạo mới |
| Xuất hoặc điều chuyển | Box phải tồn tại trong dữ liệu đã tải, đúng kho và đang trên kệ; máy chủ kiểm tra lại lúc đồng bộ |
| Hoàn | Box hoặc dòng xuất gốc phải truy được về lần giao cho bộ phận; không lấy danh sách hàng đang trên kệ làm danh sách được hoàn |
| Tra cứu | Không tìm thấy trong cache thì nói chưa có trên thiết bị; có mạng mới tra cứu tiếp |

Thông báo nhập mới phù hợp: “Đã đọc mã LA040. Đây là box mới.” Ngoại tuyến cần thêm: “Sẽ kiểm tra trùng mã trên máy chủ khi đồng bộ.”

### F03 — P0 — Hoàn hàng cần chốt cách chọn lần xuất và định danh hàng hoàn một phần

**Bằng chứng:** M089–M090 đã có “Phiếu xuất liên quan”, đây là điểm đúng. Tuy nhiên M084–M085 chưa thể hiện rõ cách chọn phiếu/dòng xuất hay số còn được hoàn. M085 dùng mã đầu/mã cuối; M087 hiển thị danh sách kiểu box trên kệ.

**Phần còn thiếu:**

1. Xác định đúng **dòng xuất**, không chỉ mã phiếu xuất ở phần xem lại.
2. Hiển thị “Đã giao / Đã hoàn / Còn được hoàn” theo PCS và quy cách gốc.
3. Tổng các lần hoàn hợp lệ không vượt lượng của dòng xuất gốc.
4. Box nguyên phải chọn/quét mã thực đã giao; không mặc nhiên giả định các mã kế tiếp đều được giao.
5. Mã box tham chiếu của hàng lẻ không mặc nhiên là mã của một bao gói mới.

**Đề xuất UI:** bổ sung bước ngắn “Chọn phiếu xuất” → chọn dòng/box đã giao → chọn hoàn nguyên box hoặc nhập PCS lẻ → chọn nơi nhận. Nếu QR xác định duy nhất một lần xuất còn khả năng hoàn, có thể điền tự động rồi cho đối chiếu.

**Đề xuất dữ liệu:** mỗi dòng hoàn có `originalIssueLineId`, `sourceBoxId`, `returnedPcs` và `destinationContainerId`. Nếu dùng lại chính thùng gốc, giữ mã; nếu chia sang một thùng vật lý khác, thùng đó phải có mã mới và liên kết nguồn. Không cho một box vật lý xuất hiện đồng thời ở hai vị trí.

Đây là điểm cần xác nhận vận hành trước dùng thật; prompt đã nêu phương án mặc định rõ ràng để triển khai và kiểm thử.

### F04 — P0 — Use case chưa thống nhất với mockup về sinh mã và cập nhật điều chuyển

**Bằng chứng:** UC-010 còn mô tả nhập mã box đầu và số lượng để sinh các chi tiết như nhập kho. Mockup M051–M056 đã chọn box tồn thực tế. UC-011 mô tả cập nhật vị trí sau xác nhận, trong khi M077–M079 phân biệt phiếu lưu máy với đã đồng bộ.

**Cách thống nhất:**

- Nhập mới: được tạo N box mới từ mã đầu khi dải mã liên tiếp được xác nhận.
- Xuất/điều chuyển/hoàn: lập chi tiết từ **các định danh box hoặc dòng xuất thực sự được chọn**; không tự tạo ra những box chưa xác định.
- Cả bốn nghiệp vụ đều lưu phiếu trên máy trước. Chỉ giao dịch đồng bộ được máy chủ chấp nhận mới đổi số tồn/vị trí chính thức.
- Điều chuyển cập nhật nguồn và đích trong một giao dịch; tổng PCS của kho không đổi.

Sửa kịch bản cho khớp trước khi dùng làm căn cứ sinh code. Mockup hiện đang thể hiện đúng phần lưu máy/chờ đồng bộ hơn câu mô tả rút gọn ở UC-011.

### F05 — P0 — Team Leader không thể tự nhìn thấy phiếu chưa rời điện thoại nhân viên

**Bằng chứng:** M012 của TL hiển thị “Phiếu trên thiết bị” với cấu trúc phiếu nháp/phiếu chờ của nhân viên; M121 là “Phiếu chờ trong phạm vi” phục vụ đối soát. M018 đã có phạm vi thông báo tất cả nhân viên.

**Vấn đề:** đây là giới hạn đường truyền dữ liệu. Phiếu chỉ nằm trên điện thoại nhân viên khi ngoại tuyến thì máy chủ và điện thoại TL chưa biết được.

**Mặc định đề xuất:**

- NV xem nháp, phiếu chờ và thông báo cục bộ của **chính tài khoản đó trên thiết bị đó**.
- TL xem toàn bộ phiếu/sự kiện **máy chủ đã nhận** trong kho được phụ trách, kể cả phiếu bị từ chối xử lý mà máy chủ đã ghi nhận.
- TL không thấy nháp riêng của nhân viên chỉ vì dùng cùng một kho; đăng nhập tài khoản TL trên máy dùng chung không được lộ dữ liệu riêng của NV.
- M121 phải ghi “Các phiếu máy chủ đã nhận trong phạm vi” và giới hạn dữ liệu; không tuyên bố đây là toàn bộ phiếu chờ của mọi điện thoại.
- Nếu cần TL giám sát phiếu chờ trước khi áp dụng tồn, phải có thêm cơ chế đăng ký/upload metadata phiếu khi có mạng. Việc này khác với đồng bộ cập nhật tồn và không thể hoạt động khi máy nhân viên hoàn toàn mất mạng.

## 5. Những điểm cần hoàn thiện trước chạy thử

| ID | Mức | Vị trí | Vấn đề và cách sửa |
| --- | --- | --- | --- |
| F06 | P1 | M010–M011 so với M060, M064, M068 | TL có thanh dưới “Trang chủ–Tra cứu–Lịch sử–Tài khoản”, nhưng các màn tra cứu TL còn hiện “Đồng bộ” như NV. Dùng một cấu hình điều hướng theo quyền; chọn đúng tab Tra cứu |
| F07 | P1 | M107–M112; M018; D06–D07 | Lịch sử mới thể hiện rõ biến thể NV. Bổ sung biến thể TL với “Tất cả nhân viên” và lọc người lập. NV không được đổi người lập để xem người khác |
| F08 | P1 | M042, M084–M085, M065/M102 | Phân biệt PCS thực nhận, PCS/box, số mã box và chỗ box. PCS thực nhận là ô số, không dùng dropdown vô nghĩa. Một thùng không đầy vẫn chiếm một chỗ; hàng gộp vào thùng đã có không tăng chỗ |
| F09 | P1 | Các màn quét M026–M028, M037, M052, M072, M086, M099 | Đã có nhập tay và lỗi camera M083; còn thiếu điều khiển đèn pin rõ ràng. Thêm Bật/Tắt đèn, xử lý thiết bị không có đèn; quét trùng không tạo thêm dòng; dừng nhận mã khi mở sheet |
| F10 | P1 | M021–M023 | M023 mang tên “Thêm tầng” nhưng có dữ liệu tầng đang dùng và nút “Lưu thay đổi”. Tách tạo mới với chỉnh sửa; bổ sung sửa/ngưng kệ/tầng, lỗi mã trùng, giảm sức chứa thấp hơn chỗ đang dùng và xung đột phiên bản |
| F11 | P1 | M020–M025; M036; M075 | Chưa thể hiện cấu hình mùi được phép trên một vị trí, trong khi NOTED!D5 quy định đúng mùi/khu. Bổ sung cấu hình nếu áp dụng: vị trí cho một hoặc một tập sản phẩm; lọc chỗ nhận phù hợp. Không hardcode mọi kệ có đúng bốn tầng |
| F12 | P1 | M040–M042, M041 | Có “Thêm nhóm hàng” nhưng phần đầu còn một sản phẩm/vị trí. Khi có nhiều nhóm, hiển thị tóm tắt theo nhóm và tổng phiếu. M041 chọn dòng box thông thường nhưng hành động ghi “Xóa dòng hàng lẻ”; đổi thành “Xóa dòng đã chọn” hoặc chỉ cho chọn đúng loại dòng |
| F13 | P1 | D01; UC-009 | “2 pcs hỏng” đang là ghi chú tự do. Không lấy số trong ghi chú để tự trừ PCS. Cần ô PCS thực nhập hợp lệ và quy tắc xử lý hàng không đủ điều kiện; quy cách chuẩn vẫn giữ để truy vết |
| F14 | P1 | M048–M050, M030–M035 | Không có phát sinh trong kỳ không đồng nghĩa không còn tồn. Tách “Không có phát sinh”, “Tồn bằng 0 có căn cứ” và “Chưa đủ dữ liệu tồn đầu kỳ”. Đối soát phải tính từ mốc tồn và lịch sử đã xác nhận, không nhập số đếm thực tế |
| F15 | P1 | M003, M005, M011 | “Mật khẩu mở khóa” chưa có bước thiết lập/đổi. Bổ sung thiết lập mã mở khóa sau đăng nhập online; không lưu mật khẩu tài khoản ở dạng đọc được. Phiên offline có hạn và gắn tài khoản/kho |
| F16 | P1 | M114, M118–M119; UC-013 | “Chờ xác minh” đã thiết kế đúng về ý nghĩa, cần thống nhất mô hình: phiếu vẫn chờ kết quả; đây là trạng thái truyền gửi riêng. Không coi timeout là đã từ chối; giữ nguyên định danh và nội dung, kiểm tra lại trước khi sửa |
| F17 | P1 | M014–M019; bảng 13 UC | Thông báo đã có mockup nhưng chưa có use case riêng. Thêm UC-014 hoặc đặc tả mở rộng UC-002; trạng thái đọc theo từng người xem; mở thông báo phải kiểm tra quyền vào phiếu |
| F18 | P1 | M005/M011: Ngôn ngữ; toàn bộ nhãn | Có mục Ngôn ngữ nhưng chưa có màn lựa chọn. Khảo sát Meeting 0411!C6 xác định nhân viên vận hành ở Philippines. Chuẩn bị resource VI/EN và màn chọn ngôn ngữ; giữ nguyên mã/tên mùi chuẩn |
| F19 | P2 | D03–D08 | D08 dùng “Loại hàng = Xuất kho”: Xuất kho là nghiệp vụ, không phải loại hàng. Đổi tên bộ lọc đúng miền. Icon lịch đang dùng cho người thực hiện/nghiệp vụ, icon đồng hồ cho tầng: thay bằng icon theo nghĩa hoặc bỏ icon trang trí |
| F20 | P2 | M065/M066, M102/M103 | Nhãn “Tổng số box” nhưng đơn vị bên cạnh là PCS. Đổi thành “4 box”, “20 box”; đây là lỗi đơn vị cần sửa dù số liệu còn là minh họa. Dòng vị trí có nhiều quy cách nên ghi “18 box · 864 PCS”, không mặc định mọi box cùng quy cách |
| F21 | P2 | M007–M008, M013; M024 | Tải dữ liệu/lưu nháp thường chỉ cần phản hồi trong ngữ cảnh hoặc Snackbar. Giữ màn riêng nếu cần thao tác tiếp. Icon tải xuống đang xuất hiện ở nhiều app bar phải có nghĩa rõ: “Tải dữ liệu mới”, khác “In/lưu nhãn” |
| F22 | P2 | M067/M104 | Giữ từ “Điều chuyển”, đổi “Điều chuyển nội bộ” cho nhất quán yêu cầu của bạn. Lịch sử cần mã phiếu liên quan và người thực hiện; chi tiết phiếu phải ghi vị trí tại thời điểm giao dịch, không nhầm với vị trí hiện tại |
| F23 | P1 | M006/M012, D02, các phiếu nháp | Bổ sung xóa nháp, xác nhận đăng xuất khi còn phiếu và hành vi khôi phục sau tắt app. Không xóa hàng đợi khi đăng xuất. Phiếu đã gửi nhưng chưa rõ kết quả không cho sửa trực tiếp |
| F24 | P1 | UC-007; M062, M082–M083 | Bảng actor chỉ ghi NV cho quét QR, nhưng TL có quét khi tra cứu. Cập nhật actor: TL được quét trong chức năng đọc/tra cứu theo quyền; không từ đó cấp quyền lập phiếu |

Các mục “cần bổ sung” nói trên là **chưa được thể hiện đủ trong PDF**, không phải kết luận tính năng chắc chắn chưa có trong code hay prototype.

## 6. Đánh giá theo từng nhóm màn hình

| Nhóm | Khung đã rà soát | Mức hoàn thiện và việc cần làm |
| --- | --- | --- |
| Đăng nhập, trang chủ, tài khoản | M001–M013 | Bố cục rõ; cần lỗi đăng nhập, thiết lập mở khóa offline, ngôn ngữ, đăng xuất còn phiếu; TL không kế thừa nháp riêng NV |
| Thông báo | M014–M019 | Đã đủ luồng cơ bản, rỗng/lỗi/offline và vai trò. Cần đặc tả nguồn sự kiện, chống trùng và quyền đã đọc; bổ sung bộ lọc thời gian/người lập theo vai trò |
| Quét và nhập mã dùng chung | M026–M029, M082–M083 | Có nhận diện box/vị trí, sai loại, từ chối quyền. Thêm đèn pin và phân biệt mã mới với box đã tồn tại |
| Quản lý kệ/tầng/QR vị trí | M020–M025 | Danh sách và nhãn tốt; thiếu biến thể sửa/ngưng, cấu hình sản phẩm, lỗi lưu/xung đột; mã vị trí ổn định, QR không chứa tồn thay đổi |
| Nhập kho | M036–M047, D01 | Luồng dải mã tốt; sửa quét mới, nhóm hàng, hàng lẻ và cách ghi nhận PCS thực nhập; mã đầu + N tạo đúng N chi tiết |
| Xuất kho | M051–M059 | Cách chọn box và bộ phận nhận phù hợp. Chuẩn hóa kịch bản UC-010 theo mockup; chặn box không còn ở nguồn khi đồng bộ |
| Điều chuyển | M070–M081 | Luồng ba bước tốt. Thêm nhập/quét vị trí đích ngay bước chọn nếu cần; lưu dự kiến khác cập nhật chính thức; sửa đích sau lỗi theo quy tắc phiên bản |
| Hoàn hàng | M084–M096 | Có nguyên box/lẻ và phiếu xuất liên quan; cần xử lý F01/F03/F08 trước khi khóa thiết kế |
| Tra cứu TL | M060–M069 | Giữ bảng mùi/vị trí và timeline; sửa navigation, đơn vị và phạm vi; phân biệt box trên kệ với lịch sử box đã giao |
| Tra cứu NV | M097–M106 | Dùng lại component tra cứu; giữ cache và lỗi tải. Không cấp quyền đọc phiếu người khác chỉ vì xem được lịch sử biến động của box |
| Lịch sử phiếu | M107–M112 | Cần biến thể TL và nhãn “Phiếu của tôi” rõ hơn cho NV; chi tiết bất biến theo giao dịch |
| Đồng bộ | M113–M120, M122 | Đã bao phủ nhiều tình huống quan trọng; ràng buộc idempotency, gửi lại, thay thế và giữ phiếu phải được hiện thực ở server |
| Đối soát | M030–M035, M121 | Hướng nghiệp vụ đúng; cần công thức/mốc tồn, phạm vi phiếu máy chủ biết, lưu snapshot version và xử lý dữ liệu mới |
| Báo cáo tồn | M048–M050 | Giữ “Tồn trên kệ”; không mở rộng thành toàn kho khi chưa có dữ liệu Pre-Packing/đã đóng combo |
| Bộ lọc và rời trang | D02–D08 | Có đặt lại/áp dụng/bỏ thay đổi. Chuẩn hóa loại trường, ý nghĩa icon và các điều kiện theo quyền; không áp dụng nháp bộ lọc khi chỉ đóng sheet |

Bảng `SANOVA_SCREEN_COVERAGE.csv` liệt kê từng khung, nhóm, use case và các mã phát hiện liên quan. Đây là ma trận bao phủ bản thiết kế, không phải kết quả kiểm thử phần mềm.

## 7. Đối chiếu Material Design và bộ quy tắc SANOVA

### Những gì đã phù hợp

- Màu nền/thẻ/chữ/teal, độ nổi tiết chế và hình box theo mùi đã thống nhất.
- Nút chính có phân cấp; đa số màn tác nghiệp dùng nút chính ở dưới và thông tin ở trên.
- Thông báo quan trọng có chữ và icon; trạng thái không chỉ dựa vào màu.
- Danh sách phiếu một cột dễ đọc hơn bản lưới cũ.
- Bộ lọc có mở sheet, áp dụng và đặt lại; điều kiện đang áp dụng có chip/badge.

### Những gì cần kiểm tra hoặc sửa khi triển khai

| Tiêu chí | Nhận xét | Yêu cầu nghiệm thu |
| --- | --- | --- |
| Vùng chạm | Không xác minh được vùng chạm thật từ PDF | Mỗi điều khiển ít nhất 48 × 48 dp; không chồng nhau; icon vẽ 24 dp vẫn có thể nằm trong vùng chạm 48 dp |
| Kiểu chữ | PDF có nhiều metadata nhỏ; một số nhãn điều hướng được xuất ở cỡ 10–11 trong hệ tọa độ thiết kế | Dùng đúng token SANOVA: nội dung chính 16 sp, hỗ trợ 14 sp, metadata/trạng thái tối thiểu 12 sp; không quy đổi PDF pt thành sp một cách máy móc |
| Tương phản | Màu tổng thể gần bộ token; lớp chữ PDF không đủ để kết luận mọi cặp màu thực tế | Áp dụng onSurfaceVariant #5D707A, onPrimaryContainer #005F5B; đo trên bản render Android; chữ đang hoạt động đạt 4,5:1 theo tiêu chí dự án |
| Điều hướng | Một số màn TL còn nav NV | Điều hướng theo vai trò từ một nguồn cấu hình; trạng thái tab đúng |
| Biểu mẫu dài | Nhập/hoàn có nội dung cao hơn viewport | Form cuộn, hành động dưới không che dòng cuối; mở bàn phím vẫn đến được trường/lỗi; không cố định chiều cao cả nội dung |
| Trường nhập | PCS lẻ có dropdown ở M042; thêm tầng đang giống sửa tầng | Dùng số/picker/chọn danh mục đúng loại; phân biệt read-only và disabled |
| Icon | Họ nét khá thống nhất nhưng icon trong filter chưa đúng nghĩa | Giữ funnel cho lọc; tầng dùng tầng/kệ hoặc bỏ icon; người lập dùng người; ngày dùng lịch |
| Quyền camera | Đã có trạng thái từ chối | Chỉ xin khi mở quét, vẫn nhập tay; có lối mở cài đặt và quay về đúng bước |
| Tăng chữ | Chưa có biến thể chứng minh | Thử 320/360/411 dp và font scale đến 200% trên Android hỗ trợ |
| Thông báo tối giản | Đã cải thiện rõ | Một thông báo chính cho mỗi sự cố; lỗi trường nằm sát trường; không phủ nhiều banner lặp cùng ý |

## 8. Rủi ro dữ liệu Excel cần xử lý trước chuyển sang app

Đây là nhận xét về **khả năng tích hợp dữ liệu**, không phải chấm lỗi các con số minh họa trong mockup.

### 8.1. Quy cách thay đổi theo lô/dòng

SANOVA `NOTED!A22:A29` ghi rõ quy cách có thể là 50, 48, 30…; DANH_MUC có nhiều dòng sản phẩm với quy cách khác nhau.

**Yêu cầu:** lưu quy cách gốc trên từng box/dòng phiếu. Không đổi mặc định sản phẩm rồi tính lại toàn bộ lịch sử bằng mặc định mới. Hai box 48 và 50 PCS vẫn là hai box, tổng 98 PCS.

### 8.2. Sức chứa đang có vùng dùng hai đơn vị khác nhau

`DANH_MUC!K5` ghi “Sức chứa tối đa (box)”; `K6:K9` là 24/24/12/36, trong khi `K12` có công thức `G12*24`, giá trị lưu 1152.

**Yêu cầu:** xác nhận capacity là số chỗ thùng vật lý; không nhập 1152 thành sức chứa 1152 box. Lưu sức chứa trên từng vị trí thay vì lấy một vùng danh mục chưa chuẩn hóa làm quy tắc chung.

### 8.3. Nhãn box có cấu hình và kết quả lưu không đồng nhất

Trong `SANOVA_Nhan_Box.xlsx → Nhập liệu`, `B6=127`, `C6=1` nhưng `D6=1096`; dòng kế tiếp có Ocean `128–488`. Với 127 box bắt đầu từ 1, đầu cuối theo phép đếm phải là 1–127.

Danh sách nhãn hiện vẫn lưu Ocean ở `C129`, mã `D129=OC001`. Vì vậy **không thể kết luận hàng Ocean đã bị gán nhầm chỉ từ ô D6**; đây là dấu hiệu cấu hình/công thức/giá trị lưu cần đối chiếu khi tính lại.

**Yêu cầu:** nhập staging, báo lỗi phạm vi chồng nhau; không tự sinh hay sửa toàn bộ nhãn thật dựa trên một giá trị cache.

### 8.4. QR cũ là văn bản ba dòng

Ví dụ thực tế trong file nhãn:

```text
STT: 0001
LAVENDER LA001
Date: 07/11/2026
```

QR không có kho, vị trí hiện tại hoặc quy cách. Trình đọc cần hỗ trợ nhãn cũ, mã box thuần và định dạng mới có phiên bản. Không được đòi mọi nhãn cũ phải là JSON mới, cũng không lấy thông tin vị trí/tồn thay đổi từ nhãn in.

Cách tạo mã trong workbook sử dụng đếm theo danh sách in; cần kiểm tra khả năng lặp mã giữa các đợt in. Không mặc định LA001 của hai ngày khác nhau là cùng một box hoặc là hai box khác nhau mà không có quy tắc định danh.

### 8.5. Có giá trị lỗi công thức được lưu trong tệp

`In nhãn!B2` dùng `_xlfn.IMAGE`, `_xlfn.ENCODEURL` và dịch vụ QR bên ngoài, đang lưu `#VALUE!`. `PRE_PACKING_MANAGEMENT → BACKLOG_BY_DAY!H7` cũng lưu `#VALUE!`.

Đây là **giá trị có sẵn trong tệp đính kèm**, chưa được tính lại bằng môi trường Excel gốc. Các vùng công thức điền sẵn rất dài, nên số ô lỗi không tương đương số box hoặc số giao dịch lỗi.

**Yêu cầu:** app tự tạo QR bằng thư viện cục bộ; import phân biệt ô nhập, công thức và cache lỗi. Không nhập kết quả lỗi thành 0.

### 8.6. Không nhập trùng số dư và phát sinh

Các sheet IMPORTED/EXPORTED là phát sinh; POSITION/TON… là tổng hợp tính từ phát sinh. Nhiều dòng lịch sử chỉ có tổng box/PCS, chưa có mã riêng từng box.

**Yêu cầu:** chọn một mốc chuyển đổi, đối chiếu số dư đầu kỳ và danh sách thùng thực tế. Không nhập cả tổng hợp lẫn phát sinh để cộng tồn hai lần. Không tự tạo mã box lịch sử và tuyên bố đó là mã đã thực sự tồn tại. Dòng “VD minh họa / Sample” và dòng công thức trống phải được phân loại khi staging.

## 9. Ranh giới nghiệp vụ cần ghi trong đồ án và phần mềm

- **SANOVA và FB Branding là hai kho logic** dùng chung không gian vật lý theo Meeting 0411!C6. Mỗi số liệu phải gắn warehouseId; không cộng chéo trừ khi báo cáo có phạm vi rõ.
- **Xuất kho hiện tại là giao từ kệ cho bộ phận**. PRE_PACKING_MANAGEMENT phân biệt RECEIVING, PACKING, PICK_LOG và SHIPPED. Không dùng phiếu XK để tự kết luận hàng đã rời kho vật lý tới khách.
- **Báo cáo của app hiện là tồn trên kệ.** Tồn cả kho vật lý còn liên quan hàng lẻ tại Pre-Packing và combo đã đóng chờ giao.
- **UC-005 là đối soát chứng từ và cập nhật tồn.** Chưa phải toàn bộ đối soát ba bên với POS/đơn sàn như workbook DOI_CHIEU_XUAT; muốn thay thế phần này phải có nguồn dữ liệu đơn và quy tắc riêng.
- **Không thêm kiểm kê, duyệt phiếu, BOM, sàn thương mại điện tử hoặc website quản trị thành yêu cầu bắt buộc** chỉ vì chúng xuất hiện trong tài liệu đề xuất rộng hơn.
- **Kho làm việc ở Manila.** Ngày nghiệp vụ/báo cáo nên theo Asia/Manila; thời điểm lưu máy/chấp nhận máy chủ lưu UTC. Không lấy múi giờ điện thoại người quản lý làm ngày kho.
- Khảo sát ban đầu và buổi Meeting có vài mô tả hạ tầng khác nhau; bối cảnh mạng chập chờn trong Meeting 0411 là lý do cần lưu cục bộ và đồng bộ có kiểm soát.

## 10. Những giao diện/trạng thái nên bổ sung

Không nhất thiết mỗi mục dưới đây là một trang mới; có thể dùng sheet/dialog hoặc biến thể component.

| Mục bổ sung | Nội dung tối thiểu |
| --- | --- |
| Lỗi đăng nhập | Sai thông tin, tài khoản khóa, máy chủ không truy cập được; giữ ô tài khoản |
| Thiết lập mở khóa offline | Tạo/đổi mã mở khóa, thông báo thời hạn phiên, không ghi mật khẩu máy chủ xuống máy |
| Ngôn ngữ | Việt/Anh, lưu lựa chọn, áp dụng toàn bộ resource |
| Lịch sử cho TL | Tất cả nhân viên trong kho được cấp, lọc người lập, phân biệt dữ liệu đã nhận và cache |
| Chọn phiếu/dòng xuất để hoàn | Còn được hoàn theo PCS, các box thực đã giao, nguồn/bộ phận trả |
| Xác định thùng nhận hàng lẻ | Giữ box gốc hoặc nhập vào thùng thực có mã; xử lý tránh một mã ở hai vị trí |
| Sửa/ngưng kệ và tầng | Trùng mã, sức chứa, còn hàng, dữ liệu đổi trong lúc sửa |
| Box mới hợp lệ khi nhập | Đã đọc nhãn nhưng chưa tồn tại; phân biệt với mã sai và trùng mã |
| Quét trùng, đèn pin | Không nhân đôi dòng; phản hồi nhẹ; có trạng thái bật/tắt |
| Nhóm hàng nhiều dòng | Tóm tắt nhiều mùi/vị trí/quy cách trong một phiếu |
| Rời trang/đăng xuất/xóa nháp | Giữ dữ liệu, bỏ thay đổi đúng đối tượng, không xóa phiếu chưa rõ kết quả gửi |
| Không có phát sinh nhưng còn tồn | Hiển thị số dư có căn cứ; thiếu mốc đầu kỳ thì báo chưa đủ dữ liệu |
| Truy cập không có quyền | Link từ thông báo/chi tiết trả lỗi quyền rõ; không lộ nội dung phiếu khác |

## 11. Thứ tự triển khai đề xuất

1. Chốt model và quy tắc F01–F05; thống nhất lại kịch bản UC-003/007/010/011/012/013.
2. Làm nền đăng nhập, phân quyền, danh mục, Room, phiên ngoại tuyến và model phiếu.
3. Hoàn thành một luồng thật: nhập dải box → lưu điện thoại → đồng bộ → truy vấn tồn/box.
4. Thêm xuất, điều chuyển và hoàn bằng cùng cơ chế giao dịch và hàng đợi.
5. Thêm lịch sử, thông báo, quản lý kệ, đối soát và báo cáo.
6. Chạy thử nhiều thiết bị, mất phản hồi, tranh chấp cùng box/chỗ kệ, chuyển đổi dữ liệu và kiểm tra UI trên máy kho.
7. Đối chiếu ma trận màn hình/use case; chỉ đánh dấu hoàn thành khi có bằng chứng build/test và luồng thật.

Prompt đi kèm đã quy định chi tiết các bước, model dữ liệu, API, quy tắc đồng bộ, tiêu chí nghiệm thu và sản phẩm bàn giao. Các mặc định thiết kế bổ sung trong prompt là **đề xuất triển khai**, không được trình bày như yêu cầu bạn đã phê duyệt từ trước.

## 12. Căn cứ kỹ thuật chính thức

Các nguồn này dùng kiểm tra hướng triển khai, không dùng để suy ra nghiệp vụ kho:

- [Android: Offline-first data layer](https://developer.android.com/topic/architecture/data-layer/offline-first): nguồn đọc cục bộ, hàng đợi bền vững và WorkManager.
- [Android: Compose accessibility defaults](https://developer.android.com/develop/ui/compose/accessibility/api-defaults): vùng chạm 48 dp và semantics.
- [Google: ML Kit barcode scanning on Android](https://developers.google.com/ml-kit/vision/barcode-scanning/android): bản model bundled dùng ngay, phù hợp quét khi không có mạng.
- [Microsoft: .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core): .NET 10 LTS còn được hỗ trợ tại thời điểm rà soát.
- [Microsoft: EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions): các thay đổi trong một giao dịch phải cùng thành công hoặc cùng rollback.

Không có APK, backend hay cơ sở dữ liệu vận hành được gửi để kiểm thử trong yêu cầu này. Tài liệu này đánh giá thiết kế và đề xuất triển khai, không phải chứng nhận phần mềm đã đúng hay đã đạt hiệu năng.

