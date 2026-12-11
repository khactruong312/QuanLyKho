# Hướng dẫn nhật ký hoạt động

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Menu **Nhật ký hoạt động** — `/AuditLogs`.

Mặc định chỉ **Admin** được xem và xuất (quyền **Xem nhật ký hoạt động**, giao thêm được cho vai trò khác trên trang [Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md)). Thủ kho vẫn xem được lịch sử trong từng phiếu và các hoạt động gần đây ở Tổng quan (không có hoạt động tài khoản). Trang này không có chức năng sửa hoặc xóa.

## Những gì được ghi

| Nhóm | Sự kiện |
| --- | --- |
| Tài khoản | Khởi tạo Admin, tạo, sửa, đặt lại/đổi mật khẩu, đăng nhập thành công hoặc thất bại, đăng xuất |
| Vai trò | Tạo vai trò, cập nhật quyền, xóa vai trò, kèm tên và danh sách quyền trước và sau |
| Danh mục, sản phẩm, nhà cung cấp | Thêm và cập nhật, kèm dữ liệu trước và sau khi sửa |
| Phiếu nhập/xuất | Tạo, sửa, hủy phiếu nháp và xác nhận phiếu |
| Cấp phát | Tạo, duyệt, từ chối, hủy và xuất hàng |
| Kiểm kê | Tạo, lưu số đếm, thêm dòng, chốt lại, gửi duyệt, trả lại, duyệt và hủy |
| Nhật ký | Mỗi lần xuất Excel nhật ký, kèm bộ lọc và số dòng |

**Không được ghi:** việc xem trang, xuất Excel ở các trang khác, in, quét mã và các thao tác thất bại ngoài đăng nhập. Vì vậy, **Thất bại** hiện chỉ gồm các lần đăng nhập sai. Phiếu và yêu cầu chỉ lưu thông tin tóm tắt trong nhật ký; nội dung đầy đủ nằm trong chứng từ.

## Cách tra cứu

- Lọc theo ngày Việt Nam, loại, kết quả, người thực hiện và từ khóa. Từ khóa tìm trong tên thao tác, nội dung, dữ liệu đã ghi, tên người dùng, tên đăng nhập và IP. Mã đối tượng chỉ tìm được nếu mã có trong nội dung hoặc dữ liệu của sự kiện.
- Bấm vào thao tác để xem chi tiết. Nếu có dữ liệu trước và sau, trang chỉ hiện ngay các trường đã thay đổi; các trường khác nằm trong phần thu gọn.
- Mã của đối tượng là **mã hiện tại**. Nếu mã đã đổi, hãy xem dữ liệu trước/sau. Đối tượng không tìm thấy được hiển thị bằng ID.
- Chuỗi quá dài trong dữ liệu trước/sau có thể đã được rút gọn kèm độ dài và mã băm khi ghi nhật ký.

### Đăng nhập sai

Đăng nhập sai được hiện là **Chưa xác thực**, kể cả khi tên đăng nhập có thật, vì chưa biết ai đã nhập mật khẩu. Bộ lọc theo người thực hiện không tính các lần này. Hãy chọn kết quả **Thất bại** hoặc tìm theo tên đăng nhập. Nếu người dùng nhập tên không tồn tại, hệ thống không lưu tên đó.

### Địa chỉ IP

Từ bản cập nhật này, phiếu nhập/xuất, cấp phát và kiểm kê cũng lưu IP. Các sự kiện cũ của ba nhóm này không có IP. Sự kiện khởi tạo Admin từ dòng lệnh cũng không có.

IP là địa chỉ kết nối trực tiếp tới ứng dụng, không đủ để xác định một người. Nếu sau này dùng reverse proxy, cần cấu hình proxy đáng tin cậy; nếu không, mọi sự kiện có thể có cùng IP của proxy.

## Xuất Excel

Nút **Xuất Excel** áp dụng bộ lọc của trang đang xem, tối đa **10.000 dòng**. Nếu vượt giới hạn, hệ thống không xuất và không ghi nhật ký. Mỗi lần xuất thành công ghi thêm một dòng **trước khi** trả tệp; nếu không ghi được thì không xuất. Tệp có thông tin nội bộ, hãy bảo quản cẩn thận.

## Bảo mật và giới hạn

- Code không ghi mật khẩu, hash, stamp, token hoặc chuỗi kết nối vào nhật ký. Bộ kiểm thử tìm mật khẩu, hash và stamp trong toàn bộ nhật ký sau khi tạo tài khoản, đặt lại mật khẩu và đăng nhập sai.
- Trang web và Excel còn ẩn giá trị của trường có tên nhạy cảm, kể cả trường lồng nhau. Lớp dự phòng này dựa vào **tên trường**, không phát hiện được thông tin nhạy cảm nằm trong nội dung tự do. Không nhập mật khẩu vào ghi chú hoặc lý do.
- `ApplicationDbContext` chặn sửa/xóa nhật ký bằng cách lưu đối tượng thông thường. Cơ chế này **không chặn** SQL trực tiếp, `ExecuteUpdate` hoặc `ExecuteDelete`. Nhật ký **không có chuỗi băm chống sửa đổi**. Khi triển khai, cần giới hạn quyền SQL, sao lưu ra nơi riêng và cân nhắc lưu nhật ký ở máy khác.
- Chưa có chính sách thời hạn lưu hoặc lưu trữ nhật ký cũ. Cần đo lại tốc độ tìm kiếm khi có nhiều dữ liệu.

## Ghi chú kỹ thuật

- `AuditLogService`: lọc, xem và xuất. `AuditData`: đọc JSON, ẩn trường nhạy cảm và so sánh. `AuditCatalog`: tên, mã và liên kết, dùng chung với Tổng quan. Khi thêm loại đối tượng mới, hãy cập nhật `AuditCatalog`.
- Không hiển thị trực tiếp `AuditLogRow.Data`; luôn dùng `AuditData`.
- `CatalogOperations.ClientIp` cung cấp IP cho các service nghiệp vụ.
- Xuất Excel dùng POST và mã chống giả mạo. Quyền `XemNhatKy` (mặc định chỉ Admin) được kiểm tra lại trong database. Người không phải Quản trị viên không thấy hoạt động của tài khoản và vai trò ở Tổng quan. Không có migration mới.
