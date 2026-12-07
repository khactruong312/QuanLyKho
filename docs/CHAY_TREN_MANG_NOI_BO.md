# Chạy web trên máy này cho các máy trong mạng nội bộ

Ngày cập nhật: **07/12/2026** (Asia/Saigon). Các script nằm trong `scripts/lan`. Chúng chạy bằng Windows PowerShell 5.1.

Sau khi cài, các máy tính và điện thoại **cùng Wi-Fi/mạng LAN** mở web tại `https://<IP máy này>:8443`, ví dụ `https://192.168.1.15:8443`. Web **không** mở được từ Internet, và cũng **không cần Internet** để chạy: font chữ và biểu tượng nằm sẵn trong web.

## Trước khi cài

- Script chỉ sửa **cấu trúc** database khi bản web mới cần (xem bảng dưới), và luôn sao lưu trước. Khi đã cho người khác nhập liệu, **phải có lịch sao lưu ra ổ ngoài** ([hướng dẫn](SAO_LUU_VA_KHOI_PHUC.md)).
- Máy chạy web được cắm sạc và kết nối vào **mạng của văn phòng/kho**. Không cài khi đang dùng Wi-Fi công cộng: script sẽ đánh dấu mạng đang dùng là mạng tin cậy (Private).
- Cài bằng **chính tài khoản Windows sẽ chạy web hằng ngày**. Web chạy khi tài khoản đó đăng nhập Windows.

## Cài hoặc cập nhật

1. Mở Start, gõ `PowerShell`, chuột phải → **Run as administrator** → chọn **Yes**.
2. Chạy:

   ```powershell
   cd C:\laragon\www\QuanLyKhoKCN
   powershell -ExecutionPolicy Bypass -File scripts\lan\Install-LanHosting.ps1
   ```

3. Khi thấy dòng **XONG**, ghi lại địa chỉ web và đường dẫn tệp chứng chỉ `C:\QuanLyKhoKCN\chung-chi\QuanLyKhoKCN-CA.cer`.

Script làm các việc sau:

| Việc | Chi tiết |
|---|---|
| Đóng gói web | Đặt vào `C:\QuanLyKhoKCN\app`, chế độ **Production**. Lần đầu, ảnh sản phẩm của dự án được **chép** sang. Bản trong dự án vẫn giữ. |
| Cấu trúc database | Chỉ khi bản mới cần cập nhật cấu trúc (migration): **sao lưu** database và ảnh trước (giống lịch sao lưu hằng ngày, có khôi phục thử), rồi mới cập nhật, trước khi thay web. Sao lưu hoặc cập nhật lỗi thì script dừng, web cũ vẫn chạy. |
| Chứng chỉ HTTPS | Cấp cho IP và tên máy, thời hạn khoảng 2 năm. Khóa của chứng chỉ gốc bị xóa ngay sau khi ký (xem [Bảo mật](#bảo-mật)). |
| Tường lửa | Mở **một cổng TCP 8443**, chỉ cho máy cùng mạng con, chỉ khi mạng là Private. |
| Loại mạng | Đổi mạng đang dùng từ Public sang **Private**. Bỏ qua bằng `-KeepNetworkProfile`. |
| Nguồn điện | Khi cắm sạc: không ngủ, không ngủ đông, **gập màn hình vẫn chạy**. Khi chạy pin: giữ nguyên. Bỏ qua bằng `-SkipPowerSettings`. |
| Tự chạy | Tác vụ **QuanLyKhoKCN - Web** chạy web mỗi khi bạn đăng nhập Windows. Web tự bật lại nếu bị tắt bất thường. |

**Cập nhật phiên bản web:** chạy lại đúng lệnh trên.

- Ảnh, khóa đăng nhập và chứng chỉ được giữ nguyên.
- Người dùng không phải đăng nhập lại, chỉ mất kết nối khoảng nửa phút.
- Script đóng gói **mã nguồn đang có trong thư mục dự án**: nhánh Git đang mở, **kể cả thay đổi chưa commit**. Tên nhánh, commit và số tệp thay đổi chưa commit (nếu có) được ghi vào `C:\QuanLyKhoKCN\app\phien-ban.txt`; lúc cài, script cũng báo màu vàng. Nên commit trước khi cài để bản cài đúng với một commit.

Tùy chọn khác:

| Tùy chọn | Tác dụng |
|---|---|
| `-Port 9443` | Đổi cổng |
| `-RenewCertificate` | Tạo chứng chỉ mới |
| `-BackupDestination E:\QuanLyKhoKCN-SaoLuu` | Thư mục sao lưu trước khi cập nhật cấu trúc database. Mặc định lấy từ lịch sao lưu hằng ngày đã cài. |
| `-Remove` | Gỡ tác vụ, quy tắc tường lửa và chứng chỉ. Thư mục `C:\QuanLyKhoKCN` (có dữ liệu) được giữ. |

## Giữ IP cố định

Router tự cấp IP và có thể đổi IP sau khi khởi động lại. Khi IP đổi, các máy khác không tìm thấy web và chứng chỉ không còn khớp.

1. Mở `http://192.168.1.1` (địa chỉ router mà script in ra) và đăng nhập trang quản lý router.
2. Tìm mục **DHCP** → **Address Reservation**, hoặc **Static Lease** / **IP-MAC Binding**.
3. Giữ IP mà script in ra cho **địa chỉ MAC** mà script in ra.

Nếu IP vẫn đổi:

1. Chạy lại script cài đặt.
2. Cài lại chứng chỉ trên các máy khác (xem mục sau).

## Cài chứng chỉ trên máy và điện thoại dùng web

**Mỗi thiết bị chỉ làm một lần.** Chỉ cần làm lại khi script báo đã tạo chứng chỉ mới. Nếu chưa cài, trình duyệt sẽ báo "Kết nối không riêng tư". Đừng bấm "Vẫn tiếp tục", hãy cài chứng chỉ.

Chép tệp `QuanLyKhoKCN-CA.cer` sang thiết bị qua USB, Zalo hoặc email.

**Windows (Chrome, Edge):**

1. Nháy đúp tệp → **Install Certificate** → **Current User**.
2. Chọn **Place all certificates in the following store** → **Browse** → **Trusted Root Certification Authorities**.
3. Bấm **Finish** → **Yes**.
4. Mở lại trình duyệt.

**Android:**

1. Vào **Cài đặt** → **Bảo mật** → **Mã hóa và thông tin xác thực** → **Cài đặt chứng chỉ** → **Chứng chỉ CA**.
2. Chọn tệp `.cer`.

Tên mục có thể khác tùy hãng điện thoại. Có thể tìm "chứng chỉ" trong Cài đặt.

**iPhone/iPad:**

1. Mở tệp bằng Safari hoặc ứng dụng Tệp, rồi chọn **Cho phép tải hồ sơ**.
2. Vào **Cài đặt** → **Đã tải về hồ sơ** → **Cài đặt**.
3. Vào **Cài đặt** → **Cài đặt chung** → **Giới thiệu** → **Cài đặt tin cậy chứng nhận**.
4. **Bật** QuanLyKhoKCN Goc Noi Bo.

Sau khi cài, mở `https://192.168.1.15:8443`. Thanh địa chỉ không còn cảnh báo. Nên lưu trang vào màn hình chính hoặc dấu trang, vì địa chỉ phải có `https://` và `:8443`.

## Vận hành hằng ngày

- **Bật web:** đăng nhập Windows trên máy chạy web. Tác vụ sẽ tự chạy. Có thể khóa màn hình (Windows+L), **không đăng xuất**.
- **Dừng web** (ví dụ trước khi khôi phục dữ liệu):

  ```powershell
  powershell -ExecutionPolicy Bypass -File C:\QuanLyKhoKCN\Stop-QuanLyKhoKCN.ps1
  ```

- **Bật lại** mà không đăng xuất:

  ```powershell
  Start-ScheduledTask -TaskName 'QuanLyKhoKCN - Web'
  ```

- **Log:** nằm trong `C:\QuanLyKhoKCN\logs`, giữ 30 ngày.
  - `khoi-chay-*.log`: các lần web bật và tắt.
  - `web-*.log`: hoạt động của web.
  - `cai-dat-*.log`: các lần cài đặt.
- Nếu web tắt bất thường 5 lần trong 10 phút, web không tự bật lại nữa. Khi đó hãy xem log, sửa lỗi, rồi bật lại.
- **Lịch sao lưu:** khi cài lịch, `Install-BackupTask.ps1` tự dùng `C:\QuanLyKhoKCN\app` để sao lưu ảnh của bản đang chạy.
- **Bắt đầu dùng thật:** khi đã thử xong, `scripts\lan\Clear-TrialData.ps1` xóa toàn bộ dữ liệu dùng thử, chỉ giữ tài khoản đăng nhập. Script tự dừng web, sao lưu trước khi xóa rồi bật lại web. Xem [hướng dẫn](BAT_DAU_DUNG_THAT.md).

## Tài khoản SQL riêng của web

Mặc định, web đăng nhập SQL Server bằng tài khoản Windows đang dùng. Tài khoản này là **quản trị SQL Server**. Script dưới đây cho web dùng tài khoản SQL `QuanLyKhoKCN_Web`. Tài khoản này chỉ được đọc và ghi dữ liệu của database `QuanLyKhoKCN`:

- **không** sửa hoặc xóa được lịch sử kho và nhật ký hoạt động;
- **không** đổi được cấu trúc database;
- **không** đọc được database khác.

Danh sách quyền đầy đủ nằm trong `scripts/sql/QuyenTaiKhoanWeb.sql`.

Chạy trong PowerShell **Run as administrator**. Quyền quản trị chỉ cần ở lần đầu, để bật đăng nhập bằng tài khoản SQL và khởi động lại SQL Server.

```powershell
cd C:\laragon\www\QuanLyKhoKCN
powershell -ExecutionPolicy Bypass -File scripts\sql\Set-WebSqlLogin.ps1
```

**Mật khẩu:**
- Mật khẩu là chuỗi ngẫu nhiên dài, không ai cần nhớ.
- Mật khẩu chỉ được lưu trong `C:\QuanLyKhoKCN\app\appsettings.Production.json`. Thư mục này chỉ quản trị, SYSTEM và tài khoản chạy web đọc được.
- Chạy lại script để đổi mật khẩu.

**Khi chạy lại `Install-LanHosting.ps1` để cập nhật web:** script giữ nguyên chuỗi kết nối này.

**Quay lại dùng tài khoản Windows:** chạy script trên kèm `-Rollback`.

**Cập nhật cấu trúc database (migration):** tài khoản SQL của web không có quyền làm việc này. `Install-LanHosting.ps1` tự làm, sau khi sao lưu, bằng tài khoản Windows đang chạy script (quản trị SQL). Lệnh bên trong là `dotnet QuanLyKhoKCN.dll --pending-migrations` (chỉ xem) và `--update-database` (áp dụng). Lệnh không tạo database mới và không chạy trên database đã được bản web mới hơn cập nhật.

**Lưu ý:** web vẫn chạy bằng tài khoản Windows `PC`, và tài khoản này là quản trị SQL. Tài khoản SQL riêng chặn được lỗi trong code web và lỗi kiểu SQL injection. Nhưng nếu kẻ xấu chạy được chương trình trên máy, họ vẫn có quyền của `PC`. Muốn chặn cả trường hợp đó thì phải chạy web bằng một tài khoản Windows riêng không có quyền quản trị.

## Lưu ý cho người phát triển

Khi chạy `dotnet run` trong dự án:

- Web dùng **cùng database** với bản đang chạy, nhưng dùng **thư mục ảnh riêng** của dự án.
- Đừng thử chức năng trên dữ liệu thật. Hãy tạo database riêng để phát triển và đổi `.env`.

## Bảo mật

- Web chỉ phục vụ **HTTPS**, chế độ Production, không hiện chi tiết lỗi.
- Web từ chối tên máy lạ (`AllowedHosts` chỉ gồm IP, tên máy và localhost).
- Tường lửa chỉ mở cổng 8443 cho máy cùng mạng con khi mạng là Private. Khi mang máy sang mạng Public, web không nhận kết nối từ máy khác.
- **Chứng chỉ gốc:**
  - Khóa riêng của nó bị xóa ngay sau khi ký chứng chỉ web. Dù máy bị xâm nhập, không ai dùng được nó để giả mạo website khác trên các thiết bị đã cài.
  - Đổi lại, khi chứng chỉ web hết hạn (khoảng 2 năm) hoặc khi đổi IP, phải cài chứng chỉ gốc mới trên các thiết bị.
- Thư mục `C:\QuanLyKhoKCN` chỉ cho quản trị Windows và tài khoản chạy web ghi.
- Web dùng tài khoản SQL riêng, ít quyền (xem [mục trên](#tài-khoản-sql-riêng-của-web)).
- **Còn phải làm trước khi nhập dữ liệu thật:** cập nhật SQL Server ([BAO_MAT.md](BAO_MAT.md)).
