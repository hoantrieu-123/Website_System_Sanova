# Runbook — triển khai SANOVA lên máy chủ cloud

Đối tượng: người vận hành máy chủ. Kết quả: API chạy trên một máy chủ Linux, truy cập bằng `https://<tên-miền>/`, và app Android bản release trỏ tới địa chỉ đó.

```
Điện thoại ──HTTPS 443──► Caddy (chứng chỉ Let's Encrypt tự động)
                              │ mạng nội bộ Docker
                              ▼
                          api:8080 ──► db (PostgreSQL 17, volume sanova-db)
```

* Chỉ cổng 22 (SSH), 80 và 443 mở ra Internet. API (8080) và PostgreSQL (5433) chỉ bind `127.0.0.1`.
* Docker **bỏ qua ufw** với cổng publish ra `0.0.0.0`. Vì vậy `docker-compose.prod.yml` ép API về `127.0.0.1`. Không sửa lại thành `0.0.0.0`.
* Chạy `docker-compose.yml` + `docker-compose.prod.yml`. File prod thêm dịch vụ `caddy` ([deploy/Caddyfile](../deploy/Caddyfile)) và bật `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, để giới hạn đăng nhập tính theo IP thật của từng máy.

## 1. Chuẩn bị

| Hạng mục | Yêu cầu |
|---|---|
| Máy chủ | Ubuntu 24.04 LTS, 2 vCPU, 4 GB RAM, ổ SSD 40 GB. Có thể dùng 2 GB RAM nếu thêm 2 GB swap (mục 7). Build image .NET cần nhiều RAM. |
| Tên miền | Một tên miền con, ví dụ `wms.congty.vn`. Tạo bản ghi DNS **A** trỏ về IP công khai của máy chủ (thêm **AAAA** nếu máy chủ có IPv6). Nếu quản lý DNS bằng Cloudflare, xem mục 1.1. |
| Tường lửa của nhà cung cấp | Security group hoặc firewall cho phép vào: TCP 22, TCP 80, TCP 443, UDP 443. |
| Máy dev | Có mã nguồn đã commit, JDK/Android Studio để build APK release. |

Kiểm tra DNS trước khi chạy Caddy: `getent hosts wms.congty.vn` phải trả về đúng IP máy chủ. Nếu DNS sai, Let's Encrypt từ chối cấp chứng chỉ và có thể tạm khóa vì thử lại nhiều lần.

### 1.1. Tên miền quản lý bằng Cloudflare

Trong Cloudflare, vào **DNS → Records → Add record** và tạo bản ghi:

| Type | Name | IPv4 address | Proxy status | TTL |
|---|---|---|---|---|
| A | `wms` | IP công khai của máy chủ | **DNS only** (đám mây xám) | Auto |

Dùng **DNS only** cho bản v1, vì cấu hình trong repo được viết cho chế độ này:

* Caddy tự xin chứng chỉ Let's Encrypt trực tiếp, không cần cấu hình gì thêm.
* API nhận đúng IP của từng điện thoại, nên giới hạn đăng nhập theo IP hoạt động đúng.
* Không có trang thử thách bot của Cloudflare chặn các lệnh gọi API từ app. App không vượt qua được trang này.

Nếu bật **Proxied** (đám mây cam), phải làm thêm những việc sau. Repo **chưa** có sẵn các cấu hình này.

* SSL/TLS mode đặt **Full (strict)**. Không dùng *Flexible*: Cloudflare sẽ gọi máy chủ bằng HTTP, Caddy chuyển hướng sang HTTPS, và trình duyệt báo lặp chuyển hướng (`ERR_TOO_MANY_REDIRECTS`).
* Caddy phải tin dải IP của Cloudflare (`trusted_proxies`) và lấy IP thật từ header `CF-Connecting-IP`. Nếu không, mọi máy bị tính theo vài IP của Cloudflare.
* Tắt Bot Fight Mode và các challenge cho tên miền con này.
* Chỉ cho dải IP của Cloudflare vào cổng 443 của máy chủ.

Sau khi tạo bản ghi, kiểm tra: `nslookup wms.congty.vn 1.1.1.1` phải trả về **đúng IP máy chủ**. Nếu ra IP của Cloudflare (104.x, 172.67.x, …), bản ghi đang ở chế độ Proxied.

## 2. Cài đặt máy chủ (một lần)

```bash
# Docker Engine + Compose v2 (script chính thức của Docker)
curl -fsSL https://get.docker.com -o get-docker.sh && sudo sh get-docker.sh
sudo usermod -aG docker "$USER"     # đăng xuất rồi SSH lại để có hiệu lực

# Tường lửa trên máy
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw allow 443/udp
sudo ufw enable

sudo mkdir -p /opt/sanova && sudo chown "$USER": /opt/sanova
```

## 3. Đưa mã nguồn lên máy chủ

Chỉ mã đã commit mới được đưa lên. File Excel/Word gốc bị `.gitignore` loại ra, nên không lên theo.

**Cách A — kho git riêng tư (khuyến nghị, cập nhật dễ):** push repo lên GitHub/GitLab ở chế độ private, thêm deploy key chỉ đọc cho máy chủ, rồi chạy:

```bash
git clone <địa-chỉ-repo> /opt/sanova
```

**Cách B — không dùng kho git:** đóng gói trên máy dev rồi chép lên máy chủ.

```bash
git archive --format=tar.gz -o sanova-src.tar.gz HEAD          # trên máy dev, tại thư mục repo
scp sanova-src.tar.gz <user>@<ip-máy-chủ>:/opt/sanova/
ssh <user>@<ip-máy-chủ> "cd /opt/sanova && tar xzf sanova-src.tar.gz && rm sanova-src.tar.gz"
```

## 4. Cấu hình `.env` trên máy chủ

```bash
cd /opt/sanova
cp .env.example .env && chmod 600 .env
sed -i "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(openssl rand -hex 24)|" .env
sed -i "s|^AUTH_SIGNING_KEY=.*|AUTH_SIGNING_KEY=$(openssl rand -base64 48)|" .env
sed -i "s|^# COMPOSE_FILE=|COMPOSE_FILE=|" .env
sed -i "s|^SANOVA_DOMAIN=.*|SANOVA_DOMAIN=wms.congty.vn|" .env      # thay bằng tên miền thật
grep -E "^(COMPOSE_FILE|SANOVA_DOMAIN|OFFLINE_GRANT_HOURS)=" .env
```

* `COMPOSE_FILE` làm mọi lệnh `docker compose ...` dùng cả hai file. Điều này cũng áp dụng cho `scripts/backup.sh` và các lệnh trong [runbook-import-cutover.md](runbook-import-cutover.md).
* Để trống `SEED_DEMO_PASSWORD` trên máy chủ thật.
* `POSTGRES_PASSWORD` chỉ có tác dụng ở **lần khởi tạo CSDL đầu tiên**. Sửa trong `.env` sau đó không đổi được mật khẩu của CSDL đã tạo.
* `.env` là bí mật. Không commit, không gửi qua chat. Hãy lưu một bản ở kho mật khẩu của công ty.

## 5. Khởi động và kiểm tra

```bash
docker compose up -d --build          # lần đầu mất vài phút: build image, db → migrate → api → caddy
docker compose ps
docker compose logs -f caddy          # chờ dòng "certificate obtained successfully", Ctrl+C để thoát
curl -fsS https://wms.congty.vn/health/ready
```

Từ một máy **bên ngoài** (ví dụ máy dev), kiểm tra:

* `curl -I http://wms.congty.vn/health/ready` chuyển hướng (308) sang `https://`.
* `curl -fsS https://wms.congty.vn/health/ready` trả 200, không có cảnh báo chứng chỉ.
* Cổng `8080` và `5433` của IP máy chủ **không** kết nối được, ví dụ `nc -vz -w 3 <ip> 8080` báo thất bại.

## 6. Dữ liệu thật

Làm theo [runbook-import-cutover.md](runbook-import-cutover.md): chạy `seed-catalog`, `create-warehouse`, `create-user`, `import-locations`, `import-opening`. Các lệnh giữ nguyên dạng `docker compose run --rm api ...`. File CSV cần import phải chép lên máy chủ trước (`scp`), sau đó mount vào bằng `-v` như runbook hướng dẫn.

**Không chạy `seed-demo` trên máy chủ thật.** Nếu cần máy chủ để chạy thử có dữ liệu demo, dùng một máy chủ và tên miền riêng.

**Danh mục 33 kệ của kho SANOVA.** File [deploy/data/sanova-ke-T001-T033.csv](../deploy/data/sanova-ke-T001-T033.csv) gồm kệ T001–T033, mỗi kệ 4 tầng, sức chứa 24/24/12/36 chỗ box theo sheet DANH_MUC. Lệnh chỉ tạo kệ/tầng còn thiếu: kệ đã có được giữ nguyên, nên chạy được cả trên kho demo đang có T001–T006.

```bash
docker compose run --rm --no-deps -v "$PWD/deploy/data:/data:ro" api import-locations \
    --file /data/sanova-ke-T001-T033.csv --warehouse SANOVA --mode dry-run    # phải báo "132 vị trí hợp lệ, 0 lỗi."
docker compose run --rm --no-deps -v "$PWD/deploy/data:/data:ro" api import-locations \
    --file /data/sanova-ke-T001-T033.csv --warehouse SANOVA --mode commit     # "Đã tạo … vị trí mới."
```

Điện thoại nhận kệ mới ở lần tải dữ liệu kế tiếp (nút tải dữ liệu ở Trang chủ, hoặc tự động khi mở app).

## 7. Vận hành

**Sao lưu.** Xem [runbook-backup-restore.md](runbook-backup-restore.md). Thêm vào `crontab -e`:

```cron
0 * * * * cd /opt/sanova && scripts/backup.sh >> /var/log/sanova-backup.log 2>&1
30 3 * * * find /opt/sanova/backups -name 'sanova-*.dump*' -mtime +14 -delete
```

Bản sao lưu phải được chép **ra ngoài máy chủ**, ví dụ bằng snapshot của nhà cung cấp hoặc rclone sang object storage có mã hóa. Sau khi triển khai, chạy thử `scripts/restore-drill.sh` một lần.

**Web quản trị.** Từ 24/11/2026 tên miền phục vụ thêm web quản trị (container `web`). Lần cập nhật đầu tiên có web và cách tạo tài khoản quản trị: [runbook-deploy-web.md](runbook-deploy-web.md).

**Cập nhật phiên bản backend:**

```bash
cd /opt/sanova
scripts/backup.sh
git pull                              # Cách B: giải nén bản mới đè lên, giữ nguyên .env và backups/
docker compose up -d --build          # migrate chạy xong thì API mới khởi động
curl -fsS https://wms.congty.vn/health/ready
docker image prune -f
```

**Xem log:** `docker compose logs --tail 200 api` và `docker compose logs --tail 200 caddy`.

**Máy 2 GB RAM bị hết bộ nhớ khi build** (`docker compose up --build` bị kill). Thêm swap rồi build lại:

```bash
sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
```

## 8. App Android bản release

Bản release chỉ gọi HTTPS. URL máy chủ được gắn cứng vào APK lúc build, nên đổi tên miền thì phải build lại.

**8.1. Tạo khóa ký (một lần, trên máy dev):**

```powershell
& "C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe" -genkeypair -v `
  -keystore C:\sanova-keys\sanova-release.jks -alias sanova -keyalg RSA -keysize 4096 -validity 10000
```

> **Giữ keystore và mật khẩu ở ít nhất hai nơi an toàn.** Mất keystore thì không phát hành bản cập nhật được. Khi đó mọi máy phải gỡ app rồi cài lại, và gỡ app sẽ **xóa các phiếu chưa đồng bộ** trên máy. Không đặt keystore trong repo (`.gitignore` đã chặn `*.jks`, `*.keystore`).

**8.2. Cấu hình build** trong `android/local.properties` (file đã gitignore):

```properties
sanovaReleaseApiBaseUrl=https://wms.congty.vn/
sanovaKeystoreFile=C:/sanova-keys/sanova-release.jks
sanovaKeyAlias=sanova
```

Mật khẩu keystore truyền qua biến môi trường lúc build, không ghi vào file. Nếu khóa con (key) có mật khẩu khác keystore, đặt thêm `SANOVA_KEY_PASSWORD`.

```powershell
$env:SANOVA_KEYSTORE_PASSWORD = Read-Host "Mật khẩu keystore"
cd android
.\gradlew.bat :app:assembleRelease
# → android\app\build\outputs\apk\release\app-release.apk
```

Nếu thiếu `sanovaKeystoreFile`, Gradle tạo `app-release-unsigned.apk`. File này không cài được lên máy.

**8.3. Cài lên điện thoại:**

* Bản debug và bản release có cùng mã ứng dụng (`com.sanova.wms`) nhưng ký bằng khóa khác nhau. Máy đang cài bản debug phải **gỡ bản debug trước**. Trước khi gỡ, đồng bộ hết phiếu trên máy, vì gỡ app là mất dữ liệu cục bộ.
* Cài bằng `adb install -r app-release.apk`. Cũng có thể gửi file APK cho từng máy và bật "Cài ứng dụng không rõ nguồn gốc" cho trình quản lý file.
* Thử đăng nhập bằng **4G, tắt Wi-Fi**, để chắc chắn máy chủ truy cập được từ Internet.

**8.4. Phát hành bản cập nhật:** tăng `versionCode` (và `versionName`) trong `android/app/build.gradle.kts`, build lại bằng **cùng keystore**, rồi cài đè bằng `adb install -r`. Dữ liệu trên máy được giữ nguyên.

## 9. Khi gặp lỗi

| Hiện tượng | Kiểm tra |
|---|---|
| Caddy không lấy được chứng chỉ | DNS chưa trỏ đúng IP (`getent hosts`), hoặc cổng 80/443 bị chặn ở firewall nhà cung cấp. Xem `docker compose logs caddy`. Sửa DNS hoặc firewall trước rồi mới `docker compose restart caddy`. |
| App báo "Không kết nối được máy chủ" | URL trong bản build (`sanovaReleaseApiBaseUrl`), `curl https://<tên-miền>/health/ready` từ bên ngoài, ngày giờ trên điện thoại (sai giờ làm chứng chỉ bị coi là không hợp lệ). |
| Nhiều máy cùng bị "Quá nhiều yêu cầu" khi đăng nhập | Kiểm tra API có `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (`docker compose config`). Thiếu biến này thì mọi máy bị tính chung một IP. |
| `required variable SANOVA_DOMAIN is missing` | Chưa đặt `SANOVA_DOMAIN` trong `.env`. |
| Trình duyệt báo `ERR_TOO_MANY_REDIRECTS` | Bản ghi Cloudflare đang Proxied với SSL mode *Flexible*. Chuyển bản ghi về **DNS only** (mục 1.1). |
