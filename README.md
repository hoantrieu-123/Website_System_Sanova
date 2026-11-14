# Gói đánh giá và prompt triển khai SANOVA

Ngày: 14/11/2026.

## Mở file nào?

1. Đọc SANOVA_MOCKUP_REVIEW.md để xem nhận xét toàn bộ, các điểm tốt, các lỗi và quy tắc cần chốt.
2. Dùng SANOVA_FULL_IMPLEMENTATION_PROMPT.md làm prompt cho AI/người lập trình. Gửi kèm tài liệu gốc và code đang có. Bản đầu gồm Android, API và database; chưa đặc tả website riêng.
3. Mở MOCKUP_INDEX.html bằng trình duyệt sau khi giải nén để tìm đúng màn hình theo M001–M122 hoặc D01–D08. Tìm kiếm theo use case hoặc mã phát hiện F01–F24.
4. SANOVA_SCREEN_COVERAGE.csv dùng đối chiếu từng khung với use case và việc cần sửa; mở bằng Excel hoặc trình soạn thảo CSV.
5. references/SANOVA_MATERIAL_DESIGN_GUIDELINES.md là bản tham chiếu bộ quy tắc đã cung cấp. Khi mâu thuẫn nghiệp vụ, ưu tiên use case New(2) và quyết định được ghi rõ trong prompt.
6. SOURCE_REGISTER.json ghi tên/checksum nguồn, tọa độ PDF và danh sách ảnh trích xuất.

Ảnh trong mockup_images là ảnh từ PDF để đối chiếu, không phải thiết kế mới. Không chứa bản sao các workbook gốc hoặc tài liệu Word gốc. Gửi các file gốc riêng cho người triển khai.

## Giới hạn

Đã rà soát thiết kế tĩnh và dữ liệu tài liệu. Chưa có source/APK/backend để kiểm thử vận hành. Các chỉ tiêu hiệu năng trong prompt là mục tiêu đề xuất, chưa phải số đo đạt được. Một số quy tắc container hàng lẻ, hàng không đủ điều kiện và cấu hình vị trí được đánh dấu là đề xuất cần xác nhận trước dùng thật.
