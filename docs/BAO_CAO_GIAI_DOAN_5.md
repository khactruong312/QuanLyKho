# Báo cáo giai đoạn 5

Ngày hoàn tất triển khai chức năng: **11/11/2026** (Asia/Saigon). Phạm vi: nhập kho, xuất kho trực tiếp và tồn kho. Dừng trước giai đoạn 6.

## Kết quả

- `/Receipts`: danh sách/tìm kiếm/lọc ngày, kho, trạng thái/phân trang; tạo/sửa/hủy nháp nhiều dòng; mã phiếu tự sinh duy nhất; xác nhận nhập; xem chi tiết, lịch sử xử lý và bản in.
- `/Issues`: cùng luồng chứng từ, chọn bộ phận nhận, kiểm tra tồn khi xác nhận, chốt giá xuất từ giá vốn và trừ tồn. Phiếu nháp chưa giữ chỗ hoặc trừ tồn.
- `/Stocks`: số tồn và giá trị theo sản phẩm, kho/vị trí; tìm kiếm, phân trang, cảnh báo dưới ngưỡng gồm cả sản phẩm chưa có tồn, xem giá vốn riêng từng vị trí.
- Nối menu và truy cập nhanh theo quyền. Admin/Thủ kho quản lý nhập/xuất/tồn; Nhân viên tiếp tục xem sản phẩm theo quyền giai đoạn 4.
- Form tiếng Việt thêm/xóa tối đa 100 dòng, vị trí theo kho, tổng dự tính, chấm/phẩy thập phân. Bản in có trạng thái, người tạo/xác nhận, chi tiết và chỗ ký; phiếu chưa xác nhận được đánh dấu rõ.
- Lưu nháp và thay đổi trạng thái có audit; trạng thái, tồn, giá vốn, lịch sử và audit được lưu nguyên tử. Lịch sử NCC/tổng quan hiện có tự đọc phiếu xác nhận mới từ database.

## Tính nhất quán và định giá

Giữ nguyên schema và migration `20261110181013_InitialWarehouseSchema`, không thêm/xóa cột, không chạy migration vào database ứng dụng, không thêm package cho ứng dụng web.

Giao dịch ghi dùng Serializable. Khóa ứng dụng SQL theo chứng từ, sau đó theo các cặp sản phẩm/vị trí theo thứ tự cố định; khóa sở hữu bởi transaction. Đọc tồn dùng UPDLOCK/HOLDLOCK, bảo vệ cả lúc chưa có dòng tồn. Unique index, rowversion và ràng buộc đã có tiếp tục là lớp bảo vệ tại database. Đọc trang chi tiết dùng RepeatableRead để header, dòng hàng và phiên bản xác nhận nhất quán.

Phiếu nháp có thể sửa/hủy; kho của phiếu đã lưu cố định vì quan hệ alternate key. Sửa riêng dòng hàng cũng cập nhật rowversion header. Xác nhận lại phiếu đã xác nhận trả thành công mà không ghi tồn/lịch sử/audit lần nữa. Phiếu xác nhận không sửa/hủy trực tiếp. Phiếu gắn yêu cầu cấp phát được chặn khỏi luồng xuất trực tiếp để không bỏ qua giới hạn duyệt ở giai đoạn 6.

Bình quân di động theo sản phẩm/vị trí, dùng giá trị tồn trước và thành tiền nhập; giá vốn lưu 4 chữ số thập phân. Phép tính dùng BigInteger có scale và làm tròn phù hợp decimal SQL, không qua double. Giá xuất được chốt khi xác nhận, không tin đơn giá/tổng do client gửi. Giới hạn số lượng, giá và tổng giá trị được kiểm tra trước khi commit.

Giá trị tồn là cột computed từ số lượng × giá vốn đã làm tròn, nên có thể chênh nhỏ với tổng giá trị chứng từ. Lịch sử lưu giá trị trước/sau thực tế để đối soát; báo cáo tiền giai đoạn 7 cần tính chênh lệch làm tròn. Ví dụ và quy tắc: [hướng dẫn nhập/xuất/tồn](NHAP_XUAT_TON_KHO.md).

Cơ chế khóa và rowversion tham khảo [SQL Server sp_getapplock](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql?view=sql-server-ver17) và [EF Core concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency).

## Kiểm chứng

| Kiểm tra | Kết quả cuối |
| --- | --- |
| Build Release ứng dụng và InventoryTests/CatalogTests/AuthTests, `--warnaserror` | 0 cảnh báo, 0 lỗi |
| InventoryTests trên SQL Server/Kestrel thật | 23 nhóm đạt, exit 0 |
| CatalogTests hồi quy | 20 nhóm đạt, exit 0 |
| AuthTests hồi quy | 30 nhóm đạt, exit 0 |
| `node --check wwwroot/js/warehouse-documents.js` | Thành công |
| InventoryTests restore `--locked-mode` | Thành công |
| EF `has-pending-model-changes` | Không có thay đổi model |
| Truy vấn độc lập database tạm sau kiểm thử | Không còn InventoryTests/CatalogTests/AuthTests database |

Tổng cộng **73 nhóm kiểm thử đạt** trong lần kiểm tra cuối của ba bộ. Chi tiết: [InventoryTests](../tests/QuanLyKhoKCN.InventoryTests/README.md).

Đã kiểm chứng thực tế: tồn 10/hai phiếu xuất 7 chỉ một thành công và còn 3; hai xác nhận cùng phiếu không ghi lặp; hai nhập vào vị trí chưa có tồn không tạo trùng; hủy/xác nhận cạnh tranh; lỗi sau flush tồn/lịch sử nhưng trước audit hoàn tác cả giao dịch; lỗi dòng sau không trừ các dòng trước; tổng tồn và chuỗi lịch sử giá trị khớp.

Truy vấn chỉ đọc cuối trên database thật: Users=1; Products/Suppliers/Warehouses/Receipts/Issues/Stocks/Movements=0; Audits=5. Bộ thử dùng database GUID riêng, không ghi fixture vào database thật. Các tiến trình Kestrel kiểm thử đã dừng.

## Lệnh đã chạy

```powershell
dotnet restore tests/QuanLyKhoKCN.InventoryTests/QuanLyKhoKCN.InventoryTests.csproj --locked-mode --nologo
dotnet build tests/QuanLyKhoKCN.InventoryTests/QuanLyKhoKCN.InventoryTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.InventoryTests/bin/Release/net10.0/QuanLyKhoKCN.InventoryTests.dll --isolated-database
dotnet build tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.CatalogTests/bin/Release/net10.0/QuanLyKhoKCN.CatalogTests.dll --isolated-database
dotnet build tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --configuration Release --no-restore --nologo --warnaserror
dotnet tests/QuanLyKhoKCN.AuthTests/bin/Release/net10.0/QuanLyKhoKCN.AuthTests.dll --isolated-database
node --check wwwroot/js/warehouse-documents.js
dotnet ef migrations has-pending-model-changes --project QuanLyKhoKCN.csproj --configuration Release --no-build -- --environment Development
```

## Tệp đã tạo

| Nhóm | Tệp |
| --- | --- |
| View model | `Models/ViewModels/WarehouseViewModels.cs` |
| Nghiệp vụ | `Services/InventoryDocumentService.cs`, `InventoryValuation.cs`, `StockQueryService.cs` |
| Controller | `Controllers/WarehouseDocumentsController.cs` (base và Receipts/Issues), `StocksController.cs` |
| View chứng từ | `Views/WarehouseDocuments/Index.cshtml`, `Edit.cshtml`, `Details.cshtml`, `_Lines.cshtml`, `Print.cshtml` |
| View tồn | `Views/Stocks/Index.cshtml`, `Details.cshtml` |
| Frontend | `wwwroot/js/warehouse-documents.js`, `wwwroot/css/warehouse-print.css` |
| Kiểm thử | `tests/QuanLyKhoKCN.InventoryTests/QuanLyKhoKCN.InventoryTests.csproj`, `Program.cs`, `IsolatedDatabase.cs`, `packages.lock.json`, `README.md` |
| Tài liệu | `docs/NHAP_XUAT_TON_KHO.md`, `docs/BAO_CAO_GIAI_DOAN_5.md` |

## Tệp đã sửa

- `Security/IdentityServiceCollectionExtensions.cs`: đăng ký service nhập/xuất và tồn.
- `Views/Shared/_Layout.cshtml`, `Views/Home/Index.cshtml`: menu và truy cập nhanh theo quyền.
- `wwwroot/css/site.css`: bảng nhập nhiều dòng, mã phiếu và ghi chú.
- `README.md`, `docs/KE_HOACH_TRIEN_KHAI.md`, `docs/THIET_KE_DATABASE.md`, `docs/QUAN_LY_DANH_MUC_SAN_PHAM.md`: cập nhật trạng thái và tài liệu sử dụng.

## Lỗi đã xử lý và giới hạn kiểm chứng

- Ca đối chiếu decimal ban đầu dùng tham số SQL không khai báo scale, làm kết quả không phản ánh kiểu cột. Đã khai báo precision 18/scale 3 và 4 rõ ràng; phép tính C# khớp SQL kể cả biên lớn và điểm làm tròn.
- Kiểm thử GET vào action chỉ POST ban đầu yêu cầu riêng HTTP 405. Conventional routing trả 404; đã chấp nhận cả 404/405 và kiểm tra xác nhận POST thật, CSRF/quyền thật.
- Một lần chạy gặp timeout HTTP khi đăng nhập trên máy cục bộ. Database tạm vẫn được dọn; lần chạy lại đầy đủ đạt. Không tăng timeout để bỏ qua lỗi nghiệp vụ.
- Kiểm tra JavaScript mới ở mức cú pháp và mã nguồn; HTTP kiểm chứng HTML từ Razor nhưng không thực thi JavaScript.
- Chưa kiểm chứng trực quan giao diện trên desktop/tablet/mobile hoặc bố cục bản in thực tế. Computer Use khởi tạo lần đầu timeout, retry thành công và đọc được danh sách cửa sổ; chưa thực hiện quy trình giao diện có đăng nhập cho ứng dụng. Không thay đổi cửa sổ hay dữ liệu qua UI.
- Database thật chưa có dữ liệu hàng hóa. Người vận hành cần tạo danh mục thật và kiểm tra form/bản in trước khi dùng nghiệp vụ.
- Chưa triển khai kiểm kê/điều chỉnh, duyệt/cấp phát, dashboard mở rộng, báo cáo Excel/PDF hay QR/barcode. Bản in HTML hiện tại sử dụng chức năng in của trình duyệt; xuất PDF chuyên dụng thuộc giai đoạn 7.

Giai đoạn tiếp theo là kiểm kê, yêu cầu cấp phát và tra cứu lịch sử giao dịch ở giai đoạn 6, thực hiện khi người dùng yêu cầu.
