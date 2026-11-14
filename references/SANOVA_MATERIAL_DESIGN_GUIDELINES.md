# SANOVA — Quy tắc thiết kế giao diện theo Material Design 3

> Phiên bản: 1.0 · Ngày biên soạn: 13/11/2026 · Nền tảng chính: Android.
>
> Mục đích: làm tài liệu chung để thiết kế Figma, lập trình giao diện và nghiệm thu UI của hệ thống quản lý kho nước hoa Sanova. Ưu tiên giao diện đơn giản, thao tác nhanh, dễ đọc và phù hợp môi trường doanh nghiệp.

## 1. Phạm vi, căn cứ và cách áp dụng

### 1.1. Ba loại quy tắc

| Nhãn | Ý nghĩa | Cách sử dụng |
| --- | --- | --- |
| **[CHUẨN]** | Hướng dẫn từ Material Design, Android Developers hoặc tiêu chí tiếp cận W3C được dẫn nguồn | Áp dụng đúng phạm vi của nguồn; không biến một ví dụ mặc định thành yêu cầu duy nhất |
| **[SANOVA]** | Quyết định thiết kế đề xuất cho dự án dựa trên mockup và nghiệp vụ hiện có | Dùng làm quy ước mặc định cho các màn hình mới; thay đổi phải cập nhật tài liệu và component dùng chung |
| **[CẦN CHỐT]** | Điểm nghiệp vụ hoặc thiết kế chưa đủ căn cứ | Không tự coi là yêu cầu đã được phê duyệt; ghi rõ giả định trong bản thiết kế |

Trong tài liệu, **PHẢI** là điều kiện bắt buộc để nghiệm thu nội bộ; **NÊN** là lựa chọn mặc định, có thể thay bằng phương án có lý do; **CÓ THỂ** là tùy chọn. Đây là mức tuân thủ của dự án, không phải tuyên bố rằng Google bắt buộc mọi ứng dụng làm giống Sanova.

### 1.2. Bộ tiêu chuẩn sử dụng

- **[CHUẨN]** Dùng Material Design 3 (M3) làm nền tảng. M3 Expressive là phần mở rộng hiện có của M3, có cập nhật về thành phần, hình dạng, chữ và chuyển động. [A03]
- **[SANOVA]** Bản 1.0 sử dụng M3 với phong cách tiết chế: nền sáng, thẻ trắng, chữ xanh đậm, điểm nhấn teal. Không bắt buộc chuyển sang kiểu dáng Expressive hoặc nâng cấp thư viện chỉ để thay diện mạo.
- **[SANOVA]** Áp dụng được cho Android Views/XML hoặc Jetpack Compose. Việc chuẩn hóa giao diện không yêu cầu viết lại ứng dụng đang có sang framework khác.
- **[SANOVA]** Website dùng cùng thuật ngữ, màu theo vai trò và trạng thái nghiệp vụ; bố cục web cần thiết kế riêng cho chuột, bàn phím và màn hình rộng.

Căn cứ nghiệp vụ: bản `Kich_ban_Use_Case_SANOVA_New(1).docx` đã được rà soát trong dự án và mockup gần nhất gồm lịch sử phiếu, phiếu nhập, điều chuyển, xuất kho, theo dõi box. Quy tắc nghiệp vụ đến từ tài liệu dự án, không đến từ Material Design. Khi kịch bản được cập nhật, phải đối chiếu lại mục 3 và mục 14.

### 1.3. Thứ tự ưu tiên khi có mâu thuẫn

1. Tính đúng của dữ liệu, quyền người dùng và quy trình đã thống nhất.
2. Khả năng đọc, vùng chạm và hỗ trợ tiếp cận.
3. Hành vi chuẩn của thành phần Material/Android.
4. Phong cách thương hiệu, mật độ và bố cục của mockup Sanova.

Không thu nhỏ chữ hoặc vùng chạm để giữ nguyên số hàng trên một ảnh mẫu. Không đổi quy trình nghiệp vụ chỉ để vừa một component.

## 2. Quy tắc bắt buộc cần nhớ

| ID | Quy tắc nghiệm thu |
| --- | --- |
| CORE-01 | Kích thước bố cục dùng `dp`; cỡ chữ dùng `sp`; không lập trình theo pixel của ảnh chụp. [A02] |
| CORE-02 | Mỗi điều khiển chạm có vùng nhận thao tác tối thiểu **48 × 48 dp**; vùng chạm không chồng nhau. [A01, A05] |
| CORE-03 | Chữ đang hoạt động trong Sanova đạt tương phản tối thiểu **4,5:1**, kể cả chữ phụ. Đây là mức dự án chọn chặt hơn ngoại lệ cho chữ lớn. [A01, W01] |
| CORE-04 | Icon hoặc đường nét cần thiết để nhận biết điều khiển/trạng thái đạt tương phản **3:1** với màu liền kề có liên quan. Không áp điều kiện này một cách máy móc cho mọi đường trang trí. [W02] |
| CORE-05 | Chức năng, lỗi và trạng thái phải có chữ hoặc tín hiệu khác ngoài màu sắc. |
| CORE-06 | Không cắt mã box, số lượng, đơn vị hoặc nút chính khi tăng cỡ chữ. |
| CORE-07 | Phân biệt dữ liệu lưu trên máy và kết quả đã được máy chủ xác nhận. |
| CORE-08 | Nhân viên kho lập và đồng bộ phiếu theo quyền của kịch bản hiện hành; không tự thêm bước quản lý phê duyệt. |
| CORE-09 | Một vùng thao tác chính chỉ có một nút được nhấn mạnh nhất. |
| CORE-10 | Tên chức năng, thuật ngữ, icon và trạng thái dùng thống nhất giữa Figma, Android và website. |
| CORE-11 | Mọi màn hình có dữ liệu phải thiết kế cả tải, rỗng, lỗi và mất mạng khi có liên quan. |
| CORE-12 | Tái sử dụng component và token; không tự tạo màu, bo góc, kiểu chữ khác cho từng màn hình. |

## 3. Nghiệp vụ Sanova mà thiết kế phải thể hiện đúng

### 3.1. Tác nhân và quyền

| Tác nhân | Chức năng theo kịch bản hiện hành |
| --- | --- |
| Nhân viên kho | Đăng nhập; xem lịch sử; tra cứu; quét QR; nhập thủ công; nhập kho; xuất kho; điều chuyển; hoàn hàng; đồng bộ phiếu |
| Team Leader | Đăng nhập; xem lịch sử; tra cứu; đối soát; quản lý kệ; xem báo cáo tồn |

**[SANOVA]** Ẩn lối vào của chức năng không được cấp quyền. Nếu truy cập qua liên kết sâu hoặc quyền bị thu hồi, giải thích “Bạn không có quyền thực hiện chức năng này”. Máy chủ vẫn phải kiểm tra quyền; việc ẩn nút chỉ là cách trình bày.

### 3.2. Từ ngữ thống nhất

| Thuật ngữ | Hiểu và hiển thị trong Sanova |
| --- | --- |
| Box | Thùng hàng có mã định danh riêng; không đồng nghĩa với số thứ tự hoặc số lượng sản phẩm |
| PCS | Số sản phẩm đơn chiếc; luôn hiển thị kèm đơn vị |
| Quy cách | Số PCS chuẩn trong một box, ví dụ `48 PCS/box` |
| Nhập kho | Ghi nhận hàng nhận vào kho theo thông tin thực tế và chứng từ liên quan |
| Xuất kho | Giao hàng từ khu lưu trữ cho team Pre-Packing hoặc team đóng gói lẻ theo kịch bản hiện tại; không tự hiểu là giao cho khách hoặc đơn vị vận chuyển |
| Pre-Packing | Bộ phận/công việc chuẩn bị và đóng gói; không tự thêm thành một phân hệ bắt buộc nếu chưa có use case |
| Hoàn hàng | Ghi nhận hàng được trả lại từ khâu đã nhận hàng; thể hiện rõ bộ phận trả, mã box, lượng trả và lý do |
| Điều chuyển | Thay đổi vị trí lưu trữ từ kệ/tầng nguồn sang kệ/tầng đích; không làm tăng tổng hàng của kho |
| Đối soát | Đối chiếu phiếu, lịch sử cập nhật và số liệu liên quan để tìm chênh lệch, xác định nguyên nhân; khác với kiểm đếm hàng thực tế |
| Tồn đã cập nhật | Dữ liệu tồn được máy chủ xác nhận, kèm thời điểm cập nhật |
| Chờ đồng bộ | Phiếu đã lưu trên thiết bị nhưng chưa có kết quả cập nhật thành công từ máy chủ |

Không dùng “ghi sổ”, “nghiệp vụ nội bộ” hoặc “xử lý thành công” khi có thể diễn đạt cụ thể hơn: “Đã lưu trên máy”, “Điều chuyển”, “Đã đồng bộ”.

### 3.3. Dữ liệu và trạng thái

**[SANOVA]** Luồng trạng thái phiếu là `Nháp → Chờ đồng bộ → Đã đồng bộ` hoặc `Cần xử lý`, tùy kết quả kiểm tra. “Đang đồng bộ” là tiến trình đang diễn ra, không phải bằng chứng tồn kho đã thay đổi.

- Người lập lấy từ tài khoản đang đăng nhập, hiển thị dưới dạng chỉ đọc. Quét mã nhân viên không thay thế xác thực hoặc cho phép mạo danh người khác.
- Chỉ phản hồi thành công của máy chủ mới chuyển sang “Đã đồng bộ”.
- Dữ liệu chờ đồng bộ và hàng chờ kiểm tra, khi nghiệp vụ có trạng thái này, phải được trình bày riêng với lượng khả dụng.
- Điều chuyển cập nhật nguồn và đích trong cùng giao dịch. UI không báo hoàn tất khi mới cập nhật được một phía.
- Không có dữ liệu lưu trên thiết bị phải hiển thị “Chưa có dữ liệu trên thiết bị”, không hiển thị tồn bằng 0.

## 4. Bố cục, kích thước và màn hình thích ứng

### 4.1. Đơn vị và lưới

**[CHUẨN]** Android hướng dẫn dùng lưới 8 dp cho bố cục và 4 dp cho chi tiết nhỏ; ghi kích thước bằng dp/sp. [A02]

**[SANOVA]** Dùng bộ khoảng cách sau:

| Token | Giá trị | Sử dụng |
| --- | --- | --- |
| `space.xs` | 4 dp | Icon với chú thích nhỏ; khoảng cách giữa hai dòng cùng nhóm |
| `space.sm` | 8 dp | Các thành phần liên quan; khoảng cách giữa thẻ |
| `space.md` | 12 dp | Đệm thẻ, nhóm thông tin có mật độ cao |
| `space.lg` | 16 dp | Lề ngang điện thoại; khoảng cách nhóm thông tin |
| `space.xl` | 24 dp | Ngăn các phần chính; lề màn hình rộng |
| `space.2xl` | 32 dp | Khoảng cách lớn, dùng hạn chế |

- Frame `411 × 891` hiện có là kích thước tham chiếu trong Figma. Khi lập trình phải dùng ràng buộc bố cục, không nhân tỷ lệ toàn màn hình.
- Nội dung chính cuộn theo chiều dọc. Hạn chế vùng cuộn nằm trong vùng cuộn cùng hướng.
- Mã, số lượng và nhãn quan trọng được xuống dòng hợp lý; không tự giảm cỡ chữ để ép vừa.
- Lề trái/phải của tiêu đề phần, thẻ và biểu mẫu phải thẳng hàng.
- Vùng camera có thể co lại khi bàn phím mở; dữ liệu vừa quét và nút thao tác vẫn phải truy cập được.

### 4.2. Phân loại cửa sổ

Các ngưỡng sau lấy từ tài liệu Android hiện hành; dựa trên **chiều rộng cửa sổ ứng dụng**, không dựa vào tên thiết bị. [A04]

| Lớp chiều rộng | Ngưỡng | Phương án Sanova |
| --- | --- | --- |
| Compact | `< 600 dp` | Một cột chính; thanh điều hướng dưới; lọc bằng sheet/dialog |
| Medium | `600 đến < 840 dp` | Có thể dùng navigation rail; tăng lề, không kéo giãn biểu mẫu vô hạn |
| Expanded | `840 đến < 1200 dp` | Có thể dùng danh sách–chi tiết hoặc biểu mẫu–tóm tắt hai vùng |
| Large | `1200 đến < 1600 dp` | Thêm vùng thông tin khi cần; vẫn giới hạn độ rộng dòng đọc |
| Extra-large | `≥ 1600 dp` | Tối ưu nhiều vùng và chuột/bàn phím; không đơn giản phóng to giao diện điện thoại |

**[SANOVA]** Chiều rộng vùng nhập liệu một cột nên giới hạn khoảng 560 dp và căn giữa khi không có vùng phụ. Hai vùng chỉ dùng nếu cả chiều rộng và chiều cao đủ thao tác. Màn hình điện thoại nằm ngang có thể rộng nhưng thấp, không mặc định chuyển hai cột.

### 4.3. System bar, bàn phím và cạnh màn hình

**[CHUẨN]** Khi target SDK 35 trở lên và chạy trên Android 15 trở lên, edge-to-edge được áp dụng; cần xử lý insets để nội dung thao tác không bị system bar che. [A06]

**[SANOVA]**

- Không vẽ cố định thanh trạng thái `09:41`, camera đục lỗ hoặc thanh cử chỉ vào giao diện thật.
- App bar, nút cuối màn hình, sheet và Snackbar phải tính vùng an toàn của system bar/cutout/IME.
- Mở bàn phím không được che trường đang sửa hoặc nút hoàn tất mà không có cách cuộn đến.
- Không cộng đệm system bar hai lần khi container/component đã xử lý insets.

## 5. Màu sắc và design token

### 5.1. Nguyên tắc

**[CHUẨN]** Màu nên được gán theo vai trò bằng token, thay vì chèn mã màu riêng vào từng màn hình. M3 hỗ trợ tùy biến thương hiệu và màu động. [A07]

**[SANOVA]** Bản mặc định dùng màu thương hiệu cố định để nhân viên nhận diện nhất quán giữa thiết bị. Màu động là tùy chọn tương lai, không bắt buộc. Khi bật phải kiểm tra lại mọi cặp chữ/nền và màu trạng thái.

### 5.2. Bộ token sáng cốt lõi

Đây là **bộ giá trị dự án**, không phải bảng màu mặc định bắt buộc của Material. Các vai trò khác của theme phải kế thừa/generate đầy đủ qua theme M3 rồi được kiểm tra; bảng này không đại diện cho toàn bộ `ColorScheme`.

| Vai trò | Token thiết kế | Giá trị | Dùng cho |
| --- | --- | --- | --- |
| `primary` | `color.primary` | `#007F79` | Nút chính; focus; chỉ báo chọn |
| `onPrimary` | `color.onPrimary` | `#FFFFFF` | Chữ/icon trên primary |
| `primaryContainer` | `color.primaryContainer` | `#E3F4F1` | Nền chọn, nền nhấn nhẹ |
| `onPrimaryContainer` | `color.onPrimaryContainer` | `#005F5B` | Chữ trên nền mint |
| `secondary` | `color.secondary` | `#52677C` | Nhấn phụ khi cần |
| `onSecondary` | `color.onSecondary` | `#FFFFFF` | Nội dung trên secondary |
| `secondaryContainer` | `color.secondaryContainer` | `#E8EEF3` | Nền thao tác phụ |
| `onSecondaryContainer` | `color.onSecondaryContainer` | `#243A4C` | Nội dung trên secondaryContainer |
| `surface` | `color.surface` | `#FFFFFF` | Thẻ, biểu mẫu, sheet |
| `surfaceContainerLow` | `color.surfaceContainerLow` | `#F5F7F8` | Nền trang theo quy ước Sanova |
| `onSurface` | `color.onSurface` | `#173542` | Tiêu đề, mã box, nội dung chính |
| `onSurfaceVariant` | `color.onSurfaceVariant` | `#5D707A` | Chữ phụ trên trắng và nền xám đã kiểm tra |
| `outline` | `color.outline` | `#637580` | Biên điều khiển khi biên cần để nhận diện |
| `outlineVariant` | `color.outlineVariant` | `#DCE5E8` | Divider/biên thẻ trang trí |
| `error` | `color.error` | `#BF3044` | Lỗi, thao tác xóa |
| `onError` | `color.onError` | `#FFFFFF` | Nội dung trên error |
| `errorContainer` | `color.errorContainer` | `#FCEEF1` | Nền lỗi nhẹ |
| `onErrorContainer` | `color.onErrorContainer` | `#BF3044` | Chữ lỗi trên nền lỗi nhẹ |
| Vai trò mở rộng | `status.warning.container` | `#FFF1DE` | Nền chờ đồng bộ/cảnh báo |
| Vai trò mở rộng | `status.warning.content` | `#9A4E0C` | Chữ/icon cảnh báo |
| Vai trò mở rộng | `status.success.container` | `#E3F4F1` | Nền đã đồng bộ |
| Vai trò mở rộng | `status.success.content` | `#005F5B` | Chữ/icon thành công |

Các token `status.*` là phần mở rộng của Sanova, không phải tên role chuẩn trong Material `ColorScheme`.

### 5.3. Kết quả kiểm tra tương phản

Tỷ lệ dưới đây được tính từ mã sRGB không trong suốt bằng công thức relative luminance `(L_sáng + 0,05) / (L_tối + 0,05)`. Hiển thị bốn chữ số thập phân; quyết định đạt/không đạt dựa trên giá trị chưa làm tròn. Không áp kết quả này cho ảnh nền, alpha, gradient hoặc màu bị overlay. Ngưỡng tham chiếu: [W01, W02]; công thức: [W03].

| Chữ/nội dung | Nền | Tỷ lệ tính được | Kết luận |
| --- | --- | --- | --- |
| `#FFFFFF` | `#007F79` | 4,8703:1 | Đạt chữ thường |
| `#173542` | `#FFFFFF` | 12,9283:1 | Đạt chữ thường |
| `#5D707A` | `#FFFFFF` | 5,1672:1 | Đạt chữ phụ |
| `#5D707A` | `#F5F7F8` | 4,8085:1 | Đạt chữ phụ |
| `#005F5B` | `#E3F4F1` | 6,6273:1 | Đạt chữ trên mint |
| `#9A4E0C` | `#FFF1DE` | 5,4449:1 | Đạt chữ cảnh báo |
| `#BF3044` | `#FCEEF1` | 5,0085:1 | Đạt chữ lỗi |
| `#637580` | `#F5F7F8` | 4,4548:1 | Không dùng làm chữ nhỏ trên nền này |
| `#007F79` | `#E3F4F1` | 4,2851:1 | Không dùng làm chữ nhỏ trên mint |
| `#DCE5E8` | `#FFFFFF` | 1,2792:1 | Chỉ dùng trang trí; không dùng làm tín hiệu duy nhất của điều khiển/focus |

**[SANOVA]** Hai điều chỉnh so với màu thường thấy trong mockup là dùng `#5D707A` cho chữ phụ và `#005F5B` cho chữ trên mint. Vẫn giữ màu teal chính. Không giải quyết tương phản bằng cách tự làm đậm mọi dòng chữ.

### 5.4. Trạng thái, chọn và giao diện tối

- Trạng thái “Đã đồng bộ” có chữ và icon xác nhận; “Chờ đồng bộ” có chữ và icon chờ; “Cần xử lý” có chữ và icon cảnh báo.
- Màu được chọn không đồng nghĩa đã đồng bộ. Checkbox/checkmark chọn dòng phải tách vị trí và ý nghĩa với badge trạng thái.
- Không dùng chấm xanh không nhãn làm thông tin duy nhất về kết nối. Có thể dùng nhãn ngắn “Trực tuyến” hoặc mô tả tiếp cận, đồng thời hiển thị rõ khi ngoại tuyến.
- Màu mùi hương chỉ hỗ trợ nhận diện sản phẩm; không thay thế màu lỗi/cảnh báo.
- **[SANOVA]** Bản 1.0 ưu tiên theme sáng. Nếu phát hành theme tối, phải có bảng token tối riêng và kiểm tra tương phản tất cả trạng thái. Không đảo màu tự động hoặc để một số màn tối, một số màn sáng ngoài ý muốn.

## 6. Kiểu chữ và cách trình bày dữ liệu

### 6.1. Thang chữ tham chiếu Material 3

Các cặp dưới đây là **cỡ chữ/chiều cao dòng** của thang mặc định được Android công bố, đơn vị sp. Sanova không bắt buộc dùng đủ tất cả kiểu. [A03]

| Nhóm | Large | Medium | Small |
| --- | --- | --- | --- |
| Display | 57/64 | 45/52 | 36/44 |
| Headline | 32/40 | 28/36 | 24/32 |
| Title | 22/28 | 16/24 | 14/20 |
| Body | 16/24 | 14/20 | 12/16 |
| Label | 14/20 | 12/16 | 11/16 |

### 6.2. Bộ chữ dùng trong Sanova

**[SANOVA]** Dùng **Noto Sans** có đầy đủ dấu tiếng Việt, thống nhất trên Figma và Android. Đây là lựa chọn của dự án; Roboto trong ví dụ Material không có nghĩa mọi ứng dụng bắt buộc dùng Roboto.

| Token | Cỡ/dòng | Weight dự án | Áp dụng |
| --- | --- | --- | --- |
| `type.screenTitle` | 22/28 sp | 600 | Tiêu đề màn hình |
| `type.sectionTitle` | 16/24 sp | 600 | “Chi tiết từng box”, tiêu đề nhóm |
| `type.itemTitle` | 16/24 sp | 600 | Mã box, mã phiếu trong danh sách |
| `type.body` | 16/24 sp | 400 | Giá trị biểu mẫu, nội dung cần đọc/thao tác |
| `type.supporting` | 14/20 sp | 400 | Vị trí, diễn giải, ngày giờ |
| `type.actionLabel` | 14/20 sp | 600 | Nút và nhãn điều khiển |
| `type.metadata` | 12/16 sp | 400 hoặc 500 | Metadata phụ, có thể mở chi tiết |
| `type.status` | 12/16 sp | 600 | Badge trạng thái |

- Nếu chỉ đóng gói font 400/700 thì phải dùng đúng hai weight đó hoặc bổ sung file 500/600/variable; không ghi Figma 600 nhưng Android dùng font khác không được kiểm tra.
- Không dùng chữ 8–10 sp cho thời gian, vị trí hay trạng thái như một số bản mẫu thu nhỏ.
- Quy ước 12 sp là cỡ nhỏ nhất của bản Sanova này, không phải mức tối thiểu chung do Material quy định. Thông tin quyết định thao tác nên từ 14–16 sp.
- Không cố định chiều cao TextView bằng đúng chiều cao dòng nếu sẽ cắt dấu tiếng Việt hoặc cắt chữ khi tăng font.
- Tiêu đề và nhãn dùng kiểu câu: “Nhập kho”, “Đồng bộ phiếu”. Giữ nguyên chữ hoa cho mã và tên mùi theo dữ liệu.
- Không căn giữa đoạn giải thích dài. Số lượng có thể căn phải để so sánh, tên/mã căn trái.

### 6.3. Đơn vị, ngày giờ và số lượng

- Ngày: `dd/MM/yyyy`; giờ: `HH:mm` theo thiết lập dự án; khi có nhiều kho/múi giờ phải quy định rõ múi giờ hiển thị.
- Tách nhãn “Lập phiếu” và “Đồng bộ” thay vì dùng hai icon kèm thời gian mà không giải thích.
- Dữ liệu phiếu sử dụng thời gian nghiệp vụ; nhật ký đồng bộ sử dụng thời điểm máy chủ xác nhận. Không đổi cả hai thành “Ngày cập nhật”.
- Hiển thị `48 PCS`, `48 PCS/box`, `T001 / Tầng 1`; không hiển thị số lượng trần.
- Phân biệt `3 mã box`, `1 box nguyên` và `84 PCS`; ba đại lượng không được thay thế cho nhau.
- Mã `C020` có số thứ tự 020; không phải 20 PCS. Với 20 box liên tiếp từ `C020`, mã cuối là `C039`; `C020–C040` gồm 21 mã nếu tính cả hai đầu.

## 7. Icon và hình nhận diện mùi hương

### 7.1. Icon chức năng

**[CHUẨN]** Material Symbols hỗ trợ điều chỉnh fill, weight, grade và optical size. [A08]

**[SANOVA]**

- Mặc định dùng một họ **Material Symbols Outlined**, hoặc bộ icon vector Sanova đang có sau khi đã rà soát độ đồng đều. Không trộn ngẫu nhiên nhiều bộ nét.
- Icon chức năng mặc định 24 × 24 dp; vùng chạm vẫn tối thiểu 48 × 48 dp.
- Nếu dùng Symbols, chọn nhất quán weight 400, grade 0, optical size phù hợp 24. Nếu dùng vector custom, kiểm tra nét và khoảng trống bằng mắt; không quy đổi weight font trực tiếp thành độ dày nét SVG.
- Chọn state có thể dùng fill hoặc nền indicator và nhãn. Không dùng thay đổi màu rất nhẹ làm dấu hiệu duy nhất.
- Icon có thao tác phải có tên tiếp cận theo hành động: “Mở bộ lọc”, “Quét mã box”, “Chọn ngày”. Icon trang trí cạnh nhãn đã rõ không được đọc lặp lại.

| Chức năng | Biểu tượng gợi ý | Quy tắc |
| --- | --- | --- |
| Trang chủ | Nhà | Dành cho điểm đến chính |
| Quét QR | Khung quét/QR scanner | Không dùng icon camera chung nếu chức năng là nhận mã |
| Nhập kho | Box và mũi tên vào | Phân biệt chiều với xuất kho |
| Xuất kho | Box và mũi tên ra | Không dùng xe giao hàng cho nghiệp vụ giao sang Pre-Packing |
| Hoàn hàng | Mũi tên quay lại và box | Luôn có nhãn “Hoàn hàng” ở lối vào |
| Điều chuyển | Hai mũi tên/vị trí nguồn–đích | Không dùng icon đồng bộ thay cho điều chuyển |
| Đồng bộ | Hai mũi tên vòng | Không dùng làm trạng thái thành công nếu chưa có xác nhận |
| Đối soát | Checklist/so sánh dữ liệu | Có nhãn; tránh icon kiểm đếm gây nhầm nghiệp vụ |
| Bộ lọc | Funnel/filter_alt hoặc một biểu tượng tương đương thống nhất | Không đổi qua lại giữa funnel và sort ở các màn |
| Sắp xếp | Sort | Khác với lọc dữ liệu |

### 7.2. Icon box theo tám mùi

**[SANOVA]** Giữ hình thùng hàng có dấu nhận diện ở mặt trước, đúng định hướng người dùng đã chọn. Icon này là hình nhận diện sản phẩm, không phải icon chức năng bắt buộc của Material.

| Tên chuẩn | Mã gợi nhớ hiện có | Dấu nhận diện |
| --- | --- | --- |
| LEMONGRASS | LE | Nhánh sả |
| PEACH | PE | Quả đào |
| OCEAN | OC | Sóng nước |
| LAVENDER | LA | Nhánh lavender |
| VANI | VA | Hoa/quả vani |
| MELON | ME | Quả dưa |
| GENTLEMAN | GE | Nơ/chi tiết trang phục |
| MOTION | MO | Nét chuyển động |

- Mã trên là quy ước hiện có trong bộ mẫu; mapping sản phẩm–tiền tố thật phải lấy từ danh mục được xác nhận, không tự suy ra chỉ từ tên.
- Dùng box icon 40–48 dp cho dòng có chỗ; có thể dùng 32 dp nếu còn nhận diện rõ. Không ép hình nhiều chi tiết xuống 16–20 dp.
- Luôn kèm tên mùi hoặc mã box; màu và hình mùi hương không phải thông tin định danh duy nhất.
- Bộ icon xuất SVG/VectorDrawable dùng cho app; PNG chỉ dùng khi có lý do về tài nguyên.

## 8. Điều hướng và cấu trúc màn hình

### 8.1. Điều hướng cấp chính

**[CHUẨN]** Navigation bar phù hợp 3–5 điểm đến ngang cấp, có tính ổn định trên cửa sổ compact. [A09]

**[SANOVA]** Thanh dưới theo mockup mới nhất cho nhân viên gồm: **Trang chủ – Đồng bộ – Lịch sử – Tài khoản**. “Đồng bộ” ở đây mở màn quản lý phiếu, không thực hiện gửi dữ liệu ngay khi chạm tab.

- Không thêm Nhập/Xuất/Điều chuyển thành các tab ngang cấp chỉ để đủ chỗ; các nghiệp vụ mở từ trang chủ.
- Badge ở tab Đồng bộ thể hiện số phiếu cần chú ý theo quy ước đã ghi nhãn, không lẫn số phiếu lỗi với tổng mọi phiếu.
- Với Team Leader, **đề xuất** Trang chủ – Tra cứu – Lịch sử – Tài khoản; các chức năng Đối soát, Quản lý kệ, Báo cáo đặt trên trang chủ. Cần chốt cấu trúc này trước triển khai vì mockup mới nhất chủ yếu thể hiện vai trò nhân viên.
- Trên màn chi tiết hoặc biểu mẫu nhiều bước có thể ẩn navigation bar để tránh rời nghiệp vụ ngoài ý muốn; vẫn phải có Back và xử lý dữ liệu chưa lưu.
- Quay lại từ chi tiết phải giữ bộ lọc và vị trí cuộn của danh sách.

### 8.2. App bar và khung trang

Mỗi trang gồm app bar, nội dung, vùng hành động khi cần; navigation bar chỉ xuất hiện ở cấp phù hợp. App bar ưu tiên tiêu đề ngắn, tối đa hai thao tác phụ có ích; phần còn lại đưa vào menu.

Không đặt một nút quét nổi che số lượng cuối danh sách. Nếu màn có nút chính cố định dưới, nội dung cuộn phải có đủ khoảng đệm để đọc hàng cuối.

## 9. Thành phần giao diện dùng chung

Các kích thước dưới đây là **quy ước Sanova** trừ khi có nhãn [CHUẨN]. Không dùng bảng này để ghi đè cứng mọi kích thước mặc định của thư viện Material.

### 9.1. Nút

Các kiểu Filled, Filled tonal, Outlined, Text và Elevated có trong bộ nút Material. [A10]

| Vai trò Sanova | Kiểu | Cách dùng |
| --- | --- | --- |
| Hành động chính | Filled | “Sinh chi tiết”, “Lưu phiếu”, “Đồng bộ 3 phiếu” |
| Hành động phụ | Outlined hoặc tonal | “Nhập thủ công”, “Quét thêm” |
| Hành động nhẹ | Text | “Hủy”, “Đặt lại”, “Xem chi tiết” |
| Hành động xóa | Phân cấp phù hợp, màu error khi cần | Nêu rõ đối tượng bị xóa; không cạnh nút chính theo cách dễ bấm nhầm |

- Nút chính trên trang nghiệp vụ có chiều cao tối thiểu 56 dp theo lựa chọn Sanova; tăng chiều cao nếu chữ xuống dòng hoặc cỡ chữ lớn.
- Icon button có vùng chạm ít nhất 48 dp. Hình vẽ bên trong có thể nhỏ hơn.
- Nút cần dữ liệu hợp lệ phải có điều kiện rõ. Nếu bị vô hiệu hóa, người dùng phải thấy trường còn thiếu/lý do, không chỉ nhìn một nút xám.
- Đang gửi: đổi nhãn thành “Đang đồng bộ…” và chặn gửi lặp. Không khóa vô lý mọi thao tác trên toàn ứng dụng.
- Không dùng “OK” khi có thể đặt tên hành động cụ thể.

### 9.2. Trường nhập và dropdown

**[CHUẨN]** Text field Material có label, hỗ trợ helper/error và kiểu filled/outlined; với Views, label/hint đặt tại `TextInputLayout`. [A11]

**[SANOVA]** Dùng **Outlined text field** làm kiểu biểu mẫu mặc định.

- Mỗi trường có nhãn luôn xác định được sau khi đã nhập. Placeholder chỉ minh họa, không thay nhãn.
- Chiều cao nền trường mặc định tối thiểu 56 dp; helper/error nằm ngoài vùng giá trị và phải có đủ chỗ tăng dòng.
- Giá trị nhập dùng 16 sp; label/helper theo token đã chọn. Không tự đặt height cố định khiến label nổi đè lên viền hoặc cắt lỗi.
- Trường chỉ đọc dùng kiểu trình bày đọc được, không làm mờ như dữ liệu không còn sử dụng.
- Trường bắt buộc ghi quy ước `*` kèm giải thích hoặc ghi “Bắt buộc”; áp dụng thống nhất.
- Số lượng box, PCS là số nguyên theo nghiệp vụ hiện tại; bàn phím số không thay thế kiểm tra dữ liệu dán vào.
- Lỗi hiển thị sát trường và nói cách sửa: “Nhập số box lớn hơn 0”, “Mã C021 đã tồn tại”.
- Ngày dùng picker và có nhãn; không yêu cầu nhớ định dạng nếu có thể chọn.
- Chọn kệ trước, sau đó chỉ hiển thị tầng thuộc kệ đó. Đổi kệ phải xóa hoặc yêu cầu chọn lại tầng không tương thích.
- Mỗi lần chỉ mở một dropdown/sheet chọn; giá trị hiện tại và trạng thái được chọn phải rõ.
- Danh mục dài có tìm kiếm; không tạo một dropdown cao che hết nội dung mà không cuộn/tìm được.
- Tách “Kệ”, “Tầng”, “Quy cách”, “PCS lẻ” thành các trường có đủ rộng. Với điện thoại hẹp, dùng hai hàng thay vì ép bốn cột như ảnh phác thảo.

### 9.3. Thẻ, danh sách và lịch sử

- Thẻ nền trắng, bo góc 12 dp; đệm 12–16 dp; khoảng cách thẻ 8 dp. Đây là quy ước Sanova, không phải bo góc bắt buộc của mọi card M3.
- Mỗi thẻ chỉ nhấn một thông tin chính: mã phiếu hoặc mã box. Không làm đậm tất cả các dòng.
- Dòng box có thứ tự: icon box → mã và mùi → vị trí/thông tin phụ → lượng PCS/trạng thái phù hợp. Nếu thiếu chỗ thì xuống dòng.
- Danh sách phiếu mặc định một cột để đọc mã, nghiệp vụ, người lập và trạng thái. Lưới hai cột theo mockup chỉ dùng khi đủ chỗ ở cỡ chữ hiện tại; phải tự chuyển một cột khi hẹp hoặc tăng font.
- Chi tiết phiếu giữ cấu trúc thẻ tóm tắt phía trên và danh sách box phía dưới như mẫu người dùng.
- Chọn nhiều phiếu: một checkbox rõ cho mỗi dòng; không dùng cùng một dấu check vừa biểu thị chọn vừa biểu thị đồng bộ thành công.
- Không bọc mọi dòng phụ trong thêm một thẻ nhỏ; dùng khoảng cách và divider khi đủ.
- Danh sách dài phải giữ định danh item ổn định, không đánh số lại mã box theo vị trí đang lọc.

### 9.4. Bo góc, đường biên và độ nổi

| Token Sanova | Giá trị dự án | Phạm vi |
| --- | --- | --- |
| `shape.field` | 8 dp | Trường nhập đã tùy biến thống nhất |
| `shape.card` | 12 dp | Thẻ tóm tắt và box |
| `shape.dialog` | Theo component M3 dùng chung | Không tự tạo một bo góc khác cho mỗi dialog |
| `shape.sheet` | Theo component M3 dùng chung | Chỉ bo phía phù hợp với sheet |
| `elevation.content` | 0 dp | Thẻ phân tách bằng nền/biên |
| `elevation.overlay` | Theo component M3 | Dialog, menu, sheet cần phân lớp |

Không tạo bóng đổ nặng cho mọi thẻ; không thêm gradient hoặc hiệu ứng trang trí vào biểu mẫu tác nghiệp. Không tô viền error cho toàn bộ màn hình chỉ vì một trường sai.

## 10. Bộ lọc và sắp xếp — quy tắc riêng

**[CHUẨN]** Filter chip có thể chọn/bỏ chọn để thu hẹp nội dung; bottom sheet là một thành phần có sẵn của Material. [A12, A13]

**[SANOVA]**

1. Dùng icon bộ lọc thống nhất 24 dp trong vùng chạm 48 dp; tên tiếp cận “Mở bộ lọc”. Có thể thêm nhãn “Lọc” khi không gian cho phép.
2. Các bộ lọc thường dùng xuất hiện thành nhóm chip có nhãn rõ, ví dụ “Nghiệp vụ”, “Trạng thái”. “Tất cả” là trạng thái không giới hạn nhóm đó, không được chọn đồng thời với một giá trị giới hạn trong nhóm chọn đơn.
3. Bộ lọc nhiều trường mở sheet có tiêu đề “Bộ lọc phiếu”, nhóm trường, “Đặt lại” và nút chính “Áp dụng”.
4. Sheet chỉnh bản nháp của bộ lọc. Chỉ nhấn “Áp dụng” mới thay đổi kết quả; đóng/hủy giữ bộ lọc trước đó. Không trộn cơ chế này với tự áp dụng ngay mà không giải thích.
5. Badge bộ lọc đếm **số nhóm có điều kiện đang áp dụng**, không đếm số kết quả. Ví dụ lọc ba mùi và một trạng thái là hai nhóm. Quy ước phải thống nhất giữa các màn.
6. Sau áp dụng, hiển thị tóm tắt điều kiện và số kết quả khi có thể: “2 bộ lọc · 18 phiếu”. Số lượng trên ảnh chỉ là dữ liệu mẫu.
7. Nếu không có kết quả, hiển thị “Không có phiếu phù hợp” và “Xóa bộ lọc”; khác với kho chưa có phiếu.
8. Sắp xếp là thao tác riêng, có nhãn “Mới nhất”, “Cũ nhất” hoặc lựa chọn phù hợp; không dùng icon lọc để thay đổi thứ tự một cách bất ngờ.
9. Khi đổi tab vai trò hoặc đăng xuất, không giữ điều kiện có thể làm lộ hoặc gợi nhầm phạm vi dữ liệu của tài khoản trước.

## 11. Quét QR và sinh nhiều chi tiết phiếu

### 11.1. Khung quét

**[SANOVA]** Giữ hướng thiết kế đơn giản: vùng quét ở trên, thông tin cần đối chiếu ở dưới. Không tạo dashboard nhiều thẻ thống kê trong màn quét.

| Vùng | Nội dung |
| --- | --- |
| App bar | Tên nghiệp vụ, Back; kết nối nếu có ảnh hưởng |
| Camera | Khung ngắm đủ rõ, hướng dẫn “Đưa mã box vào khung” |
| Điều khiển camera | Bật/tắt đèn; quét lại khi phù hợp; tên tiếp cận rõ |
| Thông tin dưới camera | Loại mã vừa đọc, mã box, sản phẩm, quy cách, kệ/tầng, số lượng theo nghiệp vụ |
| Hành động | “Dùng thông tin”, “Sinh chi tiết” hoặc hành động đúng bước; có “Nhập thủ công” |

- Hiển thị loại mã đang cần: sản phẩm, vị trí hoặc box. Quét sai loại phải giải thích, không tự điền vào trường khác.
- Thông báo quét trùng cùng mã trong cùng ngữ cảnh; không tạo thêm dòng mỗi frame camera.
- Có phản hồi nhìn thấy; âm/rung là hỗ trợ, không phải thông báo duy nhất.
- Dừng hoặc kiểm soát nhận mã khi mở dialog/sheet để tránh quét lặp ngoài ý muốn.
- Không để nội dung quan trọng đặt trực tiếp trên vùng ảnh camera thay đổi độ sáng nếu không có lớp nền đảm bảo đọc được.

### 11.2. Tối ưu nhập theo dải mã

1. Nhập/quét thông tin chung: kho, sản phẩm, lô khi có, quy cách, kệ và tầng.
2. Nhập số box, quét mã box đầu.
3. Hiển thị trước mã đầu, mã cuối, số dòng sẽ sinh và tổng PCS dự kiến.
4. Chọn “Sinh chi tiết”; hệ thống tạo từng dòng và kiểm tra trùng/định dạng.
5. Người dùng kiểm tra, sửa các dòng ngoại lệ nếu nghiệp vụ cho phép, rồi lưu phiếu.

**[SANOVA]** Ví dụ `C020`, số box `20` tạo `C020–C039`, tổng 20 mã. Nếu quy cách 48 PCS/box và tất cả là box đầy, tổng là 960 PCS. Tiền tố, độ dài phần số và quy tắc tăng mã phải lấy từ cấu hình/danh mục đã xác nhận.

- Mã cuối là giá trị tính ra, không cho sửa độc lập cùng lúc với mã đầu và số box.
- Không tự ghi đè box đã tồn tại, bỏ qua mã trùng hoặc gán lại danh tính box mà không thông báo.
- Nhóm thông tin chung chỉ được sao chép vào các thuộc tính thực sự chung. Không nhân `PCS lẻ` của cả nhóm vào tất cả các dòng.
- Không hiển thị tổng dự kiến như tồn kho đã cập nhật.

### 11.3. Quyền camera

**[CHUẨN]** Xin quyền trong ngữ cảnh sử dụng và xử lý việc từ chối bằng cách giảm chức năng phù hợp. [A14]

**[SANOVA]** Chỉ hỏi quyền camera khi người dùng mở quét. Từ chối vẫn có thể nhập thủ công theo quyền. Khi không thể hỏi lại, giải thích và cung cấp lối mở cài đặt; không lặp dialog liên tục.

## 12. Thông báo, lỗi và phản hồi

**[CHUẨN]** Snackbar là phản hồi ngắn, không chặn thao tác, có thể có hành động đi kèm. [A15]

**[SANOVA]** Chọn thành phần theo thời gian cần giữ thông tin:

| Tình huống | Cách hiển thị |
| --- | --- |
| Đã lưu nháp | Snackbar ngắn và trạng thái phiếu được cập nhật |
| Sai số lượng/quét sai mã | Lỗi gần trường hoặc khu thông tin quét; giữ dữ liệu hợp lệ |
| Ngoại tuyến ảnh hưởng tác nghiệp | Banner/nhãn bền vững kèm hành động phù hợp |
| Phiếu xung đột hoặc bị từ chối | Dòng lỗi/trang chi tiết giữ được cho đến khi xử lý |
| Bỏ dữ liệu chưa lưu | Dialog nêu “Tiếp tục sửa”, “Lưu nháp”, “Bỏ thay đổi” khi phù hợp |
| Đang tải danh sách | Progress/skeleton theo component chung; không chặn toàn trang nếu dữ liệu cũ vẫn dùng được |
| Hết hạn đăng nhập | Giải thích cần xác thực lại, giữ dữ liệu chưa đồng bộ an toàn |

Quy tắc viết thông báo: nói **đã xảy ra gì → ảnh hưởng gì → làm gì tiếp**. Ví dụ: “Chưa xác nhận được kết quả đồng bộ. Phiếu HH-1311-003 vẫn được giữ trên máy. Chọn Kiểm tra lại.”

Không dùng Toast là nơi duy nhất thông báo lỗi quan trọng. Không dùng dialog xác nhận cho mọi thao tác nhỏ, có thể đảo ngược. Không đặt thời gian hiển thị tự tạo quá ngắn hoặc ghi đè cách xử lý timeout tiếp cận của component mà chưa kiểm tra.

## 13. Ngoại tuyến và đồng bộ phiếu

Toàn bộ mục này là quy tắc nghiệp vụ/UI **[SANOVA]**, không phải quy trình do Material quy định.

### 13.1. Bảng trạng thái hiển thị

| Trạng thái | Nội dung cần thấy | Hành động phù hợp | Ảnh hưởng tồn chính thức |
| --- | --- | --- | --- |
| Nháp | “Nháp”; chưa hoàn tất thông tin | Sửa, lưu nháp, xóa nháp theo quyền | Chưa thay đổi |
| Chờ đồng bộ | “Đã lưu trên máy”; mã phiếu; thời điểm lưu | Xem, chọn đồng bộ khi hợp lệ | Chưa thay đổi |
| Đang đồng bộ | Tiến trình và mã phiếu đang gửi | Chặn gửi lặp; theo dõi kết quả | Chưa kết luận trên UI |
| Đã đồng bộ | Xác nhận và thời điểm máy chủ xác nhận | Xem chi tiết/lịch sử | Đã cập nhật theo kết quả giao dịch |
| Cần xử lý | Lý do cụ thể và dòng liên quan | Xem lỗi, sửa/đối soát theo quyền | Theo kết quả xác thực; không tự hiển thị như đã cập nhật |
| Chưa rõ kết quả gửi | “Chưa xác nhận được kết quả”; vẫn giữ phiếu chờ | Kiểm tra lại bằng cùng định danh | Không suy đoán thành công hoặc thất bại |

“Chưa rõ kết quả gửi” là tình trạng hiển thị của yêu cầu đang chờ xác minh, không bắt buộc thêm một trạng thái phiếu mới trong mô hình dữ liệu.

### 13.2. Quy tắc gửi và khôi phục

- Mất mạng trước gửi: giữ phiếu chờ và nêu điều kiện cần mạng.
- Mất phản hồi sau gửi: không tạo phiếu mới để thử lại. Kiểm tra/thử lại cùng mã định danh và cùng nội dung của lần gửi; nếu đổi nội dung phải theo quy tắc phiên bản được backend kiểm soát.
- Không xóa dữ liệu trên thiết bị chỉ vì request đã rời điện thoại.
- Đồng bộ nhiều phiếu phải có kết quả từng phiếu và tổng kết, ví dụ “3 thành công · 1 cần xử lý”. Không ghi “Đã đồng bộ tất cả” khi còn lỗi.
- Mỗi phiếu cập nhật nguyên vẹn theo giao dịch của backend; một danh sách nhiều phiếu có thể có kết quả khác nhau nếu API không quy định cả lô cùng thành công.
- Cập nhật badge và số phiếu sau kết quả, không giảm số chờ ngay lúc vừa nhấn gửi.
- Hành vi chỉnh sửa phiếu đã đồng bộ phải theo quy trình điều chỉnh có lịch sử. Màn xem lịch sử không được tự cho sửa trực tiếp dữ liệu đã xác nhận.

### 13.3. Dữ liệu ngoại tuyến

- Hiển thị mốc: “Dữ liệu tải lúc 09:18 · 13/11/2026”.
- Phân biệt “Không có kết quả”, “Chưa có dữ liệu trên máy” và “Không tải được dữ liệu mới”.
- Lần đăng nhập đầu hoặc xác thực lại khi hết hạn cần kết nối theo cơ chế xác thực của hệ thống. Chỉ cho mở phiên ngoại tuyến khi phiên và quyền đã lưu vẫn hợp lệ.
- Quản lý kệ cần kết nối để thêm/sửa/ngưng sử dụng; ngoại tuyến chỉ xem danh mục đã tải theo kịch bản hiện hành.
- Không tự thêm hàng chờ kiểm tra vào lượng khả dụng hoặc gộp chênh lệch chưa giải quyết vào tồn đã cập nhật.

## 14. Yêu cầu cho từng màn hình và use case

### 14.1. Bảng đối chiếu chức năng

| Use case | Màn hình/khối bắt buộc | Điều kiện nghiệm thu UI |
| --- | --- | --- |
| UC-001 Đăng nhập | Tài khoản, mật khẩu, ẩn/hiện mật khẩu, Đăng nhập, lỗi/kết nối | Không tự hiển thị dữ liệu tài khoản trước; giữ ô tài khoản khi sai mật khẩu; hỗ trợ bàn phím và trình quản lý mật khẩu phù hợp |
| UC-002 Xem lịch sử | Ngày, nghiệp vụ, trạng thái, danh sách, chi tiết phiếu | Bộ lọc dùng thống nhất; mã phiếu/loại/người lập/trạng thái rõ; quay lại giữ vị trí |
| UC-003 Tra cứu hàng | Nhập/quét mã; thẻ box; vị trí; lượng; lịch sử | Hiện mốc cập nhật; không nhầm lượng chờ với khả dụng; tra theo đúng loại mã |
| UC-004 Xem báo cáo tồn | Phạm vi kho/thời gian/sản phẩm; tổng hợp và chi tiết | Tên chỉ tiêu nêu rõ tồn trên kệ hay toàn kho; có đơn vị và mốc dữ liệu |
| UC-005 Đối soát | Chọn phạm vi/mốc; phiếu và lịch sử; chênh lệch/lý do | Không biến thành nhập số đếm thực tế của kiểm kê; có căn cứ cho mỗi chênh lệch |
| UC-006 Quản lý kệ | Danh sách kệ, tầng, vị trí, sức chứa, trạng thái | Sức chứa theo box/vị trí được quy định; không xóa dữ liệu đang được tham chiếu; xử lý ngoại tuyến |
| UC-007 Quét QR | Camera, loại mã cần quét, kết quả và lỗi | Có nhập thủ công; chống nhận lặp; không ghi dữ liệu không được xác nhận |
| UC-008 Nhập thủ công | Cùng bộ dữ liệu nghiệp vụ tương ứng | Kiểm tra hợp lệ như quét; không cho bỏ qua trùng mã/điều kiện quyền |
| UC-009 Nhập kho | Thông tin chung, số box, mã đầu, xem trước dải mã, chi tiết | Tổng lượng có công thức rõ; mã người lập lấy từ tài khoản; lưu máy khác đồng bộ |
| UC-010 Xuất kho | Bộ phận nhận, box/lượng giao, nguồn, đối chiếu và lưu | Nhãn nhận hàng phù hợp Pre-Packing/đóng gói lẻ; cảnh báo lượng vượt dữ liệu tham chiếu |
| UC-011 Điều chuyển | Nguồn, đích, danh sách box/lượng, đối chiếu | Không chọn cùng nguồn/đích; kiểm tra sức chứa; chờ đồng bộ không hiển thị như nguồn/đích đã cập nhật chính thức |
| UC-012 Hoàn hàng | Bộ phận trả, lượng thực trả, lý do, mã box, vị trí nhận theo quy định | Hỗ trợ hoàn một phần nếu kịch bản cho phép; không biến mọi dòng thành box đầy; giữ căn cứ với lần xuất nếu có |
| UC-013 Đồng bộ dữ liệu | Danh sách phiếu chờ, chọn phiếu, tiến trình, kết quả từng phiếu | Người có quyền tự đồng bộ; không tạo bản sao khi gửi lại; lỗi còn xem được |

Trang chủ là điểm truy cập theo quyền, không tự tạo thêm use case quản lý ngoài phạm vi.

### 14.2. Quy tắc trang chủ

- App bar có Sanova, kho/phạm vi làm việc và trạng thái kết nối khi cần.
- Nhân viên thấy các lối vào Nhập kho, Xuất kho, Điều chuyển, Hoàn hàng; có truy cập quét/tra cứu ở vị trí dễ hiểu.
- Team Leader thấy Đối soát, Quản lý kệ, Báo cáo và Tra cứu theo quyền.
- Nếu có thẻ thống kê, chỉ hiển thị thông tin có ích và nguồn/mốc dữ liệu. Không dùng số liệu trang trí không có định nghĩa.
- Hiện số phiếu chờ đồng bộ nếu giúp nhân viên tiếp tục công việc; không làm dashboard che khuất các thao tác chính.

### 14.3. Mẫu chi tiết phiếu hoàn hàng

Giữ bố cục giống bộ chi tiết NK/DC/XK hiện có: **app bar → thẻ tóm tắt → chi tiết từng box**. Không biến màn đọc phiếu thành biểu mẫu dài.

| Vùng | Nội dung cần có |
| --- | --- |
| App bar | Mã phiếu `HH-1311-003`, nút quay lại |
| Thẻ tóm tắt | Mã phiếu, trạng thái đồng bộ, người lập, bộ phận trả, thời điểm lập và đồng bộ nếu có |
| Thông tin nghiệp vụ | Lý do hoàn; phiếu xuất liên quan nếu có và đã được nghiệp vụ xác định |
| Tổng lượng | Tổng PCS thực trả; tách box nguyên và PCS lẻ khi cần |
| Chi tiết từng box | Icon box/mùi, mã box, tên mùi, lượng thực trả, quy cách gốc, vị trí nhận theo phiếu |
| Hành động | Phiếu chờ có thao tác phù hợp trạng thái; phiếu đã đồng bộ ưu tiên xem lịch sử thay vì chỉnh trực tiếp |

Ví dụ minh họa: một box LAVENDER nguyên 48 PCS; box LEMONGRASS trả 12 PCS; box PEACH trả 24 PCS. Tổng **84 PCS**, gồm **1 box nguyên và 36 PCS lẻ**, liên quan **3 mã box**. Không ghi `3 box × 48 = 144 PCS` cho trường hợp này.

**[CẦN CHỐT]** Nếu hoàn một phần làm phát sinh bao gói mới, cần xác định có giữ mã box gốc hay cấp mã mới và cách truy vết. Mẫu giao diện chỉ thể hiện mã tham chiếu, không tự quyết định quy tắc định danh.

## 15. Tiếp cận và thao tác trong môi trường kho

Các mục sau là điều kiện nghiệm thu nội bộ, bổ sung cho các ngưỡng [CHUẨN] ở mục 2.

- **Tăng cỡ chữ:** kiểm thử tối đa 200% trên Android hỗ trợ. Android 14 có cơ chế tăng chữ phi tuyến; không mô phỏng bằng cách phóng to toàn bộ ảnh màn hình. [A16]
- **TalkBack:** thứ tự đọc theo thứ tự tác nghiệp; mã box, số lượng, đơn vị, vị trí và lỗi được đọc đủ. Không đọc hai lần icon và nhãn cùng nghĩa.
- **Focus:** nhìn thấy vị trí focus và trạng thái chọn. Kiểm thử cả bàn phím/thiết bị quét nếu doanh nghiệp sử dụng.
- **Mã dài:** không cắt phần khác biệt của mã box; có cách xem/copy đầy đủ khi cần. Không dựa vào màu icon để phân biệt hai mã.
- **Điều khiển:** ưu tiên nút dễ chạm ở vùng thao tác; hỗ trợ bằng tay thật trên thiết bị dự kiến. Găng tay, ánh sáng và loại màn cảm ứng phải được thử tại kho, không giả định chỉ tăng vùng chạm là giải quyết được tất cả.
- **Chuyển động:** dùng chuyển tiếp ngắn, có mục đích và hành vi mặc định của component. Không cho hiệu ứng lặp làm chậm việc quét. Tôn trọng cài đặt hệ thống; không dùng hoạt ảnh là cách duy nhất báo kết quả.
- **Lỗi:** di chuyển focus/đưa lỗi vào vùng nhìn phù hợp sau xác nhận; không xóa dữ liệu hợp lệ vì một trường sai.
- **Đăng nhập:** cho phép dán vào ô phù hợp; nút hiện mật khẩu có tên tiếp cận; không đặt mật khẩu trong ảnh hoặc placeholder.
- **Ngôn ngữ:** dùng tiếng Việt thống nhất, giữ tên mùi/mã theo danh mục; không đổi `VANI` thành một tên khác chỉ vì ví dụ tiếng Anh dùng “Vanilla”.

## 16. Quy ước Figma và bàn giao lập trình

### 16.1. Cấu trúc file

**[SANOVA]** NÊN tổ chức các trang:

1. `00_Foundations`: màu, chữ, khoảng cách, icon, thuật ngữ.
2. `01_Components`: nút, field, chip, badge, app bar, navigation, thẻ phiếu, dòng box.
3. `02_Employee`: các luồng của nhân viên.
4. `03_TeamLeader`: tra cứu, đối soát, kệ, báo cáo.
5. `04_States`: ngoại tuyến, lỗi, rỗng, quyền, chữ lớn.
6. `05_Flows`: liên kết các màn theo use case và ghi chú chuyển trạng thái.

Không bắt buộc đổi tên/xáo trộn toàn bộ file đang làm ngay; có thể áp dụng cấu trúc này vào vùng chuẩn hóa mới.

### 16.2. Component và biến

- Dùng Auto Layout cho thẻ, hàng, form và nhóm nút. Text được tăng chiều cao; các thành phần quan trọng không bị định vị bằng tọa độ cứng.
- Tạo variables/styles cho token ở mục 4–6; bind vào component.
- Component có các trạng thái phù hợp: mặc định, focus, nhấn, disabled, error, loading, selected; không cần tạo mọi tổ hợp vô nghĩa.
- Mỗi trạng thái ghi rõ trigger, ảnh hưởng dữ liệu và cách thoát. Ví dụ badge “Chờ đồng bộ” là dữ liệu, không phải một hover variant.
- Bản mẫu thiết bị 411 dp có thêm kiểm tra 320/360 dp và chữ lớn. Bảng rộng/bộ lọc nhiều dòng có biến thể thích ứng.
- Các thành phần tái sử dụng giữ tên dễ tìm: `Button/Primary`, `Field/Outlined`, `Chip/Filter`, `Badge/SyncStatus`, `Card/Receipt`, `Row/Box`, `Sheet/Filters`.

### 16.3. Bàn giao Android

**[CHUẨN]** Material Components for Android có theme `Theme.Material3.*` cho Views; đây là đường triển khai khác với Compose Material 3. [A17]

**[SANOVA]** Chọn phiên bản thư viện ổn định phù hợp codebase và ghi trong cấu hình dependency; không ghi “latest” không kiểm soát trong tài liệu build.

| Thiết kế | Android Views/XML gợi ý | Jetpack Compose gợi ý |
| --- | --- | --- |
| Theme | `Theme.Material3.Light.NoActionBar` cho bản sáng; `DayNight` khi đã có theme tối được kiểm tra | `MaterialTheme` với color scheme/typography/shapes của dự án |
| App bar | `MaterialToolbar` | `TopAppBar` |
| Nút | `MaterialButton` | `Button`, `OutlinedButton`, `TextButton` |
| Trường nhập | `TextInputLayout` + `TextInputEditText` | `OutlinedTextField` |
| Chọn danh mục | Exposed dropdown thuộc nhóm text field Material | Exposed dropdown thuộc nhóm text field Material |
| Thanh dưới | `BottomNavigationView` | `NavigationBar` |
| Thẻ | `MaterialCardView` | `Card`/`OutlinedCard` theo token |
| Lọc | `Chip`/`ChipGroup` | `FilterChip` |
| Sheet | `BottomSheetDialogFragment` | `ModalBottomSheet` |
| Thông báo | `Snackbar` | `Snackbar` + host |
| Danh sách dài | `RecyclerView` | `LazyColumn`/`LazyVerticalGrid` khi phù hợp |

Bảng là mapping khái niệm, không phải yêu cầu dùng đồng thời hai bộ UI. Tên API cụ thể và khả năng hỗ trợ phụ thuộc phiên bản được chọn.

- Trạng thái màn hình nên được cấp từ ViewModel/UI state khi dùng MVVM; không suy ra “đã đồng bộ” chỉ từ việc ẩn progress.
- Chuỗi đặt trong resource; nội dung có tham số không nối đơn vị/ngày giờ tùy tiện ở nhiều nơi.
- Token Figma ánh xạ sang resource/theme hoặc Compose theme. Không copy mã hex vào từng layout.
- Form khôi phục dữ liệu sau xoay màn hình hoặc tái tạo tiến trình theo thiết kế lưu trữ đã chọn; không làm mất phiếu khi thay đổi cấu hình.

## 17. Những điểm nghiệp vụ phải chốt trước khi khóa thiết kế

| ID | Điểm cần quyết định | Ảnh hưởng giao diện |
| --- | --- | --- |
| OPEN-01 | PCS lẻ thuộc một box hay cả nhóm nhập; box không đầy có chiếm một vị trí kệ không? | Công thức tổng, sinh chi tiết và sức chứa |
| OPEN-02 | Hàng hoàn có kiểm tra tình trạng trước khi cộng khả dụng không? Ai thực hiện và ghi nhận ở đâu? | Trường tình trạng, nhãn chờ kiểm tra, hành động sau hoàn |
| OPEN-03 | Phạm vi “tồn kho” gồm hàng trên kệ, hàng đã giao Pre-Packing và hàng chờ kiểm tra như thế nào? | Báo cáo, tổng quan, đối soát |
| OPEN-04 | Điều chuyển hiển thị tồn dự kiến trên máy ra sao trước khi đồng bộ? | Vị trí hiện tại/dự kiến và số chờ |
| OPEN-05 | Hoàn một phần, đóng lại hoặc chia box có giữ mã cũ hay sinh mã mới? | QR, chi tiết phiếu, theo dõi box |
| OPEN-06 | Quy tắc sửa/xóa phiếu chờ, xử lý phiếu bị từ chối và phiên bản gửi lại | Nút chỉnh sửa, cảnh báo và lịch sử |
| OPEN-07 | Navigation và phạm vi dữ liệu của Team Leader; một tài khoản có thể mang nhiều vai trò không? | Trang chủ, điều hướng và kiểm tra quyền |
| OPEN-08 | Tiền tố/độ dài số box, khoảng mã hợp lệ, tình huống mã không liên tiếp | Form sinh dải mã và lỗi trùng |

Không âm thầm thiết kế thêm quy trình duyệt của quản lý để lấp các khoảng trống này. Cập nhật kịch bản nghiệp vụ trước khi coi màn hình mới là yêu cầu chính thức.

## 18. Checklist nghiệm thu thiết kế và triển khai

### 18.1. Kiểm tra hình thức và tiếp cận

- [ ] Tất cả nút/icon/chip chạm được đạt vùng nhận thao tác tối thiểu 48 × 48 dp, không chồng vùng.
- [ ] Chữ đang hoạt động đạt ngưỡng 4,5:1 của Sanova trên nền thực tế.
- [ ] Icon/biên/focus thiết yếu đạt 3:1 khi áp dụng; divider trang trí được phân biệt rõ với biên nhận diện điều khiển.
- [ ] Không có chữ metadata dưới 12 sp; thông tin quyết định thao tác đạt cỡ dự án quy định.
- [ ] Chữ lớn 200% không làm mất mã, lượng, lỗi hoặc nút thao tác.
- [ ] Không che hàng cuối bằng navigation bar, nút cố định, bàn phím hoặc system bar.
- [ ] Đọc được tiếng Việt có dấu; font và weight thực tế khớp Figma.
- [ ] TalkBack đọc đúng trường, nhãn và thứ tự; không đọc lặp hình trang trí.
- [ ] Trạng thái không chỉ phân biệt bằng màu; chọn item không bị nhầm với đã đồng bộ.

### 18.2. Kiểm tra nghiệp vụ và tương tác

- [ ] Đã đối chiếu đủ 13 use case trong mục 14.
- [ ] Thông tin người lập gắn tài khoản; các lối vào và API kiểm tra đúng quyền.
- [ ] Tên “Xuất kho” đúng bộ phận nhận theo kịch bản; “Đối soát” không bị thay bằng kiểm kê.
- [ ] C020 + 20 box sinh đúng C020–C039; có preview và kiểm tra trùng.
- [ ] PCS lẻ không bị nhân lặp; box nguyên/mã box/PCS được phân biệt.
- [ ] Đổi kệ làm tầng được chọn lại đúng danh mục; nguồn/đích điều chuyển rõ ràng.
- [ ] Phiếu lưu máy không được hiển thị là tồn đã cập nhật.
- [ ] Timeout sau gửi không gây tạo bản sao hoặc thông báo kết quả giả định.
- [ ] Lọc có nháp/áp dụng/đặt lại rõ; quay lại giữ điều kiện và cuộn.
- [ ] Phiếu hoàn hiển thị lượng thực trả và lý do; các giả định còn mở được đánh dấu.

### 18.3. Ma trận kiểm thử tối thiểu của dự án

Đây là ma trận dự án, không phải danh sách thiết bị bắt buộc do Material quy định.

| Nhóm | Ca kiểm thử |
| --- | --- |
| Chiều rộng compact | 320, 360 và 411 dp; kiểm tra nội dung dài và danh sách nhiều dòng |
| Điểm chuyển bố cục | 599/600 dp, 839/840 dp nếu có bản adaptive |
| Máy tính bảng | Ít nhất một cửa sổ medium và một cửa sổ expanded; không cần mô phỏng đầy đủ mọi thiết bị |
| Cỡ chữ | Mặc định, tăng trung gian và tối đa 200% trên thiết bị hỗ trợ |
| Hệ thống | Điều hướng cử chỉ và ba nút khi hỗ trợ; bàn phím mở; xoay màn hình |
| Mạng | Trực tuyến; mất mạng trước gửi; mất mạng sau gửi; phản hồi chậm; xung đột dữ liệu |
| Dữ liệu | Không có dữ liệu; chưa có cache; mã dài/trùng; số lượng lớn; dải mã không hợp lệ; hoàn một phần |
| Camera | Cho phép; từ chối; không thể xin lại; quét sai loại; quét liên tục cùng mã |
| Quyền | Nhân viên; Team Leader; phiên hết hạn; quyền thay đổi khi đang mở màn |

**Hoàn tất một màn hình** khi có layout chính, trạng thái liên quan, điều kiện dữ liệu/quyền, luồng ra/vào và bằng chứng kiểm tra thích hợp. Một ảnh đẹp ở 411 × 891 chưa đủ chứng minh tuân thủ trên thiết bị thật.

## 19. Hướng dẫn dùng tài liệu khi yêu cầu AI/Figma/lập trình viên

Có thể đặt đoạn sau trong yêu cầu phát triển:

```text
Hãy đọc SANOVA_MATERIAL_DESIGN_GUIDELINES.md trước khi thiết kế hoặc sửa UI.

Giữ phong cách Sanova hiện có: nền xám nhạt, thẻ trắng, chữ xanh đậm,
teal cho hành động chính, icon box có dấu nhận diện mùi. Dùng Material 3
và các token đã quy định; không đổi bố cục nghiệp vụ vì sở thích trang trí.

Với mỗi màn hình, đối chiếu use case, tác nhân và trạng thái tương ứng.
Phân biệt dữ liệu đã lưu trên máy với dữ liệu máy chủ đã xác nhận.
Không thêm quy trình duyệt, kiểm kê hoặc giao khách nếu kịch bản không có.

Thiết kế đủ trường hợp tải, rỗng, lỗi và ngoại tuyến liên quan; kiểm tra
vùng chạm 48 dp, tương phản, chữ lớn và chiều rộng compact. Sử dụng
component dùng chung, Auto Layout/ràng buộc thích ứng và nhãn rõ ràng.

Nếu gặp mục [CẦN CHỐT], ghi giả định và ảnh hưởng cụ thể; không trình bày
giả định như một quy tắc nghiệp vụ đã được xác nhận. Khi hoàn thành,
nêu thay đổi, token/component sử dụng và kết quả checklist liên quan.
```

## 20. Nguồn chính thức và giới hạn áp dụng

Ngày tra cứu: **13/11/2026, giờ Việt Nam**. Các nguồn Android và repository có thể tiếp tục cập nhật. Khi nâng phiên bản M3/thư viện hoặc thay theme, phải kiểm tra lại nguồn liên quan và ghi lịch sử thay đổi tài liệu.

Một số trang `m3.material.io` chỉ trả nội dung yêu cầu JavaScript khi truy cập tự động. Các thông số định lượng trong tài liệu này được đối chiếu qua tài liệu Android Developers, tài liệu implementation chính thức và W3C dưới đây; không dùng bản sao cộng đồng làm căn cứ thông số. Liên kết M3 được giữ để nhóm thiết kế xem hướng dẫn trực quan gốc.

### Nguồn được sử dụng

| ID | Nguồn | Nội dung áp dụng |
| --- | --- | --- |
| A01 | [Android — Make apps more accessible](https://developer.android.com/guide/topics/ui/accessibility/apps) | Vùng chạm, tương phản và mô tả tiếp cận |
| A02 | [Android — Grids and units](https://developer.android.com/design/ui/mobile/guides/layout-and-content/grids-and-units) | dp/sp, lưới 4/8 dp |
| A03 | [Android — Material Design 3 in Compose](https://developer.android.com/develop/ui/compose/designsystems/material3) | M3/M3 Expressive, thang chữ và khả năng tùy biến |
| A04 | [Android — Use window size classes](https://developer.android.com/develop/ui/compose/layouts/adaptive/use-window-size-classes) | Ngưỡng cửa sổ và xem xét cả chiều cao |
| A05 | [Google Accessibility — Touch target size](https://support.google.com/accessibility/android/answer/7101858) | Vùng nhận chạm, TouchDelegate và kiểm tra |
| A06 | [Android — Display content edge-to-edge in views](https://developer.android.com/develop/ui/views/layout/edge-to-edge) | SDK 35/Android 15 và insets |
| A07 | [Android — Color for mobile design](https://developer.android.com/design/ui/mobile/guides/styles/color) | Vai trò màu, token, tương phản và thương hiệu |
| A08 | [Google Fonts — Material Symbols guide](https://developers.google.com/fonts/docs/material_symbols) | Các trục tùy biến icon |
| A09 | [Android — Navigation bar](https://developer.android.com/develop/ui/compose/components/navigation-bar) | 3–5 điểm đến ngang cấp |
| A10 | [Material Components Android — Common buttons](https://github.com/material-components/material-components-android/blob/master/docs/components/CommonButton.md) | Các kiểu nút Material và implementation |
| A11 | [Material Components Android — Text fields](https://github.com/material-components/material-components-android/blob/master/docs/components/TextField.md) | Label, helper/error, TextInputLayout |
| A12 | [Android — Chip](https://developer.android.com/develop/ui/compose/components/chip) | Vai trò filter chip và trạng thái chọn |
| A13 | [Android — Bottom sheets](https://developer.android.com/develop/ui/compose/components/bottom-sheets) | Thành phần modal bottom sheet |
| A14 | [Android — Request runtime permissions](https://developer.android.com/training/permissions/requesting) | Xin quyền trong ngữ cảnh; xử lý từ chối |
| A15 | [Android — Snackbar](https://developer.android.com/develop/ui/compose/components/snackbar) | Phản hồi ngắn không chặn |
| A16 | [Android 14 — Non-linear font scaling to 200%](https://developer.android.com/about/versions/14/features#non-linear-font-scaling) | Tăng cỡ chữ phi tuyến và kiểm thử 200% |
| A17 | [Material Components Android — Getting started](https://github.com/material-components/material-components-android/blob/master/docs/getting-started.md) | Theme và đường triển khai Material cho Views |
| W01 | [W3C — Understanding SC 1.4.3, Contrast Minimum](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html) | Ngưỡng tương phản chữ, không làm tròn để đạt |
| W02 | [W3C — Understanding SC 1.4.11, Non-text Contrast](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html) | Tương phản thành phần/đồ họa thiết yếu và ngoại lệ |
| W03 | [W3C — WCAG 2.2, định nghĩa relative luminance](https://www.w3.org/TR/WCAG22/#dfn-relative-luminance) | Công thức tính tương phản từ màu sRGB |

### Liên kết Material Design để tham khảo trực quan

- [Material Design 3 — Foundations](https://m3.material.io/foundations)
- [Material Design 3 — Typography](https://m3.material.io/styles/typography/applying-type)
- [Material Design 3 — Navigation bar](https://m3.material.io/components/navigation-bar/overview)
- [Material Design 3 — Text fields](https://m3.material.io/components/text-fields/overview)
- [Material Design 3 — Chips](https://m3.material.io/components/chips/overview)
- [Material Design 3 — Bottom sheets](https://m3.material.io/components/bottom-sheets/overview)
- [Material Design 3 — Motion](https://m3.material.io/styles/motion)

Các mức vùng chạm và tương phản ở đây là tiêu chí thiết kế/kiểm thử. Tài liệu này không phải chứng nhận ứng dụng đã đạt toàn bộ WCAG hoặc mọi tiêu chí chất lượng Android; cần kiểm tra bản triển khai thật.

### Lịch sử thay đổi

| Phiên bản | Ngày | Thay đổi |
| --- | --- | --- |
| 1.0 | 13/11/2026 | Thiết lập quy tắc Material 3 cho Sanova; token có kiểm tra tương phản; hướng dẫn quét theo dải mã, hoàn hàng, ngoại tuyến/đồng bộ; checklist cho 13 use case |
