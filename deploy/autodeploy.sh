#!/usr/bin/env bash
# SANOVA — máy chủ tự cập nhật từ GitHub.
#
# systemd (deploy/systemd/sanova-autodeploy.timer) chạy script này mỗi phút bằng user ubuntu. Mỗi lần:
#   1. Tải tag :main của image API và web trên GHCR. GitHub Actions chỉ đẩy :main sau khi test qua (.github/workflows/ci.yml).
#   2. Nếu là commit chưa deploy (nhãn org.opencontainers.image.revision): sao lưu mã đang chạy (~/sanova-prev) và CSDL
#      (pg_dump), tải đúng mã của commit đó từ GitHub rồi đồng bộ backend/, deploy/, docker-compose*.yml (giữ nguyên .env).
#   3. Gắn tag :live cho image mới (bản đang chạy thành :previous), chạy migration, khởi động lại api và web;
#      Caddy được tạo lại khi Caddyfile đổi.
#   4. Kiểm tra /health/ready và /login qua Caddy. Hỏng thì quay về bản trước và không thử lại commit hỏng
#      cho tới khi có commit mới.
# Không có bản mới thì thoát ngay, không ghi gì. Nhật ký: ~/sanova-deploy.log và `journalctl -u sanova-autodeploy`.
#
# Bật bằng hai dòng trong .env của máy chủ:  SANOVA_IMAGE_PREFIX=ghcr.io/<tài-khoản>/sanova  và  SANOVA_TAG=live.
# Đặt SANOVA_TAG khác "live" (ví dụ ghim bản cũ) thì script không tự cập nhật nữa.
# Script không tự cập nhật chính nó (một commit lỗi không được làm hỏng việc deploy). Cài lại sau khi sửa:
#   sudo install -m 755 deploy/autodeploy.sh /usr/local/bin/sanova-autodeploy
# Xem docs/runbook-ci-cd.md.
set -euo pipefail

APP_DIR="${APP_DIR:-$HOME/sanova}"
PREV_DIR="${PREV_DIR:-$HOME/sanova-prev}"
STATE_DIR="${STATE_DIR:-$HOME/.sanova-deploy}"
BACKUP_DIR="${BACKUP_DIR:-$HOME/sanova-backups/pre-deploy}"
LOG_FILE="${LOG_FILE:-$HOME/sanova-deploy.log}"
KEEP_BACKUPS="${KEEP_BACKUPS:-5}"
HEALTH_TIMEOUT="${HEALTH_TIMEOUT:-180}"

log() {
  local line
  line="$(date -u '+%Y-%m-%d %H:%M:%S UTC') $*"
  echo "$line"
  echo "$line" >> "$LOG_FILE"
}
die() { log "LỖI: $*"; exit 1; }
env_get() { sed -n "s/^$1=//p" "$APP_DIR/.env" | tail -n 1 | tr -d "\r\"'"; }
compose() { docker compose -f docker-compose.yml -f docker-compose.prod.yml "$@"; }
label() { docker image inspect --format "{{ index .Config.Labels \"$2\" }}" "$1" 2>/dev/null || true; }
has_image() { docker image inspect "$1" > /dev/null 2>&1; }
caddy_hash() { sha256sum deploy/Caddyfile 2>/dev/null | cut -d' ' -f1; }

# Gọi qua Caddy trên chính máy chủ (đúng tên miền và chứng chỉ), không phụ thuộc DNS bên ngoài.
healthy() {
  local deadline=$((SECONDS + HEALTH_TIMEOUT))
  while ((SECONDS < deadline)); do
    if curl -fsS -o /dev/null --max-time 10 --resolve "$domain:443:127.0.0.1" "https://$domain/health/ready" &&
      curl -fsS -o /dev/null --max-time 10 --resolve "$domain:443:127.0.0.1" "https://$domain/login"; then
      return 0
    fi
    sleep 5
  done
  return 1
}

mkdir -p "$STATE_DIR"
exec 9> "$STATE_DIR/lock"
flock -n 9 || exit 0 # đang có một lần chạy khác
cd "$APP_DIR"
[[ -f .env ]] || die "không thấy $APP_DIR/.env"

prefix="$(env_get SANOVA_IMAGE_PREFIX)"
tag="$(env_get SANOVA_TAG)"
domain="$(env_get SANOVA_DOMAIN)"
[[ "$prefix" == ghcr.io/* && "$tag" == live ]] || exit 0 # chưa bật, hoặc đang ghim một bản cố định
[[ -n "$domain" ]] || die "SANOVA_DOMAIN trống trong .env"
api="$prefix-api"
web="$prefix-web"

if ! docker pull -q "$api:main" > /dev/null || ! docker pull -q "$web:main" > /dev/null; then
  echo "Không tải được $api:main hoặc $web:main: chưa có image, mất mạng, hoặc gói trên GitHub đang private." >&2
  exit 1
fi
rev="$(label "$api:main" org.opencontainers.image.revision)"
# Hai image phải cùng một commit (CI đẩy lần lượt API rồi web; chưa khớp thì đợi lần sau).
[[ "$rev" =~ ^[0-9a-f]{40}$ && "$rev" == "$(label "$web:main" org.opencontainers.image.revision)" ]] || exit 0
[[ "$rev" == "$(cat "$STATE_DIR/deployed" 2> /dev/null)" ]] && exit 0
[[ "$rev" == "$(cat "$STATE_DIR/failed" 2> /dev/null)" ]] && exit 0

short="${rev:0:7}"
source_url="$(label "$api:main" org.opencontainers.image.source)"
repo="${source_url#https://github.com/}"
[[ "$repo" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] || die "nhãn source của image không hợp lệ: '$source_url'"
log "Có bản mới $short ($source_url/commit/$rev), bắt đầu cập nhật."

# 1. Tải mã của đúng commit trong image.
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
curl -fsSL --retry 3 "https://codeload.github.com/$repo/tar.gz/$rev" | tar -xz -C "$tmp" --strip-components=1 ||
  die "không tải được mã nguồn commit $short từ GitHub"
for f in docker-compose.yml docker-compose.prod.yml deploy/Caddyfile backend/Dockerfile; do
  [[ -f "$tmp/$f" ]] || die "commit $short thiếu $f"
done

# 2. Sao lưu mã đang chạy và CSDL. Không sao lưu được thì dừng: máy chủ vẫn chạy bản cũ.
rsync -a --delete --exclude backups/ "$APP_DIR/" "$PREV_DIR/"
mkdir -p "$BACKUP_DIR"
dump="$BACKUP_DIR/$(date -u +%Y%m%dT%H%M%SZ)-$short.dump"
if ! compose exec -T db pg_dump -U sanova -d sanova -Fc > "$dump" ||
  ! compose exec -T db pg_restore --list < "$dump" > /dev/null; then
  rm -f "$dump"
  die "không sao lưu được CSDL, chưa cập nhật gì"
fi
{ ls -1t "$BACKUP_DIR"/*.dump 2> /dev/null || true; } | tail -n +"$((KEEP_BACKUPS + 1))" | xargs -r rm -f --

# 3. Đồng bộ mã mới (giữ .env, backups/ và tệp riêng của máy chủ trong deploy/).
caddy_before="$(caddy_hash)"
rsync -a --delete "$tmp/backend/" backend/
rsync -a "$tmp/deploy/" deploy/
cp "$tmp/docker-compose.yml" "$tmp/docker-compose.prod.yml" "$tmp/.env.example" .
caddy_changed=false
[[ "$caddy_before" == "$(caddy_hash)" ]] || caddy_changed=true

# 4. :previous = bản đang chạy, :live = bản mới. Compose chạy image :live (SANOVA_TAG=live).
had_live=false
if has_image "$api:live" && has_image "$web:live"; then
  docker tag "$api:live" "$api:previous"
  docker tag "$web:live" "$web:previous"
  had_live=true
fi
docker tag "$api:main" "$api:live"
docker tag "$web:main" "$web:live"

restart() {
  compose up -d --no-build || return 1
  if $caddy_changed; then compose up -d --no-build --force-recreate caddy || return 1; fi
}

if restart && healthy; then
  echo "$rev" > "$STATE_DIR/deployed"
  rm -f "$STATE_DIR/failed"
  docker image prune -f > /dev/null || true
  log "Cập nhật xong $short: https://$domain"
  exit 0
fi

# 5. Hỏng: ghi lại nhật ký, quay về bản trước (mã + image), không thử lại commit này.
log "LỖI: bản $short không chạy được (migration hoặc kiểm tra /health/ready, /login thất bại)."
{
  compose ps -a
  compose logs --no-color --tail 80 migrate api web
} >> "$LOG_FILE" 2>&1 || true
echo "$rev" > "$STATE_DIR/failed"
if $had_live; then
  rsync -a --delete --exclude backups/ --exclude .env "$PREV_DIR/" "$APP_DIR/"
  docker tag "$api:previous" "$api:live"
  docker tag "$web:previous" "$web:live"
  if restart && healthy; then
    log "Đã quay về bản trước. Sửa lỗi rồi push commit mới; CSDL trước khi cập nhật: $dump"
  else
    log "LỖI: quay về bản trước cũng không chạy, cần xử lý tay (docs/runbook-ci-cd.md). CSDL trước khi cập nhật: $dump"
  fi
else
  log "Chưa có bản trước để tự quay về: mã cũ ở $PREV_DIR, CSDL trước khi cập nhật ở $dump (docs/runbook-ci-cd.md)."
fi
exit 1
