# Runbook: sao lưu và khôi phục

Đối tượng: người vận hành máy chủ. Dữ liệu duy nhất cần sao lưu là CSDL PostgreSQL (volume `sanova-db`). API không giữ trạng thái.

## 1. Sao lưu

```bash
scripts/backup.sh
# → backups/sanova-<UTC>.dump (+ .sha256), định dạng custom của pg_dump
```

* Script chạy `pg_dump` **trong container** `db` và ghi thẳng vào thư mục mount `./backups`. Nhờ vậy file nhị phân không đi qua stdout, tránh hỏng dữ liệu trên Windows. Sau đó script kiểm tra file bằng `pg_restore --list`.
* `backups/` đã được gitignore. **Phải chép bản sao lưu ra ngoài máy chủ** (ổ khác, NAS, cloud có mã hóa). Bản sao lưu nằm cùng ổ với CSDL không bảo vệ được khi hỏng ổ.
* Lịch đề xuất (cần chủ hệ thống xác nhận): mỗi ngày sau ca, mỗi giờ trong giờ làm việc, và ngay trước mỗi lần cutover/nâng cấp. Giữ 14 bản hằng ngày và 8 bản hằng tuần.
* Ví dụ cron trên máy chủ Linux: `0 * * * * cd /opt/sanova && scripts/backup.sh >> /var/log/sanova-backup.log 2>&1`

## 2. Diễn tập khôi phục (không đụng CSDL đang chạy)

```bash
scripts/restore-drill.sh                      # bản mới nhất
scripts/restore-drill.sh backups/sanova-….dump
```

Script nạp bản sao lưu vào CSDL tạm `sanova_restore_drill` trên cùng máy chủ Postgres, rồi:

1. so số dòng 14 bảng chính với CSDL đang chạy (số khác nhau là bình thường nếu có ghi sau thời điểm sao lưu);
2. kiểm tra bất biến trên bản khôi phục: tổng `stock_movements.delta_pcs` của mỗi box bằng `box_states.on_shelf_pcs`, và số chỗ đang dùng bằng số box ON_SHELF;
3. xóa CSDL tạm, in **ĐẠT/KHÔNG ĐẠT** (mã thoát 0/1).

Nên diễn tập ít nhất mỗi tháng. Kết quả lần diễn tập trong đợt triển khai này nằm ở [test-results.md](test-results.md).

## 3. Khôi phục thật

> Chỉ làm khi CSDL hỏng hoặc mất. Khôi phục **làm mất mọi phiếu commit sau thời điểm sao lưu**.

1. Thông báo nhân viên ngừng đồng bộ. Phiếu trên điện thoại vẫn được giữ.
2. Dừng API: `docker compose stop api`
3. Sao lưu hiện trạng (nếu còn đọc được): `scripts/backup.sh`
4. Khôi phục:
   ```bash
   docker compose exec -T db psql -U sanova -d postgres -c "DROP DATABASE sanova WITH (FORCE)" -c "CREATE DATABASE sanova"
   docker compose exec -T db pg_restore -U sanova -d sanova --no-owner --exit-on-error /backups/sanova-<thời điểm>.dump
   docker compose run --rm migrate      # áp migration mới hơn bản sao lưu (nếu có)
   docker compose start api
   ```
5. Sau khi API chạy lại:
   * Change feed của điện thoại có cursor lớn hơn máy chủ, nên máy chủ trả `reset=true`. App tự xóa cache đã xác nhận và tải lại; người dùng không phải làm gì.
   * **Phiếu đã SYNCED trên điện thoại nhưng commit sau thời điểm sao lưu sẽ không còn trên máy chủ.** App không tự gửi lại phiếu đã SYNCED. TL lấy danh sách phiếu trong khoảng thời gian bị mất từ lịch sử trên từng máy, đối chiếu thực tế rồi lập phiếu mới.
   * Chạy đối soát cho các ngày bị ảnh hưởng.

## 4. Mục tiêu RPO/RTO

Chưa được chủ hệ thống chốt. Với lịch sao lưu mỗi giờ: RPO ≤ 1 giờ. RTO phụ thuộc kích thước CSDL. Diễn tập trên dữ liệu demo (92 KB) nạp trong khoảng 1 giây. **Chưa đo trên dữ liệu thật.**
