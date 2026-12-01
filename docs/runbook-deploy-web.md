# Runbook: đưa web quản trị (ASP.NET) lên máy chủ, đồng bộ với app Android

> Từ 2026-12-01 máy chủ tự cập nhật khi push lên nhánh `main` trên GitHub: xem [runbook-ci-cd.md](runbook-ci-cd.md). Các bước tay dưới đây chỉ dùng khi cần cài máy chủ mới hoặc khi tự động gặp sự cố.

Áp dụng cho máy chủ đang chạy SANOVA theo [runbook-deploy-cloud.md](runbook-deploy-cloud.md) (Docker Compose + Caddy). Lần này cập nhật cả API, CSDL và thêm web. Nội dung thay đổi:

- **Backend (API):**
  - Thêm vai trò quản trị hệ thống.
  - Thêm API `/api/v1/admin/*` và `/api/v1/warehouses/{wid}/insights/*`.
  - Thêm nhật ký đăng nhập và nhật ký quản trị.
  - Thêm migration `AdminWebConsole`, gồm 2 cột ở `users`, 2 cột ở `products` và bảng `admin_audit_log`. Migration chỉ **thêm**, không sửa hay xóa dữ liệu cũ.
- **Web:** container mới `web` chạy **ASP.NET Core MVC** (`backend/src/Sanova.Web`, cổng 8080). Web dựng trang ở máy chủ và gọi API qua mạng nội bộ Docker (`http://api:8080`), không truy cập CSDL. Caddy chuyển `/api/*`, `/health/*`, `/openapi/*` tới API, mọi đường dẫn khác tới web.
- **Volume mới `web-keys`:** giữ khóa mã hóa cookie đăng nhập. Compose tự tạo khi chạy lần đầu.
- **App Android:** **không phải build lại hay cài lại APK.** Đường dẫn API giữ nguyên. Trường mới `user.isAdmin` bị app bỏ qua.

> Mọi lệnh ghi `PowerShell` chạy trên **máy Windows**. Mọi lệnh ghi `SSH` chạy **trong cửa sổ SSH đã đăng nhập vào máy chủ Ubuntu** (dấu nhắc `ubuntu@...:~$`). Không dán lệnh của bên này sang bên kia.

Các giá trị đang dùng. Thay bằng giá trị của bạn nếu khác:

| Mục | Giá trị |
|---|---|
| Tên miền | `sanova-wms.duckdns.org` |
| Tài khoản SSH | `ubuntu`, khóa `$HOME\.ssh\sanova-key.pem` |
| Thư mục dự án trên máy chủ | `/home/ubuntu/sanova` |
| Script sao lưu | `~/scripts/backup-sanova.sh` (pg_dump → S3) |

## 1. Kiểm tra trên máy Windows trước khi gửi

```powershell
# PowerShell
cd C:\Users\hoang\Downloads\SANOVA\backend
dotnet test tests\Sanova.Web.Tests     # phải báo "Passed!" (web chạy thật với API giả)
dotnet build Sanova.slnx               # phải báo "Build succeeded"
```

Nếu PowerShell báo không tìm thấy `dotnet`, dùng đường dẫn đầy đủ `& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" test tests\Sanova.Web.Tests`.

## 2. Đóng gói và gửi mã lên máy chủ

Gói này chỉ gồm những phần máy chủ cần. Không có `.env`, `android/`, `docs/`, `web/` (bản React cũ, không còn dùng), file Excel/Word hay thư mục `scripts/`.

```powershell
# PowerShell
cd C:\Users\hoang\Downloads\SANOVA
$pkg = "$env:TEMP\sanova-src.tar.gz"
& "$env:WINDIR\System32\tar.exe" -czf $pkg --exclude=bin --exclude=obj --exclude=TestResults `
    backend deploy docker-compose.yml docker-compose.prod.yml .env.example
'{0:N2} MB' -f ((Get-Item $pkg).Length / 1MB)     # khoảng 0,3 MB
scp -i $HOME\.ssh\sanova-key.pem $pkg ubuntu@sanova-wms.duckdns.org:/home/ubuntu/sanova-src.tar.gz
ssh -i $HOME\.ssh\sanova-key.pem ubuntu@sanova-wms.duckdns.org
```

Lệnh cuối mở cửa sổ SSH. Các bước 3–6 chạy trong cửa sổ đó.

## 3. Sao lưu và giữ bản cũ để quay lại

```bash
# SSH
cd ~/sanova
export COMPOSE_FILE=docker-compose.yml:docker-compose.prod.yml   # cho mọi lệnh "docker compose" trong phiên này
~/scripts/backup-sanova.sh                                       # sao lưu CSDL + đẩy S3; phải chạy xong không lỗi
rsync -a --delete --exclude backups ~/sanova/ ~/sanova-prev/     # bản mã nguồn hiện tại, dùng khi cần quay lại (mục 7)
free -h                                                          # xem dòng "Swap"
```

Nếu dòng `Swap` báo `0B`, hãy thêm swap trước khi build. Máy 2 GB RAM build .NET dễ bị hết bộ nhớ:

```bash
# SSH (chỉ chạy một lần)
sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
```

## 4. Giải nén, build và khởi động

```bash
# SSH
cd ~/sanova
tar xzf ~/sanova-src.tar.gz -C ~/sanova && rm ~/sanova-src.tar.gz   # đè mã mới; .env và backups/ giữ nguyên
grep -c "reverse_proxy web:8080" deploy/Caddyfile                   # phải in 1 (Caddyfile mới)

# Build lần lượt từng image để không hết RAM. Phải build cả "migrate": nếu không, migrate chạy image cũ và CSDL không được nâng cấp.
docker compose build migrate        # backend mới (vài phút)
docker compose build api            # cùng mã backend, dùng lại cache nên nhanh
docker compose build web            # web quản trị ASP.NET (vài phút, dùng chung image SDK .NET đã tải)
docker compose up -d                # db → migrate (áp dụng AdminWebConsole) → api → web
docker compose up -d --force-recreate caddy   # nạp Caddyfile mới; chứng chỉ TLS giữ nguyên trong volume
docker compose ps -a                # db, api, web, caddy "Up"; migrate "Exited (0)"
docker compose logs --tail 30 migrate         # có "Database migrated."
docker compose logs --tail 20 web             # có "Now listening on: http://[::]:8080", không có "fail:"
```

Caddy **phải** được tạo lại. File Caddyfile được gắn vào container theo từng file, nên giải nén đè xong container vẫn đọc bản cũ. Nếu bỏ bước này, web sẽ trả lỗi hoặc vẫn chỉ có API.

## 5. Tạo tài khoản quản trị web

Đây là tài khoản riêng cho quản trị. Nó không tạo được phiếu kho; người đi quét hàng vẫn dùng tài khoản nhân viên. Mật khẩu chỉ nhập qua biến môi trường, không gõ trên dòng lệnh và không ghi vào log.

```bash
# SSH
read -rsp "Mật khẩu quản trị (≥ 8 ký tự): " SANOVA_ADMIN_PASSWORD; echo; export SANOVA_ADMIN_PASSWORD
docker compose run --rm --no-deps -e SANOVA_ADMIN_PASSWORD api create-user \
    --username admin --display-name "Quản trị hệ thống" --employee-code AD01 \
    --password-env SANOVA_ADMIN_PASSWORD --admin
unset SANOVA_ADMIN_PASSWORD
```

- Lệnh in `User admin (ADMIN).` là thành công.
- Muốn cấp quyền quản trị cho tài khoản có sẵn: `docker compose run --rm --no-deps api set-admin --username <tên>`. Thêm `--revoke` để thu hồi. Không thu hồi được quản trị đang hoạt động cuối cùng.
- Team Leader (ví dụ `tl.kho01`) đăng nhập web được ngay. Họ chỉ thấy kho của mình và không thấy các mục Sản phẩm, Tài khoản, Nhật ký.

## 6. Kiểm tra sau khi cập nhật

```bash
# SSH
curl -fsS https://sanova-wms.duckdns.org/health/ready             # {"status":"ready"}
curl -s -o /dev/null -w "%{http_code} %{redirect_url}\n" https://sanova-wms.duckdns.org/        # 302 …/login?returnUrl=%2F
curl -s -o /dev/null -w "%{http_code} %{content_type}\n" https://sanova-wms.duckdns.org/login   # 200 text/html; charset=utf-8
curl -s -o /dev/null -w "%{http_code}\n" https://sanova-wms.duckdns.org/api/v1/me             # 401 (API vẫn ở đường dẫn cũ)
docker image prune -f
```

Trên máy tính, mở `https://sanova-wms.duckdns.org` bằng Chrome hoặc Edge:

1. Đăng nhập bằng tài khoản `admin` vừa tạo. Màn **Tổng quan kho** hiện các số PCS, box và mức dùng kệ.
2. Đổi kho ở thanh trên cùng (SANOVA/FBB). Vào lần lượt Tồn kho, Phiếu kho, Kho và kệ, Tài khoản và quyền.
3. Đăng xuất, rồi thử đăng nhập web bằng tài khoản nhân viên (`nv.kho01`). Phải thấy thông báo *chưa được cấp quyền dùng web quản trị*.

Trên điện thoại (APK hiện tại, không cài lại):

4. Mở app, đăng nhập `nv.kho01` và đồng bộ. App phải chạy như cũ.
5. Tạo một phiếu thử và gửi lên. Trên web, phiếu xuất hiện ở **Phiếu kho** và **Tiếp nhận thiết bị**, và Tổng quan đổi số.
6. Trên web, sửa tên một kệ, rồi bấm tải dữ liệu trên app. App thấy tên mới.

Nếu một bước hỏng, xem mục 8 hoặc quay lại theo mục 7.

## 7. Quay lại bản trước (nếu cần)

Migration chỉ thêm cột và bảng mới có giá trị mặc định, nên API bản cũ vẫn chạy được trên CSDL đã nâng cấp. **Không cần khôi phục CSDL**, trừ khi dữ liệu bị hỏng vì lý do khác.

```bash
# SSH
cd ~/sanova
export COMPOSE_FILE=docker-compose.yml:docker-compose.prod.yml
rsync -a --delete --exclude backups --exclude .env ~/sanova-prev/ ~/sanova/
docker compose build migrate && docker compose build api      # backend bản cũ
docker compose up -d --remove-orphans                         # bỏ container web, API về bản cũ
docker compose up -d --force-recreate caddy
curl -fsS https://sanova-wms.duckdns.org/health/ready
```

## 8. Sự cố thường gặp

| Hiện tượng | Nguyên nhân / cách xử lý |
|---|---|
| Mở tên miền chỉ thấy lỗi 404, không có trang đăng nhập | Caddy còn dùng Caddyfile cũ. Chạy `docker compose up -d --force-recreate caddy` (mục 4). |
| `502 Bad Gateway` ở trang web | Container `web` chưa chạy. Xem `docker compose ps web` và `docker compose logs --tail 50 web`, rồi chạy `docker compose up -d web`. |
| Trang web lỗi 500, log `web` có *"not an SSL request"* | Web không nhận được `X-Forwarded-Proto: https` từ Caddy. Kiểm tra biến `ASPNETCORE_FORWARDEDHEADERS_ENABLED: "true"` của `web` trong `docker-compose.prod.yml` và truy cập bằng `https://`. |
| Build bị dừng, có `Killed` hoặc `exit code 137` | Hết RAM. Thêm swap (mục 3) và build từng image một. |
| Build `web` lỗi khi tải gói NuGet | Máy chủ không tải được gói. Kiểm tra `curl -I https://api.nuget.org/v3/index.json`, rồi chạy lại `docker compose build web`. |
| Web báo *Phiên làm việc đã hết hạn* sau khi đóng và mở lại trình duyệt | Bình thường: phiên web là cookie phiên, đóng trình duyệt là hết. Không thao tác 12 giờ cũng phải đăng nhập lại. |
| Mọi người bị đăng xuất mỗi lần cập nhật | Volume `web-keys` không được gắn hoặc đã bị xóa. Kiểm tra `docker volume ls` có `sanova_web-keys` và mục `volumes` của `web`. Không xóa volume này khi dọn dẹp. |
| Màn hình báo lỗi `column ... is_admin does not exist` hoặc API không khởi động sau cập nhật | Migration chưa chạy vì image `migrate` cũ. Chạy `docker compose build migrate && docker compose up -d`, xem `docker compose logs migrate`. |
| Đăng nhập web báo *chưa được cấp quyền dùng web quản trị* | Tài khoản chỉ có vai trò nhân viên. Cấp `TEAM_LEADER` ở màn Tài khoản và quyền, hoặc chạy `set-admin`. |
| Android báo *Không kết nối được máy chủ* sau khi cập nhật | Xem `curl https://<tên-miền>/health/ready`. Nếu trả HTML thay vì JSON thì Caddyfile sai, hãy kiểm tra `handle @api` (mục 4). |
| Quên mật khẩu tài khoản `admin` | `docker compose run --rm --no-deps -e NEWPW api reset-password --username admin --password-env NEWPW` (đặt `NEWPW` bằng `read -rsp` như mục 5). |

## 9. Chạy web ở máy dev

Cần API chạy trước ở `http://localhost:8080` (xem [DEVELOPER_README.md](../DEVELOPER_README.md), mục 1).

```powershell
# PowerShell
cd C:\Users\hoang\Downloads\SANOVA\backend
dotnet run --project src\Sanova.Web      # http://localhost:5080
```

Muốn xem web local với dữ liệu trên máy chủ thì đặt `$env:SanovaApi__BaseUrl = "https://sanova-wms.duckdns.org/"` trước `dotnet run`. Đó là **dữ liệu thật**, mọi thay đổi có hiệu lực ngay với điện thoại.
