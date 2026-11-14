# Định dạng mã box và QR

Phần mềm đọc cả nhãn cũ đang dán trên box lẫn QR mới do hệ thống in. Chung một nguyên tắc: **QR chỉ cung cấp ứng viên.** App luôn đối chiếu với danh mục, cache và cuối cùng là máy chủ. App không mở URL, không chạy nội dung trong QR, và từ chối chuỗi dài quá 512 ký tự hoặc có ký tự điều khiển.

Bộ phân tích: `android/app/src/main/java/com/sanova/wms/core/domain/QrParser.kt` (`QrParserTest`) và `backend/src/Sanova.Core/QrParser.cs` (`CoreTests`).

## 1. Mã box

* Dạng `TIỀN TỐ + SỐ`: 1–4 chữ cái in hoa, 1–6 chữ số, số thứ tự từ 1 đến 9999.
* Chuẩn hóa: bỏ khoảng trắng, đổi sang chữ hoa, đệm tối thiểu 3 chữ số. `la0001`, `LA 001`, `LA001` là **cùng một mã** (`LA001`).
* Dải mã khi nhập: mã cuối = số đầu + số box − 1, ví dụ `LA040` + 4 box → `LA040…LA043`. Dải vượt 9999 hoặc vượt 200 dòng/phiếu bị từ chối.
* Mã box là duy nhất trong một kho. Máy chủ chặn trùng (`BOX_CODE_EXISTS`) kể cả khi hai máy offline cùng nhập một mã.

## 2. Các dạng QR được chấp nhận

| Dạng | Ví dụ nội dung | Kết quả |
|---|---|---|
| Mã thuần | `LA021` | `Box(LA021)` |
| Nhãn cũ 2–4 dòng | `STT: 12`<br>`LAVENDER LA021`<br>`Date: 05/11/2026` | `LegacyLabel`: mã, tên mùi, ngày trên nhãn. Ngày theo `dd/MM/yyyy`, kiểm tra nghiêm ngặt (31/02 bị từ chối). |
| QR box mới | `{"v":1,"t":"BOX","w":"SANOVA","id":"<uuid>","c":"LA021"}` | `TypedBox`. Mã kho khác kho đang làm thì bị từ chối. |
| QR vị trí | `{"v":1,"t":"LOC","w":"SANOVA","id":"<uuid>","c":"T001-L2"}` | `Location`. In từ màn Nhãn vị trí (TL). |
| QR sản phẩm | `{"v":1,"t":"PRD","c":"LAVENDER"}` | `Product` |
| URL, JSON hỏng, `v` khác 1, loại lạ | | `Invalid` kèm lý do |

### Mỗi ô nhập chấp nhận dạng nào

| Ngữ cảnh quét (`ScanPurpose`) | Chấp nhận | Kiểm tra thêm |
|---|---|---|
| Nhập mới: nhãn box đầu (`NEW_BOX`) | Box, nhãn cũ, QR box | Tiền tố phải thuộc một sản phẩm. Mã chưa có trong cache và chưa quét trong phiên. Tên mùi trên nhãn cũ phải khớp tiền tố (`scan_label_conflict`). Ngày trên nhãn chỉ là gợi ý cho "Ngày nhập lô", người dùng kiểm tra lại. |
| Xuất / điều chuyển (`EXISTING_BOX`, quét nhiều) | Box, nhãn cũ, QR box | Box có trong cache, đang trên kệ, không nằm trong phiếu chờ khác |
| Tra cứu (`LOOKUP_BOX`) | Box, nhãn cũ, QR box | Box có trong cache |
| Hoàn hàng (`RETURN_BOX`) | Box, nhãn cũ, QR box | Tra dòng xuất qua máy chủ, hoặc cache khi offline |
| Vị trí (`LOCATION`) | Chỉ QR vị trí | Vị trí thuộc kho đang làm |
| Sản phẩm (`PRODUCT`) | QR sản phẩm, hoặc suy ra từ tiền tố mã box | |

Quét một mã đã được nhận trong cùng phiên chỉ ghi nhận một lần. Camera tạm dừng sau mỗi mã khi đang quét đơn.

## 3. Bảng alias sản phẩm (đang seed)

Hai bộ mã **khác nhau**: *tiền tố box* nằm trên nhãn, còn *mã gõ nhanh* chỉ dùng trong bảng tính cũ. Tên cũ dùng để khớp nhãn cũ và dữ liệu Excel.

| Sản phẩm | Tiền tố box | Mã gõ nhanh | Tên cũ được nhận |
|---|---|---|---|
| LEMONGRASS | LE | G | LEMONGRASS, LEMON |
| PEACH | PE | P | PEACH |
| OCEAN | OC | O | OCEAN |
| LAVENDER | LA | L | LAVENDER |
| VANI | VA | V | VANI, VANILLA |
| MELON | ME | M | MELON |
| GENTLEMAN | GE | GT | GENTLEMAN, GENTLEMENT |
| MOTION | MO | MT | MOTION |

Quy cách mặc định là 48 PCS/box. Người lập phiếu nhập có thể sửa theo thực tế. Danh mục nằm ở `CatalogSeeder.Products` (`backend/src/Sanova.Api/Seed/Seeding.cs`). Thêm alias bằng migration hoặc lệnh seed, không sửa trực tiếp trong app.

## 4. Mã trong dữ liệu Excel cũ

Bộ đọc Excel (`import-excel`) nhận dạng thêm mã có tiền tố ngày `ddMMyy` dán liền mã box, ví dụ `051126LA021` → ngày 05/11/2026, mã `LA021`. Các dòng này chỉ được **phân loại và báo cáo** (dry-run/stage) và không tự tạo tồn. Xem [runbook-import-cutover.md](runbook-import-cutover.md).
