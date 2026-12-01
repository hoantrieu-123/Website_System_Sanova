# SANOVA WMS v1 — hướng dẫn cho lập trình viên

Gồm ba phần: API ASP.NET Core .NET 10 + PostgreSQL 17 (`backend/`), app Android Kotlin/Compose (`android/`), và tài liệu (`docs/`).

| Tài liệu | Nội dung |
|---|---|
| [docs/architecture.md](docs/architecture.md) | Kiến trúc, luồng commit, ERD, từ điển dữ liệu |
| [docs/api.md](docs/api.md) · [docs/openapi.json](docs/openapi.json) | API, idempotency, gửi lại, hủy, bản thay thế |
| [docs/offline-sync.md](docs/offline-sync.md) | Ngoại tuyến, xác thực, outbox, projection, giới hạn |
| [docs/qr-formats.md](docs/qr-formats.md) | Mã box, QR cũ/mới, alias sản phẩm |
| [docs/decisions.md](docs/decisions.md) | Quyết định D01–D12 và các điểm **cần chủ hệ thống xác nhận** |
| [docs/runbook-deploy-cloud.md](docs/runbook-deploy-cloud.md) · [docs/runbook-import-cutover.md](docs/runbook-import-cutover.md) · [docs/runbook-backup-restore.md](docs/runbook-backup-restore.md) | Triển khai cloud (HTTPS, APK release) và vận hành |
| [docs/runbook-ci-cd.md](docs/runbook-ci-cd.md) | Push lên `main` → GitHub Actions test, build image → máy chủ tự cập nhật |
| [docs/huong-dan-su-dung.md](docs/huong-dan-su-dung.md) · [docs/user-guide-en.md](docs/user-guide-en.md) | Hướng dẫn người dùng VI/EN |
| [docs/traceability.md](docs/traceability.md) · [docs/test-results.md](docs/test-results.md) | Truy vết UC và kết quả kiểm thử |

File nghiệp vụ gốc (Excel/Word/PDF) ở thư mục gốc **không được sửa**. `.gitignore` loại chúng khỏi git, trừ `SANOVA_SCREEN_COVERAGE.xlsx`. Công cụ import chỉ đọc qua tham số đường dẫn.

## 1. Chạy máy chủ bằng Docker (khuyến nghị)

Yêu cầu: Docker Desktop/Engine có Compose v2.

```bash
cp .env.example .env          # đặt POSTGRES_PASSWORD và AUTH_SIGNING_KEY ngẫu nhiên (≥ 32 ký tự); không commit .env
docker compose up -d --build  # db → migrate → api (cổng 8080)
curl http://127.0.0.1:8080/health/ready
```

Dữ liệu demo (chỉ để thử; tài khoản demo **không** dùng cho môi trường thật):

```bash
# đặt SEED_DEMO_PASSWORD trong .env trước
docker compose run --rm api seed-demo
```

Lệnh demo tạo kho SANOVA (33 kệ T001–T033, mỗi kệ 4 tầng) và FBB (T028, T029, KU-001), các tài khoản `nv.kho01`, `nv.kho02`, `tl.kho01`, `nv.fbb01` với mật khẩu lấy từ `SEED_DEMO_PASSWORD`, cùng vài phiếu mẫu. Mọi dữ liệu do lệnh này tạo đều là **dữ liệu demo**.

Mật khẩu chỉ được băm và lưu lúc tạo tài khoản. Nếu sửa `SEED_DEMO_PASSWORD` trong `.env` sau đó, mật khẩu đã lưu **không** đổi theo. Chạy lại `seed-demo` cũng không giúp được, vì lệnh bỏ qua khi dữ liệu demo đã có. Đăng nhập lúc này sẽ báo "Sai tên đăng nhập hoặc mật khẩu". Đồng bộ lại bằng lệnh:

```bash
for u in nv.kho01 nv.kho02 tl.kho01 nv.fbb01; do
  docker compose run --rm --no-deps api reset-password --username "$u" --password-env SEED_DEMO_PASSWORD
done
```

Các lệnh CLI dùng chung image với API (`docker compose run --rm api <lệnh>`):

| Lệnh | Mục đích |
|---|---|
| `migrate` | Áp migration EF Core |
| `seed-catalog` | Nạp danh mục sản phẩm và alias |
| `create-warehouse --code --name [--tz]` | Tạo kho |
| `create-user --username --display-name --employee-code --warehouse --role EMPLOYEE\|TEAM_LEADER --password-env VAR` | Tạo tài khoản. Mật khẩu đọc từ biến môi trường, không đặt trên dòng lệnh. |
| `reset-password --username --password-env VAR` | Đặt lại mật khẩu. Lệnh xóa khóa tạm do nhập sai và thu hồi mọi phiên đang mở, nên mọi máy phải đăng nhập lại. Phiếu chờ đồng bộ trên máy vẫn còn. |
| `set-ledger-start --warehouse --date` | Đặt ngày bắt đầu sổ |
| `import-excel --file --warehouse --mode dry-run\|stage --out` | Khảo sát workbook. Không tạo tồn. |
| `import-locations --file --warehouse --mode dry-run\|commit` | Nạp kệ/tầng từ CSV |
| `import-opening --file --warehouse --business-date --mode dry-run\|commit` | Nạp tồn đầu từ danh sách box thực |

Sao lưu và diễn tập khôi phục: `scripts/backup.sh`, `scripts/restore-drill.sh`.

### Cấu hình máy chủ (biến môi trường, dạng `Section__Key`)

| Khóa | Mặc định | Ghi chú |
|---|---|---|
| `ConnectionStrings__Sanova` | — | Compose dùng thêm `Gss Encryption Mode=Disable` (Postgres nội bộ dùng mật khẩu, không Kerberos) |
| `Auth__SigningKey` | — | Bắt buộc, ≥ 32 ký tự ngẫu nhiên |
| `Auth__AccessTokenMinutes` / `RefreshTokenDays` / `OfflineGrantHours` | 15 / 14 / 24 | |
| `Auth__MaxFailedLogins` / `LockoutMinutes` / `LoginPermitPerMinute` | 5 / 5 / 30 | |
| `Sanova__MaxLinesPerReceipt` | 200 | |

**Môi trường thật:** đặt API sau reverse proxy có HTTPS (chứng chỉ hợp lệ). App bản release chỉ cho phép HTTPS và không tắt kiểm tra chứng chỉ. Không mở cổng Postgres ra ngoài; compose chỉ bind `127.0.0.1`. Repo có sẵn `docker-compose.prod.yml` (Caddy + Let's Encrypt). Các bước triển khai ở [docs/runbook-deploy-cloud.md](docs/runbook-deploy-cloud.md).

## 2. Phát triển và kiểm thử backend

Yêu cầu: .NET SDK 10.0.1xx (`backend/global.json`), Docker (Testcontainers khởi động PostgreSQL thật).

```bash
cd backend
dotnet build
dotnet test                       # 64 test, chạy trên PostgreSQL 17 thật
dotnet tool restore && dotnet ef migrations add <Ten> -p src/Sanova.Api   # khi đổi schema
```

`backend/nuget.config` khai báo nguồn NuGet riêng của repo, vì máy dev có thể tắt nguồn mặc định.

## 3. App Android

Mã app nằm ở repo riêng [hoantrieu-123/App_System_Sanova](https://github.com/hoantrieu-123/App_System_Sanova).
- Trên máy dev, app vẫn ở thư mục `android/`. Đó là một repo git độc lập; repo này bỏ qua thư mục đó.
- Push lên `main` của repo app thì GitHub build APK và đăng lên Releases. App trên điện thoại tự báo bản mới và cài đè.
- Xem README của repo app.

Yêu cầu: JDK 17, Android SDK (compileSdk 37). Gradle wrapper 9.6.0 đã có sẵn.

```bash
cd android
./gradlew :app:testDebugUnitTest                 # unit test JVM
./gradlew :app:assembleDebug                     # APK debug, API mặc định http://10.0.2.2:8080/ (emulator → máy dev)
./gradlew :app:assembleDebug -PsanovaApiBaseUrl=http://<IP-máy-chủ-LAN>:8080/   # điện thoại thật, cùng mạng
adb reverse tcp:8080 tcp:8080                    # điện thoại cắm USB: 127.0.0.1:8080 trên điện thoại → cổng 8080 của máy dev
./gradlew :app:assembleDebug -PsanovaApiBaseUrl=http://127.0.0.1:8080/   # dùng kèm adb reverse ở trên
./gradlew :app:assembleRelease -PsanovaReleaseApiBaseUrl=https://<tên-miền>/    # ký bằng sanovaKeystoreFile, xem docs/runbook-deploy-cloud.md mục 8
```

* Bản debug cho phép HTTP cleartext (`res/xml` của debug). Bản release không cho phép.
* Bản debug (`app-debug.apk`, bản đang cài cho kho) mặc định **không bật cờ debuggable** để Compose chạy tối ưu: cuộn, chạm, chuyển màn mượt hơn rõ trên máy yếu. Log HTTP mức BASIC và dòng địa chỉ máy chủ khi lỗi kết nối vẫn giữ (`BuildConfig.DIAGNOSTICS`). Cần gắn debugger hoặc Layout Inspector thì build với `-PsanovaDebuggable=true`, hoặc đặt `sanovaDebuggable=true` trong `local.properties`.
* `adb reverse` mất khi rút cáp hoặc khởi động lại adb. Kiểm tra bằng `adb reverse --list` và chạy lại lệnh nếu cần.
* Nút Run của Android Studio không truyền được `-P`. Hãy đặt URL cho máy mình trong `android/local.properties` (đã gitignore), ví dụ `sanovaApiBaseUrl=http://127.0.0.1:8080/`. Thứ tự ưu tiên: `-P` trên dòng lệnh > `local.properties` > `gradle.properties`.
* Bản debug hiện địa chỉ máy chủ ở cuối màn đăng nhập. Khi có Wi-Fi mà không tới được máy chủ, app báo "Không kết nối được máy chủ" (không phải "cần có mạng"). Gặp câu này thì kiểm tra lại địa chỉ đó.
* Chuỗi giao diện được **sinh** từ `android/tools/strings_catalog.txt`. Sau khi thêm hoặc sửa chuỗi, chạy `python android/tools/gen_strings.py`. Script báo lỗi nếu thiếu khóa, lệch số placeholder VI/EN, hoặc chuỗi có nhiều placeholder hơn số tham số ở chỗ gọi.
* Kiến trúc: `core/` (domain, Room, Retrofit, session, repository), `feature/*` (màn hình theo UC), `ui/` (theme, component dùng chung, điều hướng).

## 4. Web quản trị

Mã nguồn ở `backend/src/Sanova.Web`: ASP.NET Core MVC (.NET 10) — `Controllers/`, `Views/` (Razor), `Models/` (ViewModel), `Api/` (gọi API), `wwwroot/` (CSS, JS nhỏ, ảnh). Web gọi API `Sanova.Api` từ phía máy chủ, không truy cập CSDL. Tài liệu: [docs/web-admin.md](docs/web-admin.md), deploy: [docs/runbook-deploy-web.md](docs/runbook-deploy-web.md).

```bash
# API chạy trước (mục 1), mặc định http://localhost:8080
cd backend
dotnet run --project src/Sanova.Web       # http://localhost:5080
dotnet test tests/Sanova.Web.Tests        # web chạy thật với API giả: đăng nhập, quyền, làm mới token, CSV, CSRF
```

* Địa chỉ API đặt bằng `SanovaApi__BaseUrl` (mặc định `http://localhost:8080/`). Trỏ tới máy chủ thật là dùng **dữ liệu thật**.
* Phiên web là cookie mã hóa giữ token API ở phía máy chủ web; trình duyệt không đọc được token. Ở máy dev (`Development`) cookie không bắt buộc HTTPS; production bắt buộc (`Web__SecureCookies`, mặc định bật).
* Hệ chữ ở `wwwroot/css/site.css`, theo mockup đã duyệt `System Website/SANOVA_Web_Admin_Typography_Mockup.html`.
* Thư mục `web/` (bản React trước đây) không còn được build hay deploy.
* Cần tài khoản quản trị: `dotnet run --project backend/src/Sanova.Api -- create-user --username admin --display-name "Quản trị" --employee-code AD01 --password-env ADMIN_PW --admin` (hoặc `set-admin --username <tên>` cho tài khoản có sẵn; `--revoke` để thu hồi). `seed-demo` trên CSDL trống tạo sẵn `admin.demo`.
* Ảnh sản phẩm của web: `backend/src/Sanova.Web/wwwroot/img/products/<MÃ>.webp` (96×96, tạo từ thư mục `Icon_New`).

## 5. Quy ước

* Máy chủ là nguồn sự thật về tồn; app không ghi tồn trực tiếp.
* Không log mật khẩu hay token. Không hardcode IP, mật khẩu, token.
* Quyền kiểm tra ở API; UI chỉ ẩn nút để dễ dùng.
* Không thay số thiếu bằng 0; hiển thị "Chưa đủ dữ liệu".
