# QuanLyKhoKCN

Hệ thống quản lý kho vật tư – sản phẩm khu công nghiệp, phát triển trên dự án ASP.NET Core MVC hiện có.

**Trạng thái:** đã triển khai giai đoạn 1–6, gồm **yêu cầu cấp phát** (Admin đóng được yêu cầu chưa xuất đủ), **kiểm kê** và **thẻ kho**; giai đoạn 7 đã có **báo cáo nhập–xuất–tồn**, **quét mã trong phiếu** và trang **In & Quét Barcode/QR** (tra nhanh một mã, in tem hàng loạt; cần thử với máy quét thật); giai đoạn 8 đã có **trang tra cứu nhật ký**, lần **kiểm tra, sửa lỗi bảo mật** đầu tiên và **script sao lưu tự động**; ngoài ra có [nhập sản phẩm và tồn đầu kỳ từ Excel](docs/NHAP_EXCEL.md) và [lệnh xóa dữ liệu thử để bắt đầu dùng thật](docs/BAT_DAU_DUNG_THAT.md); trang **Hướng dẫn sử dụng** nằm ngay trong web (`/Guide`, mục cuối menu): mỗi vai trò một bản, in được để phát cho người mới. Font chữ và biểu tượng nằm sẵn trong web (`wwwroot/lib/fonts`), nên web chạy trong mạng nội bộ không cần Internet. Xem [việc bắt buộc trước khi triển khai](docs/BAO_MAT.md). Ngày 09/12/2026 thêm [chuyển kho và hủy phiếu đã xác nhận](docs/CHUYEN_KHO_VA_HUY_PHIEU.md), rồi thêm trang [Cần đặt hàng và nút Xuất Excel ở các danh sách](docs/CAN_DAT_HANG_VA_XUAT_EXCEL.md) (không cần migration), rồi [chuông thông báo và báo cáo tiêu hao theo bộ phận](docs/THONG_BAO_VA_TIEU_HAO.md), rồi [chốt sổ tháng và bản in yêu cầu cấp phát](docs/CHOT_SO_VA_IN_YEU_CAU.md); ngày 10/12/2026 sửa [trang tổng quan](docs/TRANG_TONG_QUAN.md) (việc cần làm, số liệu khớp báo cáo, yêu cầu của nhân viên), rồi làm lại [menu bên trái](docs/MENU.md) (chia nhóm, không đánh số, có mục con, ô tìm chức năng, nút thu gọn), rồi thêm [trả hàng](docs/TRA_HANG.md) (bộ phận trả lại vật tư thừa, trả nhà cung cấp hàng lỗi; cần migration), rồi thêm [phân quyền](docs/DANG_NHAP_VA_PHAN_QUYEN.md#phân-quyền) (Quản trị viên tạo vai trò mới và tích quyền cho từng vai trò; quyền mới có hiệu lực ngay; không cần migration); ngày 11/12/2026 thêm [hiệu ứng chuyển động](docs/HIEU_UNG_CHUYEN_DONG.md) (chuyển trang mượt, nội dung hiện dần, nút Lên đầu trang, parallax ở trang đăng nhập; chỉ CSS và site.js, không thêm thư viện), rồi làm lại trang [Đổi mật khẩu](docs/DANG_NHAP_VA_PHAN_QUYEN.md#mật-khẩu-và-phiên) (hai cột, Hiện/Ẩn cả ba ô, thanh độ mạnh mật khẩu). Schema gồm migration ban đầu, ProductMetadata, SupplyRequestClose (06/12/2026), DocumentCancelAndTransfer, NotificationSeen và MonthClose (09/12/2026), ReturnDocuments (10/12/2026). Ngày 11/12/2026: tổng cộng 185 nhóm kiểm thử đạt (nhập/xuất/tồn/cấp phát/kiểm kê/thẻ kho/báo cáo/quét mã/in tem/nhật ký/sao lưu/nhập Excel/xóa dữ liệu thử/hủy phiếu/chuyển kho/trả hàng/cần đặt hàng/xuất Excel/thông báo/tiêu hao/chốt sổ/in yêu cầu/tổng quan/vai trò tự tạo 105, danh mục 34, Identity, giao diện chung, phân quyền và chuyển động 46).

## Môi trường

- .NET SDK 10; máy đã kiểm tra có SDK `10.0.403`, runtime `10.0.15`. Máy chạy web cần **runtime ASP.NET Core `10.0.16` trở lên** (bản vá lỗi bảo mật CVE-2026-136581, phát hành 08/12/2026): cài .NET SDK `10.0.405` hoặc ASP.NET Core Runtime `10.0.16`; web tự dùng bản vá mới nhất đã cài khi khởi động lại.
- SQL Server Express; instance cục bộ đã kiểm tra: `.\SQLEXPRESS` (SQL Server 2022).
- Ba package trực tiếp cùng phiên bản `10.0.16` (nâng từ `10.0.15` ngày 10/12/2026 để vá CVE-2026-136581): `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`.
- EF CLI `10.0.16` được khai báo trong `.config/dotnet-tools.json`, không phụ thuộc bản công cụ global.
- Bootstrap `5.3.3`, jQuery `3.7.1` và thư viện validation có sẵn trong `wwwroot/lib`.

## Khôi phục và build

Chạy PowerShell tại thư mục dự án:

```powershell
dotnet restore QuanLyKhoKCN.csproj --locked-mode
dotnet tool restore
dotnet build QuanLyKhoKCN.csproj --configuration Release --no-restore --warnaserror
dotnet ef --version
```

`packages.lock.json` lưu cả phiên bản dependency gián tiếp. Khi chủ động nâng package, cần cập nhật lock file và kiểm tra lại build.

## Cấu hình SQL Server

`appsettings.json` chỉ khai báo khóa `ConnectionStrings:DefaultConnection` rỗng. Ứng dụng sử dụng configuration provider mặc định của ASP.NET Core: User Secrets trong Development, hoặc biến môi trường `ConnectionStrings__DefaultConnection` khi triển khai.

Có thể dùng tệp `.env`: chép `.env.example` thành `.env` ở thư mục gốc rồi sửa kết nối. Khi khởi động, ứng dụng đọc `.env` trong thư mục đang chạy lệnh. Thứ tự ưu tiên (trừ tham số dòng lệnh): biến môi trường có sẵn → `.env` → User Secrets → `appsettings`. `.env` không ghi đè biến có sẵn để ứng dụng do bộ kiểm thử khởi động luôn dùng database tạm. Git bỏ qua `.env`; không đưa tệp này lên Git.

Trên máy hiện tại, kết nối sau đã được lưu vào User Secrets của tài khoản Windows đang phát triển. Nếu dùng tài khoản/máy khác, cấu hình lại:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=QuanLyKhoKCN;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5" --project QuanLyKhoKCN.csproj
```

Lệnh mẫu dùng Windows Authentication, không có tài khoản SQL hay mật khẩu. User Secrets nằm ngoài source và chỉ dành cho Development; dữ liệu trong kho secrets không được mã hóa. `TrustServerCertificate=True` dùng cho SQL Server cục bộ với chứng chỉ tự ký. Khi triển khai, cung cấp kết nối bằng môi trường/kho bí mật, dùng chứng chỉ TLS hợp lệ và `TrustServerCertificate=False`.

Không đưa chuỗi kết nối có thông tin xác thực vào source, `launchSettings.json`, log hoặc tài liệu. Không chạy `dotnet user-secrets list` để chép secrets vào báo cáo.

## Kiểm tra kết nối chỉ đọc

Sau khi build Release:

```powershell
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --check-database
$LASTEXITCODE
```

Chế độ này đọc cùng cấu hình với ứng dụng, kết nối `master`, kiểm tra tên database bằng truy vấn tham số hóa và thử `SELECT 1` trong database đích nếu có. Lệnh kết thúc trước khi khởi động web server, không ghi chuỗi kết nối ra log và không tạo database/bảng, seed hay chạy migration.

| Mã thoát khi gọi DLL trực tiếp | Ý nghĩa |
| --- | --- |
| `0` | Kết nối được máy chủ và database đích. |
| `1` | Thiếu/sai cấu hình hoặc lỗi kết nối/quyền truy cập. |
| `2` | Kết nối được máy chủ, nhưng database đích chưa tồn tại hoặc chưa được tài khoản nhìn thấy. |

**Kết quả sau giai đoạn 2 trên máy hiện tại:** kết nối SQL Server và database `QuanLyKhoKCN` thành công, mã thoát `0`. Database có 18 bảng nghiệp vụ, 7 bảng Identity và 1 bảng migration history; chưa có tài khoản hoặc dữ liệu nghiệp vụ.

Có thể chạy `dotnet run --launch-profile http -- --check-database` để xem thông báo, nhưng CLI `dotnet run` trên môi trường đã kiểm tra trả `1` khi ứng dụng kết thúc khác `0`. Dùng lệnh gọi DLL trực tiếp ở trên nếu cần phân biệt mã `1` và `2` trong script.

Chạy trong tài khoản Windows có quyền SQL Server. Một tài khoản sandbox/dịch vụ khác không tự có quyền Windows Authentication hoặc quyền giải mã khóa Data Protection của tài khoản phát triển.

## Chạy ứng dụng MVC

```powershell
dotnet run --project QuanLyKhoKCN.csproj --launch-profile http
```

Mở `http://localhost:5161`. Hệ thống chuyển người chưa đăng nhập tới trang đăng nhập. Profile `https` có sẵn tại `https://localhost:7284` nếu môi trường đã tin cậy chứng chỉ development.

DbContext và Identity đã được đăng ký trong DI; cấu hình kết nối và phương pháp định giá được kiểm tra khi khởi động. Trang tổng quan lấy số liệu từ database theo quyền tài khoản. Ứng dụng không tự tạo/cập nhật schema hoặc tạo Admin khi khởi động.

Trước lần đăng nhập đầu tiên, chạy lệnh sau trong terminal tương tác để tự đặt thông tin Admin và mật khẩu nhập ẩn:

```powershell
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --initialize-identity
```

Không có tên đăng nhập/mật khẩu mặc định. Hướng dẫn chi tiết: [Đăng nhập, phân quyền và khởi tạo Admin](docs/DANG_NHAP_VA_PHAN_QUYEN.md).

## Database và migration

- DbContext: `Data/ApplicationDbContext.cs`, kế thừa `IdentityDbContext<ApplicationUser>`.
- Entity: `Models/Entities`; ánh xạ/ràng buộc: `Data/Configurations`.
- Migration đã áp dụng: `20261110181013_InitialWarehouseSchema` trong `Data/Migrations`.
- SQL để rà soát: `Data/Sql/InitialWarehouseSchema.sql` (idempotent, không tự tạo database).
- Nhập/xuất đã dùng bình quân di động theo sản phẩm/vị trí (`Inventory:ValuationMethod=MovingWeightedAverage`); giá xuất được chốt khi xác nhận.

Để sinh lại SQL và kiểm tra model (không cập nhật database):

```powershell
dotnet ef migrations script --idempotent --project QuanLyKhoKCN.csproj --output Data/Sql/InitialWarehouseSchema.sql -- --environment Development
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Review-InitialMigration.ps1
dotnet ef migrations has-pending-model-changes --project QuanLyKhoKCN.csproj -- --environment Development
```

`ExecutionPolicy Bypass` ở lệnh trên chỉ áp dụng cho tiến trình chạy script rà soát SQL; không thay đổi policy của máy. Script được lưu UTF-8 có BOM để chạy trên Windows PowerShell 5.

Database máy hiện tại đã được cập nhật. Với môi trường khác, phải đọc thiết kế/SQL, kiểm tra schema và dữ liệu hiện có, sao lưu nếu cần, rồi mới áp dụng migration đã duyệt:

```powershell
dotnet ef database update --project QuanLyKhoKCN.csproj -- --environment Development
```

Không dùng migration `Down`/`database update 0` trên database có dữ liệu: migration ban đầu có `Down` xóa các bảng do nó tạo.

## Kiểm thử tầng dữ liệu

Project console kiểm thử không cần thêm test framework. Chạy từ thư mục gốc:

```powershell
dotnet restore tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj --locked-mode
dotnet build tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.DatabaseTests/bin/Release/net10.0/QuanLyKhoKCN.DatabaseTests.dll --model-only
dotnet tests/QuanLyKhoKCN.DatabaseTests/bin/Release/net10.0/QuanLyKhoKCN.DatabaseTests.dll --database
```

`--model-only` không mở kết nối. `--database` lấy kết nối từ User Secrets của assembly ứng dụng hoặc biến môi trường; yêu cầu schema đã được áp dụng, không tự chạy migration. Chỉ chạy trên database phát triển. Mỗi ca SQL được rollback và cuối bộ kiểm thử đối chiếu số bản ghi của toàn bộ bảng. Không lưu tài khoản/dữ liệu mẫu; bộ đếm IDENTITY/rowversion có thể tăng dù transaction đã rollback theo hành vi của SQL Server.

Kết quả đã kiểm chứng ở giai đoạn 2: **20 kiểm tra đạt**, gồm tính toán decimal, mã trùng, tồn âm, FK khác kho, trạng thái xác nhận, giới hạn cấp phát, lịch sử có chứng từ, JSON nhật ký, bảo vệ lịch sử và xung đột rowversion giữa hai context. Kiểm thử nghiệp vụ xác nhận nhập/xuất đồng thời đã bổ sung ở [InventoryTests](tests/QuanLyKhoKCN.InventoryTests/README.md); bộ này cũng kiểm thử nghiệp vụ cấp phát.

## Tài liệu dự án

- [Kiểm tra hiện trạng và kế hoạch 8 giai đoạn](docs/KE_HOACH_TRIEN_KHAI.md).
- [Báo cáo, lệnh đã chạy và kết quả giai đoạn 1](docs/BAO_CAO_GIAI_DOAN_1.md).
- [Thiết kế database và quy tắc sử dụng](docs/THIET_KE_DATABASE.md).
- [Báo cáo, migration và kiểm thử giai đoạn 2](docs/BAO_CAO_GIAI_DOAN_2.md).
- [Đăng nhập, phân quyền và vận hành tài khoản](docs/DANG_NHAP_VA_PHAN_QUYEN.md).
- [Báo cáo và kiểm thử giai đoạn 3](docs/BAO_CAO_GIAI_DOAN_3.md).
- [Hướng dẫn quản lý danh mục, sản phẩm và nhà cung cấp](docs/QUAN_LY_DANH_MUC_SAN_PHAM.md).
- [Báo cáo và kiểm thử giai đoạn 4](docs/BAO_CAO_GIAI_DOAN_4.md).
- [Hướng dẫn nhập kho, xuất kho và tra cứu tồn](docs/NHAP_XUAT_TON_KHO.md).
- [Chuyển kho và hủy phiếu đã xác nhận](docs/CHUYEN_KHO_VA_HUY_PHIEU.md).
- [Trả hàng: bộ phận trả lại, trả nhà cung cấp](docs/TRA_HANG.md).
- [Cần đặt hàng và xuất Excel các danh sách](docs/CAN_DAT_HANG_VA_XUAT_EXCEL.md).
- [Thông báo trong web và báo cáo tiêu hao theo bộ phận](docs/THONG_BAO_VA_TIEU_HAO.md).
- [Chốt sổ tháng và bản in yêu cầu cấp phát](docs/CHOT_SO_VA_IN_YEU_CAU.md).
- [Hướng dẫn yêu cầu cấp phát](docs/YEU_CAU_CAP_PHAT.md).
- [Hướng dẫn kiểm kê kho](docs/KIEM_KE_KHO.md).
- [Hướng dẫn thẻ kho](docs/THE_KHO.md).
- [Hướng dẫn báo cáo nhập–xuất–tồn](docs/BAO_CAO_NHAP_XUAT_TON.md).
- [Hướng dẫn quét mã](docs/QUET_MA.md).
- [Hướng dẫn trang In & Quét Barcode/QR](docs/IN_VA_QUET_MA.md).
- [Hướng dẫn nhật ký hoạt động](docs/NHAT_KY_HOAT_DONG.md).
- [Bảo mật và việc bắt buộc trước khi triển khai](docs/BAO_MAT.md).
- [Sao lưu và khôi phục](docs/SAO_LUU_VA_KHOI_PHUC.md).
- [Bắt đầu dùng thật: xóa dữ liệu dùng thử](docs/BAT_DAU_DUNG_THAT.md).
- [Báo cáo, tệp thay đổi và kiểm thử giai đoạn 5](docs/BAO_CAO_GIAI_DOAN_5.md).

Thiết lập công cụ và secrets dựa trên tài liệu chính thức: [EF Core CLI](https://learn.microsoft.com/en-us/ef/core/cli/dotnet), [ASP.NET Core User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0&tabs=windows).
