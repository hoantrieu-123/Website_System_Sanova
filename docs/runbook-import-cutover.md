# Runbook: nhập dữ liệu và chuyển sang hệ thống (cutover)

Đối tượng: người triển khai/IT cùng trưởng nhóm kho. Mục tiêu: lấy **tồn trên kệ thực tế** làm mốc đầu cho hệ thống, không cộng dồn số tổng từ Excel.

> Nguyên tắc: file Excel/Word gốc **không bao giờ bị sửa**. Công cụ chỉ đọc (kiểm tra bằng SHA-256 trước/sau). Dry-run/stage không tạo tồn. Tồn đầu chỉ nạp từ danh sách box thực đã đếm, dán nhãn và được xác nhận.

## 0. Chuẩn bị

1. Máy chủ chạy bằng `docker compose` theo [DEVELOPER_README.md](../DEVELOPER_README.md). Migration đã chạy (dịch vụ `migrate`).
2. Danh mục sản phẩm: `docker compose run --rm api seed-catalog`. Danh sách sản phẩm và alias ở [qr-formats.md](qr-formats.md).
3. Tạo kho và tài khoản thật (không dùng tài khoản demo):
   ```bash
   docker compose run --rm api create-warehouse --code SANOVA --name "Kho SANOVA" --tz Asia/Manila
   # mật khẩu đọc từ biến môi trường, không đặt trên dòng lệnh (read -s: không hiện lên màn hình, không vào lịch sử shell):
   read -rsp "Mật khẩu: " NEW_PW; echo; export NEW_PW
   docker compose run --rm -e NEW_PW api create-user --username tl.kho01 --employee-code TL01 \
       --display-name "…" --warehouse SANOVA --role TEAM_LEADER --password-env NEW_PW
   unset NEW_PW
   ```
   Quên mật khẩu hoặc bị khóa tạm: nhập mật khẩu mới bằng `read -rsp` như trên, rồi chạy `docker compose run --rm -e NEW_PW api reset-password --username tl.kho01 --password-env NEW_PW`. Lệnh thu hồi mọi phiên của tài khoản, nên mọi máy phải đăng nhập lại. Phiếu chờ đồng bộ trên máy vẫn còn.
4. Sao lưu trước mỗi bước có ghi dữ liệu: `scripts/backup.sh` (xem [runbook-backup-restore.md](runbook-backup-restore.md)).

## 1. Khảo sát workbook (dry-run)

```bash
# Linux/macOS; trên Git Bash Windows thêm: export MSYS_NO_PATHCONV=1 và dùng đường dẫn dạng C:/...
docker compose run --rm --no-deps -v "/duong/dan/file-goc:/data:ro" -v "$PWD/import-reports:/reports" \
    api import-excel --file /data/Sanova_QuanLy_Ke_TonKho_v4.xlsx --warehouse SANOVA --mode dry-run --out /reports
```

* Kết quả nằm trong `import-reports/` (đã gitignore vì có dữ liệu kinh doanh): `*.report.md`, `*.report.json` và `*.suggested-locations.csv` nếu có sheet danh mục.
* Mã thoát: `0` đã phân tích; `2` không mở được workbook. Ví dụ hai file PRE_PACKING làm thư viện ClosedXML lỗi; cách xử lý là mở bằng Excel, *lưu thành bản sao* rồi chạy lại trên bản sao.
* Đọc kỹ các mục **Vấn đề**:
  * `CAPACITY_UNIT_MISMATCH`: sức chứa trong Excel ghi bằng PCS, phải đổi sang **số chỗ box**.
  * `OPENING_AGGREGATE_NO_BOX_ID`: dòng tồn tổng không có mã box, nên không dùng làm tồn đầu được.
  * `PLACEHOLDER_LOCATION_NOT_REAL`: vị trí giả như `KHONG_RO_VI_TRI`.
  * Mã box có tiền tố ngày (`180826PE001`), mã có khoảng trắng (`LA 001`), và các mục cần xác nhận ở [decisions.md §C](decisions.md).
* `--mode stage` ghi các dòng đã phân loại vào `import_batches`/`import_rows` để lưu vết kiểm toán. Chế độ này **vẫn không tạo tồn**.

## 2. Nạp kệ/tầng (import-locations)

Chuẩn bị CSV UTF-8 theo mẫu [templates/locations.example.csv](templates/locations.example.csv). Các dòng trong mẫu chỉ là ví dụ, phải thay bằng số liệu thật đã xác nhận.

| Cột | Bắt buộc | Ghi chú |
|---|---|---|
| `shelfCode` | ✔ | Ví dụ `T001` |
| `shelfName` | | Mặc định là "Kệ {mã}" |
| `tierCode` | ✔ | Ví dụ `1`, `2`, `K0`. Mã vị trí sinh ra = `{kệ}-L{tầng}`. |
| `tierName` | | |
| `capacitySlots` | ✔ | **Số chỗ box** (≥ 0), không phải PCS |
| `allowedProducts` | | Mã sản phẩm hoặc alias, cách nhau bằng `;`. Bỏ trống nghĩa là mọi sản phẩm. |
| `needsConfirmation` | | `YES` làm dòng bị từ chối. Đổi thành `NO` sau khi đã xác nhận. |

```bash
docker compose run --rm --no-deps -v "$PWD/cutover:/data:ro" api import-locations --file /data/locations.csv --warehouse SANOVA --mode dry-run
docker compose run --rm --no-deps -v "$PWD/cutover:/data:ro" api import-locations --file /data/locations.csv --warehouse SANOVA --mode commit
```

Có bất kỳ dòng lỗi nào thì **không ghi gì cả**. Sửa file rồi chạy lại.

## 3. Kiểm đếm thực tế và nạp tồn đầu (import-opening)

1. Chọn **ngày mốc** (ví dụ ngày đầu tháng). Ngừng xuất/nhập trong lúc đếm.
2. Đếm từng box trên kệ: dán nhãn mã box nếu box chưa có, ghi vị trí, quy cách và **PCS thực tế** (box lẻ ghi số thật).
3. Điền CSV theo mẫu [templates/opening.example.csv](templates/opening.example.csv):

| Cột | Bắt buộc | Ghi chú |
|---|---|---|
| `boxCode` | ✔ | Được chuẩn hóa (`LA 1` → `LA001`). Trùng mã thì cả file bị từ chối. |
| `product` | ✔ | Mã sản phẩm hoặc alias |
| `locationCode` | ✔ | Mã vị trí đã tạo ở bước 2 |
| `packSize` | ✔ | > 0. Không tự áp 48. |
| `actualPcs` | ✔ | 1…packSize |
| `receivedDate` | ✔ | `yyyy-MM-dd`, không sau ngày mốc |
| `shelvedDate` | | Mặc định là ngày mốc |
| `externalBatchCode` | | |

```bash
docker compose run --rm --no-deps -v "$PWD/cutover:/data:ro" api import-opening --file /data/opening.csv --warehouse SANOVA \
    --business-date 2026-12-01 --mode dry-run
docker compose run --rm --no-deps -v "$PWD/cutover:/data:ro" api import-opening --file /data/opening.csv --warehouse SANOVA \
    --business-date 2026-12-01 --mode commit
```

* Commit đi qua **chính commit engine** của app, với loại phiếu INBOUND và nguồn IMPORT. Vì vậy sức chứa, trùng mã và sản phẩm được phép đều được kiểm tra như phiếu thường.
* `ledger_start_date` của kho được đặt bằng ngày mốc. Báo cáo trước ngày này hiển thị *Chưa đủ dữ liệu*.
* Chạy lại cùng file sẽ không cộng thêm: checksum và ID xác định trước đảm bảo việc này (đã kiểm thử). File khác (đã sửa) là một lần nạp mới, nên chỉ chứa box **chưa** nạp.

## 4. Kiểm tra sau nạp

1. TL đăng nhập app, vào **Báo cáo tồn kệ** cho ngày mốc. Tồn cuối phải bằng tổng PCS đã đếm.
2. **Đối soát** ngày mốc: kết quả phải là 0 lệch.
3. Đi kiểm ngẫu nhiên vài vị trí: tra cứu trên app phải khớp box thực tế.

## 5. Đi vào vận hành

* Nhân viên đăng nhập lần đầu khi có mạng và đặt PIN ngoại tuyến.
* Ngừng ghi tồn kệ trên Excel từ ngày mốc. Excel cũ chỉ giữ để tra cứu.
* Tuần đầu: cuối mỗi ngày đồng bộ hết phiếu trên mọi máy, rồi TL chạy đối soát.

## 6. Quay lui

* **Trước khi app được dùng thật:** khôi phục bản sao lưu chụp ngay trước bước 2/3 (xem [runbook-backup-restore.md](runbook-backup-restore.md)), sửa CSV rồi nạp lại.
* **Sau khi đã có phiếu thật:** không xóa dữ liệu. Sửa sai bằng phiếu điều chuyển/xuất/nhập mới có lý do rõ ràng, để sổ chuyển động luôn chỉ ghi thêm.
