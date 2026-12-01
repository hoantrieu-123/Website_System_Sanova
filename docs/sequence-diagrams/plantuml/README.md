# Sơ đồ tuần tự SANOVA (PlantUML)

13 sơ đồ tuần tự của app Android SANOVA theo MVVM, viết bằng PlantUML. Nội dung giống bộ ảnh trong [`../png/`](../png/).

| Ký hiệu | Lớp MVVM | Ví dụ |
|---|---|---|
| `boundary` | View (màn hình Compose) | `LoginScreen`, `InboundFormScreen` |
| `control` | ViewModel | `AuthViewModel`, `InboundViewModel` |
| `control` | Phần xử lý của Model | `SessionManager`, `ReceiptRepository`, Room DAO, Retrofit `SanovaApi` |
| `entity` | Phần dữ liệu của Model | `AccountEntity`, `ReceiptEntity`, `OutboxEntity`, CSDL máy chủ |

Mỗi file `.puml` tự chứa đủ kiểu hiển thị. Phần **Use Case** (Basic course, Alternate courses) nằm trong khối `legend` ở đầu sơ đồ.

## Xem trong VS Code

**Cách 1: Markdown Preview Enhanced** (đã cài trên máy này)

1. Mở file này, bấm `Ctrl+K` rồi `V` (Markdown Preview Enhanced: Open Preview to the Side).
2. Cả 13 sơ đồ ở cuối trang sẽ được vẽ.

> Mặc định Markdown Preview Enhanced gửi mã PlantUML lên `kroki.io` để vẽ. Nếu không muốn gửi nội dung dự án ra ngoài, hãy vẽ trên máy:
> 1. Tải `plantuml.jar` từ https://plantuml.com/download.
> 2. Vào Settings, đặt `markdown-preview-enhanced.plantumlJarPath` bằng đường dẫn tới file vừa tải.
>
> Máy đã có Java 17.

**Cách 2: extension PlantUML** (`jebbs.plantuml`)

1. Mở một file `.puml`, bấm `Alt+D` để xem.
2. Muốn xuất ảnh PNG/SVG cho báo cáo thì dùng lệnh *PlantUML: Export Current Diagram*.

## Danh sách

| Use case | File |
|---|---|
| UC-001 Đăng nhập | [UC-001-dang-nhap.puml](UC-001-dang-nhap.puml) |
| UC-002 Xem lịch sử | [UC-002-xem-lich-su.puml](UC-002-xem-lich-su.puml) |
| UC-003 Tra cứu hàng | [UC-003-tra-cuu-hang.puml](UC-003-tra-cuu-hang.puml) |
| UC-004 Xem báo cáo tồn | [UC-004-xem-bao-cao-ton.puml](UC-004-xem-bao-cao-ton.puml) |
| UC-005 Đối soát | [UC-005-doi-soat.puml](UC-005-doi-soat.puml) |
| UC-006 Quản lý kệ | [UC-006-quan-ly-ke.puml](UC-006-quan-ly-ke.puml) |
| UC-007 Quét mã QR | [UC-007-quet-ma-qr.puml](UC-007-quet-ma-qr.puml) |
| UC-008 Nhập dữ liệu thủ công | [UC-008-nhap-thu-cong.puml](UC-008-nhap-thu-cong.puml) |
| UC-009 Nhập kho | [UC-009-nhap-kho.puml](UC-009-nhap-kho.puml) |
| UC-010 Xuất kho | [UC-010-xuat-kho.puml](UC-010-xuat-kho.puml) |
| UC-011 Điều chuyển | [UC-011-dieu-chuyen.puml](UC-011-dieu-chuyen.puml) |
| UC-012 Hoàn hàng | [UC-012-hoan-hang.puml](UC-012-hoan-hang.puml) |
| UC-013 Đồng bộ dữ liệu | [UC-013-dong-bo-du-lieu.puml](UC-013-dong-bo-du-lieu.puml) |

## Sơ đồ

@import "UC-001-dang-nhap.puml"

@import "UC-002-xem-lich-su.puml"

@import "UC-003-tra-cuu-hang.puml"

@import "UC-004-xem-bao-cao-ton.puml"

@import "UC-005-doi-soat.puml"

@import "UC-006-quan-ly-ke.puml"

@import "UC-007-quet-ma-qr.puml"

@import "UC-008-nhap-thu-cong.puml"

@import "UC-009-nhap-kho.puml"

@import "UC-010-xuat-kho.puml"

@import "UC-011-dieu-chuyen.puml"

@import "UC-012-hoan-hang.puml"

@import "UC-013-dong-bo-du-lieu.puml"
