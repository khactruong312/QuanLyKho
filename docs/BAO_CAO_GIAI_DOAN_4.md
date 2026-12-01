# Báo cáo giai đoạn 4

Ngày cập nhật: **11/11/2026** (Asia/Saigon). Đã triển khai quản lý sản phẩm, nhà cung cấp, danh mục, đơn vị tính, kho/vị trí và bộ phận. Chưa triển khai giai đoạn 5.

## Kết quả

- Sản phẩm: thêm/sửa/ngừng sử dụng, mã duy nhất, giá tham khảo, tồn tối thiểu, liên kết danh mục/đơn vị/NCC, tìm kiếm/lọc/phân trang và trang chi tiết tồn thực theo vị trí.
- Nhà cung cấp: thông tin liên hệ, mã duy nhất, tìm/lọc/phân trang, ngừng sử dụng, lịch sử phiếu nhập đã xác nhận và xem chi tiết chỉ đọc.
- Danh mục chung: quản lý danh mục, đơn vị tính, kho/vị trí và bộ phận; kiểm tra dữ liệu đang sử dụng trước khi ngừng.
- Admin quản lý toàn bộ; Thủ kho quản lý sản phẩm/NCC và xem danh mục chung; Nhân viên chỉ xem sản phẩm. Kiểm tra quyền ở controller lẫn service và đối chiếu vai trò thật trong SQL.
- Server validation, chống CSRF, giới hạn decimal, chống sửa id/loại danh mục từ form, HTML encoding và rowversion. Lưu thay đổi cùng nhật ký cốt lõi trong transaction Serializable.
- Không sửa số tồn trực tiếp; không đổi đơn vị sau phát sinh; không chuyển vị trí sang kho khác; giữ dữ liệu lịch sử bằng trạng thái ngừng hoạt động.

## Database và kiểm thử

Giữ nguyên migration `20261110181013_InitialWarehouseSchema`. Lệnh EF xác nhận không có thay đổi model. Không tạo migration hoặc thay đổi schema database thật.

| Kiểm tra | Kết quả |
| --- | --- |
| Restore CatalogTests với `--locked-mode` | Thành công |
| Build Release CatalogTests và ứng dụng với `--warnaserror` | 0 cảnh báo, 0 lỗi |
| CatalogTests SQL Server/Kestrel thật | 20 nhóm đạt, exit 0 |
| Hồi quy AuthTests SQL Server/Kestrel thật | 30 nhóm đạt, exit 0 |
| EF `has-pending-model-changes` | Không có thay đổi |
| Truy vấn độc lập database tạm sau kiểm thử | Không còn AuthTests/CatalogTests database |

Kiểm thử dùng database GUID riêng, fixture không được ghi vào database ứng dụng. Khi kiểm tra cuối, database thật có 1 tài khoản; sản phẩm, NCC, danh mục, kho và tồn đều 0. Nhật ký có 5 dòng tại thời điểm kiểm tra, so với 3 dòng ở mốc đầu; ứng dụng thật có thể phát sinh hoạt động trong phiên, không xóa hay phục hồi nhật ký để ép số đếm. Không kết luận toàn bộ bảng nhật ký bất biến.

Các nhóm kiểm thử chi tiết và lệnh chạy: [CatalogTests](../tests/QuanLyKhoKCN.CatalogTests/README.md), [AuthTests](../tests/QuanLyKhoKCN.AuthTests/README.md).

```powershell
dotnet restore tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj --locked-mode --nologo
dotnet build tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.CatalogTests/bin/Release/net10.0/QuanLyKhoKCN.CatalogTests.dll --isolated-database
dotnet build tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.AuthTests/bin/Release/net10.0/QuanLyKhoKCN.AuthTests.dll --isolated-database
dotnet ef migrations has-pending-model-changes --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development
```

## Tệp đã tạo

| Nhóm | Tệp |
| --- | --- |
| View model | `Models/ViewModels/CatalogViewModels.cs`, `PaginationViewModel.cs` |
| Nhập decimal | `Infrastructure/DecimalInputBinder.cs` |
| Service | `Services/CatalogOperations.cs`, `MasterCatalogService.cs`, `ProductCatalogService.cs`, `SupplierCatalogService.cs` |
| Controller | `Controllers/CatalogControllerBase.cs`, `CatalogsController.cs`, `ProductsController.cs`, `SuppliersController.cs` |
| View danh mục | `Views/Catalogs/Index.cshtml`, `Edit.cshtml` |
| View sản phẩm | `Views/Products/Index.cshtml`, `Edit.cshtml`, `Details.cshtml` |
| View NCC | `Views/Suppliers/Index.cshtml`, `Edit.cshtml`, `History.cshtml`, `Receipt.cshtml` |
| Phân trang | `Views/Shared/_CatalogPagination.cshtml` |
| Kiểm thử | `tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj`, `Program.cs`, `IsolatedDatabase.cs`, `packages.lock.json`, `README.md` |
| Tài liệu | `docs/QUAN_LY_DANH_MUC_SAN_PHAM.md`, `docs/BAO_CAO_GIAI_DOAN_4.md` |

## Tệp đã sửa

- `Security/AppPolicies.cs`, `IdentityServiceCollectionExtensions.cs`: policy xem sản phẩm/quản lý danh mục và đăng ký service.
- `Views/_ViewImports.cshtml`, `Views/Shared/_Layout.cshtml`, `Views/Home/Index.cshtml`: import, menu thật theo quyền và liên kết truy cập nhanh.
- `wwwroot/css/site.css`, `wwwroot/js/site.js`: form/bảng/tab responsive và kiểm tra số thập phân phía trình duyệt.
- `tests/QuanLyKhoKCN.AuthTests/AppServer.cs`: helper dùng chung xuất dòng lỗi có tên exception từ ứng dụng con để chẩn đoán.
- `README.md`, `docs/KE_HOACH_TRIEN_KHAI.md`: trạng thái và liên kết tài liệu.

Không thêm NuGet package cho ứng dụng web; không sửa entity/DbContext/migration.

## Lỗi đã xử lý và hạn chế

- Sửa lỗi kiểu trả về khi tìm entity qua API không generic, biểu thức Razor SelectList và cảnh báo capture tham số của validator; build cuối không còn lỗi/cảnh báo.
- SQL Server báo xung đột collation khi ghép mã/tên kho. Đã dùng collation rõ ràng tại các phép ghép trong truy vấn; không thay collation hoặc schema database.
- Kiểm thử tạo trùng mã đồng thời phát hiện deadlock được EF bọc nhiều lớp và SQL đã tự rollback. Đã xử lý lỗi lồng nhau, rollback phù hợp và trả thông báo tải lại thay vì lỗi 500; không retry một phần transaction.
- Restore sandbox bị hạn chế mạng; kiểm tra restore bằng quyền phù hợp đã thành công, lock file được giữ.
- Chưa nghiệm thu hình ảnh trình duyệt/JavaScript. Công cụ điều khiển trình duyệt ở phiên trước không xác nhận được URL; không dùng cách khác để vượt hạn chế đó. Đã kiểm tra bằng HTTP, SQL và mã nguồn; cần kiểm tra responsive, hộp xác nhận và validation phía trình duyệt trực tiếp.
- Chưa có UI tạo/xác nhận nhập/xuất, kiểm kê, yêu cầu cấp phát, biểu đồ, Excel/PDF hoặc quét/in mã. Lịch sử NCC chỉ đọc dữ liệu thực nếu đã có phiếu xác nhận.

## Đề xuất tiếp theo

Nghiệm thu giao diện và chuẩn bị danh mục thật theo thứ tự danh mục/đơn vị → kho/vị trí → bộ phận/NCC → sản phẩm. Sau đó triển khai giai đoạn 5 theo thứ tự: service giao dịch/định giá → nhập kho → xuất kho → tra cứu tồn → kiểm thử đồng thời và đối soát.

Giữ phương pháp bình quân di động theo sản phẩm/vị trí đã thiết kế. Xác nhận phiếu phải cập nhật trạng thái, tồn, giá vốn, lịch sử và audit trong cùng transaction; xác nhận lặp không cộng/trừ lần nữa. Phiếu xác nhận không sửa/xóa trực tiếp. Nghiệm thu bắt buộc có ca hai phiếu xuất tranh cùng tồn, xác nhận hai lần, lỗi giữa giao dịch và đối chiếu tổng tồn với lịch sử. Chỉ triển khai khi người dùng yêu cầu giai đoạn 5.
