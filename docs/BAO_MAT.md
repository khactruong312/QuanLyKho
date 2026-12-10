# Bảo mật: những gì đã có và việc cần làm khi triển khai

Ngày cập nhật: **07/12/2026** (Asia/Saigon). Tài liệu này ghi lại các biện pháp bảo vệ trong code và những việc **bắt buộc phải làm trước khi cho máy khác truy cập**. Trang này không có thông tin bí mật.

## Đăng nhập

- **Không khóa tài khoản khi nhập sai mật khẩu.** Nếu khóa, người lạ chỉ cần biết tên đăng nhập là có thể đẩy chủ tài khoản (kể cả Admin duy nhất) ra ngoài. `LoginThrottle` chỉ tạm chặn **việc thử tiếp**, trong 15 phút kể từ lần sai đầu tiên trong đợt:
  - cùng tài khoản từ cùng IP: 5 lần sai;
  - một IP thử nhiều tài khoản: 20 lần sai;
  - một tài khoản bị thử từ nhiều IP: 50 lần sai.

  Khi bị chặn, mật khẩu đúng cũng chưa vào được. Phiên đang đăng nhập **không bị ảnh hưởng**. Bộ đếm nằm trong bộ nhớ nên khởi động lại web sẽ xóa bộ đếm.
- Ngoài ra, mỗi IP chỉ được gửi tối đa 30 yêu cầu đăng nhập/phút; quá giới hạn trả về 429.
- Hệ thống luôn kiểm tra mật khẩu trước rồi mới xét trạng thái tài khoản, nên thời gian trả lời gần như nhau và không dò được tài khoản nào tồn tại, bị ngừng hay đang bị chặn. Thông báo lỗi giống nhau cho mọi trường hợp.
- Đổi mật khẩu: nhập sai mật khẩu hiện tại 5 lần thì tạm chặn 15 phút và ghi nhật ký mỗi lần sai.
- **Đăng xuất** đổi mã bảo mật của tài khoản, nên **mọi phiên của tài khoản đó trên mọi thiết bị** đều phải đăng nhập lại, kể cả cookie bị sao chép.
- Mỗi lần đăng nhập có hạn tối đa **12 giờ**, kể cả khi đang dùng liên tục. Cookie hết hạn sau 8 giờ không dùng.
- Các phiên đăng nhập có trước bản cập nhật này phải đăng nhập lại một lần.

## Trình duyệt và lỗi

- Mọi phản hồi có CSP (chỉ chạy JavaScript từ tệp của website), `X-Frame-Options`, `nosniff`, `Referrer-Policy` và `Permissions-Policy`. Máy chủ không gửi tiêu đề `Server`.
  - **Không thêm mã JavaScript viết trực tiếp trong HTML** (`<script>…</script>`, `onclick=`). CSP sẽ chặn; hãy đặt mã vào `wwwroot/js`.
  - `Permissions-Policy` đang tắt camera. Khi làm quét mã bằng camera, cần đổi thành `camera=(self)`.
  - Font chữ và biểu tượng nằm trong `wwwroot/lib/fonts` (xem đầu tệp `fonts.css`), nên CSP chỉ cho phép tệp của website và web dùng được khi không có Internet. **Không thêm CSS, JS hay font tải từ CDN**: bộ kiểm thử Identity sẽ báo lỗi.
- Lỗi 404, 405, 429 và lỗi 400 có thông báo đều hiện trang cùng giao diện. Ở chế độ Production, lỗi 500 hiện trang chung, không lộ chi tiết.
- Khi người dùng rời trang lúc máy chủ đang tải, lỗi hủy lệnh SQL không còn bị ghi là `fail` trong log.
- Trang kiểm tra kết nối database cần đăng nhập và có giới hạn 20 lần/phút.

## Bắt buộc trước khi cho máy khác truy cập

1. Chạy ở chế độ **Production** với **HTTPS**. Lệnh `dotnet run --launch-profile http` dùng chế độ Development, hiện lỗi chi tiết và chỉ dành cho máy phát triển. Trong mạng nội bộ: dùng `scripts/lan/Install-LanHosting.ps1` ([hướng dẫn](CHAY_TREN_MANG_NOI_BO.md)), script tự làm mục 1, 2, 5.
2. Đặt `AllowedHosts` đúng tên miền hoặc địa chỉ thật thay cho `*` (script mạng nội bộ ghi vào `appsettings.Production.json` của bản đang chạy).
3. Cho web dùng tài khoản SQL **riêng, chỉ có quyền cần thiết** trên database `QuanLyKhoKCN`. Không dùng tài khoản quản trị SQL Server (sysadmin); không cho tài khoản này sửa/xóa nhật ký. Dùng `scripts/sql/Set-WebSqlLogin.ps1` (xem [hướng dẫn](CHAY_TREN_MANG_NOI_BO.md#tài-khoản-sql-riêng-của-web)); quyền nằm trong `scripts/sql/QuyenTaiKhoanWeb.sql`. Chạy test với `QLK_TEST_WEB_SQL_LOGIN=1` để mọi nhóm kiểm thử dùng đúng quyền đó.
4. Cài bản cập nhật bảo mật mới nhất cho SQL Server, Windows và .NET. **Sao lưu ra ngoài máy trước khi cập nhật** ([hướng dẫn](SAO_LUU_VA_KHOI_PHUC.md)). Ngày 10/12/2026: lỗi CVE-2026-136581 (ASP.NET Core Identity, người đã đăng nhập có thể làm web tốn tài nguyên) được vá bằng cách nâng package lên `10.0.16`, và máy chạy web phải cài runtime ASP.NET Core `10.0.16` trở lên (.NET SDK `10.0.405` có sẵn runtime này). Kiểm tra bằng `dotnet --list-runtimes`. Xem lỗ hổng của package bằng `dotnet list package --vulnerable --include-transitive`.
5. Khóa Data Protection (khóa mã hóa cookie): ngoài chế độ Development, web tự lưu khóa vào `App_Data/keys` (đổi bằng `DataProtection__KeysFolder`) và mã hóa bằng DPAPI của tài khoản Windows chạy web, nên khởi động lại không làm mọi người bị đăng xuất. **Phải chạy web bằng đúng một tài khoản Windows**; đổi tài khoản thì mọi người đăng nhập lại một lần. Không chép thư mục này sang máy khác.
6. Nếu đặt web sau reverse proxy, cấu hình Forwarded Headers chỉ tin proxy đó. Nếu không, mọi người dùng có cùng IP: bộ đếm theo IP có thể chặn tất cả mọi người, và nhật ký không ghi đúng IP.
7. Tạo ít nhất **hai tài khoản Admin** để vẫn còn người quản trị khi một người vắng mặt.

## Nên làm thêm

- Bỏ dữ liệu ẩn (ví dụ vị trí GPS) trong ảnh sản phẩm khi tải lên.
- Bật xác thực hai bước cho Admin, nhất là khi mở web qua Internet.
- Nhờ người kiểm tra bảo mật độc lập trước khi mở web qua Internet.

## Kiểm thử

`tests/QuanLyKhoKCN.AuthTests` kiểm tra chặn nhập sai mà không khóa tài khoản hay đẩy chủ tài khoản ra, bộ đếm theo IP/tài khoản và thời gian hết chặn, thời hạn 12 giờ, đăng xuất trên mọi thiết bị, giới hạn đổi mật khẩu, tiêu đề bảo vệ, trang không tải gì từ Internet, trang 404/400 và trang kiểm tra database.
