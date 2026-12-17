# Hướng dẫn sử dụng SANOVA Kho (bản v1)

Dành cho **nhân viên kho (NV)** và **trưởng nhóm (TL)**. Đổi ngôn ngữ ở *Tài khoản → Ngôn ngữ* (Tiếng Việt / English).

Mục 3–7 dành cho nhân viên kho. Mặc định trưởng nhóm không lập hay gửi phiếu thay nhân viên (quyết định D01); trưởng nhóm dùng mục 8–9.

## 1. Những điều cần nhớ

* **Phiếu chỉ được tính vào tồn khi máy chủ xác nhận** (trạng thái *Đã đồng bộ*). Phiếu *Chờ đồng bộ* mới nằm trên điện thoại. Các con số kèm chữ "dự kiến" đã tính cả những phiếu này.
* **Chờ xác minh** không có nghĩa là lỗi. App chưa biết máy chủ đã nhận phiếu hay chưa, và sẽ tự hỏi lại trước khi gửi. Phiếu không bao giờ bị gửi trùng.
* Mất mạng vẫn làm việc được: lập phiếu, lưu, tra cứu theo dữ liệu đã tải. Khi có mạng, vào tab **Đồng bộ** để gửi.
* **Cuối ca phải đồng bộ hết.** Trưởng nhóm không nhìn thấy phiếu còn nằm trên điện thoại của bạn.
* **Khi nhập sai hoặc thiếu**, ô đó báo đỏ ngay bên dưới, kèm một thông báo đỏ ở trên cùng màn hình. Thông báo nêu tên ô và lỗi; nếu nhiều ô cùng sai thì ghi số ô và tên các ô. Thông báo tự ẩn sau vài giây, không cần bấm xác nhận; chạm vào nếu muốn ẩn sớm. Lỗi khi lưu phiếu, đăng nhập, mở khóa hay lưu kệ/tầng cũng báo theo cách này.

## 2. Đăng nhập và PIN

1. Lần đầu: nhập *Tên đăng nhập* và *Mật khẩu* khi có mạng, rồi chọn kho nếu bạn làm ở nhiều kho.
2. Đặt **PIN ngoại tuyến** (6–8 số) theo gợi ý trên Trang chủ. PIN chỉ dùng để mở app trên máy này khi mất mạng.
3. Nhập sai PIN 5 lần thì app khóa 5 phút. Khi hết hạn dùng ngoại tuyến, cần đăng nhập lại bằng mật khẩu lúc có mạng. Phiếu trên máy vẫn được giữ.
4. Không dùng chung tài khoản. Mỗi người chỉ thấy phiếu mình lập trên máy.

## 3. Nhập kho

1. *Trang chủ → Nhập kho.*
2. Chọn **Sản phẩm**, hoặc bấm **Quét nhãn box đầu**. App lấy mã, sản phẩm và ngày trên nhãn cũ làm gợi ý; hãy kiểm tra lại "Ngày nhập lô".
3. Điền *Ngày nhập lô*, *Ngày lên kệ*, *Số box*, *Mã box đầu*. Chọn sản phẩm xong, ô *Mã box đầu* có sẵn tiền tố của sản phẩm (ví dụ PEACH → **PE**), chỉ cần gõ tiếp phần số. Đổi sang sản phẩm khác thì tiền tố đổi theo, phần số giữ nguyên. App tự tính *Mã box cuối* (ví dụ LA040 + 4 box → LA043).
4. Chọn **Kệ → Tầng**. Kệ hoặc tầng không đủ chỗ cho số box nhập, hoặc không nhận sản phẩm này, sẽ bị mờ và có ghi lý do. Chọn Tầng **Tất cả** khi muốn xếp số box lần lượt từ tầng 1 lên các tầng trên của kệ (đầy tầng này mới sang tầng sau).
5. Kiểm tra *Quy cách (PCS/box)*: app điền sẵn quy cách của sản phẩm; chạm mũi tên ▾ để chọn **48** hoặc **50**, hoặc gõ thẳng số khác vào ô. Nhập *Lý do nhập* nếu cần (không bắt buộc), xem khung **Xem trước**, rồi bấm **Sinh chi tiết**. App hiện bảng tóm tắt mọi thông tin vừa nhập (sản phẩm, ngày, số box, mã box đầu và cuối, vị trí nhận, quy cách, tổng dự kiến). Bấm **Xác nhận sinh** để sinh chi tiết, hoặc **Kiểm tra lại** để quay về sửa.
6. Ở màn xem lại: box nào lẻ thì bấm vào dòng đó để sửa **PCS thực tế**. Box lẻ không có trong dải thì dùng **Thêm box lẻ**. Muốn thêm sản phẩm hoặc dải khác thì bấm **Thêm nhóm**. Muốn xóa dòng: **nhấn giữ** một dòng để chọn, chạm thêm dòng khác hoặc bấm **Chọn tất cả**, rồi bấm **Xóa dòng hàng lẻ**.
7. Bấm **Lưu phiếu nhập**. Phiếu chuyển sang *Chờ đồng bộ*.

## 4. Xuất kho

1. *Trang chủ → Xuất kho.*
2. **Nhấn giữ** một box để chọn, khi đó mọi box hiện ô chọn; chạm box khác để chọn thêm hoặc bỏ chọn. Bấm **Chọn tất cả** (cạnh *Đã chọn*) để chọn mọi box đang hiện theo ô tìm và bộ lọc; mỗi phiếu tối đa 200 box. Hoặc bấm biểu tượng quét để **quét nhiều box** liên tục; quét nhầm thì bấm **Quét lại** (cạnh *Đã chọn*) để xóa danh sách vừa quét và quét lại từ đầu, app hỏi lại trước khi xóa. Chỉ box đang trên kệ và chưa nằm trong phiếu chờ khác mới được nhận.
3. **Tiếp tục**, rồi chọn *Bộ phận nhận* (ví dụ Pre-Packing), *Ngày xuất* và *Lý do xuất*.
4. **Xem lại**, rồi **Lưu phiếu xuất**. App hiện bảng tóm tắt phiếu: bộ phận nhận, người lập, ngày giao, lý do, vị trí nguồn, tổng lượng và từng box. Phiếu chỉ được lưu vào điện thoại khi bạn bấm **Xác nhận lưu**. Mỗi box xuất nguyên thùng, với số PCS thực tế của thùng đó.

## 5. Điều chuyển

1. *Trang chủ → Điều chuyển.* Chọn **Vị trí nguồn**, rồi chọn hoặc quét các box tại vị trí đó. Cách chọn giống Xuất kho: nhấn giữ một box, chạm thêm box khác, hoặc bấm **Chọn tất cả**. Mỗi thẻ vị trí ghi số box theo từng quy cách, mỗi quy cách một dòng (ví dụ "5 box × 48 PCS", dòng dưới "7 box × 50 PCS").
2. **Chọn vị trí đích.** Danh sách hiện số chỗ còn trống. Bạn cũng có thể **Quét vị trí** trên nhãn kệ. Vị trí quét được phải đạt cùng điều kiện như trong danh sách: khác vị trí nguồn, đang sử dụng, nhận sản phẩm của các box và đủ chỗ. Nếu không đạt, app báo lý do và giữ nguyên vị trí đích đã chọn.
3. Nhập *Lý do điều chuyển*, kiểm tra số chỗ "hiện tại → dự kiến" ở cả nguồn và đích, rồi **Lưu điều chuyển**. App hiện bảng tóm tắt phiếu (nguồn, đích, lý do, tổng lượng và từng box); bấm **Xác nhận lưu** để lưu vào điện thoại.

## 6. Hoàn hàng

1. *Trang chủ → Hoàn hàng.* Chọn *Bộ phận hoàn*, *Ngày hoàn*, *Lý do hoàn*, và tick **xác nhận hàng đủ điều kiện lên kệ**.
2. Nhập hoặc quét **mã box đã xuất**. App tự tìm dòng xuất; nếu có nhiều phiếu xuất gốc thì chọn đúng phiếu. App hiện số PCS *còn được hoàn*.
3. Chọn hình thức:
   * **Nguyên box**: hoàn đủ toàn bộ PCS đã xuất về **thùng gốc**.
   * **Hàng lẻ**: nhập số PCS hoàn, rồi chọn thùng nhận:
     * *Thùng gốc*: chỉ chọn được khi thùng gốc không còn ở trên kệ.
     * *Gộp vào thùng đang trên kệ*: cùng sản phẩm, cùng lô; không dùng thêm chỗ.
     * *Thùng mới*: ô mã box mới có sẵn tiền tố sản phẩm, gõ tiếp phần số; dùng 1 chỗ. Ô *Quy cách thùng mới* điền sẵn quy cách thùng gốc; chọn **48** / **50** hoặc nhập số khác nếu thùng mới khác loại. Số PCS hoàn không được vượt quy cách này.
4. Chọn *Kệ nhận → Tầng nhận* (thùng gộp thì lấy luôn vị trí của thùng đó). Thẻ **Thông tin box** cập nhật ngay theo dữ liệu đã nhập. Mỗi phiếu hoàn một box.
5. Bấm **Đối chiếu**; ô nào còn thiếu sẽ báo lỗi và hết lỗi ngay khi sửa xong. Sau đó **Lưu phiếu hoàn**.

## 7. Đồng bộ

* Tab **Đồng bộ** có hai thẻ: *Chờ đồng bộ* và *Cần xử lý*.
* Chọn phiếu giống chọn box ở Xuất kho và Điều chuyển. Lúc đầu thẻ phiếu không có ô chọn; chạm vào phiếu để mở chi tiết. **Nhấn giữ** một phiếu để chọn phiếu đó, khi đó mọi phiếu hiện ô chọn. Chạm phiếu khác để chọn thêm, chạm lại phiếu đã chọn để bỏ chọn, hoặc bấm **Chọn tất cả** để chọn mọi phiếu chờ. Bỏ chọn hết, hoặc bấm **Bỏ chọn**, thì ô chọn ẩn đi. Phiếu đang gửi không chọn được.
* Bấm **Đồng bộ n phiếu** (cần mạng) hoặc **Đồng bộ khi có mạng** (app tự gửi khi có kết nối).
* Nếu bấm khi điện thoại đang ngoại tuyến, app hiện thông báo *Thiết bị đang ngoại tuyến*. Phiếu đã chọn được giữ trên máy, vẫn nằm trong danh sách *Chờ đồng bộ*, và app tự gửi khi có mạng.
* Phiếu phụ thuộc phiếu khác (ví dụ xuất box vừa nhập offline) sẽ được đề nghị **Gửi kèm** phiếu trước.
* **Cần xử lý** nghĩa là máy chủ không áp dụng phiếu và tồn không đổi. Mở phiếu để đọc *Chi tiết lỗi* và *cách xử lý*, sửa rồi bấm **Tạo bản thay thế**.
* **Chờ xác minh**: bấm **Xác minh với máy chủ** khi có mạng. Nếu không muốn phiếu này được áp dụng nữa, bấm **Hủy phiếu**. App sẽ hiển thị đúng kết quả máy chủ trả về.
* Phiếu đã lưu nhưng **chưa gửi lần nào** có thể **Chuyển về nháp** để sửa.

## 8. Tra cứu, lịch sử, thông báo

* **Tra cứu**: tìm mã box, vị trí, sản phẩm, hoặc quét mã box. Màn hình luôn ghi "dữ liệu tải lúc…".
* **Lịch sử**: NV thấy phiếu mình lập; TL thấy mọi phiếu của kho. Có bộ lọc theo ngày, loại, trạng thái, sản phẩm, người lập.
* **Thông báo** (biểu tượng chuông): diễn biến phiếu, như đã đồng bộ hoặc bị từ chối. Thông báo được cập nhật khi mở app hoặc khi đồng bộ; bản này chưa có thông báo đẩy.

## 9. Dành cho trưởng nhóm

* **Kệ và tầng** (cần mạng): thêm/sửa kệ, thêm tầng, đặt *sức chứa (số box)* và *sản phẩm được phép*. Không giảm được sức chứa xuống dưới số box đang có, và không ngưng sử dụng kệ còn hàng.
* **Nhãn vị trí**: mở tầng, bấm biểu tượng QR, rồi **Chia sẻ / In nhãn** để gửi ảnh nhãn sang ứng dụng in.
* **Báo cáo tồn kệ**: chọn khoảng ngày và sản phẩm. *Chưa đủ dữ liệu* nghĩa là khoảng ngày nằm trước ngày bắt đầu sổ; số này không phải 0. Bấm một dòng để xem các phiếu nguồn.
* **Kiểm kê**: chọn phạm vi, rồi **Tải dữ liệu kiểm kê**. Mở các mục *Lệch* hoặc *Thiếu dữ liệu* để ghi nguyên nhân và hướng xử lý. Việc lưu chỉ ghi chú, **không sửa tồn**. Muốn sửa tồn phải lập phiếu.
* **Phiếu bị từ chối**: danh sách phiếu máy chủ đã từ chối mà chưa có bản thay thế. Nhắc người lập xử lý.

## 10. Khi gặp sự cố

| Thấy gì | Làm gì |
|---|---|
| "Đang ngoại tuyến" | Tiếp tục làm. Gửi khi có mạng. |
| "Cần đăng nhập lại" | Đăng nhập bằng đúng tài khoản khi có mạng. Phiếu vẫn còn. |
| "Sai tên đăng nhập hoặc mật khẩu." | Kiểm tra lại; mật khẩu phân biệt chữ hoa/thường. Sai 5 lần liên tiếp sẽ bị khóa đăng nhập 5 phút. Quên mật khẩu: báo quản trị hệ thống đặt lại, rồi đăng nhập lại trên từng máy. Phiếu trên máy vẫn còn. |
| "Không có box … trong dữ liệu đã tải" | Kết nối mạng để tải dữ liệu mới. Nếu vẫn không có, báo TL. |
| Phiếu *Cần xử lý* | Đọc lỗi, tạo bản thay thế. Không lập phiếu mới trùng nội dung. |
| Camera không quét được | Bật đèn, giữ máy cách nhãn khoảng 15–25 cm, hoặc bấm **Nhập tay**. |
| Nhiều nhãn cùng lọt vào camera | App đọc nhãn gần giữa khung nhất. Đưa nhãn cần quét vào giữa khung. |
| Quét nhầm mã, muốn quét mã khác | Bấm **Quét lại**, hoặc chạm vào vùng camera khi đang hiện *Đã nhận mã*, rồi quét mã đúng. Mã vừa quét được bỏ qua 2 giây để camera không đọc lại ngay nhãn cũ; nhãn khác đọc được ngay. Ở màn quét nhiều box, **Quét lại** xóa cả danh sách vừa quét (app hỏi lại trước khi xóa). |
