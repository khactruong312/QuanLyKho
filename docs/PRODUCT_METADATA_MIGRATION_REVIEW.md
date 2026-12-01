# Kiểm tra lỗi schema sản phẩm

## Kết quả kiểm tra ngày 12/11/2026

- DbContext: `QuanLyKhoKCN.Data.ApplicationDbContext`, đăng ký tại `Data/DependencyInjection.cs` bằng `UseSqlServer` và khóa `ConnectionStrings:DefaultConnection`.
- Profile HTTP/HTTPS dùng Development. Cấu hình được kiểm tra lấy kết nối từ Development User Secrets; không ghi chuỗi kết nối hoặc thông tin xác thực vào báo cáo.
- Kết nối chỉ đọc trả về server `truongnk\SQLEXPRESS`, database `QuanLyKhoKCN`, bảng `dbo.SanPham`.
- `__EFMigrationsHistory` chỉ có `20261110181013_InitialWarehouseSchema` (EF 10.0.15).
- Migration cần áp dụng đã tồn tại: `20261111173241_ProductMetadata`.
- EF báo `No changes have been made to the model since the last migration.` Không cần migration mới.
- Bảng hiện có 12 cột cũ và thiếu đúng 13 cột bên dưới. Đây là migration chưa áp dụng, không phải migration rỗng hay snapshot bị lệch.
- Nguyên nhân triển khai: mã mới đã được build/chạy trong khi migration vẫn chờ duyệt theo yêu cầu trước đó. `ToListAsync` thực thi SELECT chứa các cột mới nên SQL Server từ chối. Đổi phân trang hoặc bỏ thuộc tính khỏi model không giải quyết việc lưu các trường mới.
- Số dòng tại thời điểm kiểm tra: SanPham=0, Kho=0, ViTriKho=0, PhieuNhap=0, PhieuXuat=0, TonKho=0. Cần xác nhận đúng database này trước khi cập nhật nếu người dùng kỳ vọng đang có dữ liệu.
- Không tìm thấy bản backup full trong lịch sử `msdb` cho database này. Điều này không chứng minh không tồn tại file backup ở nơi khác; hiện chưa xác nhận được backup có thể dùng.

## Các cột thiếu và cách xử lý dữ liệu cũ

| Cột | Kiểu SQL | Nullable / giá trị cho bản ghi cũ |
|---|---|---|
| Barcode | nvarchar(100), Vietnamese_100_CI_AS | NULL |
| DiemDatHangLai | decimal(18,3) | NULL |
| HangSanXuat | nvarchar(200) | NULL |
| KhoMacDinhId | int | NULL |
| MoTa | nvarchar(4000) | NULL |
| ModelNhaSanXuat | nvarchar(100) | NULL |
| QuyCach | nvarchar(2000) | NULL |
| TenTepAnh | nvarchar(80) | NULL |
| TheoDoiHanSuDung | bit | NOT NULL, DEFAULT 0 |
| TheoDoiLo | bit | NOT NULL, DEFAULT 0 |
| TheoDoiSerial | bit | NOT NULL, DEFAULT 0 |
| TonKhoToiDa | decimal(18,3) | NULL |
| ViTriMacDinhId | int | NULL |

## Rà soát migration tiến lên

File `Data/Sql/ProductMetadata.review.sql` được EF sinh từ migration ban đầu tới ProductMetadata, chưa thực thi.

- 13 lệnh ALTER TABLE ADD, không ALTER COLUMN, DROP, DELETE hoặc TRUNCATE.
- Ba index mới; Barcode có unique index lọc `IS NOT NULL`, cho phép các bản ghi cũ cùng có Barcode NULL.
- Ba CHECK: điểm đặt hàng không âm; điểm đặt hàng không vượt tồn tối đa khi cả hai có giá trị; tồn tối đa không nhỏ hơn tồn tối thiểu.
- Hai FK tùy chọn: KhoMacDinhId → Kho.Id; ViTriMacDinhId → ViTriKho.Id. Hai PK đích đã tồn tại, không cascade delete, cột mới NULL nên không tạo liên kết giả cho dữ liệu cũ.
- ViTriKho đã có FK tới Kho và unique key (Id, KhoId). Hai FK mới độc lập chỉ bảo đảm bản ghi đích tồn tại; điều kiện vị trí thuộc kho được ProductCatalogService kiểm tra khi lưu. Migration hiện tại không thêm ràng buộc kép cho điều kiện này.
- Script có transaction và thao tác ghi migration history chuẩn do EF sinh. Không sửa history bằng tay.
- Phần Down trong mã migration có DROP các cột mới để rollback; không chạy Down vì sẽ làm mất metadata đã lưu sau nâng cấp.
- ALTER TABLE cần khóa schema, nên tạm dừng truy cập/ghi dữ liệu trong lúc áp dụng.

## Kế hoạch sau khi được xác nhận

1. Xác nhận target ở trên, dừng tiến trình website đang phục vụ và chạy lại script kiểm tra chỉ đọc để chốt số dòng trước cập nhật.
2. Chạy `Data/Sql/BackupBeforeProductMetadata.sql` trên đúng SQL instance: full COPY_ONLY, CHECKSUM, tên file mới; chạy RESTORE VERIFYONLY WITH CHECKSUM. Lưu đường dẫn backup. VERIFYONLY là kiểm tra khả năng đọc/cấu trúc backup, không thay thế thử restore riêng.
3. Chỉ khi backup thành công mới áp dụng đúng migration ProductMetadata bằng EF, không chạy song song cả script SQL và database update.
4. Chạy build, xác minh history/13 cột/FK/index, đối chiếu số dòng cũ và khởi động lại ứng dụng.
5. Kiểm tra /Products, Create, Edit và các trang nhập/xuất/tồn; kiểm thử ghi/đọc metadata, validation, ảnh và QR trên môi trường kiểm thử cô lập. Không tạo dữ liệu nghiệp vụ giả trong database người dùng nếu chưa được phép.

```powershell
# Chỉ đọc, có thể chạy trước khi duyệt
powershell -NoProfile -File scripts\Inspect-ProductSchema.ps1
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef migrations has-pending-model-changes --context ApplicationDbContext --configuration Release --no-build
dotnet ef migrations script 20261110181013_InitialWarehouseSchema 20261111173241_ProductMetadata --context ApplicationDbContext --configuration Release --no-build --output Data\Sql\ProductMetadata.review.sql

# CHỈ SAU KHI ĐƯỢC DUYỆT VÀ BACKUP ĐÃ KIỂM TRA
dotnet ef database update 20261111173241_ProductMetadata --context ApplicationDbContext --configuration Release
dotnet build QuanLyKhoKCN.csproj -c Release --no-restore --warnaserror
dotnet run --project QuanLyKhoKCN.csproj -c Release --no-build --launch-profile http
```

## Đã thực hiện trong lần kiểm tra này

Ban đầu chỉ đọc database, sinh SQL script và chờ duyệt. Sau khi người dùng xác nhận, đã thực hiện:

- Backup full COPY_ONLY có CHECKSUM và RESTORE VERIFYONLY thành công.
- File backup: `C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\QuanLyKhoKCN_before_ProductMetadata_F7EF526C-48D9-4CC1-877B-A917BB338BC0.bak`.
- Đã áp dụng `20261111173241_ProductMetadata` bằng EF Core; history có đủ hai migration, danh sách cột thiếu rỗng.
- Số dòng SanPham/Kho/ViTriKho/PhieuNhap/PhieuXuat/TonKho sau cập nhật vẫn là 0, bằng trước cập nhật.
- Build Release thành công, 0 cảnh báo, 0 lỗi.
- Cổng 5161 có tiến trình website đang lắng nghe; lần khởi động thêm không thành công vì cổng đã được sử dụng.
- Lệnh chạy lại CatalogTests chưa được thực hiện: hệ thống duyệt lệnh tự động hết hạn mức nên không hoàn tất approval review. Chưa xác minh lại các luồng HTTP tạo/sửa và nhập/xuất sau lần áp dụng này; không coi kiểm tra schema là kiểm tra hoàn chỉnh website.
