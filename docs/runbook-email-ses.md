# Mã xác nhận qua email (Amazon SES)

Các thao tác nhạy cảm trên web quản trị cần thêm một mã 6 chữ số gửi tới email chủ hệ thống:

- đặt mật khẩu tạm;
- khóa hoặc mở khóa tài khoản;
- xóa sản phẩm, kệ, phiếu;
- xóa kho;
- dọn sạch dữ liệu kho.

Mã có hiệu lực 10 phút và chỉ dùng được một lần. Mỗi mã gắn với đúng người yêu cầu, đúng thao tác và đúng đối tượng. Nhập sai 5 lần thì mã bị hủy. Mỗi tài khoản xin tối đa 5 mã trong 15 phút. Máy chủ chỉ lưu HMAC của mã. Mỗi lần gửi mã và mỗi lần nhập sai đều được ghi vào **Nhật ký hệ thống**.

Chưa cấu hình email thì các thao tác trên **bị chặn**: web báo "Máy chủ chưa cấu hình gửi email". Khi cần khẩn cấp, vẫn có thể đặt lại mật khẩu bằng CLI `reset-password` trên máy chủ.

## 1. Cấu hình Amazon SES (một lần, trong AWS Console)

Chọn vùng **Asia Pacific (Sydney) ap-southeast-2**, cùng vùng với EC2.

1. **SES → Identities → Create identity → Email address.**
   - Nhập địa chỉ gửi và nhận mã, ví dụ email của chủ hệ thống.
   - Mở email AWS gửi tới và bấm link xác minh. Trạng thái phải thành *Verified*.
2. Tài khoản SES mới ở chế độ **sandbox**: chỉ gửi được tới địa chỉ đã xác minh. Ở đây người gửi và người nhận là cùng một địa chỉ đã xác minh, nên dùng được ngay mà không cần xin ra khỏi sandbox.
3. **SES → SMTP settings → Create SMTP credentials.**
   - AWS tạo một IAM user chỉ có quyền gửi mail.
   - Tải về **SMTP username** và **SMTP password**. Mật khẩu chỉ hiện một lần.
   - Endpoint: `email-smtp.ap-southeast-2.amazonaws.com`, cổng `587` (STARTTLS).

## 2. Đặt vào `.env` trên máy chủ (không commit)

```bash
cd ~/sanova
cat >> .env <<'EOF'
EMAIL_MODE=smtp
EMAIL_SMTP_HOST=email-smtp.ap-southeast-2.amazonaws.com
EMAIL_SMTP_PORT=587
EMAIL_SMTP_USERNAME=<SMTP username>
EMAIL_SMTP_PASSWORD=<SMTP password>
EMAIL_FROM=<địa chỉ đã xác minh>
STEP_UP_EMAIL=<địa chỉ nhận mã>
EOF
chmod 600 .env
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --no-build api
```

`up -d api` tạo lại container API để nhận biến mới. Không cần build lại.

Kiểm tra: trên web, vào **Tài khoản và quyền**, chọn **Tạm khóa** một tài khoản thử, rồi bấm **Gửi mã xác nhận**. Email phải tới trong vài giây; không thấy thì xem thư mục Spam. Nếu web báo lỗi gửi mail, xem log:

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml logs --tail 50 api | grep -i "email\|smtp"
```

Lỗi hay gặp:

- *Email address is not verified*: địa chỉ ở `EMAIL_FROM` hoặc `STEP_UP_EMAIL` chưa xác minh trên SES (bước 1.1).
- *Authentication failed*: sai SMTP username hoặc password. Lưu ý đây **không phải** access key của IAM.

## 3. Máy dev

`appsettings.Development.json` đặt `Email:Mode = log`. Mã không được gửi đi mà ghi ra log của API, ở dòng `EMAIL (chế độ log, không gửi thật)`. Test tích hợp thay bộ gửi bằng `FakeEmailSender`.
