# Báo cáo giai đoạn 2

Ngày hoàn tất: **11/11/2026** (Asia/Saigon). Phạm vi: entity, DbContext, schema, migration và kiểm thử tầng dữ liệu. Chưa triển khai giai đoạn 3.

## Kết quả triển khai

- Kiểm tra lại source/cấu hình và SQL Server trước thay đổi; database `QuanLyKhoKCN` chưa tồn tại. Không có dữ liệu/schema cũ cần chuyển đổi hoặc ghi đè.
- Thiết kế đủ các bảng được yêu cầu và bổ sung `BoPhan`; kế thừa ASP.NET Core Identity để tạo 7 bảng Identity tiêu chuẩn.
- Đăng ký `ApplicationDbContext` trong DI, SQL Server provider và tùy chọn định giá bình quân di động; không thêm mật khẩu/chuỗi kết nối nhạy cảm vào source.
- Số lượng `decimal(18,3)`, đơn giá `decimal(18,4)`, giá trị `decimal(28,4)`; các tổng/chênh lệch phù hợp được SQL tính persisted.
- 16 bảng nghiệp vụ có `rowversion`. Lịch sử và nhật ký được chặn sửa/xóa qua SaveChanges của DbContext.
- Sinh migration và SQL idempotent, rà soát trước khi áp dụng. Giảm độ dài khóa Identity về 128 ký tự trong quá trình rà soát, khi migration còn chưa áp dụng; không dùng `--force` để gỡ migration.
- Kiểm tra lại database chưa tồn tại ngay trước áp dụng, rồi tạo database và áp dụng `20261110181013_InitialWarehouseSchema` thành công.

Schema thực tế đã đối chiếu: **26 bảng** (18 nghiệp vụ + 7 Identity + migration history), **48 FK**, **48 CHECK**, **16 rowversion**. Không có FK/CHECK bị tắt hoặc không trusted; khóa chính ghép lớn nhất **768 byte**.

SQL đã rà soát: `Data/Sql/InitialWarehouseSchema.sql`.

SHA-256: `00D709474CC31CB8A092C0A1A7A84A212FADB556B2506AA9CD936DAD2B716250`.

Script UP chỉ tạo schema/chỉ mục và thêm migration history; không có thao tác xóa/sửa dữ liệu nghiệp vụ. `Down` tiêu chuẩn có xóa bảng, nhưng **không được chạy**. Không tự cập nhật database khi ứng dụng khởi động.

## Tệp đã sửa

| Tệp | Thay đổi |
| --- | --- |
| `Program.cs` | Đăng ký tầng dữ liệu qua `AddWarehouseData`. |
| `appsettings.json` | Thêm cấu hình định giá, giữ kết nối rỗng trong source. |
| `QuanLyKhoKCN.csproj` | Loại source/output của project kiểm thử khỏi compile/content của web project. |
| `README.md` | Cập nhật trạng thái, hướng dẫn schema/migration/kiểm thử và kết nối. |
| `docs/KE_HOACH_TRIEN_KHAI.md` | Cập nhật tiến độ và điểm dừng sau giai đoạn 2. |

## Tệp đã tạo

- `Models/Entities/Entity.cs`, `ApplicationUser.cs`, `TrangThai.cs`.
- 18 entity nghiệp vụ trong `Models/Entities`: `DanhMuc.cs`, `DonViTinh.cs`, `BoPhan.cs`, `Kho.cs`, `ViTriKho.cs`, `NhaCungCap.cs`, `SanPham.cs`, `TonKho.cs`, `PhieuNhap.cs`, `ChiTietPhieuNhap.cs`, `PhieuXuat.cs`, `ChiTietPhieuXuat.cs`, `YeuCauCapPhat.cs`, `ChiTietYeuCau.cs`, `KiemKe.cs`, `ChiTietKiemKe.cs`, `LichSuKho.cs`, `NhatKyHoatDong.cs`.
- `Data/ApplicationDbContext.cs`, `Data/DependencyInjection.cs`, `Data/InventoryOptions.cs`.
- `Data/Configurations/ConfigurationHelpers.cs`, `MasterDataConfiguration.cs`, `DocumentConfiguration.cs`, `RequestAndCountConfiguration.cs`, `InventoryConfiguration.cs`.
- `Data/Migrations/20261110181013_InitialWarehouseSchema.cs`, file `.Designer.cs` tương ứng và `ApplicationDbContextModelSnapshot.cs`.
- `Data/Sql/InitialWarehouseSchema.sql`.
- `scripts/Review-InitialMigration.ps1`.
- `tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj`, `Program.cs`, `TestData.cs`, `packages.lock.json`.
- `docs/THIET_KE_DATABASE.md`, `docs/BAO_CAO_GIAI_DOAN_2.md`.

Các tệp `bin`/`obj` là kết quả build và log thử nghiệm, đã được loại khỏi quản lý source. Không thay đổi controller, view hoặc thư viện frontend hiện có.

## Lệnh chính đã chạy

```powershell
dotnet --version
dotnet build QuanLyKhoKCN.csproj --configuration Release --no-restore --nologo --warnaserror

dotnet ef migrations add InitialWarehouseSchema --project QuanLyKhoKCN.csproj --output-dir Data/Migrations --configuration Release --no-build -- --environment Development
dotnet ef migrations remove --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development
# Lệnh remove ở trên chỉ dùng cho bản chưa áp dụng trong lúc chỉnh khóa Identity.
# Sau đó build và chạy lại migrations add để có migration cuối cùng.

dotnet restore tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj --source https://api.nuget.org/v3/index.json --nologo
dotnet restore tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj --locked-mode --source https://api.nuget.org/v3/index.json --nologo
dotnet build tests/QuanLyKhoKCN.DatabaseTests/QuanLyKhoKCN.DatabaseTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.DatabaseTests/bin/Release/net10.0/QuanLyKhoKCN.DatabaseTests.dll --model-only

dotnet ef migrations script --idempotent --project QuanLyKhoKCN.csproj --output Data/Sql/InitialWarehouseSchema.sql --configuration Release --no-build -- --environment Development
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Review-InitialMigration.ps1

dotnet ef database update --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development --Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command=Warning

dotnet tests/QuanLyKhoKCN.DatabaseTests/bin/Release/net10.0/QuanLyKhoKCN.DatabaseTests.dll --database
dotnet ef migrations has-pending-model-changes --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --check-database

sqlcmd -S '.\SQLEXPRESS' -E -C -d QuanLyKhoKCN -l 5 -b -i Data/Sql/InitialWarehouseSchema.sql
```

Đã dùng `sqlcmd` với truy vấn SELECT để kiểm tra database chưa tồn tại, collation có sẵn, tài khoản Windows đủ quyền; ngay trước cập nhật có điều kiện `THROW` để dừng nếu database đã xuất hiện. Sau migration, truy vấn `sys.tables`, `sys.foreign_keys`, `sys.check_constraints`, `sys.columns`, thông tin kích thước khóa và migration history để đối chiếu schema thực tế. Kiểm thử đếm bản ghi thực tế từng bảng trước/sau bằng `COUNT_BIG`.

Smoke test web dùng `Start-Process -WindowStyle Hidden` trên `http://127.0.0.1:5197`, `Invoke-WebRequest` rồi dừng đúng tiến trình trong `finally`. Log ở `obj/phase2-http.*.log`; không để web server chạy nền sau thử nghiệm.

## Kết quả kiểm thử

Build web và project kiểm thử Release với `--warnaserror`: **0 warning, 0 error**. Đây là project console kiểm thử, chạy trực tiếp DLL; không phải bộ xUnit/vstest và không cần cài test framework.

**20 kiểm tra đạt**:

1. Model có đúng 25 entity/bảng; rowversion, precision, FK không shadow và hành vi xóa đúng thiết kế.
2. Cột tính tiền, giá trị tồn, chênh lệch kiểm kê và giá trị biến động đúng; GUID quét được sinh.
3. Mã sản phẩm trùng (khác hoa/thường) bị unique index từ chối.
4. Tồn âm bị CHECK từ chối.
5. Bản tồn trùng sản phẩm/vị trí bị từ chối.
6. Chi tiết nhập số lượng 0 bị từ chối.
7. Vị trí khác kho với phiếu nhập bị FK từ chối.
8. Phiếu xác nhận thiếu người/thời gian bị từ chối.
9. Duyệt vượt số đề nghị bị từ chối.
10. Bộ đếm đã cấp vượt số duyệt bị từ chối.
11. Phiếu xuất từ yêu cầu sai kho/bộ phận bị từ chối.
12. Biến động lặp trên cùng dòng chứng từ bị unique index từ chối.
13. Biến động không có chứng từ nguồn bị từ chối.
14. Lịch sử sai sản phẩm/vị trí so với dòng nguồn bị từ chối.
15. JSON nhật ký sai định dạng bị từ chối.
16. DbContext chặn sửa lịch sử.
17. DbContext chặn xóa lịch sử.
18. DbContext chặn sửa và xóa nhật ký.
19. Hai context đọc cùng phiên bản tồn kho: bản cập nhật sau dùng rowversion cũ bị `DbUpdateConcurrencyException`; không ghi đè cập nhật trước.
20. Số bản ghi của mọi bảng trước/sau bộ thử nghiệm bằng nhau nhờ rollback.

Các kiểm tra bổ sung:

| Kiểm tra | Kết quả |
| --- | --- |
| Migration update | Thành công; đúng một bản ghi migration ban đầu. |
| Restore web/test bằng `--locked-mode` | Thành công, dependency khớp các lock file. |
| Script idempotent chạy lại | Thành công, không tạo lặp schema/migration. |
| EF pending model | Không có thay đổi model chưa được migration ghi nhận. |
| Lệnh kiểm tra kết nối | Server/database đều thành công, mã thoát `0`. |
| Startup MVC với DbContext và Inventory options | Thành công, trang chủ HTTP `200`. |
| Bootstrap CSS | HTTP `200`. |
| FK/CHECK thực tế | Đủ số lượng, tất cả được bật/trusted. |
| Tài khoản/dữ liệu nghiệp vụ sau kiểm thử | **0 bản ghi**; chỉ có bản ghi migration history. |

Các test kiểm chứng schema và tầng lưu trữ, chưa kiểm chứng service xác nhận nhập/xuất/cấp phát vì các service đó thuộc giai đoạn 5–6. Cơ chế rowversion đã được thử bằng hai context có phiên bản dữ liệu cũ; không gọi đây là kiểm thử đầy đủ nhiều phiếu xuất đồng thời.

## Lỗi đã gặp và xử lý

- Restore trong sandbox bị chặn socket NuGet (`NU1301`): chạy lại bằng quyền truy cập được cấp, restore thành công.
- Lần build đầu của project kiểm thử có hai lỗi dùng API/namespace EF và cảnh báo SQL động: đã sửa dùng `BaseType`, bổ sung namespace transaction và quote tên bảng từ model bằng `SqlCommandBuilder.QuoteIdentifier`; build lại đạt với warnings-as-errors. Không tắt analyzer.
- Script PowerShell ban đầu bị Execution Policy chặn và Windows PowerShell 5 đọc UTF-8 không BOM sai: lưu script UTF-8 có BOM, chạy trong tiến trình riêng với policy theo lệnh nêu trên; không thay đổi policy máy. Script rà soát cuối cùng đạt.
- Một lệnh rà soát inline có lỗi cú pháp PowerShell: chuyển thành script `.ps1` đã kiểm chứng để dùng lại.
- HTTP-only smoke test vẫn có cảnh báo không xác định được cổng HTTPS từ pipeline mẫu ban đầu; HTTP hoạt động. Chưa kiểm thử chứng chỉ/profile HTTPS.

Không còn lỗi build hoặc migration chưa xử lý.

## Phạm vi còn lại

Thiết kế và những quy tắc cần triển khai ở service được ghi rõ trong [THIET_KE_DATABASE.md](THIET_KE_DATABASE.md). CHECK/FK không tự thực hiện nghiệp vụ xác nhận phiếu, tính bình quân, cập nhật tồn/bộ đếm, phê duyệt hoặc phân quyền. Các phần này vẫn thuộc giai đoạn tương ứng trong kế hoạch.

Giai đoạn 3 tiếp theo: cấu hình Identity store/role, đăng nhập/đăng xuất, đổi mật khẩu, quản lý tài khoản và giao diện quản trị tiếng Việt. **Dừng sau giai đoạn 2, chờ người dùng xác nhận trước khi tiếp tục.**
