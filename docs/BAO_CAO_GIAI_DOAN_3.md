# Báo cáo giai đoạn 3

Ngày hoàn tất: **11/11/2026** (Asia/Saigon). Phạm vi: Identity, tài khoản, phân quyền và giao diện quản trị. Chưa triển khai các module nghiệp vụ của giai đoạn 4 trở đi.

## Kết quả

- Đăng nhập bằng tên đăng nhập/email, đăng xuất POST, đổi mật khẩu và kiểm tra return URL nội bộ.
- Ba vai trò `Admin`, `ThuKho`, `NhanVien`, hiển thị tiếng Việt; bảo vệ bằng policy/Authorize và kiểm tra lại quyền tại service.
- Admin có danh sách/tìm kiếm/lọc/phân trang người dùng, tạo tài khoản, sửa hồ sơ/quyền/trạng thái, đặt lại mật khẩu. Tài khoản dùng ngừng hoạt động thay cho xóa.
- Mật khẩu do Identity băm; quy tắc 12–128 ký tự và đủ loại ký tự, khóa 15 phút sau 5 lần sai, giới hạn login POST theo IP.
- Security Stamp/trạng thái/quyền được kiểm tra ở mỗi request, thu hồi cookie cũ sau thay đổi quyền/mật khẩu/trạng thái. Khóa tài khoản không chỉ ẩn menu.
- Thay đổi quản trị tài khoản được lưu cùng audit trong transaction Serializable, khóa thống nhất, kiểm tra `ConcurrencyStamp`, chặn tự vô hiệu hóa/gỡ Admin và bảo vệ Admin cuối trong thao tác đồng thời.
- Lệnh khởi tạo ba vai trò/Admin đầu tiên có bước nhập mật khẩu ẩn; không có tài khoản/mật khẩu mặc định và không tự seed khi web startup.
- Giao diện xanh navy/trắng/xám: sidebar, header, trang tổng quan theo quyền, login riêng, form quản lý tài khoản, thông báo, xác nhận thao tác và CSS responsive. Bootstrap/jQuery dùng file cục bộ, không thêm CDN.
- Tổng quan lấy dữ liệu thực từ SQL Server; chưa có biểu đồ hoặc dữ liệu báo cáo giả.

## Database

Giữ nguyên migration `20261110181013_InitialWarehouseSchema`; EF xác nhận không có thay đổi model chưa được migration ghi nhận. Vẫn **26 bảng**, không thêm/xóa cột hay áp dụng migration mới.

Đối chiếu database `QuanLyKhoKCN` trước và sau công việc: `AspNetUsers = 0`, `AspNetRoles = 0`, `NhatKyHoatDong = 0`. Bộ kiểm thử không lưu fixture vào database ứng dụng. Chưa khởi tạo thông tin đăng nhập cá nhân của người dùng; người vận hành chạy lệnh nhập ẩn để tự đặt Admin đầu tiên.

Tất cả database tạm mang tiền tố `QuanLyKhoKCN_AuthTests_` đã được xóa sau thử nghiệm; truy vấn độc lập xác nhận không còn database tạm. Web server kiểm thử và preview do tác vụ tạo đã được dừng.

## Tệp đã tạo

| Nhóm | Tệp |
| --- | --- |
| Security | `Security/AppRoles.cs`, `AppPolicies.cs`, `ActiveUserSignInManager.cs`, `VietnameseIdentityErrorDescriber.cs`, `IdentityServiceCollectionExtensions.cs`, `IdentityBootstrapper.cs`. |
| Account controller | `Controllers/AccountController.cs`. |
| Users controller | `Controllers/UsersController.cs`. |
| Service | `Services/AccountSecurityService.cs`, `DashboardService.cs`, `IUserAdministrationService.cs`, `UserAdministrationService.cs`. |
| View model | `Models/ViewModels/AccountViewModels.cs`, `DashboardViewModel.cs`, `UserViewModels.cs`. |
| Account views | `Views/Account/Login.cshtml`, `ChangePassword.cshtml`, `AccessDenied.cshtml`. |
| User views | `Views/Users/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `ResetPassword.cshtml`, `_UserFields.cshtml`. |
| Auth layout | `Views/Shared/_AuthLayout.cshtml`. |
| Kiểm thử | `tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj`, `packages.lock.json`, `Program.cs`, `HttpSession.cs`, `AppServer.cs`, `IsolatedDatabase.cs`, `README.md`. |
| Tài liệu | `docs/DANG_NHAP_VA_PHAN_QUYEN.md`, `docs/BAO_CAO_GIAI_DOAN_3.md`. |

`ActiveUserSignInManager.cs` cũng chứa factory tạo claim họ tên; `VietnameseIdentityErrorDescriber.cs` chứa validator giới hạn độ dài mật khẩu. Không có mật khẩu người dùng trong các tệp này.

## Tệp đã sửa

- `Program.cs`: cấu hình Identity, middleware authentication/authorization, CSRF toàn cục, không cache trang động, culture tiếng Việt, CLI khởi tạo và cho phép tài nguyên tĩnh ở trang đăng nhập.
- `Controllers/HomeController.cs`: bảo vệ trang tổng quan và dùng service lấy dữ liệu theo quyền; Privacy/Error có quyền truy cập phù hợp.
- `Views/Shared/_Layout.cshtml`, `_Layout.cshtml.css`, `Error.cshtml`: giao diện quản trị và lỗi tiếng Việt; styles tập trung trong `site.css`.
- `Views/Home/Index.cshtml`, `Privacy.cshtml`: tổng quan theo dữ liệu/quyền và thông tin bảo mật tiếng Việt.
- `wwwroot/css/site.css`, `wwwroot/js/site.js`: giao diện responsive, hiển thị mật khẩu, xác nhận thao tác và focus lỗi.
- `README.md`, `docs/KE_HOACH_TRIEN_KHAI.md`: trạng thái, cách khởi tạo và điểm dừng sau giai đoạn 3.

Không cần thêm NuGet package cho web project; dùng Identity/EF đã cài từ giai đoạn 1. Mã nguồn nghiệp vụ và migration giai đoạn 2 được giữ nguyên.

## Lệnh chính và kiểm tra

```powershell
dotnet build QuanLyKhoKCN.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet ef migrations has-pending-model-changes --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development

dotnet restore tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --locked-mode --source https://api.nuget.org/v3/index.json --nologo
dotnet build tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.AuthTests/bin/Release/net10.0/QuanLyKhoKCN.AuthTests.dll --isolated-database
```

Các truy vấn `sqlcmd` chỉ đọc đã đối chiếu số tài khoản/vai trò/nhật ký, migration history, tổng bảng và danh sách database tạm trước/sau kiểm thử.

Kết quả build web và project AuthTests: **0 warning, 0 error**. Restore `--locked-mode` thành công. Các thử nghiệm HTTP dùng ứng dụng Kestrel thực trên cổng loopback tạm; project console không dùng test framework giả hoặc handler mô phỏng đăng nhập.

## 30 nhóm kiểm thử đạt

1. Migration/Identity model khớp schema đã có.
2. Khởi tạo Admin/vai trò chạy lặp không nhân bản hoặc đổi mật khẩu hiện có.
3. Service từ chối Nhân viên, principal giả có claim Admin nhưng tài khoản không có quyền thật, và Admin nhiều vai trò không hợp lệ.
4. Người chưa đăng nhập được chuyển về trang login khi mở trang chính/Users.
5. Trang login tiếng Việt có anti-forgery token.
6. CSS Bootstrap được truy cập khi chưa đăng nhập.
7. Login thiếu CSRF token bị từ chối.
8. Không tồn tại tài khoản/sai mật khẩu dùng thông báo chung.
9. Cả ba vai trò đăng nhập được, mật khẩu được Identity băm; trang tổng quan render từ database.
10. Chỉ Admin mở được quản lý/tạo người dùng qua URL trực tiếp.
11. Tạo tài khoản yêu cầu quyền Admin và token hợp lệ.
12. Server từ chối vai trò ngoài danh sách và mật khẩu yếu.
13. Admin tạo tài khoản, gán đúng một vai trò và tìm kiếm được.
14. Email trùng bị từ chối.
15. Chặn tự vô hiệu hóa hoặc tự gỡ Admin.
16. Đổi vai trò thu hồi phiên cũ.
17. Form cũ với ConcurrencyStamp không ghi đè cập nhật mới.
18. Admin reset mật khẩu và ngừng tài khoản; phiên cũ hết hiệu lực.
19. ReturnUrl ngoài website không tạo open redirect.
20. Đăng xuất không nhận GET; POST thiếu token không làm mất phiên hợp lệ.
21. Đổi mật khẩu yêu cầu CSRF, mật khẩu cũ hết hiệu lực, mật khẩu mới đăng nhập được; phiên khác bị thu hồi.
22. Tài khoản ngừng hoạt động không đăng nhập được.
23. Năm lần nhập sai khóa tạm tài khoản, kể cả sau đó nhập đúng.
24. Cookie đang đăng nhập bị thu hồi khi tài khoản bị ngừng hoạt động.
25. Security Stamp cũ bị từ chối ngay request kế tiếp.
26. Đăng xuất hợp lệ kết thúc phiên.
27. Tài khoản có nhiều vai trò không hợp lệ không đăng nhập được.
28. Có thể sửa tài khoản nhiều vai trò không hợp lệ về một vai trò hợp lệ.
29. Hai Admin đồng thời vô hiệu hóa nhau: chỉ một thao tác thành công và còn đúng một Admin hoạt động.
30. Audit không chứa mật khẩu thử hoặc PasswordHash.

Thứ tự/liên kết chi tiết của các nhóm nằm trong [AuthTests README](../tests/QuanLyKhoKCN.AuthTests/README.md) và chương trình kiểm thử. Tất cả mật khẩu kiểm thử được sinh ngẫu nhiên trong bộ nhớ; database GUID được guard tên/server trước khi tạo và trước khi drop.

## Lỗi đã xử lý và giới hạn xác minh

- Build giữa lúc triển khai báo thiếu service quản lý người dùng đang được viết song song; sau khi ghép đủ module, build và toàn bộ suite đều đạt.
- Hai giả định ban đầu của helper HTTP chưa đúng với framework: cookie challenge có thể là URL tuyệt đối cùng origin; conventional routing có thể trả 404 thay vì 405 cho GET logout. Đã sửa kiểm tra theo ý nghĩa bảo mật, vẫn xác nhận GET/POST thiếu token không kết thúc phiên. Không thêm route GET làm thay đổi dữ liệu.
- Rà soát độc lập phát hiện race tài khoản bị thu hồi quyền trong lúc đổi mật khẩu: đã xử lý bằng đăng xuất/challenge thay vì 500. Service quản trị cũng chặn tài khoản nhiều vai trò để nhất quán với SignInManager.
- Công cụ Computer Use bị dừng vì không xác minh được URL Chrome đủ tin cậy. **Chưa kiểm tra trực quan bằng screenshot hoặc thao tác thực tế trên desktop/mobile.** Đã rà soát mã HTML/CSS/JS, breakpoint responsive và kiểm thử render/truy cập HTTP. Chưa xác minh tương tác offcanvas, hộp thoại confirm, nút hiện mật khẩu bằng trình duyệt.
- Chưa kiểm thử chứng chỉ/profile HTTPS; cookie Production đã cấu hình yêu cầu Secure. HTTP localhost dùng Development như hướng dẫn.

## Cách bắt đầu sử dụng

Mở terminal trong dự án, chạy lệnh sau để tự nhập tên đăng nhập/email/họ tên và mật khẩu ẩn:

```powershell
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --initialize-identity
dotnet run --project QuanLyKhoKCN.csproj --launch-profile http
```

Mở `http://localhost:5161`. Hướng dẫn đầy đủ tại [DANG_NHAP_VA_PHAN_QUYEN.md](DANG_NHAP_VA_PHAN_QUYEN.md).

**Dừng sau giai đoạn 3.** Giai đoạn 4 tiếp theo là quản lý danh mục, đơn vị tính, kho/vị trí, sản phẩm và nhà cung cấp sau khi người dùng xác nhận.
