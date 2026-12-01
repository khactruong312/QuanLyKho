# Báo cáo giai đoạn 1

Ngày hoàn tất: **11/11/2026** (Asia/Saigon).

## Kết quả

Đã kiểm tra dự án MVC hiện có, thêm package và EF CLI `10.0.15`, cấu hình SQL Server bằng User Secrets, build thành công và kiểm tra HTTP/kết nối thực tế. Chưa triển khai giai đoạn 2 trở đi.

- Giữ nguyên target `net10.0`, controller, model và toàn bộ Views/frontend hiện có.
- Ba package trực tiếp được restore đúng `10.0.15`; EF Design có `PrivateAssets=all`.
- `packages.lock.json` lưu phiên bản và hash các dependency.
- EF CLI được cố định bằng manifest cục bộ, kiểm tra ra `10.0.15`.
- `ConnectionStrings:DefaultConnection` trong source rỗng. Kết nối development dùng Windows Authentication, lưu trong User Secrets ngoài mã nguồn; không có mật khẩu SQL trong source.
- Có chế độ `--check-database` sử dụng SqlClient từ dependency SQL Server provider, truy vấn chỉ đọc/tham số hóa, thông báo tiếng Việt và không in chuỗi kết nối.
- SQL Server Express đang chạy, tên máy chủ `truongnk\SQLEXPRESS`, phiên bản `16.0.1000.6` (SQL Server 2022 Express 64-bit).
- Database `QuanLyKhoKCN` chưa tồn tại. Đã xác nhận kết nối SQL thành công; không tạo database, bảng, seed hay migration.

## Tệp thay đổi

| Tệp | Loại | Nội dung |
| --- | --- | --- |
| `QuanLyKhoKCN.csproj` | Sửa | Package references, UserSecretsId, bật lock file. |
| `appsettings.json` | Sửa | Thêm khóa DefaultConnection rỗng. |
| `Program.cs` | Sửa | Thêm nhánh CLI kiểm tra database trước khi chạy MVC; giữ pipeline web hiện có. |
| `Data/SqlServerConnectionCheck.cs` | Tạo | Kiểm tra cấu hình và kết nối chỉ đọc. |
| `.config/dotnet-tools.json` | Tạo | Cố định EF CLI `10.0.15`. |
| `packages.lock.json` | Tạo bởi restore | Khóa dependency NuGet. |
| `.gitignore` | Tạo | Loại trừ build output, cấu hình bí mật cục bộ và log. |
| `README.md` | Tạo | Hướng dẫn restore, build, cấu hình, kiểm tra và chạy. |
| `docs/KE_HOACH_TRIEN_KHAI.md` | Tạo | Hiện trạng và kế hoạch 8 giai đoạn, điều kiện nghiệm thu. |
| `docs/BAO_CAO_GIAI_DOAN_1.md` | Tạo | Báo cáo này. |

Ngoài source: đã lưu khóa `ConnectionStrings:DefaultConnection` vào User Secrets của tài khoản Windows phát triển. `bin`/`obj` chứa kết quả restore/build; log HTTP thử nghiệm ở `obj/phase1-http.*.log` được loại khỏi quản lý source.

## Lệnh đã chạy

Các lệnh dưới đây được chạy tại thư mục dự án, trừ thao tác đọc tệp yêu cầu đính kèm. Kiểm kê dùng `rg --files`, `Get-ChildItem`, `Get-Content`, kiểm tra dịch vụ dùng `Get-Service` và đọc registry tên instance.

```powershell
dotnet --info
dotnet nuget locals all --list
dotnet nuget list source
dotnet tool list --local
git status --short
dotnet build QuanLyKhoKCN.csproj --no-restore --nologo

sqlcmd -S '.\SQLEXPRESS' -E -C -d master -l 5 -b -W -s '|' -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS ServerName, CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS Edition, CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS ProductVersion; SELECT name, state_desc, compatibility_level FROM sys.databases WHERE name = N'QuanLyKhoKCN';"

dotnet restore QuanLyKhoKCN.csproj --source https://api.nuget.org/v3/index.json --disable-parallel --nologo
dotnet restore QuanLyKhoKCN.csproj --locked-mode --source https://api.nuget.org/v3/index.json --nologo
dotnet tool restore
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Server=.\SQLEXPRESS;Database=QuanLyKhoKCN;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5' --project QuanLyKhoKCN.csproj
dotnet build QuanLyKhoKCN.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet ef --version
dotnet list QuanLyKhoKCN.csproj package --no-restore
dotnet list QuanLyKhoKCN.csproj package --vulnerable --include-transitive --no-restore --source https://api.nuget.org/v3/index.json

dotnet run --project QuanLyKhoKCN.csproj --configuration Release --no-build --launch-profile http -- --check-database
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --check-database
```

Các trường hợp cấu hình lỗi được gọi trực tiếp trên DLL Release với môi trường Production và biến `ConnectionStrings__DefaultConnection` tạm trong tiến trình; sau đó phục hồi môi trường ban đầu. Trường hợp database `master` hiện có và server không khả dụng dùng tham số cấu hình tạm thời trên dòng lệnh; không thay đổi User Secrets.

Kiểm tra HTTP: khởi động DLL Release bằng `Start-Process -WindowStyle Hidden` với `--environment Development --urls http://127.0.0.1:5197`, gửi `Invoke-WebRequest` tới các URL trong bảng dưới, rồi dừng đúng tiến trình vừa tạo trong khối `finally`. Không để lại server chạy nền.

## Kiểm thử

| Kiểm tra | Kết quả |
| --- | --- |
| Build Debug ban đầu | Thành công, 0 warning, 0 error. |
| Restore NuGet | Thành công, các package trực tiếp đều `10.0.15`. |
| Restore lại với `--locked-mode` | Thành công, dependency khớp lock file. |
| Restore EF CLI và `dotnet ef --version` | Thành công, `10.0.15`. |
| Build Release với `--warnaserror` | Thành công, 0 warning, 0 error. |
| Cảnh báo lỗ hổng package, gồm dependency gián tiếp | NuGet không báo package có lỗ hổng tại thời điểm kiểm tra; kết quả phụ thuộc nguồn advisory hiện tại. |
| SQL Express bằng `sqlcmd`, chỉ đọc | Thành công; xác nhận tên/phiên bản server và database đích chưa có. |
| User Secrets Development qua DLL | SQL kết nối thành công; mã thoát `2` do database đích chưa tồn tại. |
| Kết nối database `master` bằng cấu hình tạm, chỉ `SELECT` | Thành công, mã thoát `0`. |
| Thiếu DefaultConnection | Thông báo cấu hình thiếu, mã thoát `1`. |
| Chuỗi kết nối sai định dạng | Thông báo không hợp lệ, mã thoát `1`, không in chuỗi. |
| Thiếu tên Database | Thông báo phải có Server/Database, mã thoát `1`. |
| Server không khả dụng (`tcp:127.0.0.1,1`) | Thông báo lỗi kết nối được xử lý, mã thoát `1`, không thay đổi dữ liệu. |
| `GET /` | HTTP `200`, có nội dung QuanLyKhoKCN. |
| `GET /Home/Privacy` | HTTP `200`, nội dung trang hiện có. |
| `GET /lib/bootstrap/dist/css/bootstrap.min.css` | HTTP `200`, có nội dung Bootstrap. |
| `GET /does-not-exist` | HTTP `404` như dự kiến. |

## Lỗi gặp và cách xử lý

1. `git status --short` báo `not a git repository`: hiện trạng ban đầu, không tự tạo Git repository.
2. Restore NuGet/tool trong sandbox bị chặn socket tới `api.nuget.org:443`: đã chạy lại bằng quyền truy cập được cấp, restore thành công.
3. `sqlcmd` trong tài khoản sandbox báo lỗi SSL/security package: đã chạy lại trong tài khoản Windows phát triển, kết nối thành công, không sửa dịch vụ SQL.
4. `dotnet ef --version` trong sandbox không tìm thấy tool do dùng hồ sơ người dùng khác: kiểm tra lại trong tài khoản đã restore tool, thành công.
5. Lần kiểm tra HTTP trong sandbox gặp lỗi giải mã Data Protection (DPAPI) và quyền Windows Event Log: chạy lại bằng tài khoản phát triển, toàn bộ kiểm tra HTTP đạt. Không đổi cơ chế mã hóa khóa hay tắt bảo vệ trong ứng dụng.
6. `dotnet run ... --check-database` báo database chưa có và CLI trả `1`; gọi DLL trực tiếp xác nhận mã ứng dụng là `2`. Các mã trong README/bảng kiểm thử dùng cách gọi DLL trực tiếp.
7. Khi thử HTTP riêng trên cổng `5197`, middleware HTTPS của mẫu ban đầu ghi cảnh báo không xác định được cổng HTTPS để redirect. Kiểm tra HTTP vẫn đạt; chưa kiểm tra chứng chỉ HTTPS. Profile HTTPS sẵn có được giữ nguyên.

Không có lỗi build còn tồn tại. Lỗi quyền sandbox nêu trên thuộc môi trường chạy kiểm tra, đã có kết quả chạy thành công trong tài khoản Windows phát triển.

## Phần việc tiếp theo

- Database đích, DbContext, entity và migration chưa được tạo: thuộc giai đoạn 2. Chưa thể kiểm thử nghiệp vụ kho khi chưa có schema/module.
- Identity mới có dependency, chưa đăng ký store hay triển khai đăng nhập: thuộc giai đoạn 3.
- Giao diện mẫu và các module nghiệp vụ chưa thay đổi: triển khai theo kế hoạch sau khi được xác nhận.
- Chưa cài thư viện báo cáo/QR hoặc tạo dữ liệu mẫu; chọn và bổ sung đúng giai đoạn sử dụng.

**Dừng tại đây và chờ người dùng xác nhận trước khi tiếp tục giai đoạn 2.**
