#!/usr/bin/env bash
# Sao lưu PostgreSQL (định dạng custom của pg_dump) vào ./backups, kèm file .sha256.
# Chạy từ bất kỳ đâu: scripts/backup.sh   (cần stack docker compose đang chạy dịch vụ db)
set -euo pipefail
cd "$(dirname "$0")/.."

ts=$(date -u +%Y%m%dT%H%M%SZ)
name="sanova-$ts.dump"

# Ghi trực tiếp trong container vào thư mục mount ./backups (tránh hỏng dữ liệu nhị phân khi đi qua stdout).
docker compose exec -T db pg_dump -U sanova -d sanova -Fc -f "/backups/$name"
# File phải đọc được bằng pg_restore thì mới coi là bản sao lưu hợp lệ.
docker compose exec -T db pg_restore --list "/backups/$name" > /dev/null

if command -v sha256sum > /dev/null; then
  (cd backups && sha256sum "$name" > "$name.sha256")
fi
echo "OK backups/$name ($(du -h "backups/$name" | cut -f1))"
