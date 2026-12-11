# Bắt đầu dùng thật: xóa dữ liệu dùng thử

Ngày cập nhật: **07/12/2026** (Asia/Saigon). Chỉ dùng khi đã thử xong và sắp nhập dữ liệu thật. Thường chỉ chạy **một lần**.

## Lệnh này làm gì

| | |
|---|---|
| **Xóa** | Sản phẩm (cả ảnh), tồn kho, phiếu nhập, phiếu xuất, phiếu kiểm kê, yêu cầu cấp phát, lịch sử kho (thẻ kho), nhật ký hoạt động, kho, vị trí kho, nhà cung cấp, danh mục, đơn vị tính, bộ phận. |
| **Giữ** | Tài khoản đăng nhập: tên đăng nhập, mật khẩu, vai trò, trạng thái hoạt động. Vai trò tự tạo và quyền của mọi vai trò (trang Phân quyền). Tài khoản chỉ bị **bỏ gán bộ phận**, vì bộ phận cũng bị xóa. |
| **Không đổi** | Cấu trúc database, tài khoản SQL của web, chứng chỉ HTTPS, lịch sao lưu, khóa đăng nhập (người đang đăng nhập không bị đăng xuất). |
| **Ghi lại** | Nhật ký mới có đúng 1 dòng **Xóa dữ liệu thử** (loại **Hệ thống**), ghi số dòng đã xóa và thư mục sao lưu. |

Các lớp bảo vệ:

- Script cho **xem trước** số dòng sẽ xóa và các tài khoản được giữ, rồi mới hỏi. Phải gõ đúng `XOA DU LIEU THU` (chữ in hoa, không dấu). Gõ khác hoặc chỉ nhấn Enter thì dừng.
- Script tự **sao lưu** database và ảnh ngay trước khi xóa, có khôi phục thử, như lịch sao lưu hằng ngày. Sao lưu lỗi thì không xóa gì.
- Mọi bảng được xóa **trong một lần**: lỗi giữa chừng thì không mất dòng nào.
- Lệnh không xóa khi web hoặc phần mềm khác (ví dụ SSMS) còn mở database. Script tự dừng web trước khi xóa và bật lại sau đó.
- Nếu đã xóa một lần, lần xem trước sau sẽ cảnh báo: dữ liệu đang có **có thể là dữ liệu thật**.

## Các bước

**Trước đó:** cài bản web có lệnh này bằng `Install-LanHosting.ps1` ([hướng dẫn](CHAY_TREN_MANG_NOI_BO.md)). Nếu chưa cài, script sẽ báo và dừng. Báo mọi người **ngừng dùng web** khoảng 5 phút.

1. Mở Start, gõ `PowerShell`, chuột phải → **Run as administrator** → chọn **Yes**.
2. Chạy:

   ```powershell
   cd C:\laragon\www\QuanLyKhoKCN
   powershell -ExecutionPolicy Bypass -File scripts\lan\Clear-TrialData.ps1
   ```

3. Đọc bảng **Dữ liệu dùng thử sẽ bị xóa** và danh sách **Giữ lại ... tài khoản**. Nếu thấy sai, chỉ nhấn Enter để dừng.
4. Gõ `XOA DU LIEU THU` rồi nhấn Enter. Script dừng web, sao lưu, xóa, rồi bật lại web.
5. Chờ dòng **XONG**. Ghi lại đường dẫn ở dòng **Bản sao lưu ngay trước khi xóa**.

Thư mục sao lưu lấy từ lịch sao lưu đã cài. Nếu chưa cài lịch, thêm `-BackupDestination E:\QuanLyKhoKCN-SaoLuu` vào cuối lệnh ở bước 2. Mọi bước được ghi vào `C:\QuanLyKhoKCN\logs\xoa-du-lieu-thu-*.log`.

## Sau khi xóa

Đăng nhập bằng tài khoản **Admin**:

1. Mục **Danh mục, đơn vị & kho**: tạo **Kho**, **Vị trí kho** và **Bộ phận** thật. Nhà cung cấp tạo ở mục **Nhà cung cấp**.
2. Mục **Quản lý người dùng**: gán bộ phận cho tài khoản cần (ví dụ nhân viên lập yêu cầu cấp phát).
3. Mục **Nhập dữ liệu từ Excel**: tải tệp mẫu, điền sản phẩm và tồn đầu kỳ thật, bấm **Kiểm tra tệp** rồi **Xác nhận nhập** ([hướng dẫn](NHAP_EXCEL.md)).
4. Mở **Tổng quan** và **Tồn kho** để xem số liệu đã đúng chưa.

## Lấy lại dữ liệu cũ

Dùng thư mục sao lưu đã ghi ở bước 5 với `scripts\backup\Restore-QuanLyKhoKCN.ps1`, theo [hướng dẫn khôi phục](SAO_LUU_VA_KHOI_PHUC.md#khôi-phục). Luôn khôi phục thử ra database mới trước. Chỉ ghi đè bằng `-ReplaceLive` khi chắc chắn: mọi dữ liệu nhập sau lúc xóa sẽ mất khỏi database đang dùng.

## Lệnh bên trong (cho người phát triển)

Script gọi hai lệnh của web đã cài, chạy trong thư mục `C:\QuanLyKhoKCN\app` để đọc đúng ảnh và trạng thái sao lưu:

| Lệnh | Việc | Mã thoát |
|---|---|---|
| `dotnet QuanLyKhoKCN.dll --trial-data-summary` | Chỉ xem, không ghi gì. | 0: có dữ liệu để xóa; 3: chỉ còn tài khoản; 1: lỗi |
| `dotnet QuanLyKhoKCN.dll --clear-trial-data "XOA DU LIEU THU"` | Xóa. | 0: đã xóa; 3: chỉ còn tài khoản; 1: từ chối hoặc lỗi, không có thay đổi nào |

- Lệnh đăng nhập SQL bằng **tài khoản Windows** đang chạy, vì tài khoản SQL của web cố ý không được xóa lịch sử kho và nhật ký. Chuỗi kết nối của web chỉ dùng để biết máy chủ và database; mật khẩu trong đó không được in ra.
- `--clear-trial-data` chỉ xóa khi: database đã có migration và đúng phiên bản của bản web này; `App_Data\backup-status.json` ghi một lần sao lưu thành công **trong 1 giờ qua**; `manifest.json` của bản đó đúng tên database và còn tệp `.bak`; không còn kết nối nào khác vào database (chờ tối đa 10 giây). Để thấy kết nối khác, tài khoản Windows phải có quyền `VIEW SERVER STATE` (tài khoản quản trị SQL Server luôn có); thiếu quyền thì lệnh từ chối.
- Ảnh bị xóa là các tệp trong `App_Data\ProductImages` có tên do web tạo (GUID + `.jpg`/`.png`/`.webp`). Tệp khác trong thư mục được giữ.
- Thứ tự xóa nằm trong `Data/TrialDataResetTool.cs`. Khi thêm bảng mới vào model, phải khai báo bảng đó ở đây: lệnh đối chiếu model trước khi xóa và từ chối nếu có bảng chưa khai báo hoặc khóa ngoại sai thứ tự.
- Kiểm thử: nhóm cuối của `tests/QuanLyKhoKCN.InventoryTests` chạy lệnh trên database tạm sau khi các nhóm khác đã tạo đủ loại dữ liệu.
