# Kiểm thử Identity và phân quyền

Đây là project console .NET 10, không thêm test framework hoặc NuGet package ngoài dependency của ứng dụng.

Chạy từ thư mục gốc, bằng tài khoản Windows có quyền tạo/xóa database trên SQL Server Express cục bộ:

```powershell
dotnet restore tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --locked-mode
dotnet build tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.AuthTests/bin/Release/net10.0/QuanLyKhoKCN.AuthTests.dll --isolated-database
```

Chương trình đọc cấu hình kết nối hiện có từ User Secrets/môi trường để xác định SQL Server, sau đó luôn thay tên database bằng `QuanLyKhoKCN_AuthTests_<GUID32>`. Chỉ chấp nhận máy chủ Windows cục bộ và Windows Authentication. Tên tạm phải khớp regex chính xác và khác `QuanLyKhoKCN` trước khi tạo/xóa.

Migration đã có được áp dụng vào database tạm. Tài khoản và mật khẩu kiểm thử được sinh ngẫu nhiên trong bộ nhớ. Bộ thử chạy ứng dụng thật bằng Kestrel trên cổng localhost tạm, kiểm tra HTTP, cookie, anti-forgery và các thay đổi Identity. Tiến trình con chỉ nhận kết nối tạm qua môi trường, không truyền mật khẩu trên dòng lệnh hoặc ghi tệp. Database ứng dụng không nhận fixture kiểm thử.

Các nhóm kiểm tra gồm khởi tạo Admin/vai trò và chạy lặp, quyền tại service/controller, đăng nhập ba vai trò, lỗi đăng nhập chung, cookie an toàn, CSRF, quản lý tài khoản, email trùng, mật khẩu yếu, vai trò không hợp lệ, concurrency stamp, reset/đổi mật khẩu, thu hồi phiên, khóa đăng nhập, tài khoản nhiều vai trò, redirect nội bộ và logout POST. Nhật ký được kiểm tra không chứa mật khẩu/hash.

Ngày 02/12/2026 cập nhật theo [Bảo mật](../../docs/BAO_MAT.md): đăng nhập sai không còn khóa tài khoản; thêm kiểm tra bộ đếm, thời hạn 12 giờ, đăng xuất trên mọi thiết bị, giới hạn đổi mật khẩu, tiêu đề bảo vệ và trang lỗi, tổng cộng **34 nhóm đạt**.

Ngày 07/12/2026 thêm nhóm **không tải gì từ Internet**: trang đăng nhập và trang tổng quan của ba vai trò không dẫn tới địa chỉ ngoài website; mọi CSS, font chữ và biểu tượng mà các trang đó dùng đều tải được khi chưa đăng nhập, tệp font đúng kiểu `font/woff2`; CSP chỉ cho phép tệp của website. Cùng ngày thêm nhóm **menu**: trang tổng quan, trang con (tạo phiếu nhập), danh mục, người dùng, thẻ kho và yêu cầu cấp phát chỉ sáng đúng một mục (`active` + `aria-current="page"`); trang đổi mật khẩu và bảo mật thông tin không sáng mục nào; nút menu trên điện thoại mở ngăn kéo qua Bootstrap, có `aria-expanded`; khách chỉ thấy liên kết đăng nhập; CSS và site.js cùng dùng lớp `is-scrolled` cho bóng của thanh trên cùng; trang hướng dẫn sử dụng làm sáng mục của nó. Cùng ngày thêm nhóm **hướng dẫn sử dụng** (`/Guide`): khách bị chuyển tới đăng nhập; mỗi vai trò mở bản của mình, Thủ kho và Admin chọn được bản của vai trò thấp hơn, `?role=` của vai trò cao hơn bị bỏ qua; mục lục (cả bản điện thoại) liệt kê đủ, đúng chữ và thứ tự các mục; id không trùng; dòng "Trên menu" có chữ giống hệt mục trên menu của người xem; mọi liên kết trong trang trả HTTP 200 với người xem; nút In dùng `guide.js`; menu tài khoản có liên kết tới trang. Tổng cộng **38 nhóm đạt**.

Kết quả đã chạy ngày 11/11/2026: **30 nhóm đạt**, build Release **0 warning/0 error**, mã thoát `0`. Có kiểm tra hai Admin đồng thời vô hiệu hóa nhau qua service: chỉ một thao tác thành công và vẫn giữ một Admin hoạt động. Các request thật cũng kiểm tra trang tổng quan được render từ database cho cả ba vai trò. Đây là kiểm thử HTTP/tầng nghiệp vụ, không thay thế kiểm tra hình ảnh trình duyệt hoặc chứng chỉ HTTPS.

Khối `finally` dừng đúng tiến trình ứng dụng vừa tạo, dispose service/connection pool rồi xóa đúng database tạm đã xác thực tên. Nếu việc dọn dẹp thất bại, chương trình trả lỗi và nêu tên database tạm để người vận hành kiểm tra; không chuyển sang xóa database khác.
