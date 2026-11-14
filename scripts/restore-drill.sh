#!/usr/bin/env bash
# Diễn tập khôi phục: nạp một bản sao lưu vào CSDL tạm "sanova_restore_drill" trên cùng máy chủ Postgres,
# so số dòng các bảng chính với CSDL đang chạy và kiểm tra bất biến tồn kho, rồi xóa CSDL tạm.
# KHÔNG đụng tới CSDL "sanova" đang chạy.
#   scripts/restore-drill.sh [backups/sanova-....dump]   (mặc định: bản mới nhất)
set -euo pipefail
cd "$(dirname "$0")/.."

dump="${1:-$(ls -t backups/*.dump 2> /dev/null | head -1)}"
[ -n "$dump" ] && [ -f "$dump" ] || { echo "Không tìm thấy file .dump trong backups/"; exit 1; }
name=$(basename "$dump")
drill=sanova_restore_drill
psql() { docker compose exec -T db psql -U sanova -v ON_ERROR_STOP=1 "$@" | tr -d '\r'; }

if [ -f "backups/$name.sha256" ] && command -v sha256sum > /dev/null; then
  (cd backups && sha256sum -c "$name.sha256")
fi

psql -d postgres -qc "DROP DATABASE IF EXISTS $drill" -c "CREATE DATABASE $drill" > /dev/null
start=$(date +%s)
docker compose exec -T db pg_restore -U sanova -d "$drill" --no-owner --exit-on-error "/backups/$name"
echo "Khôi phục $name vào $drill: $(( $(date +%s) - start )) giây"

status=0
printf '%-26s %10s %10s\n' "bảng" "đang chạy" "khôi phục"
for t in warehouses users products shelves locations location_occupancy boxes box_states receipts receipt_lines \
         stock_movements issue_line_balances sync_operations receipt_events; do
  live=$(psql -d sanova -tAc "select count(*) from $t")
  restored=$(psql -d "$drill" -tAc "select count(*) from $t")
  mark=""
  [ "$live" = "$restored" ] || mark="  ← khác (có thể do ghi sau thời điểm sao lưu)"
  printf '%-26s %10s %10s%s\n' "$t" "$live" "$restored" "$mark"
done

# Bất biến trên bản khôi phục: tổng chuyển động của mỗi box = PCS trên kệ; chỗ dùng = số box ON_SHELF.
bad_boxes=$(psql -d "$drill" -tAc "select count(*) from box_states s left join (select box_id, sum(delta_pcs) p from stock_movements group by box_id) m on m.box_id = s.box_id where coalesce(m.p, 0) <> s.on_shelf_pcs")
bad_slots=$(psql -d "$drill" -tAc "select count(*) from location_occupancy o left join (select current_location_id id, count(*) c from box_states where physical_state = 'ON_SHELF' group by current_location_id) b on b.id = o.location_id where coalesce(b.c, 0) <> o.occupied_slots")
echo "Box lệch sổ chuyển động: $bad_boxes | Vị trí lệch số chỗ: $bad_slots"
[ "$bad_boxes" = "0" ] && [ "$bad_slots" = "0" ] || status=1

psql -d postgres -qc "DROP DATABASE $drill" > /dev/null
[ $status -eq 0 ] && echo "DIỄN TẬP KHÔI PHỤC: ĐẠT" || echo "DIỄN TẬP KHÔI PHỤC: KHÔNG ĐẠT"
exit $status
