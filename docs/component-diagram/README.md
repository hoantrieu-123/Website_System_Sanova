# Sơ đồ thành phần SANOVA WMS

Hai sơ đồ thành phần UML:

- **Tổng thể app Android**: các thành phần chính của app SANOVA Kho và cách chúng liên kết với nhau, với máy chủ và GitHub Releases.

  ![Sơ đồ thành phần tổng thể app Android](sanova-android-overview.png)

- **Chi tiết toàn hệ thống**: app, web quản trị, máy chủ (Caddy, API, PostgreSQL, tác vụ vận hành) và các dịch vụ ngoài. Mô tả từng thành phần nằm ở [architecture.md](../architecture.md#1-thành-phần).

  ![Sơ đồ thành phần chi tiết](sanova-components.png)

| Tệp | Nội dung |
|---|---|
| `sanova-android-overview.png` / `.svg` | Tổng thể app Android (PNG 2940 × 1540 px, SVG vector). |
| `sanova-components.png` / `.svg` | Chi tiết toàn hệ thống (PNG 3280 × 2250 px, SVG vector). |
| `build.py` | Mã dựng SVG. Mỗi sơ đồ là một hàm: `android_overview()`, `detailed()`. |

## Sửa sơ đồ

```bash
python docs/component-diagram/build.py      # ghi lại cả hai tệp SVG
```

Dựng lại PNG từ SVG bằng Edge chạy ẩn, tỉ lệ 2× cho ảnh nét khi in. Ví dụ cho sơ đồ chi tiết; sơ đồ tổng thể dùng `--window-size=1470,770` và tên tệp `sanova-android-overview`:

```bash
"/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe" --headless=new --hide-scrollbars \
  --window-size=1640,1125 --force-device-scale-factor=2 \
  --screenshot="C:/…/docs/component-diagram/sanova-components.png" "file:///C:/…/docs/component-diagram/sanova-components.svg"
```
