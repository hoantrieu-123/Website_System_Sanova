import { mkdir, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

// Sơ đồ mô tả luồng chính ở mức cơ bản, đối chiếu tài liệu Word và mã Android.
// Mỗi thông điệp mang ý nghĩa tương tác; chỉ tên có () mới biểu diễn hàm thực tế.
const base = dirname(fileURLToPath(import.meta.url));
const p = (id, name, role) => ({ id, name, role });
const user = p('user', 'Nhân viên kho', 'Tác nhân');
const leader = p('leader', 'Team Leader', 'Tác nhân');
const room = p('room', 'Room', 'Dữ liệu cục bộ');
const api = p('api', 'Backend API', 'Máy chủ');
const cat = p('catalog', 'CatalogRepository', 'Model');
const receipts = p('receipts', 'ReceiptRepository', 'Model');
const online = p('online', 'OnlineRepository', 'Model');
const qr = p('qr', 'QrParser', 'Domain');
const m = (from, to, label, reply = false) => ({ from, to, label, reply });
const sourceRoot = '../../android/app/src/main/java/com/sanova/wms/';
const source = (path, line) => ({ path, line });

const diagrams = [
  {
    id: '00-mvvm-overview', code: 'Tổng quát', title: 'Lưu phiếu và đồng bộ theo MVVM',
    purpose: 'Mẫu đọc chung cho các nghiệp vụ kho. Lifeline Model gộp ReceiptRepository và SyncRepository để làm rõ trách nhiệm từng lớp.',
    participants: [user, p('view', 'Compose Screen', 'View'), p('vm', 'ViewModel', 'ViewModel'), p('model', 'Các Repository', 'Model'), room, api],
    messages: [
      m('user', 'view', 'Nhập dữ liệu và xác nhận phiếu'),
      m('view', 'vm', 'Yêu cầu hoàn tất phiếu'),
      m('vm', 'model', 'Kiểm tra và lưu phiếu'),
      m('model', 'room', 'Ghi PENDING_SYNC và outbox'),
      m('room', 'model', 'Phiếu đã lưu trên thiết bị', true),
      m('model', 'vm', 'Kết quả lưu và luồng dữ liệu', true),
      m('vm', 'view', 'Cập nhật trạng thái Chờ đồng bộ', true),
      m('user', 'view', 'Chọn phiếu và đồng bộ'),
      m('view', 'vm', 'Yêu cầu bắt đầu đồng bộ'),
      m('vm', 'model', 'Lập lượt và chạy đồng bộ nền'),
      m('model', 'api', 'Gửi operationId và nội dung phiếu'),
      m('api', 'api', 'Kiểm tra và commit toàn phiếu'),
      m('api', 'model', 'Trả kết quả nghiệp vụ', true),
      m('model', 'room', 'Lưu kết quả và dữ liệu xác nhận'),
      m('model', 'vm', 'Phát trạng thái từ Room', true),
      m('vm', 'view', 'Hiển thị kết quả đồng bộ', true),
    ],
    notes: [
      'Lưu phiếu cục bộ chỉ tạo trạng thái Chờ đồng bộ. Chỉ máy chủ commit thành công mới cập nhật tồn chính thức.',
      'Luồng dữ liệu từ Room được Repository chuyển tới ViewModel; View quan sát StateFlow hoặc trạng thái Compose. Các mũi tên trả về biểu diễn dữ liệu hoặc trạng thái, không phải Repository gọi trực tiếp View.',
      'Chi tiết WorkManager và SyncWorker nằm ở UC-013. Lớp Model là nhóm Repository, entity, DAO và nguồn dữ liệu; mã hiện tại không có một class Model chung.',
    ],
    sources: [source('core/data/repo/ReceiptRepository.kt', 275), source('core/data/repo/SyncRepository.kt', 100)],
  },
  {
    id: 'uc-001-login', code: 'UC-001', title: 'Đăng nhập',
    purpose: 'Nhân viên kho hoặc Team Leader đăng nhập trực tuyến, thiết lập phiên và mở các chức năng theo quyền.',
    participants: [p('user', 'Người dùng', 'Tác nhân'), p('view', 'LoginScreen', 'View'), p('vm', 'AuthViewModel', 'ViewModel'), p('session', 'SessionManager', 'Model'), api, p('local', 'SecureStore và Room', 'Dữ liệu cục bộ')],
    messages: [
      m('user', 'view', 'Nhập tài khoản và mật khẩu'),
      m('view', 'view', 'Kiểm tra trường bắt buộc'),
      m('view', 'vm', 'login(username, password)'),
      m('vm', 'session', 'login(username, password)'),
      m('session', 'api', 'POST /api/v1/auth/login'),
      m('api', 'api', 'Xác thực tài khoản và quyền kho'),
      m('api', 'session', 'Token, quyền và danh sách kho', true),
      m('session', 'local', 'Mã hóa token, lưu tài khoản và kho'),
      m('local', 'session', 'Lưu dữ liệu phiên thành công', true),
      m('session', 'session', 'Thiết lập SessionState'),
      m('session', 'vm', 'LoginOutcome.Success', true),
      m('vm', 'view', 'Cập nhật trạng thái đăng nhập', true),
      m('view', 'user', 'Đi tiếp theo phiên và kho đã chọn', true),
    ],
    notes: [
      'SessionManager đảm nhiệm phần Model của xác thực; mã hiện tại không có AuthRepository. Token lưu trong SecureStore, không lưu mật khẩu trong Room.',
      'Sau đăng nhập, luồng điều hướng có thể yêu cầu chọn kho, thiết lập PIN hoặc tải danh mục trước khi mở trang chủ. AppViewModel và LoadingDataViewModel xử lý các bước này.',
      'Sai thông tin hoặc tài khoản khóa: hiển thị lỗi. Đăng nhập lần đầu cần mạng. Mở khóa phiên ngoại tuyến dùng UnlockScreen và SessionManager.unlock(pin), chỉ khi quyền ngoại tuyến còn hiệu lực.',
    ],
    sources: [source('feature/auth/AuthScreens.kt', 92), source('core/data/session/SessionManager.kt', 159), source('ui/nav/Navigation.kt', 187)],
  },
  {
    id: 'uc-002-history', code: 'UC-002', title: 'Xem lịch sử',
    purpose: 'Đọc phiếu trong phạm vi được cấp quyền, lọc lịch sử và mở chi tiết. Sơ đồ tập trung vào dữ liệu đã lưu trên thiết bị.',
    participants: [p('user', 'Người dùng', 'Tác nhân'), p('view', 'HistoryScreen', 'View'), p('vm', 'HistoryViewModel', 'ViewModel'), receipts, room],
    messages: [
      m('user', 'view', 'Mở Xem lịch sử'),
      m('view', 'vm', 'Quan sát danh sách và trạng thái'),
      m('vm', 'receipts', 'receipts(accountId, warehouseId)'),
      m('receipts', 'room', 'Đọc phiếu đúng tài khoản và kho'),
      m('room', 'receipts', 'Danh sách phiếu và trạng thái', true),
      m('receipts', 'vm', 'Flow danh sách phiếu', true),
      m('vm', 'view', 'Dữ liệu lịch sử', true),
      m('user', 'view', 'Chọn bộ lọc thời gian, loại, trạng thái'),
      m('view', 'vm', 'apply(filter)'),
      m('vm', 'vm', 'matches(receipt): lọc danh sách'),
      m('vm', 'view', 'Cập nhật kết quả lọc', true),
      m('user', 'view', 'Chọn một phiếu'),
      m('view', 'user', 'Mở ReceiptDetailScreen', true),
    ],
    notes: [
      'Khi làm mới, HistoryViewModel.refresh() gọi CatalogRepository.pull() để tải change feed, gộp phiếu máy chủ vào Room; luồng receipts tự cập nhật giao diện.',
      'Chi tiết dùng ReceiptDetailViewModel và ReceiptRepository.receipt()/lines(). Nhân viên chỉ thấy phiếu của mình theo quyền máy chủ; Team Leader xem phạm vi kho được cấp.',
      'Ngoại tuyến: chỉ có phiếu cục bộ và lịch sử đã tải, kèm mốc cập nhật. Không có kết quả thì hiển thị danh sách rỗng; xem lịch sử không sửa tồn.',
    ],
    sources: [source('feature/receipt/ReceiptScreens.kt', 518), source('feature/receipt/ReceiptScreens.kt', 190), source('core/data/repo/CatalogRepository.kt', 96)],
  },
  {
    id: 'uc-003-lookup', code: 'UC-003', title: 'Tra cứu hàng',
    purpose: 'Tra cứu sản phẩm, vị trí và box từ danh mục và projection cục bộ. Phân biệt tồn đã xác nhận với phát sinh dự kiến.',
    participants: [p('user', 'Người dùng', 'Tác nhân'), p('view', 'LookupScreen', 'View'), p('vm', 'LookupViewModel', 'ViewModel'), cat, room],
    messages: [
      m('user', 'view', 'Mở Tra cứu hàng'),
      m('view', 'vm', 'Quan sát dữ liệu tra cứu'),
      m('vm', 'catalog', 'products(), locations(), projection()'),
      m('catalog', 'room', 'Đọc cache và phiếu đang chờ'),
      m('room', 'catalog', 'Danh mục, box và phiếu cục bộ', true),
      m('catalog', 'catalog', 'Tính projection dự kiến'),
      m('catalog', 'vm', 'Flow danh mục và projection', true),
      m('user', 'view', 'Nhập mã hoặc tên hàng'),
      m('view', 'vm', 'Cập nhật từ khóa tìm kiếm'),
      m('vm', 'vm', 'searchBoxes(), searchProducts()'),
      m('vm', 'view', 'Kết quả và mốc cập nhật', true),
      m('view', 'user', 'Hiển thị hàng và vị trí', true),
    ],
    notes: [
      'ProjectionEngine kết hợp cache xác nhận và phiếu chờ trên máy; phần dự kiến không được gọi là tồn chính thức.',
      'Mở chi tiết box: LookupViewModel.loadDetail() gọi OnlineRepository.boxDetail(), truy vấn API và có cache Room. CatalogRefresher phụ trách làm mới danh mục dùng chung.',
      'Ngoại tuyến dùng dữ liệu đã tải và hiển thị mốc cập nhật. Mã không tồn tại thì báo không tìm thấy và cho nhập lại.',
    ],
    sources: [source('feature/lookup/LookupScreens.kt', 106), source('core/data/repo/CatalogRepository.kt', 80), source('core/domain/Projection.kt', 1)],
  },
  {
    id: 'uc-004-report', code: 'UC-004', title: 'Xem báo cáo tồn',
    purpose: 'Team Leader xem báo cáo theo kỳ. Máy chủ tổng hợp số liệu từ các biến động đã commit.',
    participants: [leader, p('view', 'ReportScreen', 'View'), p('vm', 'ReportViewModel', 'ViewModel'), online, api, room],
    messages: [
      m('leader', 'view', 'Chọn kỳ và bộ lọc báo cáo'),
      m('view', 'vm', 'load()'),
      m('vm', 'vm', 'Kiểm tra ngày bắt đầu và kết thúc'),
      m('vm', 'online', 'report(kho, từ ngày, đến ngày, sản phẩm)'),
      m('online', 'api', 'GET reports/shelf-stock'),
      m('api', 'api', 'Kiểm tra quyền, tổng hợp tồn đã commit'),
      m('api', 'online', 'Báo cáo và mốc dữ liệu', true),
      m('online', 'room', 'Lưu bản báo cáo vào kv_cache'),
      m('online', 'vm', 'Cached báo cáo và thời điểm tải', true),
      m('vm', 'view', 'Cập nhật trạng thái báo cáo', true),
      m('view', 'leader', 'Hiển thị tồn và các phát sinh', true),
    ],
    notes: [
      'Mở phiếu nguồn đi qua loadSources() và OnlineRepository.reportSources(). Phiếu chưa đồng bộ không được cộng vào báo cáo tồn chính thức.',
      'Ngoại tuyến chỉ xem đúng bản báo cáo đã cache, kèm kỳ và thời điểm tải. Không có cache thì báo chưa có dữ liệu.',
      'Thiếu tồn đầu kỳ hoặc lịch sử: hiển thị Chưa đủ dữ liệu, không thay bằng 0. Kỳ không phát sinh vẫn có thể có tồn đầu và cuối kỳ.',
    ],
    sources: [source('feature/tl/ReportScreens.kt', 105), source('core/data/repo/OnlineRepositories.kt', 84)],
  },
  {
    id: 'uc-005-reconciliation', code: 'UC-005', title: 'Đối soát',
    purpose: 'Team Leader tạo lượt đối soát, kiểm tra chênh lệch và lưu ghi chú theo phiên bản dữ liệu.',
    participants: [leader, p('view', 'Các Recon Screen', 'View'), p('vm', 'ReconViewModel', 'ViewModel'), online, api],
    messages: [
      m('leader', 'view', 'Chọn phạm vi đối soát'),
      m('view', 'vm', 'create()'),
      m('vm', 'online', 'createRecon(kho, phạm vi)'),
      m('online', 'api', 'POST reconciliations'),
      m('api', 'api', 'Đối chiếu phiếu, sổ và tồn theo mốc'),
      m('api', 'online', 'Mã lượt, phiên bản và chênh lệch', true),
      m('online', 'vm', 'Kết quả tạo lượt đối soát', true),
      m('vm', 'view', 'Mở kết quả và chi tiết đối soát', true),
      m('leader', 'view', 'Nhập nguyên nhân và hướng xử lý'),
      m('view', 'vm', 'saveItem()'),
      m('vm', 'online', 'saveRecon(id, version, notes)'),
      m('online', 'api', 'POST reconciliations/{id}/save'),
      m('api', 'api', 'Kiểm tra mốc dữ liệu và lưu ghi chú'),
      m('api', 'online', 'Kết quả đã lưu', true),
      m('online', 'vm', 'Bản đối soát đã cập nhật', true),
      m('vm', 'view', 'Hiển thị kết quả lưu', true),
    ],
    notes: [
      'Các View thực tế gồm ReconScopeScreen, ReconResultScreen và ReconItemScreen. Khi mở kết quả, loadRun() gọi OnlineRepository.recon(id); sơ đồ rút gọn bước tải màn chi tiết.',
      'Đối soát mới và lưu ghi chú cần mạng. Ngoại tuyến chỉ xem kết quả đã cache. Phiếu chờ đồng bộ được xem riêng; thiếu dữ liệu phải đánh dấu rõ.',
      'Lưu ghi chú không tự sửa tồn. Nếu có biến động mới làm thay đổi snapshot, máy chủ từ chối lưu và yêu cầu tải lại phần liên quan.',
    ],
    sources: [source('feature/tl/ReportScreens.kt', 293), source('core/data/repo/OnlineRepositories.kt', 120)],
  },
  {
    id: 'uc-006-shelves', code: 'UC-006', title: 'Quản lý kệ',
    purpose: 'Team Leader thêm hoặc sửa kệ. Sửa tầng/vị trí theo cùng hướng tương tác và có kiểm tra sức chứa.',
    participants: [leader, p('view', 'ShelfFormScreen', 'View'), p('vm', 'ShelfViewModel', 'ViewModel'), online, api, cat, room],
    messages: [
      m('leader', 'view', 'Nhập thông tin kệ và chọn Lưu'),
      m('view', 'vm', 'saveShelf()'),
      m('vm', 'vm', 'Kiểm tra mã và tên kệ'),
      m('vm', 'online', 'createShelf() hoặc updateShelf()'),
      m('online', 'api', 'Gửi yêu cầu lưu kệ'),
      m('api', 'api', 'Kiểm tra quyền, mã và phiên bản'),
      m('api', 'online', 'Kệ đã lưu và phiên bản mới', true),
      m('online', 'catalog', 'pull(warehouseId)'),
      m('catalog', 'api', 'GET changes theo cursor'),
      m('api', 'catalog', 'Danh mục đã thay đổi', true),
      m('catalog', 'room', 'Cập nhật danh mục và cursor'),
      m('online', 'vm', 'Kết quả lưu thành công', true),
      m('vm', 'view', 'Hoàn tất và làm mới danh sách', true),
    ],
    notes: [
      'TierFormScreen dùng saveTier(), createLocation() hoặc updateLocation(). Sức chứa tính bằng chỗ box; không giảm thấp hơn số chỗ đang dùng.',
      'LabelScreen dùng loadLabel() và OnlineRepository.label(). QR chứa định danh vị trí ổn định, không nhúng tồn kho cố định.',
      'Ghi danh mục cần mạng. Trùng mã, xung đột phiên bản hoặc không đủ quyền thì hiển thị lỗi. Ngừng dùng hoặc xóa phải tuân thủ kiểm tra hàng, phiếu liên quan và lịch sử của máy chủ.',
    ],
    sources: [source('feature/tl/ShelfScreens.kt', 138), source('core/data/repo/OnlineRepositories.kt', 138)],
  },
  {
    id: 'uc-007-qr', code: 'UC-007', title: 'Quét mã QR',
    purpose: 'Đọc QR bằng camera, kiểm tra mã theo mục đích quét và trả kết quả về biểu mẫu nghiệp vụ.',
    participants: [user, p('view', 'ScanScreen', 'View'), p('vm', 'ScanViewModel', 'ViewModel'), cat, room, qr],
    messages: [
      m('user', 'view', 'Mở quét và cấp quyền camera'),
      m('vm', 'catalog', 'Quan sát danh mục và projection'),
      m('catalog', 'room', 'Đọc dữ liệu tham chiếu'),
      m('room', 'catalog', 'Danh mục và box đã tải', true),
      m('catalog', 'vm', 'Flow dữ liệu tham chiếu', true),
      m('view', 'view', 'CameraX và ML Kit đọc mã thô'),
      m('view', 'vm', 'onCode(raw)'),
      m('vm', 'qr', 'parse(raw)'),
      m('qr', 'vm', 'Loại mã và dữ liệu đã đọc', true),
      m('vm', 'vm', 'evaluate(): đúng loại, đúng kho, chống trùng'),
      m('vm', 'view', 'ScanHit và phản hồi kiểm tra', true),
      m('user', 'view', 'Xác nhận kết quả quét'),
      m('view', 'user', 'Trả dữ liệu về đúng biểu mẫu', true),
    ],
    notes: [
      'ScanResultEffect nhận kết quả qua SavedStateHandle để ViewModel nghiệp vụ điền đúng trường. Quét QR không tự lập giao dịch cập nhật tồn.',
      'Thiếu quyền hoặc lỗi camera: hướng dẫn cấp quyền hoặc chuyển nhập tay. Mã sai, mờ, sai kho hoặc trùng: không nhận mã và cho quét lại.',
    ],
    sources: [source('feature/scan/ScanScreens.kt', 132), source('feature/scan/ScanScreens.kt', 435), source('core/domain/QrParser.kt', 1)],
  },
  {
    id: 'uc-008-manual', code: 'UC-008', title: 'Nhập dữ liệu thủ công',
    purpose: 'Luồng minh họa việc nhập mã box bằng tay; mã này dùng lại ScanViewModel và quy tắc kiểm tra của chức năng quét.',
    participants: [user, p('view', 'ManualCodeScreen', 'View'), p('vm', 'ScanViewModel', 'ViewModel'), qr],
    messages: [
      m('user', 'view', 'Nhập mã box và chọn sử dụng'),
      m('view', 'view', 'Chuẩn hóa mã với BoxCode'),
      m('view', 'vm', 'onCode(raw)'),
      m('vm', 'qr', 'parse(raw)'),
      m('qr', 'vm', 'Thông tin mã đã phân tích', true),
      m('vm', 'vm', 'evaluate() với danh mục đã tải'),
      m('vm', 'view', 'Mã hợp lệ hoặc lỗi chi tiết', true),
      m('view', 'user', 'Điền mã về biểu mẫu nghiệp vụ', true),
    ],
    notes: [
      'Chọn sản phẩm và vị trí dùng danh mục hợp lệ đã tải qua CatalogRepository; vị trí được chọn từ danh sách. Các ô số lượng, ngày và lý do nằm trong biểu mẫu nghiệp vụ và do ViewModel tương ứng kiểm tra khi lưu.',
      'Mã sai hoặc thiếu thông tin: giữ dữ liệu nhập và hiển thị lỗi để sửa. Không có ManualEntryViewModel riêng trong mã hiện tại.',
      'Nhập tay và quét chỉ cung cấp dữ liệu đầu vào. Luồng hoàn tất phiếu nằm ở UC-009 đến UC-012.',
    ],
    sources: [source('feature/scan/ScanScreens.kt', 496), source('feature/scan/ScanScreens.kt', 151)],
  },
  {
    id: 'uc-009-inbound', code: 'UC-009', title: 'Nhập kho',
    purpose: 'Tạo chi tiết theo từng box, kiểm tra sức chứa dự kiến và lưu phiếu nhập chờ đồng bộ.',
    participants: [user, p('view', 'InboundFormScreen', 'View'), p('vm', 'InboundViewModel', 'ViewModel'), cat, receipts, room],
    messages: [
      m('user', 'view', 'Nhập hoặc quét hàng, chọn vị trí'),
      m('vm', 'catalog', 'Quan sát danh mục và projection'),
      m('catalog', 'room', 'Đọc cache và phiếu chờ'),
      m('catalog', 'vm', 'Dữ liệu và sức chứa dự kiến', true),
      m('user', 'view', 'Chọn Sinh phiếu'),
      m('view', 'vm', 'Yêu cầu sinh chi tiết box'),
      m('vm', 'vm', 'Kiểm tra mã, dải box và sức chứa'),
      m('vm', 'receipts', 'generateGroup()'),
      m('receipts', 'room', 'Lưu chi tiết nháp cho từng box'),
      m('user', 'view', 'Kiểm tra chi tiết và chọn Lưu'),
      m('view', 'vm', 'Yêu cầu hoàn tất phiếu'),
      m('vm', 'receipts', 'complete(localId, projection, locations)'),
      m('receipts', 'room', 'Ghi PENDING_SYNC và outbox nguyên khối'),
      m('receipts', 'vm', 'CompleteResult.Saved', true),
      m('vm', 'view', 'Hiển thị Chờ đồng bộ', true),
    ],
    notes: [
      'Phiếu nháp được tạo trước khi vào form bằng ReceiptRepository.createDraft(INBOUND). InboundReviewScreen dùng chung InboundViewModel để kiểm tra chi tiết trước khi hoàn tất.',
      'Mã box trùng, dữ liệu thiếu hoặc không đủ chỗ box: chặn sinh/hoàn tất và yêu cầu sửa. Hàng hỏng được ghi chú theo kịch bản; việc nhận vào tồn khả dụng cần tuân theo quy tắc hàng của hệ thống.',
      'Sau khi lưu, thực hiện UC-013. Máy chủ kiểm tra lại từng box và sức chứa; chỉ COMMITTED mới tăng tồn chính thức. Dữ liệu bất thường chuyển phiếu sang Cần xử lý.',
    ],
    sources: [source('feature/inbound/InboundScreens.kt', 130), source('core/data/repo/ReceiptRepository.kt', 77), source('core/data/repo/ReceiptRepository.kt', 275)],
  },
  {
    id: 'uc-010-issue', code: 'UC-010', title: 'Xuất kho cho bộ phận',
    purpose: 'Chọn các box thực có trên kệ, xác định bộ phận nhận và lưu phiếu xuất chờ đồng bộ.',
    participants: [user, p('view', 'Các Screen xuất kho', 'View'), p('vm', 'MoveViewModel', 'ViewModel'), cat, receipts, room],
    messages: [
      m('user', 'view', 'Mở xuất kho và chọn box'),
      m('vm', 'catalog', 'Quan sát projection và danh mục'),
      m('catalog', 'vm', 'Box trên kệ và tồn dự kiến', true),
      m('view', 'vm', 'Chọn các box đủ điều kiện'),
      m('vm', 'vm', 'Loại box không có hoặc đang bị giữ'),
      m('vm', 'receipts', 'setBoxes()'),
      m('receipts', 'room', 'Lưu box nguồn và phiên bản vào nháp'),
      m('user', 'view', 'Chọn bộ phận nhận và xác nhận'),
      m('view', 'vm', 'complete()'),
      m('vm', 'receipts', 'complete(localId, projection, locations)'),
      m('receipts', 'receipts', 'Kiểm tra nguồn, số lượng, bộ phận'),
      m('receipts', 'room', 'Lưu phiếu ISSUE và outbox'),
      m('receipts', 'vm', 'CompleteResult.Saved', true),
      m('vm', 'view', 'Hiển thị Chờ đồng bộ', true),
    ],
    notes: [
      'Các View gồm BoxSelectScreen, IssueFormScreen và MoveReviewScreen. Phiếu được tạo với loại ISSUE và dùng chung MoveViewModel với điều chuyển.',
      'Xuất kho ở đây là xuất cho Pre-Packing hoặc bộ phận nội bộ, theo định nghĩa trong tài liệu Word.',
      'Không đủ box, box đổi vị trí hoặc thuộc phiếu chờ khác: chặn và yêu cầu kiểm tra lại. Ngoại tuyến dùng cache gần nhất. UC-013 kiểm tra lại trên máy chủ và chỉ giảm tồn trên kệ khi commit thành công.',
    ],
    sources: [source('feature/move/MoveScreens.kt', 111), source('core/data/repo/ReceiptRepository.kt', 179), source('core/data/repo/ReceiptRepository.kt', 275)],
  },
  {
    id: 'uc-011-transfer', code: 'UC-011', title: 'Điều chuyển',
    purpose: 'Chọn box ở vị trí nguồn và vị trí đích đủ sức chứa trong cùng kho; lưu phiếu điều chuyển.',
    participants: [user, p('view', 'Các Screen điều chuyển', 'View'), p('vm', 'MoveViewModel', 'ViewModel'), cat, receipts, room],
    messages: [
      m('user', 'view', 'Chọn vị trí nguồn và các box'),
      m('vm', 'catalog', 'Quan sát vị trí và projection'),
      m('catalog', 'vm', 'Box nguồn và sức chứa dự kiến', true),
      m('view', 'vm', 'persistSelection()'),
      m('vm', 'receipts', 'setBoxes()'),
      m('receipts', 'room', 'Lưu box và phiên bản nguồn'),
      m('user', 'view', 'Chọn vị trí đích và xác nhận'),
      m('view', 'vm', 'setDestination(location)'),
      m('vm', 'receipts', 'setDestination(localId, location)'),
      m('receipts', 'room', 'Lưu vị trí đích trong phiếu nháp'),
      m('view', 'vm', 'complete()'),
      m('vm', 'receipts', 'complete(localId, projection, locations)'),
      m('receipts', 'receipts', 'Kiểm tra nguồn khác đích và đủ chỗ'),
      m('receipts', 'room', 'Lưu phiếu TRANSFER và outbox'),
      m('receipts', 'vm', 'CompleteResult.Saved', true),
      m('vm', 'view', 'Hiển thị Chờ đồng bộ', true),
    ],
    notes: [
      'Các View gồm BoxSelectScreen, DestinationScreen và MoveReviewScreen. Cùng MoveViewModel với xuất kho; loại phiếu là TRANSFER.',
      'Theo cơ chế offline-first của Android, xác nhận trước hết lưu phiếu cục bộ rồi đi qua UC-013. Bước cập nhật hệ thống trong kịch bản diễn ra khi máy chủ commit.',
      'Máy chủ giảm nguồn và tăng đích trong một giao dịch; tổng tồn kho không đổi. Không tách thành hai yêu cầu cập nhật độc lập. Đích đầy hoặc nguồn thay đổi thì từ chối toàn phiếu.',
    ],
    sources: [source('feature/move/MoveScreens.kt', 111), source('core/data/repo/ReceiptRepository.kt', 179), source('core/data/repo/ReceiptRepository.kt', 200)],
  },
  {
    id: 'uc-012-return', code: 'UC-012', title: 'Hoàn hàng',
    purpose: 'Tra dòng xuất gốc, nhập số PCS hoàn và tình trạng hàng, rồi lưu phiếu hoàn chờ đồng bộ.',
    participants: [user, p('view', 'ReturnFormScreen', 'View'), p('vm', 'ReturnViewModel', 'ViewModel'), online, api, receipts, room],
    messages: [
      m('user', 'view', 'Nhập hoặc quét mã box hoàn'),
      m('view', 'vm', 'search()'),
      m('vm', 'online', 'returnable(kho, boxCode)'),
      m('online', 'api', 'GET returnable-issue-lines'),
      m('api', 'online', 'Dòng xuất và số PCS còn được hoàn', true),
      m('online', 'vm', 'Danh sách dòng xuất phù hợp', true),
      m('vm', 'view', 'Hiển thị thông tin dòng xuất', true),
      m('user', 'view', 'Chọn dòng xuất, số PCS và vị trí'),
      m('view', 'vm', 'Xác nhận tình trạng và hoàn tất'),
      m('vm', 'vm', 'Kiểm tra số hoàn và container nhận'),
      m('vm', 'receipts', 'saveReturnLine() và complete()'),
      m('receipts', 'receipts', 'Kiểm tra phiếu hoàn hợp lệ'),
      m('receipts', 'room', 'Lưu phiếu RETURN và outbox'),
      m('receipts', 'vm', 'CompleteResult.Saved', true),
      m('vm', 'view', 'Hiển thị Chờ đồng bộ', true),
    ],
    notes: [
      'ReturnReviewScreen dùng chung ReturnViewModel. Mã hiện tại bổ sung liên kết dòng xuất gốc, xác nhận đủ điều kiện và container nhận để kiểm soát hoàn trùng hoặc vượt số đã xuất.',
      'Ngoại tuyến dùng issueLines đã xác nhận trong cache qua CatalogRepository, kèm mốc tải. Thiếu dữ liệu tham chiếu thì chưa thể xác nhận là hàng hoàn hợp lệ.',
      'UC-013 kiểm tra lại số PCS còn được hoàn, tình trạng và sức chứa. Mất mạng giữ Chờ đồng bộ; lỗi nghiệp vụ chuyển Cần xử lý; chỉ commit thành công mới tăng tồn khả dụng trên kệ.',
    ],
    sources: [source('feature/returns/ReturnScreens.kt', 130), source('feature/returns/ReturnScreens.kt', 219), source('core/data/repo/ReceiptRepository.kt', 208)],
  },
  {
    id: 'uc-013-sync', code: 'UC-013', title: 'Đồng bộ dữ liệu',
    purpose: 'Lập lượt đồng bộ từ các phiếu đã chọn; WorkManager chạy SyncWorker để gửi và nhận kết quả mà không cập nhật tồn nhiều lần.',
    participants: [user, p('view', 'SyncScreen', 'View'), p('vm', 'SyncViewModel', 'ViewModel'), p('sync', 'SyncRepository', 'Model'), p('worker', 'SyncWorker', 'Tác vụ nền'), room, api],
    messages: [
      m('user', 'view', 'Chọn phiếu và nhấn Đồng bộ'),
      m('view', 'vm', 'start(whenOnline)'),
      m('vm', 'sync', 'missingParents() và startSync()'),
      m('sync', 'room', 'Lưu lượt và đánh dấu phiếu đã chọn'),
      m('sync', 'worker', 'Xếp lịch qua WorkManager'),
      m('worker', 'sync', 'processBatch(accountId, kho, batchId)'),
      m('sync', 'room', 'Đọc outbox, phụ thuộc và ghi SENDING'),
      m('sync', 'api', 'POST receipt-operations cùng operationId'),
      m('api', 'api', 'Kiểm tra quyền và mã đã xử lý'),
      m('api', 'api', 'Kiểm tra tồn, commit toàn phiếu'),
      m('api', 'sync', 'COMMITTED hoặc REJECTED', true),
      m('sync', 'room', 'Lưu kết quả, cập nhật cache xác nhận'),
      m('sync', 'sync', 'Gọi CatalogRepository.pull() nếu đã commit'),
      m('sync', 'api', 'GET changes theo cursor'),
      m('api', 'sync', 'Các thay đổi đã xác nhận', true),
      m('sync', 'room', 'CatalogRepository lưu thay đổi và cursor'),
      m('sync', 'vm', 'Flow hàng đợi và trạng thái lượt', true),
      m('vm', 'view', 'Hiển thị thành công, chờ, cần xử lý', true),
    ],
    notes: [
      'Các bước tải changes được gộp qua SyncRepository để giữ hình dễ đọc; lời gọi thực tế là SyncRepository → CatalogRepository → SanovaApi/Room. WorkManager bảo đảm điều kiện mạng cho SyncWorker.',
      'Lỗi nghiệp vụ: REJECTED → NEEDS_ACTION, không ghi một phần tồn. Chưa có mạng hoặc phiên hết hạn: giữ hàng đợi và yêu cầu kết nối hoặc đăng nhập lại.',
      'Mất phản hồi sau khi gửi: ghi UNKNOWN_RESULT, GET receipt-operations/{operationId} để xác minh. Nếu máy chủ chưa có kết quả, gửi lại cùng operationId và cùng payload; không tạo mã mới chỉ để thử lại.',
      'Máy chủ trả kết quả đã lưu cho mã đã xử lý; không cộng hoặc trừ tồn lần hai. Nếu phải sửa nội dung phiếu đã bị từ chối, tạo bản thay thế có liên kết và operationId mới.',
      'Nếu đã COMMITTED nhưng kéo cache thất bại, giữ phiếu Đã đồng bộ và đánh dấu riêng việc chưa tải được dữ liệu mới.',
    ],
    sources: [source('feature/sync/SyncScreens.kt', 80), source('core/data/repo/SyncRepository.kt', 100), source('core/data/repo/SyncRepository.kt', 179), source('core/data/repo/SyncRepository.kt', 352)],
  },
];

const esc = (value) => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
function wrap(text, limit) {
  const words = text.split(/\s+/), lines = [];
  let line = '';
  for (const word of words) {
    if (line && line.length + word.length + 1 > limit) { lines.push(line); line = word; }
    else line += `${line ? ' ' : ''}${word}`;
  }
  if (line) lines.push(line);
  return lines;
}

const colors = {
  'Tác nhân': ['#f2f0e9', '#5a5543'], 'View': ['#e5f2f0', '#176b61'],
  'ViewModel': ['#e8eefc', '#315ba4'], 'Model': ['#efe9f8', '#735298'],
  'Dữ liệu cục bộ': ['#fff2de', '#95631c'], 'Máy chủ': ['#e6eef4', '#42657d'],
  'Domain': ['#f1eaf3', '#825989'], 'Tác vụ nền': ['#eaf1e1', '#557438'],
};

function svgFor(d) {
  const gap = 232, first = 124, width = d.participants.length * gap + 132;
  const positions = Object.fromEntries(d.participants.map((part, i) => [part.id, first + i * gap]));
  let y = 154;
  const rows = d.messages.map((message, index) => {
    const x1 = positions[message.from], x2 = positions[message.to], self = x1 === x2;
    const available = self ? 184 : Math.min(470, Math.abs(x2 - x1) - 30);
    const lines = wrap(message.label, Math.max(18, Math.floor(available / 7.5)));
    const top = y, arrowY = y + lines.length * 19 + 9;
    y = arrowY + (self ? 39 : 29);
    return { ...message, index: index + 1, x1, x2, self, lines, top, arrowY, available };
  });
  const height = y + 48;
  const parts = [
    `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" role="img" aria-labelledby="title desc">`,
    `<title id="title">${esc(d.code + ' — ' + d.title)}</title><desc id="desc">${esc(d.purpose)}</desc>`,
    '<defs><marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M 0 0 L 10 5 L 0 10 z" fill="#45596c"/></marker></defs>',
    `<rect width="${width}" height="${height}" fill="#fff"/>`,
    '<g font-family="Segoe UI, Arial, sans-serif">',
    `<text x="28" y="30" fill="#667580" font-size="12">${esc(d.code + ' · ' + d.title)} · Mũi tên liền: yêu cầu / xử lý · Mũi tên nét đứt: kết quả / trạng thái</text>`,
  ];
  for (const part of d.participants) {
    const x = positions[part.id], [bg, fg] = colors[part.role] || colors.Model;
    parts.push(`<line x1="${x}" y1="121" x2="${x}" y2="${height - 23}" stroke="#cbd3dc" stroke-width="1.4" stroke-dasharray="5 5"/>`);
    parts.push(`<rect x="${x - 104}" y="52" width="208" height="69" rx="9" fill="${bg}" stroke="#d6dee6"/>`);
    parts.push(`<text x="${x}" y="76" text-anchor="middle" fill="${fg}" font-size="11" font-weight="700" letter-spacing="1">${esc(part.role.toUpperCase())}</text>`);
    const nameLines = wrap(part.name, 25);
    nameLines.forEach((line, i) => parts.push(`<text x="${x}" y="${nameLines.length === 1 ? 103 : 95 + i * 16}" text-anchor="middle" fill="#1d3344" font-size="14" font-weight="600">${esc(line)}</text>`));
  }
  for (const row of rows) {
    const { x1, x2, top, arrowY, self, lines, reply } = row;
    const stroke = reply ? '#738397' : '#45596c';
    const dash = reply ? ' stroke-dasharray="6 4"' : '';
    parts.push(`<circle cx="17" cy="${arrowY - 1}" r="10" fill="#f0f4f7"/><text x="17" y="${arrowY + 3}" text-anchor="middle" fill="#65788b" font-size="10">${row.index}</text>`);
    if (self) {
      parts.push(`<path d="M ${x1} ${arrowY} h 64 v 22 h -64" fill="none" stroke="${stroke}" stroke-width="1.6"${dash} marker-end="url(#arrow)"/>`);
      lines.forEach((line, i) => parts.push(`<text x="${x1 + 12}" y="${top + 17 + i * 19}" fill="#263d50" font-size="14">${esc(line)}</text>`));
    } else {
      const center = (x1 + x2) / 2;
      // White label backplate keeps text clear where it crosses a lifeline.
      const textWidth = Math.min(row.available + 12, Math.max(...lines.map(line => line.length)) * 7.5 + 16);
      parts.push(`<rect x="${center - textWidth / 2}" y="${top + 2}" width="${textWidth}" height="${lines.length * 19 + 2}" rx="3" fill="#fff"/>`);
      lines.forEach((line, i) => parts.push(`<text x="${center}" y="${top + 17 + i * 19}" text-anchor="middle" fill="#263d50" font-size="14">${esc(line)}</text>`));
      parts.push(`<line x1="${x1}" y1="${arrowY}" x2="${x2}" y2="${arrowY}" stroke="${stroke}" stroke-width="1.6"${dash} marker-end="url(#arrow)"/>`);
    }
  }
  parts.push('</g></svg>');
  return parts.join('\n');
}

function mermaidFor(d) {
  return ['sequenceDiagram', '    autonumber', ...d.participants.map(part => `    ${part.role === 'Tác nhân' ? 'actor' : 'participant'} ${part.id} as ${part.name}`), '', ...d.messages.map(message => `    ${message.from}${message.reply ? '-->>' : '->>'}${message.to}: ${message.label}`), ''].join('\n');
}

// Fail early if authored data would produce missing lifelines or lose a use case.
if (diagrams.length !== 14 || new Set(diagrams.map(d => d.code)).size !== 14) throw new Error('Cần một sơ đồ tổng quát và đủ 13 UC.');
for (const d of diagrams) {
  const ids = new Set(d.participants.map(part => part.id));
  if (ids.size !== d.participants.length) throw new Error(`Lifeline trùng trong ${d.id}`);
  for (const message of d.messages) {
    if (!ids.has(message.from) || !ids.has(message.to) || !message.label) throw new Error(`Thông điệp không hợp lệ trong ${d.id}`);
  }
}

await mkdir(join(base, 'svg'), { recursive: true });
await mkdir(join(base, 'mermaid'), { recursive: true });
for (const d of diagrams) {
  d.svg = svgFor(d);
  d.mermaid = mermaidFor(d);
  await writeFile(join(base, 'svg', `${d.id}.svg`), d.svg, 'utf8');
  await writeFile(join(base, 'mermaid', `${d.id}.mmd`), d.mermaid, 'utf8');
}

const nav = diagrams.map(d => `<a href="#${d.id}"><span>${esc(d.code)}</span>${esc(d.title)}</a>`).join('\n');
const sections = diagrams.map((d, i) => `<section class="diagram-section" id="${d.id}">
  <div class="section-top"><div><div class="eyebrow">${esc(d.code)} ${i === 0 ? '' : ' / 13'}</div><h2>${esc(d.title)}</h2></div><div class="downloads"><a href="svg/${d.id}.svg" download>Tải SVG</a><a href="mermaid/${d.id}.mmd" download>Mã Mermaid</a></div></div>
  <p class="purpose">${esc(d.purpose)}</p>
  <div class="diagram"><img src="svg/${d.id}.svg" alt="Sequence diagram ${esc(d.code)} ${esc(d.title)}" loading="${i < 2 ? 'eager' : 'lazy'}"/></div>
  <div class="notes"><h3>Cách đọc và ngoại lệ</h3><ul>${d.notes.map(note => `<li>${esc(note)}</li>`).join('')}</ul></div>
  <details><summary>Đối chiếu mã Android và mã Mermaid</summary><p class="sources">${d.sources.map(item => `<a href="${sourceRoot}${item.path}">${esc(item.path)}</a> <span>(dòng tham chiếu ${item.line})</span>`).join('<br>')}</p><pre><code>${esc(d.mermaid)}</code></pre></details>
</section>`).join('\n');

const html = `<!DOCTYPE html>
<html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>SANOVA — Sequence diagram theo MVVM</title>
<style>
:root{font-family:Segoe UI,Arial,sans-serif;color:#203747;background:#f3f6f8;font-synthesis:none;line-height:1.6}*{box-sizing:border-box}body{margin:0}a{color:#176c68;text-underline-offset:3px}aside{position:fixed;inset:0 auto 0 0;width:260px;background:#102f3d;color:#e9f0f3;padding:30px 21px;overflow:auto}aside .brand{font-size:24px;font-weight:750;letter-spacing:2px}aside .sub{font-size:12px;color:#a8bec8;margin:6px 0 25px;line-height:1.6}nav{display:grid;gap:3px}nav a{color:#dde8ec;text-decoration:none;font-size:12px;padding:9px 10px;border-radius:6px;line-height:1.4}nav a span{display:block;color:#8fb7c4;font-size:10px;letter-spacing:.7px;margin-bottom:2px}nav a:hover,nav a.active{background:#244957;color:white}main{margin-left:260px;padding:38px 42px 70px;max-width:2100px}.eyebrow{color:#26756e;font-size:11px;letter-spacing:1.4px;text-transform:uppercase;font-weight:700}h1{font-size:34px;line-height:1.2;letter-spacing:-.8px;margin:12px 0 17px;color:#132f3e;font-weight:700}h2{font-size:25px;line-height:1.25;margin:7px 0 0;letter-spacing:-.5px}h3{font-size:14px;margin:0 0 7px}header>p{max-width:950px;font-size:15px;color:#526672}.meta{font-size:12px;color:#75858f;margin:18px 0}.legend{display:flex;gap:9px;flex-wrap:wrap;margin:22px 0}.legend span{font-size:12px;padding:6px 12px;border-radius:5px}.legend .view{background:#e5f2f0;color:#176b61}.legend .vm{background:#e8eefc;color:#315ba4}.legend .model{background:#efe9f8;color:#735298}.legend .data{background:#fff2de;color:#95631c}.reading{padding:20px 24px;background:white;border:1px solid #dce4e9;border-radius:10px;font-size:13px;margin:23px 0 30px}.reading p{margin:5px 0}.reading strong{color:#183749}.reading code{background:#f1f4f7;padding:1px 4px}.diagram-section{scroll-margin-top:25px;padding:29px 30px;margin:0 0 28px;border:1px solid #dce4e9;background:#fff;border-radius:12px;box-shadow:0 3px 10px #15364d04}.section-top{display:flex;align-items:center;justify-content:space-between;gap:20px}.downloads{display:flex;gap:12px;flex-shrink:0}.downloads a{font-size:12px;border:1px solid #d7e3e6;padding:6px 10px;border-radius:6px;text-decoration:none}.downloads a:hover{background:#eef6f4}.purpose{font-size:14px;color:#596e7b;margin:15px 0 20px;max-width:1100px}.diagram{border:1px solid #e4eaee;border-radius:8px;overflow:auto;background:white;padding:8px}.diagram img{display:block;width:100%;min-width:900px;height:auto}.notes{font-size:13px;color:#526672;margin-top:23px}.notes ul{margin:0;padding-left:20px}.notes li{margin:7px 0}details{margin:21px 0 0;padding-top:16px;border-top:1px solid #e8edef;font-size:12px}summary{cursor:pointer;font-weight:600;color:#366674}.sources{line-height:1.9;overflow-wrap:anywhere}.sources span{color:#7a8891}pre{overflow:auto;border:1px solid #e5eaee;background:#f7f9fa;padding:16px;line-height:1.65;color:#324b5b;font-size:12px}footer{font-size:12px;color:#6e808a}.top-actions{display:flex;gap:15px;align-items:center;margin:22px 0 12px}.top-actions button{border:0;background:#176b61;color:white;border-radius:6px;padding:10px 15px;font:inherit;font-size:12px;cursor:pointer}.top-actions span{font-size:12px;color:#768992}table{width:100%;border-collapse:collapse;margin-top:15px;font-size:12px}th,td{text-align:left;border-bottom:1px solid #e5ebee;padding:9px 10px;vertical-align:top}th{color:#355766;background:#f3f7f8}td code{font-size:11px} .mapping{margin:0 0 30px;background:white;padding:18px 24px;border-radius:10px;border:1px solid #dce4e9}.mapping summary{font-size:14px} .mapping details{margin:0;padding:0;border:0}
@media(min-width:1850px){.diagram img{min-width:1100px}}@media(max-width:1000px){aside{position:relative;width:auto;padding:20px}aside .sub{margin-bottom:12px}nav{display:flex;overflow:auto}nav a{min-width:155px}main{margin-left:0;padding:25px 18px}.diagram-section{padding:22px 18px}.section-top{align-items:flex-start;flex-direction:column}.diagram img{min-width:1000px}h1{font-size:29px}}
@media print{@page{size:A3 landscape;margin:12mm}aside,.top-actions,.downloads,.mapping,details,footer{display:none!important}main{margin:0;padding:0;max-width:none}body{background:white}header{break-after:page}.diagram-section{border:0;box-shadow:none;padding:0;margin:0;break-before:page;break-inside:avoid}.diagram{border:0;padding:0;overflow:visible}.diagram img{min-width:0;width:auto;max-width:100%;max-height:200mm;margin:auto}.notes{font-size:10px;margin-top:8px}.notes li{margin:3px 0}.purpose{margin:8px 0;font-size:11px}h2{font-size:20px}}
</style></head><body>
<aside><div class="brand">SANOVA</div><div class="sub">SEQUENCE DIAGRAM<br>Android · MVVM · 13 use case</div><nav>${nav}</nav></aside>
<main><header><div class="eyebrow">Từ kịch bản đến các lớp Android</div><h1>Sequence diagram theo MVVM</h1><p>Bộ sơ đồ cơ bản cho 13 use case trong <strong>Kich_ban_Use_Case_SANOVA_New.docx</strong>, đối chiếu với mã Android hiện tại. Mỗi hình trình bày luồng chính; các ngoại lệ và bước rút gọn được giải thích ngay dưới hình.</p><div class="meta">Nguồn: tài liệu Word trong thư mục gốc và android/app/src/main/java/com/sanova/wms · Lập ngày 28/11/2026</div>
<div class="legend"><span class="view">View · Compose Screen</span><span class="vm">ViewModel · Trạng thái giao diện</span><span class="model">Model · Repository và nghiệp vụ</span><span class="data">Room · Dữ liệu cục bộ</span></div>
<div class="reading"><h3>Quy ước đọc sơ đồ</h3><p>Thời gian đi từ trên xuống. Mũi tên liền biểu diễn yêu cầu hoặc xử lý; mũi tên nét đứt biểu diễn kết quả hoặc dữ liệu trạng thái. View quan sát dữ liệu do ViewModel cung cấp.</p><p><strong>API</strong> là máy chủ được gọi qua Retrofit <code>SanovaApi</code>; xử lý và database phía máy chủ được gộp bên trong lifeline này. <strong>Room</strong> là database trên điện thoại. <strong>Model</strong> là một nhóm lớp, không phải một class mang tên Model.</p><p><strong>Lưu cục bộ → Chờ đồng bộ → Máy chủ commit → Đã đồng bộ.</strong> Projection có phiếu chờ chỉ là tồn dự kiến. Tồn chính thức chỉ đổi khi máy chủ chấp nhận toàn phiếu.</p></div>
<div class="top-actions"><button type="button" onclick="window.print()">In bộ sơ đồ</button><span>HTML và SVG xem được ngoại tuyến · Mở SVG riêng để phóng to</span></div></header>
<div class="mapping"><details><summary>Ánh xạ các lớp trong mã Android</summary><table><thead><tr><th>Use case</th><th>View / Screen chính</th><th>ViewModel</th><th>Model chính</th></tr></thead><tbody>
<tr><td>001 Đăng nhập</td><td>LoginScreen, UnlockScreen</td><td>AuthViewModel</td><td>SessionManager</td></tr>
<tr><td>002 Lịch sử</td><td>HistoryScreen, ReceiptDetailScreen</td><td>HistoryViewModel, ReceiptDetailViewModel</td><td>ReceiptRepository, CatalogRepository</td></tr>
<tr><td>003 Tra cứu</td><td>LookupScreen, BoxDetailScreen</td><td>LookupViewModel</td><td>CatalogRepository, OnlineRepository</td></tr>
<tr><td>004 Báo cáo</td><td>ReportScreen, ReportProductScreen</td><td>ReportViewModel</td><td>OnlineRepository</td></tr>
<tr><td>005 Đối soát</td><td>ReconScopeScreen, ReconResultScreen, ReconItemScreen</td><td>ReconViewModel</td><td>OnlineRepository</td></tr>
<tr><td>006 Kệ</td><td>ShelvesScreen, ShelfFormScreen, TierFormScreen, LabelScreen</td><td>ShelfViewModel</td><td>OnlineRepository, CatalogRepository</td></tr>
<tr><td>007–008 QR / Nhập tay</td><td>ScanScreen, ManualCodeScreen</td><td>ScanViewModel</td><td>CatalogRepository, QrParser</td></tr>
<tr><td>009 Nhập kho</td><td>InboundFormScreen, InboundReviewScreen</td><td>InboundViewModel</td><td>ReceiptRepository, CatalogRepository</td></tr>
<tr><td>010 Xuất kho</td><td>BoxSelectScreen, IssueFormScreen, MoveReviewScreen</td><td>MoveViewModel</td><td>ReceiptRepository, CatalogRepository</td></tr>
<tr><td>011 Điều chuyển</td><td>BoxSelectScreen, DestinationScreen, MoveReviewScreen</td><td>MoveViewModel</td><td>ReceiptRepository, CatalogRepository</td></tr>
<tr><td>012 Hoàn hàng</td><td>ReturnFormScreen, ReturnReviewScreen</td><td>ReturnViewModel</td><td>ReceiptRepository, OnlineRepository, CatalogRepository</td></tr>
<tr><td>013 Đồng bộ</td><td>SyncScreen, SyncProgressScreen</td><td>SyncViewModel, SyncProgressViewModel</td><td>SyncRepository, SyncWorker, CatalogRepository</td></tr>
</tbody></table><p class="meta">Tên lớp bám theo source hiện có; các lớp liên quan được ghi trong bảng dù sơ đồ đã gộp bước để dễ đọc. Các tên thông điệp có () là hàm trong source; nhãn còn lại mô tả ý nghĩa tương tác.</p></details></div>
${sections}<footer>Phạm vi: UC-001 đến UC-013 trong tài liệu Word. Không bổ sung UC-014 từ tài liệu kỹ thuật khác. Đây là sơ đồ tương tác cơ bản; không thay thế đặc tả kiểm tra nghiệp vụ hoặc transaction máy chủ.</footer></main>
<script>const links=[...document.querySelectorAll('nav a')];const observer=new IntersectionObserver(entries=>{for(const e of entries){if(e.isIntersecting){links.forEach(a=>a.classList.toggle('active',a.hash==='#'+e.target.id));}}},{rootMargin:'-5% 0px -70% 0px'});document.querySelectorAll('.diagram-section').forEach(s=>observer.observe(s));</script>
</body></html>`;

await writeFile(join(base, 'index.html'), html, 'utf8');
await writeFile(join(base, 'diagram-data.json'), JSON.stringify(diagrams.map(({ svg, mermaid, ...data }) => data), null, 2) + '\n', 'utf8');
console.log(`Created ${diagrams.length} SVG diagrams, ${diagrams.length} Mermaid sources and index.html.`);
