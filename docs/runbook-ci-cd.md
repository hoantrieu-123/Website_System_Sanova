# Cập nhật tự động từ GitHub (CI/CD)

Commit lên nhánh `main` của repo [hoantrieu-123/Website_System_Sanova](https://github.com/hoantrieu-123/Website_System_Sanova) thì máy chủ tự cập nhật API và web quản trị. Không cần đóng gói, scp hay SSH như [runbook-deploy-web.md](runbook-deploy-web.md); cách làm tay đó vẫn dùng được khi cần.

```
Laptop ── git push (main) ──► GitHub Actions: test backend → build image API + web → GHCR (:main, :sha-xxxxxxx)
                                                                                          │
Máy chủ EC2 ── sanova-autodeploy.timer (mỗi phút) ── /usr/local/bin/sanova-autodeploy ◄───┘
   kéo :main về → sao lưu mã và CSDL → lấy compose/Caddyfile của đúng commit đó → migration
   → khởi động lại api, web → kiểm tra /health/ready và /login → hỏng thì quay về bản trước
```

- Workflow: [.github/workflows/ci.yml](../.github/workflows/ci.yml). Script máy chủ: [deploy/autodeploy.sh](../deploy/autodeploy.sh). systemd: [deploy/systemd/](../deploy/systemd/).
- CI chỉ chạy khi commit đổi `backend/`, `deploy/`, `docker-compose*.yml` hoặc chính workflow. Sửa app Android hay tài liệu thì máy chủ không deploy lại. App Android vẫn cần build APK như cũ.
- Test hỏng thì không có image mới, máy chủ giữ nguyên bản đang chạy.
- Chạy CI bằng tay (ví dụ sau lần push đầu vào repo trống, lần đó bộ lọc `paths` không kích hoạt): tab **Actions** → **CI** → **Run workflow**, chọn nhánh `main`.
- Máy chủ tự hỏi GitHub. GitHub không gửi lệnh vào máy chủ, nên không mở thêm cổng và repo không giữ khóa SSH hay mật khẩu nào.
- Repo là **public**: tuyệt đối không commit `.env`, khóa SSH (`*.pem`), keystore, token, mật khẩu. `.gitignore` đã chặn các tệp này. Pull request từ người ngoài chỉ chạy test trên máy của GitHub.

## Dùng hằng ngày

```bash
git add <tệp> && git commit -m "Mô tả thay đổi"
git push                      # nhánh main
```

1. Tab **Actions** trên GitHub: job *Test backend* rồi *Build và đẩy image*, khoảng 5–8 phút.
2. Trong khoảng 1 phút sau đó máy chủ cập nhật. Có thể kiểm tra trên máy chủ:

```bash
tail -n 20 ~/sanova-deploy.log                     # "Có bản mới …", "Cập nhật xong …" hoặc "LỖI: …"
journalctl -u sanova-autodeploy -n 50 --no-pager   # chi tiết từng lần chạy
systemctl list-timers sanova-autodeploy.timer      # lần kiểm tra kế tiếp
```

Không có bản mới thì script thoát ngay và không ghi gì vào `~/sanova-deploy.log`.

## Khi bản mới không chạy

- Script tự quay về bản trước (mã + image) và ghi `LỖI` kèm trạng thái, log của `migrate`, `api`, `web` vào `~/sanova-deploy.log`. Commit hỏng không bị thử lại: sửa lỗi rồi push commit mới.
- CSDL ngay trước mỗi lần cập nhật nằm ở `~/sanova-backups/pre-deploy/` (giữ 5 bản gần nhất, đã kiểm tra bằng `pg_restore --list`). Migration đã chạy thì quay về image cũ không hoàn tác CSDL. Cần khôi phục thì chép tệp vào `~/sanova/backups/` rồi làm theo [runbook-backup-restore.md](runbook-backup-restore.md).
- Mã của lần chạy trước nằm ở `~/sanova-prev`.

### Ghim một bản cố định (tạm dừng tự cập nhật)

Mỗi commit có image `sha-<7 ký tự đầu của commit>` trên GHCR.

```bash
cd ~/sanova
sed -i 's/^SANOVA_TAG=.*/SANOVA_TAG=sha-1a2b3c4/' .env
docker compose -f docker-compose.yml -f docker-compose.prod.yml pull migrate api web
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --no-build
```

Script bỏ qua mọi bản mới khi `SANOVA_TAG` khác `live`. Bật lại tự cập nhật: đặt `SANOVA_TAG=live`, chạy `up -d --no-build`. Lần kiểm tra kế tiếp sẽ đưa lên bản mới nhất nếu có.

### Tắt hẳn

```bash
sudo systemctl disable --now sanova-autodeploy.timer
```

## Cài đặt một lần trên máy chủ

Đã làm cho `sanova-wms.duckdns.org` ngày 2026-12-01. Ghi lại để cài máy chủ khác hoặc cài lại.

1. Lần chạy CI đầu tiên tạo hai gói `sanova-api`, `sanova-web` trong mục **Packages** của tài khoản GitHub. Máy chủ tải ẩn danh, nên gói phải **public**: mở gói → *Package settings* → *Change visibility* → *Public*. Nếu muốn giữ private, đăng nhập một lần trên máy chủ bằng token GitHub chỉ có quyền `read:packages`: `docker login ghcr.io -u <tài-khoản>`.
2. Có mã mới nhất trong `~/sanova` (lần đầu: chép tay như runbook-deploy-web, hoặc tải `https://github.com/hoantrieu-123/Website_System_Sanova/archive/refs/heads/main.tar.gz`), rồi cài script và timer:

   ```bash
   cd ~/sanova
   sudo install -m 755 deploy/autodeploy.sh /usr/local/bin/sanova-autodeploy
   sudo install -m 644 deploy/systemd/sanova-autodeploy.service deploy/systemd/sanova-autodeploy.timer /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now sanova-autodeploy.timer
   ```

3. Bật bằng hai dòng trong `~/sanova/.env` (tên tài khoản GitHub viết thường):

   ```bash
   printf '\nSANOVA_IMAGE_PREFIX=ghcr.io/hoantrieu-123/sanova\nSANOVA_TAG=live\n' >> ~/sanova/.env
   ```

4. Theo dõi lần cập nhật đầu: `journalctl -u sanova-autodeploy -f`.

Script **không tự cập nhật chính nó**, để một commit lỗi không làm hỏng việc deploy. Sau khi sửa `deploy/autodeploy.sh` hoặc `deploy/systemd/*`, push rồi chờ máy chủ cập nhật xong. Sau đó chạy lại các lệnh `sudo install …` và `daemon-reload` ở bước 2.

## Ghi chú

- Image do GitHub build chạy dưới tag `:live` trên máy chủ (bản trước là `:previous`). Không chạy `docker compose pull` khi `SANOVA_TAG=live`: tag `live` chỉ có trên máy chủ.
- Máy dev để trống `SANOVA_IMAGE_PREFIX` và `SANOVA_TAG`: compose build tại chỗ thành `sanova-api:local`, `sanova-web:local` như trước.
- Image của lần deploy tay (`sanova-api:latest`, `sanova-migrate:latest`, `sanova-web:latest`) không còn dùng. Xóa được khi bản tự động đã chạy ổn: `docker image rm sanova-api:latest sanova-migrate:latest sanova-web:latest`.
