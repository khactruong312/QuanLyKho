# Đăng nhập, phân quyền và vận hành tài khoản

Giai đoạn 3 sử dụng ASP.NET Core Identity trên schema đã có. Không có đăng ký công khai, mật khẩu mặc định, cập nhật migration hoặc tự tạo Admin khi web khởi động.

## Tạo tài khoản Admin đầu tiên

Sau khi build, mở terminal tương tác ở thư mục dự án và chạy:

```powershell
dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --environment Development --initialize-identity
```

Nhập tên đăng nhập, email, họ tên và mật khẩu hai lần. Mỗi ký tự mật khẩu hiển thị bằng dấu `*`; nhấn Enter để xác nhận, Backspace để sửa. Nội dung mật khẩu không được in lại hoặc truyền qua tham số dòng lệnh. Mật khẩu phải có 12–128 ký tự, gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt và ít nhất 4 ký tự khác nhau.

Nếu bản chạy cũ không hiện ký tự hoặc dấu `*`, mật khẩu vẫn đang được nhận: gõ và nhấn Enter, sau đó nhập lại để xác nhận. Để dùng bản đã có dấu `*`, nhấn Ctrl+C thoát lệnh cũ, build lại rồi chạy lại lệnh trên. Dùng tab **Terminal** (PowerShell) của IDE hoặc Windows Terminal; cửa sổ **Output/Debug Console** không phải terminal nhập tương tác. Khi dán mật khẩu, dùng chức năng Paste của terminal; không gõ dấu nháy bao quanh mật khẩu.

Lệnh kiểm tra các migration đã được áp dụng, sau đó tạo ba vai trò và tài khoản Admin trong cùng transaction. Khi đã có Admin, chạy lại chỉ bảo đảm vai trò có sẵn, giữ nguyên mật khẩu/quyền của tài khoản hiện có. Lệnh không tự cập nhật schema hay phục hồi/đặt lại mật khẩu một Admin có sẵn.

Nếu chạy tự động không có terminal tương tác, cung cấp `BootstrapAdmin:UserName`, `BootstrapAdmin:Email`, `BootstrapAdmin:FullName`, `BootstrapAdmin:Password` qua User Secrets hoặc các biến môi trường tương ứng với dấu `__`. Dọn giá trị mật khẩu bootstrap sau khi khởi tạo thành công. Tránh đưa mật khẩu vào lệnh, source, log hoặc file cấu hình trong dự án.

## Quên mật khẩu

- **Nhân viên hoặc Thủ kho quên mật khẩu:** Admin vào **Quản lý tài khoản** → **Đặt lại mật khẩu**.
- **Quên mật khẩu Admin**, và không còn Admin nào khác đăng nhập được: đặt lại ngay trên máy chủ. Mở PowerShell thường (không cần Run as administrator) ở thư mục dự án và chạy:

  ```powershell
  dotnet bin/Release/net10.0/QuanLyKhoKCN.dll --reset-password
  ```

Lệnh in danh sách tài khoản hiện có. Bạn nhập tên đăng nhập, rồi nhập mật khẩu mới hai lần (hiện dấu `*`). Mật khẩu mới phải theo cùng quy tắc như trên.

Lệnh làm giống chức năng **Đặt lại mật khẩu** của Admin trên web:

- bỏ khóa tài khoản;
- đăng xuất mọi phiên cũ của tài khoản đó trên mọi thiết bị;
- ghi vào nhật ký hoạt động với người thực hiện để trống, kèm tài khoản Windows đã chạy lệnh;
- không đổi vai trò, và không mở lại tài khoản đang ngừng hoạt động.

Lệnh dùng database trong `.env` của dự án. Chỉ người ngồi tại máy chủ, có quyền vào database, mới chạy được; không có cách nào làm việc này qua web.

Nếu web đang tạm chặn vì nhập sai nhiều lần, hãy chờ 15 phút, hoặc khởi động lại web:

```powershell
powershell -ExecutionPolicy Bypass -File C:\QuanLyKhoKCN\Stop-QuanLyKhoKCN.ps1
Start-ScheduledTask -TaskName 'QuanLyKhoKCN - Web'
```

Để không phải dùng cách này, hãy luôn có **ít nhất hai Admin**.

## Chạy web khi phát triển

```powershell
dotnet run --project QuanLyKhoKCN.csproj --launch-profile http
```

Mở `http://localhost:5161`. Chưa đăng nhập sẽ được chuyển tới `/Account/Login`. Có thể đăng nhập bằng tên đăng nhập hoặc email; không có dữ liệu giả hay tài khoản thử được giữ lại trong database ứng dụng.

## Vai trò và quyền

Có ba vai trò có sẵn. Quản trị viên tạo thêm vai trò khác (ví dụ Kế toán, Giám đốc) trên trang [Phân quyền](#phân-quyền).

| Mã vai trò | Hiển thị | Quyền |
| --- | --- | --- |
| `Admin` | Quản trị viên | Mọi quyền, trừ hai phần việc cần người khác duyệt: đếm hàng kiểm kê và xuất hàng theo yêu cầu. Chỉ vai trò này quản lý tài khoản và phân quyền. Không sửa được. |
| `ThuKho` | Thủ kho | Mặc định: xem tồn, nhập, xuất, chuyển kho, trả hàng, kiểm kê (đếm), gửi yêu cầu, xuất hàng theo yêu cầu, xem và quản lý sản phẩm, xem báo cáo. |
| `NhanVien` | Nhân viên | Mặc định: xem sản phẩm, gửi và theo dõi yêu cầu cấp phát của mình. |
| Tên tự đặt | Như tên | Đúng các quyền được tích khi tạo hoặc sửa vai trò. |

Mỗi tài khoản có đúng một vai trò. Tài khoản chưa có vai trò, có nhiều vai trò, bị ngừng hoạt động hoặc đang bị khóa không được cấp phiên đăng nhập. Menu, trang Tổng quan, chuông thông báo và trang Hướng dẫn chỉ hiện phần việc mà vai trò có quyền.

### 18 quyền

| Nhóm | Quyền (mã) | Cần kèm |
| --- | --- | --- |
| Kho hàng | Xem tồn kho (`XemTonKho`): Tồn kho, Thẻ kho, Cần đặt hàng, In & Quét Barcode/QR; xem danh mục, kho, vị trí | Xem sản phẩm |
| | Nhập kho (`NhapKho`), Xuất kho (`XuatKho`), Chuyển kho (`ChuyenKho`), Trả hàng (`TraHang`) | |
| | Kiểm kê, đếm hàng (`KiemKe`); Duyệt kiểm kê (`DuyetKiemKe`) | Xem tồn kho |
| | Hủy phiếu đã xác nhận (`HuyPhieuDaXacNhan`) | Một trong: Nhập kho, Xuất kho, Trả hàng |
| Yêu cầu cấp phát | Gửi yêu cầu (`GuiYeuCau`); Duyệt yêu cầu (`DuyetYeuCau`), gồm từ chối và đóng yêu cầu | |
| | Xuất hàng theo yêu cầu (`XuatTheoYeuCau`) | Xuất kho |
| Sản phẩm & danh mục | Xem sản phẩm (`XemSanPham`), gồm in tem (không có giá) | |
| | Quản lý sản phẩm (`QuanLySanPham`), gồm giá nhập và nhà cung cấp | Xem sản phẩm |
| | Quản lý danh mục (`QuanLyDanhMuc`): danh mục, đơn vị tính, kho, vị trí, bộ phận | |
| | Nhập dữ liệu từ Excel (`NhapExcel`) | Quản lý danh mục |
| Báo cáo | Xem báo cáo (`XemBaoCao`), gồm tiêu hao theo bộ phận | |
| | Chốt sổ tháng (`ChotSo`) | Xem báo cáo |
| Hệ thống | Xem nhật ký hoạt động (`XemNhatKy`) | |

Hủy phiếu đã xác nhận còn cần quyền của đúng loại phiếu: hủy phiếu xuất cần cả Xuất kho.

Không giao cho cùng một vai trò: **Duyệt yêu cầu** với **Xuất hàng theo yêu cầu**, **Kiểm kê (đếm hàng)** với **Duyệt kiểm kê**. Người làm và người duyệt phải là hai người khác nhau. Ngoài ra không ai duyệt được yêu cầu hoặc phiếu kiểm kê do chính mình tạo.

### Quyền lưu ở đâu, có hiệu lực khi nào

- Quyền của vai trò lưu trong bảng `AspNetRoleClaims`: loại claim `QuyenChucNang`, giá trị là mã quyền. Claim `QuyenDaLuu` đánh dấu vai trò đã được lưu trên trang Phân quyền. **Không cần migration.**
- Thủ kho và Nhân viên chưa được lưu lần nào thì dùng quyền mặc định ở bảng trên, đúng như trước khi có trang Phân quyền.
- Quyền được đọc từ database ở mỗi request (`Security/UserAccess.cs`), không lấy từ cookie. Đổi quyền có hiệu lực ở lần bấm tiếp theo; người dùng không phải đăng nhập lại. Service ghi dữ liệu đọc lại quyền ngay trong transaction ghi, nên quyền vừa bị gỡ không dùng tiếp được.
- Lệnh xóa dữ liệu thử ([Bắt đầu dùng thật](BAT_DAU_DUNG_THAT.md)) giữ nguyên vai trò và quyền.

Policy nằm trong `Security/AppPolicies.cs`. Mỗi mã quyền là một policy cùng tên, thêm năm policy:

- `AccessApplication`: đã đăng nhập, tài khoản đang hoạt động, không bị khóa, có đúng một vai trò.
- `ManageUsers`: chỉ Quản trị viên (Quản lý người dùng, Phân quyền).
- `ViewCatalogs`: Quản lý danh mục hoặc Xem tồn kho. Chỉ Quản lý danh mục mới sửa được.
- `UseSupplyRequests`: Gửi, Duyệt hoặc Xuất hàng theo yêu cầu. Người có quyền duyệt hoặc xuất thấy mọi yêu cầu; người chỉ gửi thấy yêu cầu của mình.
- `UseStockCounts`: Kiểm kê hoặc Duyệt kiểm kê.

Controller dùng `[Authorize]` theo policy. Service kiểm tra lại quyền trong database, nên ẩn menu không phải lớp bảo vệ duy nhất. Các trang được bảo vệ không có cấu hình cache nội dung; CSS/JS tĩnh được phép truy cập để trang đăng nhập hoạt động.

## Phân quyền

Quản trị viên mở **Quản trị & hệ thống → Phân quyền** (`/Permissions`). Bảng cho thấy mỗi vai trò có quyền nào và bao nhiêu tài khoản đang dùng.

1. **Thêm vai trò:** bấm **Thêm vai trò**, đặt tên (2–50 ký tự, không trùng vai trò khác, kể cả tên của ba vai trò có sẵn), tích quyền, bấm **Lưu vai trò**.
2. **Sửa quyền:** bấm **Sửa quyền** ở cột của vai trò. Vai trò có sẵn giữ nguyên tên; vai trò tự tạo đổi được tên.
3. **Giao cho người dùng:** vào **Quản lý người dùng**, sửa tài khoản và chọn vai trò mới.
4. **Xóa vai trò tự tạo:** chỉ khi không còn tài khoản nào dùng. Không xóa được ba vai trò có sẵn.

Thiếu quyền đi kèm, hoặc tích hai quyền không được đi cùng nhau, thì trang báo lỗi và không lưu. Hai Quản trị viên cùng sửa một vai trò thì người lưu sau được báo tải lại trang. Mỗi lần tạo vai trò, sửa quyền và xóa vai trò được ghi nhật ký, loại **Vai trò**, kèm tên vai trò và danh sách quyền trước và sau khi sửa.

## Quản lý tài khoản

Admin mở **Quản lý người dùng** để tìm kiếm, lọc vai trò/trạng thái và phân trang 20 dòng. Có thể:

1. Tạo tài khoản với tên đăng nhập/email duy nhất, họ tên, vai trò và bộ phận đang hoạt động nếu có.
2. Sửa hồ sơ, đổi vai trò hoặc ngừng sử dụng; không có xóa tài khoản.
3. Đặt lại mật khẩu bằng token Identity tạo tại server, xóa trạng thái khóa (nếu có) và thu hồi các phiên cũ.

Tên đăng nhập không thay đổi qua form sửa. `ConcurrencyStamp` giúp từ chối form cũ khi tài khoản vừa được cập nhật. Admin không thể tự ngừng tài khoản hoặc tự gỡ vai trò Admin. Thao tác quản trị dùng transaction Serializable, khóa tập tài khoản theo cùng thứ tự trước khi kiểm tra Admin cuối và lưu thay đổi/nhật ký, tránh hai thao tác quản trị cùng làm mất quyền điều hành.

Thay đổi hồ sơ/vai trò/trạng thái của tài khoản cập nhật Security Stamp. Nếu Admin sửa hồ sơ hoặc đặt lại mật khẩu của chính mình, phiên hiện tại cũng hết hiệu lực ở lần truy cập tiếp theo; đăng nhập lại bằng thông tin hợp lệ.

## Mật khẩu và phiên

- Identity băm mật khẩu; chỉ `PasswordHash` được lưu. Mật khẩu/token không nằm trong dữ liệu nhật ký thay đổi.
- Đăng nhập sai **không khóa tài khoản**: cùng tài khoản từ cùng IP sai 5 lần thì tạm chặn thử tiếp 15 phút; phiên đang dùng không bị ảnh hưởng. Chi tiết trong [Bảo mật](BAO_MAT.md). Form dùng cùng thông báo cho mọi trường hợp và có thời gian trả lời gần như nhau.
- Login POST có giới hạn 30 lần/phút theo địa chỉ kết nối để giảm yêu cầu đoán mật khẩu; hết giới hạn trả HTTP 429.
- Cookie có HttpOnly, SameSite Lax và thời hạn ticket 8 giờ, sliding expiration; mỗi lần đăng nhập có hạn tối đa 12 giờ. Production yêu cầu Secure/HTTPS; Development dùng theo giao thức request để chạy trên localhost.
- Security Stamp và trạng thái tài khoản được kiểm tra ở mỗi request được xác thực; đổi vai trò của tài khoản, đổi/reset mật khẩu hoặc ngừng tài khoản làm phiên cũ hết hiệu lực. Sửa quyền của một vai trò không đăng xuất ai: quyền mới có hiệu lực ở lần bấm tiếp theo.
- Đổi mật khẩu cá nhân yêu cầu mật khẩu hiện tại; sai 5 lần thì tạm chặn 15 phút; không cho dùng lại ngay mật khẩu hiện tại. Phiên hiện tại được làm mới sau khi đổi thành công; các phiên khác bị thu hồi.
- Trang **Đổi mật khẩu** (menu tài khoản ở góc trên bên phải) có hai cột: biểu mẫu và hướng dẫn chọn mật khẩu. Cả ba ô có nút **Hiện/Ẩn**. Khi gõ mật khẩu mới, thanh 5 đoạn sáng thêm một đoạn cho mỗi điều kiện đạt (từ 12 ký tự, chữ thường, chữ hoa, chữ số, ký tự đặc biệt); đủ cả 5 là **Rất mạnh**, cũng là mức máy chủ chấp nhận. Hai điều kiện đo được ở cột hướng dẫn chuyển nền xanh khi đạt. Thanh chỉ để xem, không chặn gửi; máy chủ vẫn kiểm tra (`wwwroot/js/account-password.js`).
- Đăng xuất chỉ nhận POST với anti-forgery token và làm mọi phiên của tài khoản trên mọi thiết bị hết hiệu lực. Form đăng nhập, đổi mật khẩu và các thao tác tài khoản đều được kiểm tra anti-forgery phía server.
- ReturnUrl chỉ nhận URL nội bộ; địa chỉ bên ngoài bị thay bằng trang tổng quan.

Login, logout, đổi mật khẩu, tạo/sửa/reset tài khoản, khởi tạo Admin, tạo/sửa quyền/xóa vai trò có ghi nhật ký tương ứng. Nhật ký đăng nhập thất bại không phản hồi cho người dùng rằng tài khoản có tồn tại hay không. Tra cứu nhật ký đầy đủ thuộc giai đoạn 8.

## Kiểm thử

```powershell
dotnet restore tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --locked-mode
dotnet build tests/QuanLyKhoKCN.AuthTests/QuanLyKhoKCN.AuthTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.AuthTests/bin/Release/net10.0/QuanLyKhoKCN.AuthTests.dll --isolated-database
```

Chỉ chạy trên SQL Server cục bộ dùng Windows Authentication và tài khoản có quyền tạo/drop database kiểm thử. Bộ thử tạo tên duy nhất `QuanLyKhoKCN_AuthTests_<GUID>`, áp dụng migration đã có, sinh mật khẩu ngẫu nhiên trong bộ nhớ và chạy web trên cổng loopback tạm. Cuối cùng dừng đúng tiến trình đã tạo, kiểm tra lại tên và xóa đúng database tạm; không thay đổi database `QuanLyKhoKCN`. Không có mật khẩu thử trong source hoặc output.

Hướng dẫn cấu hình dựa trên tài liệu chính thức: [Identity options/cookie/lockout](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0), [role authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/roles?view=aspnetcore-10.0), [anti-forgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).
