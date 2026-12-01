import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const out = dirname(fileURLToPath(import.meta.url));
const old = JSON.parse(await readFile(join(out, 'source-mapping.json'), 'utf8').catch(() => readFile(join(out, '../sequence-diagrams/diagram-data.json'), 'utf8')));
await writeFile(join(out, 'source-mapping.json'), JSON.stringify(old, null, 2), 'utf8');
const p = (id, name, role) => ({ id, name, role });
const m = (from, to, label, reply = false) => ({ type: 'message', from, to, label, reply });
const alt = (...branches) => ({ type: 'alt', branches: branches.map(([guard, ...events]) => ({ guard, events })) });
const say = (text) => m('vm', 'view', text, true);
const readCatalog = [m('vm', 'catalog', 'Quan sát danh mục và projection'), m('catalog', 'room', 'Đọc cache và phiếu cục bộ'), m('room', 'catalog', 'Dữ liệu đã tải và phiếu chờ', true), m('catalog', 'vm', 'Flow danh mục, tồn dự kiến', true)];
const savePending = [m('receipts', 'room', 'Transaction: phiếu PENDING_SYNC + outbox'), m('room', 'receipts', 'Lưu nguyên khối thành công', true), m('receipts', 'vm', 'CompleteResult.Saved', true), say('Trạng thái: Chờ đồng bộ')];
const cases = [
  {
    code: 'UC-001', basic: 'Nhân viên kho hoặc Team Leader mở ứng dụng, nhập tài khoản, mật khẩu và chọn Đăng nhập. View kiểm tra trường bắt buộc rồi gửi sự kiện đến AuthViewModel. SessionManager gọi API xác thực. Khi hợp lệ, ứng dụng lưu token an toàn và thông tin tài khoản, kho; cập nhật trạng thái phiên. View quan sát trạng thái để đi tiếp đến chọn kho, thiết lập PIN hoặc tải dữ liệu và trang chủ.',
    alternatives: [
      ['Thiếu thông tin', 'View thông báo tại trường tương ứng và yêu cầu nhập lại.'],
      ['Sai thông tin hoặc bị khóa', 'Từ chối đăng nhập, hiển thị lỗi xác thực.'],
      ['Không có kết nối', 'Đăng nhập mới cần mạng. Phiên ngoại tuyến còn hiệu lực được mở khóa bằng PIN qua luồng riêng.'],
    ],
    events: [m('user', 'view', 'Nhập tài khoản, mật khẩu và chọn Đăng nhập'), m('view', 'view', 'Kiểm tra trường bắt buộc'),
      alt(['Thiếu thông tin', m('view', 'view', 'Hiển thị lỗi, yêu cầu bổ sung')],
        ['Thông tin đầy đủ', m('view', 'vm', 'login(username, password)'), m('vm', 'session', 'login(username, password)'), m('session', 'api', 'POST auth/login'),
          alt(['Sai thông tin hoặc tài khoản bị khóa', m('api', 'session', 'Lỗi xác thực', true), m('session', 'vm', 'LoginOutcome.Failed', true), say('Hiển thị lỗi đăng nhập')],
            ['Không kết nối máy chủ', m('session', 'vm', 'Offline / ServerUnreachable', true), say('Yêu cầu kết nối hoặc mở khóa phiên đã lưu')],
            ['Xác thực thành công', m('api', 'session', 'Token, tài khoản và quyền kho', true), m('session', 'local', 'Mã hóa token, lưu tài khoản và kho'), m('local', 'session', 'Đã lưu dữ liệu phiên', true), m('session', 'session', 'Thiết lập SessionState'), m('session', 'vm', 'LoginOutcome.Success', true), say('Cập nhật trạng thái phiên'), m('view', 'view', 'Điều hướng theo phiên và kho đã chọn')])])],
  },
  {
    code: 'UC-002', basic: 'Người dùng mở Xem lịch sử. HistoryViewModel quan sát các phiếu của tài khoản và kho từ ReceiptRepository. Repository đọc Room và trả luồng dữ liệu. Người dùng chọn bộ lọc theo thời gian, nghiệp vụ hoặc trạng thái; ViewModel lọc danh sách và cập nhật trạng thái giao diện. Khi chọn một phiếu, View mở màn hình chi tiết để xem hàng, vị trí, số lượng và kết quả xử lý.',
    alternatives: [
      ['Không có kết quả', 'Hiển thị danh sách rỗng và cho thay đổi bộ lọc.'],
      ['Ngoại tuyến', 'Chỉ xem phiếu trên thiết bị và lịch sử đã tải; hiển thị mốc cập nhật.'],
    ],
    events: [m('user', 'view', 'Chọn Xem lịch sử'), m('view', 'vm', 'Quan sát trạng thái lịch sử'), m('vm', 'receipts', 'receipts(accountId, warehouseId)'), m('receipts', 'room', 'Đọc phiếu đúng tài khoản và kho'), m('room', 'receipts', 'Danh sách phiếu và trạng thái', true), m('receipts', 'vm', 'Flow danh sách phiếu', true), say('Hiển thị lịch sử và mốc dữ liệu'), m('user', 'view', 'Chọn bộ lọc lịch sử'), m('view', 'vm', 'apply(filter)'), m('vm', 'vm', 'matches(receipt)'),
      alt(['Không có phiếu phù hợp', say('Hiển thị Không tìm thấy dữ liệu')], ['Có phiếu phù hợp', say('Cập nhật danh sách đã lọc'), m('user', 'view', 'Chọn phiếu cần xem'), m('view', 'view', 'Mở ReceiptDetailScreen')])],
  },
  {
    code: 'UC-003', basic: 'Người dùng mở Tra cứu hàng. LookupViewModel lấy danh mục, vị trí và projection từ CatalogRepository. Repository kết hợp cache đã xác nhận với các phiếu đang chờ trên thiết bị. Người dùng nhập mã, tên hàng hoặc chọn bộ lọc; ViewModel tìm trên dữ liệu đã nhận và cập nhật kết quả cho View. Hệ thống hiển thị sản phẩm, box, vị trí, số lượng và thời điểm cập nhật; phần dự kiến được phân biệt với tồn đã xác nhận.',
    alternatives: [
      ['Không tìm thấy', 'Thông báo mã hoặc điều kiện tìm kiếm không có kết quả; cho nhập lại.'],
      ['Ngoại tuyến', 'Dùng dữ liệu đã tải và ghi rõ mốc cập nhật. Projection không phải tồn chính thức.'],
    ],
    events: [m('user', 'view', 'Chọn Tra cứu hàng'), ...readCatalog, m('user', 'view', 'Nhập mã, tên hàng hoặc chọn bộ lọc'), m('view', 'vm', 'Cập nhật từ khóa tra cứu'), m('vm', 'vm', 'searchBoxes(), searchProducts()'),
      alt(['Không có kết quả', say('Hiển thị Không tìm thấy mã / dữ liệu')], ['Có kết quả', say('Kết quả, tồn dự kiến và mốc dữ liệu'), m('user', 'view', 'Chọn hàng hoặc vị trí'), m('view', 'view', 'Mở màn hình chi tiết tương ứng')])],
  },
  {
    code: 'UC-004', basic: 'Team Leader mở Báo cáo tồn, chọn kỳ và bộ lọc. ReportViewModel kiểm tra kỳ rồi gọi OnlineRepository. Repository yêu cầu API tổng hợp số liệu từ các biến động đã commit. Khi thành công, báo cáo được lưu vào cache Room và trả về cùng mốc dữ liệu. ViewModel cập nhật trạng thái, View hiển thị tồn đầu kỳ, nhập, xuất, hoàn và tồn cuối kỳ; người dùng có thể mở các phiếu nguồn.',
    alternatives: [
      ['Kỳ không hợp lệ', 'Yêu cầu chọn lại khoảng thời gian.'],
      ['Không có mạng', 'Chỉ mở bản báo cáo đã cache của đúng kỳ, kèm thời điểm tải.'],
      ['Chưa đủ dữ liệu', 'Hiển thị thiếu dữ liệu; không coi thiếu tồn đầu kỳ là 0.'],
    ],
    events: [m('leader', 'view', 'Chọn kỳ báo cáo và bộ lọc'), m('view', 'vm', 'load()'), m('vm', 'vm', 'Kiểm tra ngày bắt đầu và kết thúc'),
      alt(['Kỳ không hợp lệ', say('Yêu cầu chọn lại kỳ')], ['Kỳ hợp lệ', m('vm', 'online', 'report(warehouseId, from, to, productId)'), m('online', 'api', 'GET reports/shelf-stock'),
        alt(['Tải máy chủ thành công', m('api', 'online', 'Báo cáo và mức đầy đủ dữ liệu', true), m('online', 'room', 'Lưu báo cáo vào kv_cache'), m('online', 'vm', 'Cached(report, thời điểm tải)', true), say('Hiển thị báo cáo / cảnh báo thiếu dữ liệu')],
          ['Không có kết nối', m('online', 'room', 'Đọc báo cáo cache đúng kỳ và bộ lọc'), m('room', 'online', 'Bản đã lưu hoặc chưa có cache', true), m('online', 'vm', 'Cached với mốc cũ / không có dữ liệu', true), say('Hiển thị bản đã lưu hoặc yêu cầu tải dữ liệu')])])],
  },
  {
    code: 'UC-005', basic: 'Team Leader chọn kho, kỳ và phạm vi đối soát. ReconViewModel yêu cầu OnlineRepository tạo lượt đối soát trên máy chủ. API đối chiếu phiếu, lịch sử cập nhật và tồn theo một mốc dữ liệu, trả các dòng khớp hoặc chênh lệch. Team Leader xem chứng từ, nhập nguyên nhân và hướng xử lý, rồi chọn lưu. Hệ thống kiểm tra lại phiên bản và mốc dữ liệu trước khi lưu kết quả. Ghi chú đối soát không tự thay đổi tồn kho.',
    alternatives: [
      ['Không có mạng', 'Chưa thể đối soát hiện tại; chỉ xem kết quả đã lưu.'],
      ['Thiếu dữ liệu', 'Đánh dấu Chưa đủ dữ liệu và tách riêng phiếu chưa đồng bộ.'],
      ['Có dữ liệu mới', 'Từ chối lưu theo mốc cũ; yêu cầu tải lại để kiểm tra.'],
    ],
    events: [m('leader', 'view', 'Chọn phạm vi và thực hiện đối soát'), m('view', 'vm', 'create()'), m('vm', 'online', 'createRecon(warehouseId, request)'), m('online', 'api', 'POST reconciliations'),
      alt(['Không có kết nối', m('online', 'vm', 'Lỗi kết nối', true), say('Chỉ cho xem kết quả đã lưu')],
        ['Có kết nối', m('api', 'api', 'Đối chiếu phiếu, sổ và tồn theo snapshot'), m('api', 'online', 'Run, version và các dòng kết quả', true), m('online', 'vm', 'Kết quả lượt đối soát', true), say('Hiển thị khớp, chênh lệch, thiếu dữ liệu'), m('leader', 'view', 'Nhập ghi chú và chọn Lưu'), m('view', 'vm', 'saveItem()'), m('vm', 'online', 'saveRecon(id, version, notes)'), m('online', 'api', 'POST reconciliations/{id}/save'),
          alt(['Dữ liệu nguồn hoặc phiên bản đã thay đổi', m('api', 'online', 'SNAPSHOT_CHANGED / xung đột', true), m('online', 'vm', 'Lưu không thành công', true), say('Yêu cầu tải và kiểm tra lại')], ['Mốc dữ liệu còn hợp lệ', m('api', 'api', 'Lưu kết quả và ghi chú, không sửa tồn'), m('api', 'online', 'Kết quả đã lưu', true), m('online', 'vm', 'Bản đối soát đã cập nhật', true), say('Thông báo lưu thành công')])])],
  },
  {
    code: 'UC-006', basic: 'Team Leader mở Quản lý kệ và chọn thêm hoặc sửa kệ, tầng, vị trí. View gửi dữ liệu cho ShelfViewModel kiểm tra các trường và sức chứa. OnlineRepository gửi yêu cầu lưu đến API. Máy chủ kiểm tra quyền, tính duy nhất, quan hệ dữ liệu và phiên bản đang sửa; lưu thay đổi cùng nhật ký. Repository kéo thay đổi về Room qua CatalogRepository. View quan sát dữ liệu mới và hiển thị danh sách cập nhật; nhãn QR dùng mã vị trí ổn định.',
    alternatives: [
      ['Thông tin hoặc sức chứa sai', 'Yêu cầu sửa; sức chứa tính bằng chỗ box và không thấp hơn lượng đang dùng.'],
      ['Trùng mã hoặc xung đột', 'Không lưu; tải bản mới để đối chiếu.'],
      ['Ngoại tuyến / không đủ quyền', 'Giữ biểu mẫu, không ghi thay đổi danh mục chính thức.'],
    ],
    events: [m('leader', 'view', 'Nhập thông tin kệ / tầng và chọn Lưu'), m('view', 'vm', 'saveShelf() / saveTier()'), m('vm', 'vm', 'Kiểm tra trường, mã và sức chứa'),
      alt(['Thông tin không hợp lệ', say('Hiển thị lỗi trường, yêu cầu chỉnh sửa')], ['Thông tin hợp lệ', m('vm', 'online', 'Tạo / cập nhật kệ hoặc vị trí'), m('online', 'api', 'Gửi yêu cầu lưu danh mục'),
        alt(['Trùng mã, xung đột hoặc không đủ quyền', m('api', 'online', 'Lỗi nghiệp vụ / phiên bản', true), m('online', 'vm', 'Kết quả lỗi', true), say('Giữ biểu mẫu và hiển thị lỗi')],
          ['Không có kết nối', m('online', 'vm', 'Lỗi kết nối', true), say('Chưa lưu, yêu cầu kết nối lại')],
          ['Máy chủ chấp nhận', m('api', 'api', 'Lưu danh mục và nhật ký'), m('api', 'online', 'Dữ liệu và phiên bản mới', true), m('online', 'catalog', 'pull(warehouseId)'), m('catalog', 'api', 'GET changes theo cursor'), m('api', 'catalog', 'Danh mục đã thay đổi', true), m('catalog', 'room', 'Cập nhật danh mục và cursor'), m('online', 'vm', 'Lưu thành công', true), say('Hoàn tất và làm mới danh sách')])])],
  },
  {
    code: 'UC-007', basic: 'Nhân viên kho mở chức năng quét QR tại biểu mẫu nghiệp vụ. ScanViewModel nhận danh mục và projection từ CatalogRepository. View mở camera và dùng CameraX, ML Kit để đọc chuỗi mã. ViewModel gọi QrParser rồi kiểm tra loại mã, kho, dữ liệu tham chiếu và mã đã nhận. Khi hợp lệ, View hiển thị thông tin để nhân viên xác nhận và trả ScanHit về đúng trường trên biểu mẫu.',
    alternatives: [
      ['Camera chưa được cấp quyền hoặc bị lỗi', 'Hướng dẫn cấp quyền hoặc chuyển sang nhập tay.'],
      ['Mã sai, sai kho hoặc trùng', 'Không nhận dữ liệu; báo nguyên nhân và cho quét lại.'],
    ],
    events: [m('user', 'view', 'Mở Quét mã QR'), ...readCatalog,
      alt(['Không có quyền camera / camera lỗi', m('view', 'view', 'Hướng dẫn cấp quyền hoặc mở nhập tay')],
        ['Camera sẵn sàng', m('view', 'view', 'CameraX + ML Kit đọc chuỗi QR'), m('view', 'vm', 'onCode(raw)'), m('vm', 'qr', 'parse(raw)'), m('qr', 'vm', 'Loại mã và thông tin đã đọc', true), m('vm', 'vm', 'evaluate(): loại mã, kho, chống trùng'),
          alt(['Mã không hợp lệ hoặc đã nhận', say('Từ chối mã và cho quét lại')], ['Mã hợp lệ', say('Hiển thị ScanHit được chấp nhận'), m('user', 'view', 'Xác nhận thông tin'), m('view', 'view', 'Trả kết quả qua SavedStateHandle')])])],
  },
  {
    code: 'UC-008', basic: 'Nhân viên chọn Nhập dữ liệu thủ công khi không quét được QR. Ở luồng nhập mã box, ManualCodeScreen chuẩn hóa chuỗi mã và dùng lại ScanViewModel cùng QrParser để kiểm tra. Sản phẩm và vị trí được chọn từ danh mục đã tải. Khi hợp lệ, View trả dữ liệu về biểu mẫu nghiệp vụ; nhân viên tiếp tục nhập số lượng, ngày, lý do và các thông tin còn thiếu. ViewModel của nghiệp vụ kiểm tra lại khi hoàn tất phiếu.',
    alternatives: [
      ['Mã sai hoặc thiếu', 'Hiển thị lỗi và yêu cầu nhập lại.'],
      ['Thiếu dữ liệu biểu mẫu', 'ViewModel nghiệp vụ không cho hoàn tất phiếu cho đến khi bổ sung đủ.'],
    ],
    events: [m('user', 'view', 'Chọn Nhập dữ liệu thủ công'), ...readCatalog, m('user', 'view', 'Nhập mã box và chọn Sử dụng'), m('view', 'view', 'BoxCode.normalizeRaw(value)'), m('view', 'vm', 'onCode(raw)'), m('vm', 'qr', 'parse(raw)'), m('qr', 'vm', 'Thông tin mã đã phân tích', true), m('vm', 'vm', 'evaluate() với danh mục đã nhận'),
      alt(['Mã sai hoặc không đủ điều kiện', say('Hiển thị lỗi, giữ nội dung nhập')], ['Mã hợp lệ', say('ScanHit được chấp nhận'), m('view', 'view', 'Điền kết quả về biểu mẫu nghiệp vụ')])],
  },
  {
    code: 'UC-009', basic: 'Nhân viên nhập hoặc quét sản phẩm, mã box đầu, lô, quy cách, số box và vị trí nhận. InboundViewModel kiểm tra dữ liệu và sức chứa dự kiến. Khi chọn Sinh phiếu, ReceiptRepository tạo chi tiết theo từng box và lưu nháp trong Room. Nhân viên đối chiếu chi tiết, bổ sung nếu cần, rồi chọn Lưu. Repository kiểm tra lần cuối và lưu phiếu Chờ đồng bộ cùng outbox trong một giao dịch cục bộ. Việc cập nhật tồn chính thức thực hiện ở UC-013.',
    alternatives: [
      ['Sai dữ liệu, trùng mã hoặc thiếu sức chứa', 'Chặn sinh / hoàn tất và yêu cầu chỉnh sửa.'],
      ['Có hàng hỏng', 'Kịch bản yêu cầu ghi nhận tình trạng tại chi tiết để kiểm tra nghiệp vụ.'],
      ['Ngoại tuyến', 'Giữ phiếu Chờ đồng bộ; chưa tăng tồn chính thức.'],
    ],
    events: [m('user', 'view', 'Nhập / quét thông tin hàng và vị trí'), ...readCatalog, m('user', 'view', 'Chọn Sinh phiếu'), m('view', 'vm', 'generate()'), m('vm', 'vm', 'Kiểm tra mã box, số lượng và chỗ trống'),
      alt(['Sai dữ liệu, trùng mã hoặc không đủ chỗ', say('Hiển thị lỗi, chưa sinh chi tiết')],
        ['Đủ điều kiện sinh chi tiết', m('vm', 'receipts', 'generateGroup()'), m('receipts', 'room', 'Lưu chi tiết nháp cho từng box'), m('receipts', 'vm', 'Dữ liệu chi tiết qua Flow', true), say('Hiển thị chi tiết để đối chiếu'), m('user', 'view', 'Đối chiếu và chọn Lưu'), m('view', 'vm', 'complete()'), m('vm', 'receipts', 'complete(localId, projection, locations)'),
          alt(['Kiểm tra cuối phát hiện lỗi', m('receipts', 'vm', 'CompleteResult.Invalid', true), say('Yêu cầu sửa phiếu')], ['Phiếu hợp lệ', ...savePending])])],
  },
  {
    code: 'UC-010', basic: 'Nhân viên chọn Xuất kho, chọn các box trên kệ và bộ phận nội bộ nhận hàng. MoveViewModel lấy projection và danh mục qua CatalogRepository, chỉ cho chọn box phù hợp. Lựa chọn được lưu vào nháp qua ReceiptRepository cùng vị trí và phiên bản nguồn. Nhân viên kiểm tra, nhập lý do và xác nhận. Repository kiểm tra phiếu rồi lưu loại ISSUE với trạng thái Chờ đồng bộ và outbox. Máy chủ kiểm tra lại và giảm tồn trên kệ khi đồng bộ thành công.',
    alternatives: [
      ['Box không đủ hoặc nguồn không hợp lệ', 'Không cho hoàn tất, yêu cầu kiểm tra lại box và vị trí.'],
      ['Ngoại tuyến', 'Dùng dữ liệu gần nhất; phiếu lưu Chờ đồng bộ.'],
      ['Nguồn thay đổi khi đồng bộ', 'Máy chủ từ chối toàn phiếu; chuyển Cần xử lý tại UC-013.'],
    ],
    events: [m('user', 'view', 'Chọn Xuất kho và các box'), ...readCatalog, m('view', 'vm', 'persistSelection()'), m('vm', 'vm', 'Lọc box trên kệ, loại box bị giữ'), m('vm', 'receipts', 'setBoxes()'), m('receipts', 'room', 'Lưu box và phiên bản nguồn vào nháp'), m('user', 'view', 'Chọn bộ phận nhận, lý do và xác nhận'), m('view', 'vm', 'complete()'), m('vm', 'receipts', 'complete(localId, projection, locations)'), m('receipts', 'receipts', 'validate(): nguồn, box và bộ phận'),
      alt(['Phiếu không hợp lệ / không đủ box', m('receipts', 'vm', 'CompleteResult.Invalid', true), say('Thông báo lỗi và yêu cầu kiểm tra lại')], ['Phiếu hợp lệ', ...savePending])],
  },
  {
    code: 'UC-011', basic: 'Nhân viên chọn vị trí nguồn và các box cần chuyển trong cùng kho. MoveViewModel lấy dữ liệu vị trí và sức chứa dự kiến. Nhân viên chọn vị trí đích đang hoạt động, khác nguồn và đủ chỗ. ReceiptRepository lưu lựa chọn vào phiếu nháp. Khi xác nhận, hệ thống kiểm tra và lưu phiếu TRANSFER ở trạng thái Chờ đồng bộ. Tại UC-013, máy chủ giảm vị trí nguồn và tăng vị trí đích trong cùng giao dịch; tổng tồn kho không đổi.',
    alternatives: [
      ['Nguồn bằng đích hoặc không đủ chỗ', 'Không cho hoàn tất; yêu cầu chọn vị trí khác.'],
      ['Ngoại tuyến', 'Dùng dữ liệu đã tải để lập phiếu; chờ đồng bộ.'],
      ['Dữ liệu nguồn hoặc sức chứa thay đổi', 'Máy chủ từ chối toàn phiếu khi đồng bộ, không cập nhật một phía.'],
    ],
    events: [m('user', 'view', 'Chọn vị trí nguồn và các box'), ...readCatalog, m('view', 'vm', 'persistSelection()'), m('vm', 'receipts', 'setBoxes()'), m('receipts', 'room', 'Lưu box và vị trí nguồn'), m('user', 'view', 'Chọn vị trí đích'), m('view', 'vm', 'setDestination(location)'), m('vm', 'receipts', 'setDestination(localId, location)'), m('receipts', 'room', 'Lưu đích trong nháp'), m('user', 'view', 'Xác nhận điều chuyển'), m('view', 'vm', 'complete()'), m('vm', 'receipts', 'complete(localId, projection, locations)'), m('receipts', 'receipts', 'Kiểm tra nguồn khác đích và đủ chỗ'),
      alt(['Nguồn / đích hoặc sức chứa không hợp lệ', m('receipts', 'vm', 'CompleteResult.Invalid', true), say('Thông báo lỗi, yêu cầu chọn lại')], ['Phiếu hợp lệ', ...savePending])],
  },
  {
    code: 'UC-012', basic: 'Nhân viên nhập hoặc quét mã box hoàn. ReturnViewModel gọi OnlineRepository lấy các dòng xuất còn được hoàn. Nhân viên chọn dòng xuất gốc, nhập số PCS, lý do, tình trạng và container hoặc vị trí nhận. ViewModel kiểm tra thông tin, số còn được hoàn và xác nhận điều kiện hàng. ReceiptRepository lưu dòng hoàn và phiếu RETURN cùng outbox trong Room. Phiếu ở Chờ đồng bộ; chỉ khi máy chủ kiểm tra và commit thành công mới tăng tồn khả dụng trên kệ.',
    alternatives: [
      ['Không có dòng xuất tham chiếu', 'Yêu cầu bổ sung hoặc tải dữ liệu; chưa cho nhận là phiếu hoàn hợp lệ.'],
      ['Hoàn trùng, vượt PCS hoặc thiếu xác nhận', 'Chặn hoàn tất và thông báo để sửa.'],
      ['Ngoại tuyến', 'Dùng dòng xuất đã cache; phiếu hợp lệ vẫn chờ đồng bộ.'],
    ],
    events: [m('user', 'view', 'Nhập / quét mã box hoàn'), m('view', 'vm', 'search()'), m('vm', 'online', 'returnable(warehouseId, boxCode)'), m('online', 'api', 'GET returnable-issue-lines'),
      alt(['Tải trực tuyến thành công', m('api', 'online', 'Danh sách dòng xuất còn được hoàn', true), m('online', 'vm', 'Kết quả tra dòng xuất', true)],
        ['Không có kết nối', m('online', 'vm', 'Lỗi kết nối', true), m('vm', 'catalog', 'Dùng issueLines đã quan sát từ cache'), m('catalog', 'vm', 'Flow dòng xuất đã xác nhận', true)]),
      alt(['Không có dòng xuất phù hợp', m('vm', 'vm', 'Không đủ dữ liệu tham chiếu'), say('Yêu cầu bổ sung hoặc tải lại dữ liệu')],
        ['Có dòng xuất từ máy chủ hoặc cache', say('Hiển thị dòng xuất để chọn'), m('user', 'view', 'Chọn dòng xuất, PCS, vị trí, tình trạng'), m('view', 'vm', 'Yêu cầu kiểm tra và hoàn tất'), m('vm', 'vm', 'Kiểm tra PCS, container và điều kiện'),
          alt(['Hoàn vượt, trùng hoặc thiếu xác nhận', say('Hiển thị lỗi, chưa hoàn tất phiếu')], ['Dữ liệu hợp lệ', m('vm', 'receipts', 'saveReturnLine() và complete()'), ...savePending])])],
    extra: 'Ở nhánh có mạng, API trả các dòng xuất qua OnlineRepository. Khi lỗi kết nối, ReturnViewModel dùng issueLines đã xác nhận từ CatalogRepository; Flow này được quan sát từ khi khởi tạo ViewModel. Thông điệp ở nhánh cache biểu diễn việc dùng dữ liệu đã nhận, không phải một lệnh gọi API mới.',
  },
  {
    code: 'UC-013', basic: 'Nhân viên chọn các phiếu và Đồng bộ. SyncViewModel kiểm tra chuỗi phụ thuộc, yêu cầu SyncRepository lập lượt; WorkManager chạy SyncWorker khi có mạng. Worker gọi processBatch để gửi nội dung bất biến với operationId duy nhất. Máy chủ kiểm tra quyền, mã đã xử lý và dữ liệu nghiệp vụ, rồi commit toàn phiếu hoặc từ chối toàn phiếu. Repository lưu kết quả vào Room, cập nhật cache xác nhận và kéo dữ liệu mới. View quan sát trạng thái để hiển thị kết quả từng phiếu.',
    alternatives: [
      ['Chưa có mạng / phiên hết hạn', 'Giữ hàng đợi; chờ kết nối hoặc đăng nhập lại.'],
      ['REJECTED', 'Chuyển Cần xử lý; không cập nhật một phần tồn.'],
      ['Mất phản hồi', 'Đánh dấu UNKNOWN_RESULT, xác minh; gửi lại cùng operationId và nội dung nếu máy chủ chưa có kết quả.'],
    ],
    events: [m('user', 'view', 'Chọn phiếu và nhấn Đồng bộ'), m('view', 'vm', 'start(whenOnline)'), m('vm', 'sync', 'missingParents() và startSync()'), m('sync', 'room', 'Lưu lượt và đánh dấu phiếu đã chọn'), m('sync', 'worker', 'Xếp lịch bằng WorkManager'), m('worker', 'sync', 'processBatch(accountId, warehouseId, batchId)'), m('sync', 'sync', 'Kiểm tra phiên và thứ tự phụ thuộc'),
      alt(['Phiên không hợp lệ / chưa đủ điều kiện gửi', m('sync', 'room', 'Giữ phiếu trong hàng đợi'), m('sync', 'vm', 'Đang chờ / cần đăng nhập lại', true), say('Hiển thị hướng xử lý')],
        ['Đủ điều kiện gửi', m('sync', 'room', 'Đọc payload bất biến và ghi SENDING'), m('sync', 'api', 'POST receipt-operations(operationId, payload)'),
          alt(['COMMITTED', m('api', 'api', 'Áp dụng toàn phiếu, lưu kết quả theo mã'), m('api', 'sync', 'COMMITTED và dữ liệu xác nhận', true), m('sync', 'room', 'Transaction: SYNCED + cache xác nhận'), m('sync', 'sync', 'CatalogRepository.pull(): tải thay đổi')],
            ['REJECTED', m('api', 'sync', 'REJECTED và lỗi nghiệp vụ', true), m('sync', 'room', 'Lưu NEEDS_ACTION, không đổi tồn')],
            ['Mất phản hồi sau khi gửi', m('sync', 'sync', 'Không giả định giao dịch đã thất bại'), m('sync', 'room', 'Lưu UNKNOWN_RESULT'), m('sync', 'api', 'GET receipt-operations/{operationId}'), m('api', 'sync', 'Kết quả đã lưu hoặc chưa có kết quả', true), m('sync', 'room', 'Áp dụng kết quả / giữ chờ và gửi lại cùng mã')])]),
      m('sync', 'vm', 'Flow hàng đợi và trạng thái lượt', true), say('Hiển thị thành công, chờ và cần xử lý')],
    extra: 'WorkManager chỉ kích hoạt Worker khi có mạng. Luồng kéo changes được gộp tại CatalogRepository.pull(); thực tế Repository gọi SanovaApi và lưu Room. Nếu phiếu đã COMMITTED nhưng kéo cache lỗi, vẫn giữ Đã đồng bộ và đánh dấu riêng lỗi làm mới.',
  },
];

for (const d of cases) {
  const original = old.find(item => item.code === d.code);
  if (!original) throw new Error(`Thiếu nguồn ${d.code}`);
  d.title = original.title;
  d.id = original.id;
  d.participants = structuredClone(original.participants);
  d.sources = original.sources;
  if (d.code === 'UC-007') d.participants = [d.participants[0], d.participants[1], d.participants[2], d.participants[3], d.participants[4], d.participants[5]];
  if (d.code === 'UC-008') d.participants = [d.participants[0], d.participants[1], d.participants[2], p('catalog', 'CatalogRepository', 'Model'), p('room', 'Room', 'Dữ liệu cục bộ'), d.participants[3]];
  if (d.code === 'UC-012') d.participants.splice(4, 0, p('catalog', 'CatalogRepository', 'Model'));
  const view = d.participants.find(item => item.id === 'view');
  if (d.code === 'UC-005') view.name = 'Các Recon Screen';
  if (d.code === 'UC-009') view.name = 'InboundForm / Review';
  if (d.code === 'UC-010') view.name = 'Các Screen xuất kho';
  if (d.code === 'UC-011') view.name = 'Các Screen điều chuyển';
  if (d.code === 'UC-012') view.name = 'ReturnForm / Review';
}

// Bộ primitive dùng chung để xuất SVG và các đối tượng chỉnh sửa được trong draw.io.
const xml = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const BLUE = '#79CEEB', INK = '#111111';
function wrap(value, width, size = 16, serif = false) {
  const max = Math.max(12, Math.floor(width / (size * (serif ? .46 : .51))));
  const result = []; let line = '';
  for (const word of String(value).split(/\s+/)) {
    if (line && line.length + word.length + 1 > max) { result.push(line); line = word; }
    else line += (line ? ' ' : '') + word;
  }
  if (line) result.push(line);
  return result;
}
function text(scene, value, x, y, width, size = 16, options = {}) {
  const lines = options.noWrap ? [String(value)] : wrap(value, width, size, options.serif);
  const leading = options.leading || Math.ceil(size * 1.25);
  for (let i = 0; i < lines.length; i++) scene.push({ type: 'text', value: lines[i], x, y: y + i * leading, width, size, ...options });
  return y + lines.length * leading;
}
const allMessages = events => events.flatMap(e => e.type === 'message' ? [e] : e.branches.flatMap(b => allMessages(b.events)));
function layout(d) {
  const scene = [], noteX = 42, noteY = 76, noteW = 544;
  const firstX = 720, gap = 260, right = firstX + (d.participants.length - 1) * gap + 240;
  const positions = Object.fromEntries(d.participants.map((part, index) => [part.id, firstX + index * gap]));
  const messages = [], frames = [];
  const used = new Set(d.participants.map(item => item.id));
  for (const event of allMessages(d.events)) if (!used.has(event.from) || !used.has(event.to)) throw new Error(`Lifeline sai ${d.code}: ${JSON.stringify(event)}`);

  // Dàn khối ghi chú theo cùng phong cách ảnh mẫu, cho phép tự tăng chiều cao.
  const noteText = [];
  let noteCursor = noteY + 31;
  noteCursor = text(noteText, `Use Case: ${d.title}`, noteX + 17, noteCursor, noteW - 54, 25, { serif: true, bold: true, leading: 31 });
  noteCursor += 24;
  noteCursor = text(noteText, 'BASIC COURSE', noteX + 17, noteCursor, noteW - 40, 24, { serif: true, bold: true });
  noteCursor += 18;
  noteCursor = text(noteText, d.basic, noteX + 17, noteCursor, noteW - 42, 21, { serif: true, leading: 26 });
  noteCursor += 27;
  noteCursor = text(noteText, 'ALTERNATE COURSES', noteX + 17, noteCursor, noteW - 40, 24, { serif: true, bold: true });
  noteCursor += 20;
  for (const [heading, body] of d.alternatives) {
    noteCursor = text(noteText, `${heading}:`, noteX + 17, noteCursor, noteW - 42, 21, { serif: true, bold: true, leading: 26 });
    noteCursor = text(noteText, body, noteX + 17, noteCursor + 2, noteW - 42, 21, { serif: true, leading: 26 });
    noteCursor += 22;
  }
  const noteH = noteCursor - noteY + 5;

  // Bố trí combined fragment alt/else thực sự; không trải phẳng các nhánh lỗi.
  let cursor = 178;
  function eventsLayout(events, depth = 0) {
    for (const event of events) {
      if (event.type === 'message') {
        const x1 = positions[event.from], x2 = positions[event.to], self = x1 === x2;
        const width = self ? 193 : Math.min(650, Math.abs(x2 - x1) - 28);
        const lines = wrap(event.label, width, 13);
        const row = { ...event, x1, x2, self, lines, top: cursor, y: cursor + lines.length * 16 + 6 };
        messages.push(row);
        cursor = row.y + (self ? 32 : 23);
      } else {
        const startY = cursor - 5, parts = [];
        const involved = new Set(allMessages(event.branches.flatMap(b => b.events)).flatMap(a => [a.from, a.to]));
        const xx = [...involved].map(id => positions[id]);
        const left = Math.min(...xx) - 82 + depth * 4;
        const far = Math.max(...xx) + 215 - depth * 4;
        for (const [index, branch] of event.branches.entries()) {
          if (index > 0) cursor += 12;
          const branchY = cursor;
          const guardLines = wrap(`[${branch.guard}]`, far - left - (index === 0 ? 69 : 25), 14);
          parts.push({ index, y: branchY, guardLines });
          cursor += guardLines.length * 18 + 18;
          eventsLayout(branch.events, depth + 1);
          cursor += 7;
        }
        frames.push({ x: left, y: startY, width: far - left, height: cursor - startY, parts, depth });
        cursor += 22;
      }
    }
  }
  eventsLayout(d.events);
  let height = Math.max(noteY + noteH, cursor + 35) + 98;
  const lifeEnd = height - 85;
  scene.push({ type: 'note', x: noteX, y: noteY, width: noteW, height: noteH, fill: BLUE, stroke: '#293b43' });
  scene.push(...noteText);

  // Icon actor, boundary, control và entity theo quy ước UML trong mẫu.
  for (const part of d.participants) {
    const x = positions[part.id], y = 47;
    if (part.role === 'Tác nhân') {
      scene.push({ type: 'ellipse', x: x - 6, y: y - 28, width: 12, height: 12, fill: BLUE, stroke: INK });
      scene.push({ type: 'line', x1: x, y1: y - 16, x2: x, y2: y + 7 });
      scene.push({ type: 'line', x1: x - 12, y1: y - 6, x2: x + 12, y2: y - 6 });
      scene.push({ type: 'line', x1: x, y1: y + 7, x2: x - 11, y2: y + 20 });
      scene.push({ type: 'line', x1: x, y1: y + 7, x2: x + 11, y2: y + 20 });
    } else {
      scene.push({ type: 'ellipse', x: x - 19, y: y - 19, width: 38, height: 38, fill: BLUE, stroke: '#273842' });
      if (part.role === 'View') {
        scene.push({ type: 'line', x1: x - 68, y1: y - 20, x2: x - 68, y2: y + 20 });
        scene.push({ type: 'line', x1: x - 68, y1: y, x2: x - 19, y2: y });
      } else if (part.role === 'Dữ liệu cục bộ' || part.role === 'Máy chủ') {
        scene.push({ type: 'line', x1: x - 39, y1: y + 24, x2: x + 39, y2: y + 24 });
      } else {
        scene.push({ type: 'line', x1: x - 8, y1: y - 18, x2: x + 6, y2: y - 18 });
        scene.push({ type: 'line', x1: x - 8, y1: y - 18, x2: x - 1, y2: y - 24 });
        scene.push({ type: 'line', x1: x - 8, y1: y - 18, x2: x, y2: y - 13 });
      }
    }
    const stereotype = part.role === 'Tác nhân' ? '' : part.role === 'View' ? '«View»' : part.role === 'ViewModel' ? '«ViewModel»' : part.id === 'worker' ? '«Worker»' : ['room', 'local'].includes(part.id) ? '«Local data»' : part.id === 'api' ? '«API»' : part.role === 'Domain' ? '«Domain»' : part.id === 'session' ? '«Session»' : '«Repository»';
    let labelY = 96;
    if (stereotype) { text(scene, stereotype, x - 100, 88, 200, 13, { align: 'center' }); labelY = 107; }
    const lastY = text(scene, part.name, x - 103, labelY, 206, 15, { align: 'center', leading: 18 });
    scene.push({ type: 'line', x1: x, y1: Math.max(142, lastY + 8), x2: x, y2: lifeEnd, dash: true, color: '#333333' });
  }

  // Activation bars. Lớp ViewModel kéo dài trong tương tác; mỗi nguồn dữ liệu có khoảng xử lý riêng.
  for (const part of d.participants) {
    const x = positions[part.id], involved = messages.filter(item => item.from === part.id || item.to === part.id);
    if (!involved.length) continue;
    if (part.role === 'Tác nhân') {
      scene.push({ type: 'rect', x: x - 4, y: 156, width: 8, height: lifeEnd - 156, fill: BLUE, stroke: '#33424a' });
    } else if (part.role === 'ViewModel') {
      const start = Math.min(...involved.map(item => item.y)) - 10, end = Math.max(...involved.map(item => item.y)) + 13;
      scene.push({ type: 'rect', x: x - 4, y: start, width: 8, height: end - start, fill: BLUE, stroke: '#33424a' });
    } else {
      for (let i = 0; i < messages.length; i++) {
        const item = messages[i];
        if (item.to !== part.id || item.reply || item.self) continue;
        const nextCall = messages.slice(i + 1).findIndex(next => next.to === part.id && next.from === item.from && !next.reply && !next.self);
        const beforeNextCall = nextCall < 0 ? messages.slice(i + 1) : messages.slice(i + 1, i + 1 + nextCall);
        const matching = beforeNextCall.filter(next => next.from === part.id && next.to === item.from && next.reply).at(-1);
        const end = matching ? matching.y + 7 : item.y + 30;
        scene.push({ type: 'rect', x: x - 4, y: item.y - 9, width: 8, height: Math.max(25, end - item.y + 9), fill: BLUE, stroke: '#33424a' });
      }
    }
  }

  // Frames trước mũi tên để đường viền không che nội dung thông điệp.
  for (const frame of frames.sort((a, b) => a.depth - b.depth)) {
    scene.push({ type: 'rect', x: frame.x, y: frame.y, width: frame.width, height: frame.height, fill: 'none', stroke: INK });
    scene.push({ type: 'tab', x: frame.x, y: frame.y, width: 44, height: 25 });
    text(scene, 'alt', frame.x + 8, frame.y + 18, 32, 14, { bold: true });
    for (const part of frame.parts) {
      if (part.index > 0) scene.push({ type: 'line', x1: frame.x, y1: part.y - 12, x2: frame.x + frame.width, y2: part.y - 12, dash: true });
      const textX = frame.x + (part.index === 0 ? 54 : 13);
      part.guardLines.forEach((line, index) => text(scene, line, textX, part.y + 16 + index * 18, frame.width - 75, 14, { bold: true }));
    }
  }
  for (const item of messages) {
    const mid = (item.x1 + item.x2) / 2;
    for (let index = 0; index < item.lines.length; index++) {
      const x = item.self ? item.x1 + 14 : mid - 330;
      text(scene, item.lines[index], x, item.top + 14 + index * 16, item.self ? 196 : 660, 13, { align: item.self ? 'left' : 'center', noWrap: true, backplate: true });
    }
    if (item.self) {
      scene.push({ type: 'line', x1: item.x1 + 4, y1: item.y, x2: item.x1 + 60, y2: item.y, dash: item.reply });
      scene.push({ type: 'line', x1: item.x1 + 60, y1: item.y, x2: item.x1 + 60, y2: item.y + 22, dash: item.reply });
      scene.push({ type: 'line', x1: item.x1 + 60, y1: item.y + 22, x2: item.x1 + 4, y2: item.y + 22, dash: item.reply, arrow: item.reply ? 'open' : 'block' });
    } else scene.push({ type: 'line', x1: item.x1 + (item.x2 > item.x1 ? 4 : -4), y1: item.y, x2: item.x2 + (item.x2 > item.x1 ? -4 : 4), y2: item.y, dash: item.reply, arrow: item.reply ? 'open' : 'block' });
  }
  const footer = `${d.code} · SANOVA Android MVVM · Luồng dữ liệu về View đi qua trạng thái của ViewModel · Chỉ server commit mới đổi tồn chính thức`;
  text(scene, footer, 42, height - 35, right - 90, 14, { color: '#405360' });
  return { width: right, height, scene, messages: messages.length, frames: frames.length };
}

function svgScene(d, result) {
  const { width, height, scene } = result;
  const lines = [`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" role="img" aria-label="${xml(d.code + ' ' + d.title)}">`, `<title>${xml(d.code + ' — ' + d.title)}</title>`, '<defs><marker id="block" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="9" markerHeight="9" orient="auto"><path d="M 0 0 L 10 5 L 0 10 z" fill="#111"/></marker><marker id="open" viewBox="0 0 12 10" refX="11" refY="5" markerWidth="10" markerHeight="9" orient="auto"><path d="M 1 0 L 11 5 L 1 10" fill="none" stroke="#111" stroke-width="1"/></marker></defs>', `<rect width="${width}" height="${height}" fill="white"/>`];
  for (const item of scene) {
    const { x, y, width: w, height: h } = item;
    if (item.type === 'text') {
      const anchor = item.align === 'center' ? 'middle' : 'start';
      const tx = item.align === 'center' ? x + w / 2 : x;
      lines.push(`<text x="${tx}" y="${y}" text-anchor="${anchor}" font-family="${item.serif ? 'Times New Roman, Times, serif' : 'Arial, Segoe UI, sans-serif'}" font-size="${item.size}" font-weight="${item.bold ? 700 : 400}" fill="${item.color || INK}">${xml(item.value)}</text>`);
    } else if (item.type === 'rect') lines.push(`<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${item.fill || 'none'}" stroke="${item.stroke || INK}" stroke-width="1"/>`);
    else if (item.type === 'ellipse') lines.push(`<ellipse cx="${x + w / 2}" cy="${y + h / 2}" rx="${w / 2}" ry="${h / 2}" fill="${item.fill}" stroke="${item.stroke}" stroke-width="1.2"/>`);
    else if (item.type === 'note') lines.push(`<path d="M ${x} ${y} H ${x + w - 17} L ${x + w} ${y + 17} V ${y + h} H ${x} Z" fill="${item.fill}" stroke="${item.stroke}"/><path d="M ${x + w - 17} ${y} V ${y + 17} H ${x + w}" fill="white" stroke="${item.stroke}"/>`);
    else if (item.type === 'tab') lines.push(`<path d="M ${x} ${y} H ${x + w} V ${y + h - 7} L ${x + w - 7} ${y + h} H ${x} Z" fill="white" stroke="#111"/>`);
    else if (item.type === 'line') lines.push(`<line x1="${item.x1}" y1="${item.y1}" x2="${item.x2}" y2="${item.y2}" stroke="${item.color || INK}" stroke-width="1"${item.dash ? ' stroke-dasharray="7 5"' : ''}${item.arrow ? ` marker-end="url(#${item.arrow})"` : ''}/>`);
  }
  return lines.join('\n') + '\n</svg>\n';
}

function drawioPage(d, result) {
  let id = 2;
  const cells = ['<mxCell id="0"/><mxCell id="1" parent="0"/>'];
  for (const item of result.scene) {
    const current = id++;
    if (item.type === 'line') {
      const style = `endArrow=${item.arrow || 'none'};endFill=${item.arrow === 'open' ? 0 : 1};strokeColor=${item.color || INK};strokeWidth=1;${item.dash ? 'dashed=1;dashPattern=7 5;' : ''}`;
      cells.push(`<mxCell id="${current}" style="${style}" edge="1" parent="1"><mxGeometry relative="1" as="geometry"><mxPoint x="${item.x1}" y="${item.y1}" as="sourcePoint"/><mxPoint x="${item.x2}" y="${item.y2}" as="targetPoint"/></mxGeometry></mxCell>`);
    } else {
      let style = '', value = '', y = item.y, h = item.height;
      if (item.type === 'text') {
        value = xml(item.value); h = Math.ceil(item.size * 1.35); y -= item.size;
        style = `text;html=0;whiteSpace=wrap;overflow=visible;align=${item.align || 'left'};verticalAlign=top;fontFamily=${item.serif ? 'Times New Roman' : 'Arial'};fontSize=${item.size};fontStyle=${item.bold ? 1 : 0};fontColor=${item.color || INK};strokeColor=none;fillColor=none;spacing=0;`;
      } else style = `${item.type === 'ellipse' ? 'ellipse;' : item.type === 'note' ? 'shape=note;size=17;' : item.type === 'tab' ? 'shape=note;size=7;' : 'rounded=0;'}fillColor=${item.fill || 'none'};strokeColor=${item.stroke || INK};strokeWidth=1;`;
      cells.push(`<mxCell id="${current}" value="${value}" style="${style}" vertex="1" parent="1"><mxGeometry x="${item.x}" y="${y}" width="${item.width}" height="${h}" as="geometry"/></mxCell>`);
    }
  }
  return `<diagram id="${d.id}" name="${xml(d.code + ' ' + d.title)}"><mxGraphModel dx="1200" dy="800" grid="0" page="1" pageScale="1" pageWidth="${result.width}" pageHeight="${result.height}"><root>${cells.join('')}</root></mxGraphModel></diagram>`;
}

function mermaid(d) {
  const lines = ['sequenceDiagram', '    autonumber'];
  for (const part of d.participants) lines.push(`    ${part.role === 'Tác nhân' ? 'actor' : 'participant'} ${part.id} as ${part.name}`);
  function add(events, indent) {
    for (const event of events) {
      if (event.type === 'message') lines.push(`${indent}${event.from}${event.reply ? '-->>' : '->>'}${event.to}: ${event.label}`);
      else { event.branches.forEach((branch, index) => { lines.push(`${indent}${index ? 'else' : 'alt'} ${branch.guard}`); add(branch.events, indent + '    '); }); lines.push(`${indent}end`); }
    }
  }
  add(d.events, '    ');
  return lines.join('\n') + '\n';
}

for (const dir of ['svg', 'png', 'mermaid']) await mkdir(join(out, dir), { recursive: true });
const manifest = [], pages = [];
for (const d of cases) {
  const result = layout(d);
  await writeFile(join(out, 'svg', d.id + '.svg'), svgScene(d, result), 'utf8');
  await writeFile(join(out, 'mermaid', d.id + '.mmd'), mermaid(d), 'utf8');
  pages.push(drawioPage(d, result));
  manifest.push({ id: d.id, code: d.code, title: d.title, width: result.width, height: result.height, messages: result.messages, altFrames: result.frames });
}
await writeFile(join(out, 'SANOVA_MVVM_13_Use_Cases.drawio'), `<?xml version="1.0" encoding="UTF-8"?><mxfile host="app.diagrams.net" agent="SANOVA" version="24.7.17" pages="13">${pages.join('')}</mxfile>`, 'utf8');
await writeFile(join(out, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n', 'utf8');
await writeFile(join(out, 'use-case-data.json'), JSON.stringify(cases, null, 2) + '\n', 'utf8');
await writeFile(join(out, 'HUONG_DAN.txt'), 'SANOVA MVVM — 13 SEQUENCE DIAGRAM THEO MAU UML\n\n1. Mo index.html de xem toan bo so do ngoai tuyen.\n2. Thu muc png: anh PNG rieng cho tung use case, dung chen vao bao cao.\n3. Thu muc svg: anh vector, phong to khong vo net.\n4. SANOVA_MVVM_13_Use_Cases.drawio: mo bang diagrams.net / draw.io, gom 13 trang va cac doi tuong chinh sua duoc.\n5. Thu muc mermaid: noi dung tuong tac va cac nhanh alt/else. Bo cuc theo anh mau nam trong SVG, PNG va draw.io.\n6. Nguon nghiep vu: Kich_ban_Use_Case_SANOVA_New.docx; ten lop doi chieu ma Android trong du an.\n7. Tai tao SVG / draw.io: node build-reference.mjs. Xuat PNG tren Windows: chay export-png.ps1 voi Edge da cai.\n\nCau truc: View -> ViewModel -> Repository -> Room/API.\nLuu phieu cuc bo la Cho dong bo. Chi may chu commit thanh cong moi doi ton chinh thuc.\n', 'utf8');

const nav = cases.map(d => `<a href="#${d.id}">${xml(d.code)} · ${xml(d.title)}</a>`).join('');
const section = cases.map(d => `<section id="${d.id}"><header><h2>${xml(d.code)} · ${xml(d.title)}</h2><div><a href="png/${d.id}.png" download>Tải PNG</a><a href="svg/${d.id}.svg" download>Tải SVG</a><a href="mermaid/${d.id}.mmd" download>Mã Mermaid</a></div></header><a class="image-link" href="png/${d.id}.png" target="_blank"><img src="svg/${d.id}.svg" alt="${xml(d.code + ' ' + d.title)}"></a><details><summary>Ánh xạ MVVM và nguồn</summary><p>${d.participants.map(part => `<strong>${xml(part.role)}</strong>: ${xml(part.name)}`).join(' · ')}</p>${d.extra ? `<p>${xml(d.extra)}</p>` : ''}<p>Đối chiếu: Kich_ban_Use_Case_SANOVA_New.docx; ${d.sources.map(ref => xml(ref.path)).join('; ')}.</p><p>Các nhãn mô tả tương tác ở mức cơ bản; tên lớp bám mã Android. Ký hiệu boundary/control/entity được dùng để trình bày vai trò của các lifeline trong MVVM.</p></details></section>`).join('\n');
await writeFile(join(out, 'index.html'), `<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>SANOVA MVVM — Sequence diagram theo mẫu UML</title><style>*{box-sizing:border-box}body{margin:0;background:#f1f5f7;color:#142d3a;font-family:Arial,Segoe UI,sans-serif;line-height:1.6}aside{position:fixed;inset:0 auto 0 0;width:245px;overflow:auto;background:#103545;color:white;padding:28px 18px}aside strong{font-size:23px;letter-spacing:2px}aside p{font-size:12px;color:#b9d1dc;margin-bottom:24px}nav a{display:block;color:#edf6fa;text-decoration:none;padding:9px 8px;font-size:12px;border-radius:5px}nav a:hover{background:#285567}main{margin-left:245px;padding:30px 32px 70px}h1{font-size:30px;line-height:1.25;margin:0 0 17px}main>header>p{font-size:14px;max-width:1000px}.actions{display:flex;gap:12px;flex-wrap:wrap;margin:20px 0 28px}.actions a{background:white;border:1px solid #c9d9df;border-radius:5px;padding:8px 13px;font-size:13px;color:#175b68;text-decoration:none}section{scroll-margin-top:20px;background:white;margin-bottom:26px;padding:22px 24px;border:1px solid #d7e1e6;border-radius:8px}section header{display:flex;justify-content:space-between;align-items:center;gap:18px}h2{font-size:21px;margin:0 0 13px}section header a{font-size:12px;margin-left:16px;color:#1a6470}.image-link{display:block;overflow:auto;border:1px solid #edf0f2}img{display:block;width:100%;min-width:1100px;height:auto}details{font-size:12px;color:#4e6673;margin-top:14px}summary{cursor:pointer}footer{font-size:12px;color:#677c87}@media(max-width:900px){aside{position:relative;width:auto}aside p{margin-bottom:10px}nav{display:flex;overflow:auto;gap:4px}nav a{min-width:165px}main{margin-left:0;padding:22px 16px}section header{display:block}section header a{margin:0 14px 0 0}h1{font-size:26px}}</style></head><body><aside><strong>SANOVA</strong><p>Sequence diagram theo mẫu UML<br>13 use case · Android MVVM</p><nav>${nav}</nav></aside><main><header><h1>Sequence diagram SANOVA theo MVVM</h1><p>Trình bày theo ảnh mẫu: ghi chú xanh <strong>BASIC COURSE / ALTERNATE COURSES</strong> bên trái; actor, boundary, control, entity, thanh kích hoạt và khung <strong>alt/else</strong> bên phải. Tương tác giữ cấu trúc <strong>View → ViewModel → Repository → Room/API</strong>.</p><p>Nhấn vào hình để mở PNG đầy đủ. SVG giữ nét khi phóng to; file draw.io có 13 trang với các đối tượng chỉnh sửa được.</p><div class="actions"><a href="SANOVA_MVVM_13_Use_Cases.drawio" download>Tải file draw.io 13 trang</a><a href="../SANOVA_MVVM_Theo_Mau_UML.zip" download>Tải trọn bộ PNG và nguồn</a></div></header>${section}<footer>Nguồn nghiệp vụ: Kich_ban_Use_Case_SANOVA_New.docx. Lưu cục bộ là Chờ đồng bộ; chỉ commit thành công ở máy chủ mới thay đổi tồn chính thức. Bản Mermaid giữ nội dung nhánh; bố cục và ký hiệu giống ảnh mẫu nằm trong SVG, PNG và draw.io.</footer></main></body></html>`, 'utf8');
console.log(JSON.stringify(manifest, null, 2));
