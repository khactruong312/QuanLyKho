# Thiết kế database — Giai đoạn 2

Database phát triển: `QuanLyKhoKCN`, SQL Server Express. EF Core `10.0.15`, Code First. Migration ban đầu: `20261110181013_InitialWarehouseSchema`.

## Quy ước

| Nội dung | Thiết kế |
| --- | --- |
| Khóa nghiệp vụ | `Id int IDENTITY`; mã nghiệp vụ `nvarchar(50)`, unique và không rỗng. |
| Khóa lịch sử/nhật ký | `Id bigint IDENTITY` để hỗ trợ số lượng bản ghi lớn. |
| Khóa Identity | Chuỗi tối đa 128 ký tự; phù hợp GUID mặc định của Identity. Các phần khóa login/token cũng tối đa 128; khóa chính ghép lớn nhất 768 byte. |
| Chuỗi tiếng Việt | `nvarchar`; mã dùng collation `Vietnamese_100_CI_AS` để không phân biệt hoa/thường, vẫn phân biệt dấu. |
| Số lượng | `decimal(18,3)`. |
| Đơn giá | `decimal(18,4)`. |
| Giá trị/thành tiền | `decimal(28,4)`; cột tính toán persisted từ SQL, không nhận giá trị tổng do client gửi. |
| Thời điểm | `datetimeoffset(3)`; mặc định SQL `SYSUTCDATETIME()`, mặc định C# `DateTimeOffset.UtcNow`. Hiển thị theo múi giờ Việt Nam ở tầng giao diện sau này. |
| Đồng thời | 16 bảng nghiệp vụ có `rowversion`, ánh xạ concurrency token của EF. Hai bảng lịch sử/nhật ký chỉ thêm mới qua DbContext. |
| Xóa quan hệ | FK nghiệp vụ dùng `NO ACTION`; ngừng sử dụng dữ liệu danh mục bằng `DangHoatDong`. Các FK nội bộ Identity giữ cascade tiêu chuẩn. |

## Các bảng

| Bảng | Dữ liệu/quan hệ chính |
| --- | --- |
| `DanhMuc` | Mã, tên, mô tả, trạng thái; một danh mục có nhiều sản phẩm. |
| `DonViTinh` | Mã, tên, trạng thái; một đơn vị dùng cho nhiều sản phẩm. |
| `BoPhan` | Mã, tên, trạng thái; tham chiếu từ người dùng, yêu cầu và phiếu xuất. |
| `Kho` | Mã, tên, địa chỉ, trạng thái; quản lý các vị trí/chứng từ. |
| `ViTriKho` | Thuộc một kho; mã vị trí duy nhất trong từng kho. Có khóa phụ `(Id, KhoId)` để kiểm tra kho của chi tiết chứng từ. |
| `NhaCungCap` | Mã, tên, địa chỉ, điện thoại, email, người liên hệ, trạng thái. |
| `SanPham` | Mã/tên, danh mục, đơn vị, nhà cung cấp ưu tiên tùy chọn, giá nhập tham khảo, mức tồn tối thiểu, trạng thái và GUID `MaQuet` duy nhất. |
| `TonKho` | Một dòng cho mỗi `(SanPhamId, ViTriKhoId)`; số lượng, đơn giá bình quân, giá trị tồn tính toán. |
| `PhieuNhap` | Mã, kho, nhà cung cấp, trạng thái, người tạo/xác nhận, thời gian xác nhận, ghi chú. |
| `ChiTietPhieuNhap` | Phiếu, kho, sản phẩm, vị trí, số lượng, đơn giá, thành tiền tính toán; sản phẩm/vị trí không lặp trong một phiếu. |
| `PhieuXuat` | Mã, kho, bộ phận, yêu cầu nguồn tùy chọn, trạng thái và thông tin xác nhận. |
| `ChiTietPhieuXuat` | Phiếu, kho, sản phẩm, vị trí, dòng yêu cầu nguồn tùy chọn, số lượng, giá xuất và thành tiền. |
| `YeuCauCapPhat` | Mã, kho, bộ phận, người yêu cầu, lý do sử dụng, trạng thái, người/thời điểm duyệt và lý do từ chối. |
| `ChiTietYeuCau` | Sản phẩm, số lượng đề nghị, số lượng được duyệt, số lượng đã cấp; duy nhất theo yêu cầu/sản phẩm. |
| `KiemKe` | Mã, kho, người tạo, lý do, trạng thái, thời điểm chốt số liệu, người/thời điểm phê duyệt. |
| `ChiTietKiemKe` | Sản phẩm/vị trí, số sổ sách, số thực tế (có thể chưa nhập), chênh lệch tính toán, giá sổ sách và snapshot rowversion tồn kho. |
| `PhieuChuyenKho` | Mã, kho đi, kho đến, trạng thái, người tạo/xác nhận, thời gian xác nhận, ghi chú (thêm 09/12/2026). |
| `ChiTietPhieuChuyen` | Phiếu, sản phẩm, vị trí đi (thuộc kho đi), vị trí đến (thuộc kho đến), số lượng, giá vốn và thành tiền tính toán. |
| `PhieuTraHang` | Mã, loại (bộ phận trả lại / trả nhà cung cấp), kho, phiếu xuất hoặc phiếu nhập gốc, trạng thái, người lập/xác nhận, lý do, thông tin hủy (thêm 10/12/2026). |
| `ChiTietPhieuTra` | Phiếu trả, sản phẩm, vị trí, dòng phiếu xuất hoặc dòng phiếu nhập gốc, số lượng, đơn giá lấy từ dòng gốc và thành tiền tính toán. |
| `LichSuKho` | Sản phẩm/vị trí, loại biến động, chi tiết chứng từ nguồn, số lượng trước/biến động/sau, giá trị trước/sau, người thực hiện và lý do. |
| `NhatKyHoatDong` | Người thực hiện tùy chọn, thời điểm, thao tác, đối tượng/khóa, JSON thay đổi tùy chọn, kết quả, thông điệp và IP. |

Bảy bảng Identity: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, `AspNetUserTokens`. `AspNetUsers` bổ sung họ tên, bộ phận, trạng thái và ngày tạo; chỉ có `PasswordHash` tiêu chuẩn, không có trường mật khẩu thuần.

Bảng `__EFMigrationsHistory` do EF quản lý. Tổng cộng **26 bảng, 48 FK, 48 CHECK constraint** sau migration ban đầu. Migration `DocumentCancelAndTransfer` (09/12/2026) thêm hai bảng chuyển kho và cột hủy phiếu; xem [chuyển kho và hủy phiếu](CHUYEN_KHO_VA_HUY_PHIEU.md#database). Migration `NotificationSeen` (09/12/2026) thêm cột `AspNetUsers.ThongBaoDaXemLuc` (datetimeoffset(3), có thể trống): lần cuối người dùng mở trang Thông báo; xem [thông báo và tiêu hao](THONG_BAO_VA_TIEU_HAO.md). Migration `MonthClose` (09/12/2026) thêm bảng `ChotSoThang` (bản chốt sổ tháng: tháng duy nhất, người chốt, số liệu JSON, 1 FK, 2 CHECK); xem [chốt sổ tháng](CHOT_SO_VA_IN_YEU_CAU.md#database). Migration `ReturnDocuments` (10/12/2026) thêm hai bảng phiếu trả hàng, cột `LichSuKho.ChiTietPhieuTraId` và bốn loại biến động 8–11; xem [trả hàng](TRA_HANG.md#database).

## Quan hệ kho và chứng từ

```mermaid
erDiagram
    DanhMuc ||--o{ SanPham : phan_loai
    DonViTinh ||--o{ SanPham : don_vi
    Kho ||--o{ ViTriKho : vi_tri
    SanPham ||--o{ TonKho : ton
    ViTriKho ||--o{ TonKho : luu_tru
    NhaCungCap ||--o{ PhieuNhap : cung_cap
    Kho ||--o{ PhieuNhap : nhap
    PhieuNhap ||--o{ ChiTietPhieuNhap : chi_tiet
    Kho ||--o{ PhieuXuat : xuat
    BoPhan ||--o{ PhieuXuat : nhan
    PhieuXuat ||--o{ ChiTietPhieuXuat : chi_tiet
    YeuCauCapPhat o|--o{ PhieuXuat : nguon
    YeuCauCapPhat ||--o{ ChiTietYeuCau : de_nghi
    Kho ||--o{ KiemKe : kiem_ke
    KiemKe ||--o{ ChiTietKiemKe : doi_chieu
    SanPham ||--o{ LichSuKho : bien_dong
    ViTriKho ||--o{ LichSuKho : tai_vi_tri
```

Sơ đồ trên thể hiện các quan hệ chính; các FK đầy đủ nằm trong SQL migration.

## Ràng buộc đã có tại database

1. Mã danh mục/đơn vị/bộ phận/kho/nhà cung cấp/sản phẩm/chứng từ không rỗng, có unique index. Vị trí duy nhất theo kho; GUID quét sản phẩm có unique index.
2. Tồn và giá không âm; số lượng chi tiết nhập/xuất phải lớn hơn 0. Tồn duy nhất theo sản phẩm/vị trí.
3. Composite FK buộc chi tiết nhập/xuất/kiểm kê cùng kho với phiếu và vị trí. Phiếu xuất tham chiếu yêu cầu phải cùng kho/bộ phận. Dòng xuất tham chiếu dòng yêu cầu phải đúng sản phẩm.
4. Phiếu đã xác nhận phải có người và thời gian xác nhận hợp lệ; phiếu nháp/hủy không mang thông tin xác nhận. Yêu cầu bị từ chối phải có lý do, người và thời điểm xử lý.
5. `0 <= SoLuongDaCap <= SoLuongDuyet <= SoLuongDeNghi`, với số đề nghị dương. `rowversion` trên dòng yêu cầu hỗ trợ cập nhật bộ đếm an toàn.
6. Lịch sử phải chỉ đến đúng một loại chi tiết nguồn; nhập có biến động dương, xuất âm, kiểm kê khác 0. Sản phẩm/vị trí phải khớp chi tiết nguồn bằng composite FK.
7. Một dòng nhập/xuất/kiểm kê chỉ có một bản ghi biến động nhờ unique index có filter; đây là lớp bảo vệ bổ sung cho xác nhận lặp.
8. Số sau = số trước + biến động, cả trước/sau không âm; giá trị tồn trước/sau không âm. Giá trị biến động do SQL tính từ hai giá trị tồn.
9. JSON nhật ký phải hợp lệ nếu có. DbContext từ chối sửa/xóa lịch sử hoặc nhật ký bằng SaveChanges/SaveChangesAsync.

## Tồn kho và định giá

`SanPham` không có cột tồn riêng để tránh hai nguồn số liệu. Tồn theo sản phẩm được tổng hợp từ `TonKho`, tồn theo kho qua `ViTriKho.KhoId`. Nhà cung cấp trên sản phẩm là thông tin ưu tiên; lịch sử cung ứng thực tế lấy từ các phiếu nhập.

Thiết kế chọn **bình quân di động theo sản phẩm/vị trí**, cấu hình `Inventory:ValuationMethod=MovingWeightedAverage`. `GiaTriTon` = số lượng × đơn giá bình quân; tổng phiếu là tổng thành tiền các dòng. Giá nhập tham khảo trên sản phẩm không dùng thay đơn giá bình quân để định giá tồn. Dòng xuất sẽ lưu giá vốn tại thời điểm xác nhận để báo cáo không thay đổi khi giá tồn về sau đổi.

Giai đoạn 2 chuẩn bị các cột, precision và cấu hình. Giai đoạn 5 đã bổ sung service tính bình quân khi nhập và chốt giá vốn khi xuất, giữ nguyên schema; xem [hướng dẫn nhập/xuất/tồn](NHAP_XUAT_TON_KHO.md) về giới hạn và chênh lệch làm tròn. Chỉ cấu hình phương pháp đã thiết kế được chấp nhận khi startup; chưa khai báo FIFO hay phương pháp chưa có cơ sở dữ liệu hỗ trợ.

## Quy tắc phải thực hiện ở service các giai đoạn sau

CHECK/FK chỉ kiểm tra một dòng/quan hệ khóa; không thay thế transaction, phân quyền hoặc kiểm tra tổng hợp chứng từ:

- Phiếu phải có ít nhất một dòng hợp lệ; chỉ cho phép chuyển trạng thái đúng quy trình và không sửa dòng của chứng từ đã xác nhận.
- Xác nhận nhập/xuất phải cập nhật trạng thái, tồn, bộ đếm cấp phát và lịch sử trong cùng transaction; xử lý `DbUpdateConcurrencyException` bằng cách rollback hoặc đọc lại và kiểm tra toàn bộ nghiệp vụ.
- Dòng xuất có yêu cầu nguồn phải thuộc đúng yêu cầu trên header, yêu cầu đã duyệt và không vượt tổng được duyệt. CHECK bộ đếm không tự tính tổng các phiếu xuất; service chịu trách nhiệm cập nhật bộ đếm và xử lý cạnh tranh.
- Không có đường cập nhật số lượng/giá tồn từ form sản phẩm. Mọi cập nhật tồn nghiệp vụ phải có chứng từ đã xác nhận/được phê duyệt và lịch sử phù hợp.
- Kiểm kê phải kiểm tra snapshot `PhienBanTonKho`; nếu tồn thay đổi sau khi chốt thì yêu cầu xử lý lại trước khi điều chỉnh. Phê duyệt cần lý do, đầy đủ dòng thực đếm và người có quyền.
- Bảo vệ chỉ thêm mới trong DbContext không chặn SQL trực tiếp, `ExecuteUpdate` hoặc `ExecuteDelete`. Giai đoạn bảo mật cần quyền SQL runtime phù hợp và không cấp đường cập nhật/xóa log cho người dùng thường.
- Giai đoạn 3 cần giữ giới hạn khóa Identity 128 ký tự khi cấu hình store; thay đổi phiên bản schema Identity phải được phát hiện bằng kiểm tra pending model và migration riêng nếu cần.

Không có tự chạy migration hoặc dữ liệu seed khi khởi động. Tài khoản, vai trò và dữ liệu mẫu chưa được tạo trong giai đoạn 2.

Tham chiếu chính thức: [Composite FK/alternate key](https://learn.microsoft.com/en-us/ef/core/modeling/relationships/foreign-and-principal-keys), [rowversion và concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency), [rà soát và áp dụng migration](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).
