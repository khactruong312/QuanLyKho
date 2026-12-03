# Kiểm tra hiện trạng và kế hoạch triển khai

Ngày kiểm tra ban đầu: **11/11/2026** (Asia/Saigon). Đã triển khai chức năng giai đoạn 1–5 theo yêu cầu của người dùng. Ngày 01/12/2026 đã làm thêm [yêu cầu cấp phát](YEU_CAU_CAP_PHAT.md) , [kiểm kê](KIEM_KE_KHO.md) và [thẻ kho](THE_KHO.md) của giai đoạn 6, cùng [báo cáo nhập–xuất–tồn](BAO_CAO_NHAP_XUAT_TON.md) và [quét mã](QUET_MA.md) của giai đoạn 7; [trang tra cứu nhật ký](NHAT_KY_HOAT_DONG.md) và [lần sửa lỗi bảo mật đầu tiên](BAO_MAT.md) và [script sao lưu, khôi phục](SAO_LUU_VA_KHOI_PHUC.md) của giai đoạn 8. Chi tiết mới nhất ở [báo cáo giai đoạn 5](BAO_CAO_GIAI_DOAN_5.md); còn kiểm tra trực quan giao diện/bản in. Giai đoạn 7–8 chưa hoàn tất.

## Hiện trạng trước thay đổi

Đã đọc toàn bộ 17 tệp mã nguồn/cấu hình do dự án sở hữu; kiểm kê các tài nguyên frontend và đọc thông tin phiên bản thư viện có sẵn. Các thư mục `bin`, `obj` là kết quả build; `wwwroot/lib` chứa thư viện bên thứ ba.

```text
QuanLyKhoKCN/
  QuanLyKhoKCN.csproj             net10.0; chưa tham chiếu NuGet package
  Program.cs                     pipeline MVC mặc định
  appsettings.json               logging và AllowedHosts
  appsettings.Development.json   logging Development
  Controllers/HomeController.cs  Index, Privacy, Error
  Models/ErrorViewModel.cs        model hiển thị lỗi
  Properties/launchSettings.json  HTTP 5161, HTTPS 7284
  Views/
    _ViewImports.cshtml
    _ViewStart.cshtml
    Home/Index.cshtml
    Home/Privacy.cshtml
    Shared/_Layout.cshtml
    Shared/_Layout.cshtml.css
    Shared/_ValidationScriptsPartial.cshtml
    Shared/Error.cshtml
  wwwroot/
    css/site.css
    js/site.js
    favicon.ico
    lib/                         Bootstrap, jQuery, validation
```

| Hạng mục | Kết quả ban đầu |
| --- | --- |
| ASP.NET Core MVC | Đã có, build Debug thành công với 0 warning/0 error. |
| .NET | Target `net10.0`, nullable và implicit usings đã bật. SDK đang dùng `10.0.403`. |
| Frontend | Bootstrap `5.3.3`, jQuery `3.7.1`, jQuery Validation và Unobtrusive Validation đã có. |
| Giao diện | Mẫu tiếng Anh, chưa có sidebar, dashboard hay màn hình nghiệp vụ tiếng Việt. |
| EF Core/SQL provider | Chưa có package, cấu hình kết nối, DbContext, entity hoặc migration. |
| Identity/phân quyền | Chưa có package, tài khoản, vai trò, luồng đăng nhập hoặc kiểm tra quyền nghiệp vụ. |
| Kiến trúc | Có Models/Views/Controllers; chưa có Data/Services. Tạo lớp thực tế khi cần, không thêm lớp rỗng. |
| Nghiệp vụ | Chưa có sản phẩm, danh mục, nhà cung cấp, nhập/xuất/tồn, kiểm kê, cấp phát hoặc nhật ký. |
| Báo cáo/QR | Chưa có Chart.js, xuất Excel/PDF, mã QR/barcode hoặc quét mã. |
| Kiểm thử | Chưa có test project hoặc test nghiệp vụ. |
| Git | Thư mục hiện tại chưa là Git repository. Không tự khởi tạo repository. |
| SQL Server | Dịch vụ `MSSQL$SQLEXPRESS` đang chạy; instance `truongnk\SQLEXPRESS`, Express 64-bit, phiên bản `16.0.1000.6`. |
| Database đích | Kiểm tra chỉ đọc trên instance bằng Windows Authentication: chưa có database `QuanLyKhoKCN`. |

## Giai đoạn 1 — Môi trường, package và kết nối

1. Giữ nguyên dự án MVC; đọc mã nguồn, kiểm tra SDK, dịch vụ SQL và build mốc ban đầu.
2. Thêm SQL Server provider, EF Design và Identity EF cùng nhánh `10.0.x`; cố định bản đã kiểm chứng `10.0.15`.
3. Khai báo EF CLI cục bộ cùng phiên bản; lưu dependency lock file để restore có thể lặp lại.
4. Bật User Secrets; để chuỗi kết nối trong source rỗng, cấu hình Windows Authentication ngoài source.
5. Thêm chế độ kiểm tra kết nối chỉ đọc, xác nhận database đích có tồn tại, không thay đổi database.
6. Kiểm tra build Release, phiên bản công cụ, cảnh báo bảo mật package, cấu hình hợp lệ/lỗi và các trang/tài nguyên MVC.
7. Ghi hướng dẫn và báo cáo, dừng trước giai đoạn 2 theo yêu cầu.

Điều kiện nghiệm thu: restore/build thành công, công cụ chạy đúng phiên bản, kết nối được SQL Server, biết rõ trạng thái database đích, MVC hiện có vẫn hoạt động. Việc tạo schema không thuộc giai đoạn 1.

## Giai đoạn 2 — Database, DbContext và migration

1. Chốt mô hình cho `SanPham`, `DanhMuc`, `DonViTinh`, `Kho`, `ViTriKho`, `TonKho`, `NhaCungCap`, các phiếu nhập/xuất và chi tiết, kiểm kê và chi tiết, yêu cầu cấp phát và chi tiết, lịch sử kho, nhật ký và bảng Identity.
2. Thiết kế bộ phận nhận vật tư và quan hệ với yêu cầu/phiếu xuất; chốt đơn vị số lượng, độ chính xác tiền tệ và phương pháp định giá tồn kho.
3. Đặt khóa duy nhất cho mã nghiệp vụ và cặp sản phẩm/vị trí tồn; quy định khóa ngoại, hành vi xóa, `decimal`, ràng buộc số lượng/đơn giá và chỉ mục tra cứu.
4. Thiết kế `rowversion`/cơ chế kiểm soát đồng thời và chuyển trạng thái chứng từ; không cập nhật tồn trực tiếp từ form sửa sản phẩm.
5. Xây DbContext, đăng ký DI/SQL Server, tạo migration và xuất SQL để rà soát. Nếu database hiện có khi bắt đầu giai đoạn này, phải đối chiếu schema/dữ liệu trước.
6. Chỉ áp dụng migration đã được kiểm tra và được phép; không dùng `EnsureDeleted`, không chạy migration tự động khi startup.

Nghiệm thu: model và SQL nhất quán; khóa/ràng buộc kiểm chứng được trên database phát triển; có kế hoạch sao lưu trước thay đổi schema hiện hữu.

## Giai đoạn 3 — Identity và giao diện quản trị

1. Xây đăng nhập/đăng xuất, đổi mật khẩu, quản lý tài khoản bằng ASP.NET Core Identity.
2. Triển khai các vai trò Admin, Thủ kho, Nhân viên; thống nhất mã role và nhãn hiển thị tiếng Việt.
3. Áp dụng policy/Authorize tại controller/action và kiểm tra quyền tại service; chống CSRF, kiểm tra return URL và xử lý tài khoản bị khóa.
4. Thiết kế sidebar/header, thông báo kết quả, xác nhận thao tác, responsive với tông xanh/trắng/xám.
5. Tài khoản bootstrap được cung cấp ngoài source; không dùng mật khẩu mặc định cố định trong production.

Nghiệm thu: kiểm tra đăng nhập, đăng xuất, đổi mật khẩu và truy cập trực tiếp URL theo từng vai trò; giao diện tiếng Việt.

## Giai đoạn 4 — Dữ liệu danh mục

1. Xây quản lý danh mục, đơn vị tính, kho/vị trí, sản phẩm và nhà cung cấp.
2. Dùng view model và validation phía server; kiểm tra mã trùng bằng ứng dụng và unique index.
3. Có tìm kiếm, lọc, phân trang; ngừng sử dụng thay vì xóa dữ liệu đã có chứng từ.
4. Hiển thị tồn từ dữ liệu tồn kho, không cho form thông tin sản phẩm thay đổi số tồn.
5. Bổ sung lịch sử nhà cung cấp khi có chứng từ nhập.

Nghiệm thu: kiểm tra các thao tác hợp lệ/không hợp lệ, mã trùng, phân quyền và dữ liệu liên quan.

## Giai đoạn 5 — Nhập, xuất và tồn kho

1. Xây phiếu nháp nhiều dòng, mã phiếu duy nhất, xem chi tiết/lịch sử và bản in.
2. Tính tổng tiền tại service từ dữ liệu đầu vào đã kiểm tra, không tin tổng tiền do trình duyệt gửi.
3. Xác nhận phiếu và ghi lịch sử/tăng giảm tồn trong cùng transaction.
4. Xác nhận lại không được tác động tồn lần nữa; xử lý xung đột đồng thời và nhiều phiếu xuất cạnh tranh cùng tồn kho.
5. Xuất vượt tồn phải bị từ chối cả khi có truy cập đồng thời; không để tồn âm.
6. Xây tìm kiếm/lọc tồn theo sản phẩm, vị trí và cảnh báo mức tối thiểu.

Nghiệm thu: integration test nhập/xuất trên SQL Server, rollback khi lỗi, xác nhận lặp và xuất đồng thời; tổng tồn khớp lịch sử.

## Giai đoạn 6 — Kiểm kê và cấp phát

1. Ghi số kiểm kê, chênh lệch và lý do; chỉ điều chỉnh qua chứng từ có phê duyệt.
2. Chốt cách xử lý tồn thay đổi trong thời gian kiểm kê để tránh ghi đè giao dịch phát sinh.
3. Nhân viên tạo yêu cầu; người có quyền duyệt/từ chối, có lịch sử trạng thái và phạm vi xem phù hợp.
4. Thủ kho lập phiếu xuất từ yêu cầu đã duyệt; tổng đã cấp cộng phần đang xử lý không vượt mức được duyệt, kể cả đồng thời.
5. Liên kết lịch sử kho với chứng từ, người thực hiện và người phê duyệt.

Nghiệm thu: kiểm thử phê duyệt, từ chối, cấp phát từng phần/đồng thời và điều chỉnh tồn; không có đường cập nhật tồn không qua chứng từ.

## Giai đoạn 7 — Dashboard, báo cáo và QR/barcode

1. Dashboard và biểu đồ Chart.js lấy từ database; thống nhất ngày nghiệp vụ theo múi giờ Việt Nam.
2. Báo cáo nhập/xuất/tồn và nhập–xuất–tồn theo khoảng ngày, kho và sản phẩm; đối chiếu tồn đầu + nhập − xuất + điều chỉnh = tồn cuối.
3. Tính giá trị tồn theo phương pháp đã chốt; xuất Excel/PDF với số liệu khớp màn hình và bộ lọc.
4. Sinh/in mã sản phẩm duy nhất; hỗ trợ máy quét dạng bàn phím và chọn dòng hàng nhanh trong phiếu.
5. Quét chỉ tìm/chọn sản phẩm, không tự xác nhận nhập/xuất.

Nghiệm thu: kiểm tra báo cáo bằng dữ liệu SQL thực, file xuất đọc được/in đúng và quét mã không phát sinh giao dịch ngoài ý muốn.

## Giai đoạn 8 — Nhật ký, bảo mật và hoàn thiện

1. Ghi người thực hiện, thời gian, thao tác, đối tượng, thay đổi quan trọng và kết quả; không ghi mật khẩu/token/chuỗi kết nối.
2. Admin có tra cứu/lọc; tài khoản thường không có đường sửa/xóa nhật ký.
3. Hoàn thiện xử lý lỗi, logging, validation, CSRF, authorization, quản lý secrets và cấu hình production.
4. Bổ sung dữ liệu mẫu có kiểm soát chỉ trong Development; không dùng dữ liệu giả cho dashboard production.
5. Kiểm thử toàn bộ luồng nhập/xuất/tồn, đồng thời, phê duyệt, bảo mật và báo cáo; kiểm tra giao diện trên máy tính/tablet/điện thoại.
6. Viết hướng dẫn vận hành, sao lưu/khôi phục, triển khai và báo cáo các hạn chế còn lại.

Mỗi giai đoạn có danh sách tệp thay đổi, lệnh đã chạy, kết quả kiểm thử và vấn đề tồn tại. Giai đoạn 5 đã đạt 23 nhóm nhập/xuất/tồn, 20 nhóm hồi quy danh mục và 30 nhóm hồi quy Identity; dừng trước giai đoạn 6. Cần nghiệm thu trực quan giao diện/bản in và chuẩn bị dữ liệu thật. Bước nghiệp vụ tiếp theo là kiểm kê, yêu cầu cấp phát và lịch sử giao dịch khi người dùng yêu cầu.
