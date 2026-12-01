# Kiểm thử danh mục, sản phẩm và nhà cung cấp

Project console .NET 10 dùng SQL Server thật và ứng dụng Kestrel thật; không thêm test framework. Chạy từ thư mục gốc bằng tài khoản Windows có quyền tạo/xóa database trên SQL Server cục bộ:

```powershell
dotnet restore tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj --locked-mode
dotnet build tests/QuanLyKhoKCN.CatalogTests/QuanLyKhoKCN.CatalogTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.CatalogTests/bin/Release/net10.0/QuanLyKhoKCN.CatalogTests.dll --isolated-database
```

Kết nối lấy từ cấu hình Development của ứng dụng; chỉ chấp nhận SQL Server cục bộ dùng Windows Authentication. Tên database luôn được thay bằng `QuanLyKhoKCN_CatalogTests_<GUID32>`, kiểm tra regex trước tạo/xóa và từ chối dùng database đã tồn tại. Không ghi fixture vào `QuanLyKhoKCN`.

Database tạm áp dụng migration hiện có. Ba tài khoản/vai trò kiểm thử và mật khẩu ngẫu nhiên được tạo trong bộ nhớ. Ứng dụng con nhận kết nối tạm qua biến môi trường và cổng localhost ngẫu nhiên. Không xuất mật khẩu/chuỗi kết nối ra log.

34 nhóm kiểm tra bao gồm lọc danh sách sản phẩm, xuất Excel, in tem, ngừng/dùng lại sản phẩm, bộ lọc kỳ trên trang tổng quan, thứ tự mã thiếu hàng, metadata/QR/ảnh sản phẩm, nhật ký dài, tìm barcode, quyền xem giá, dọn ảnh cũ, ranh giới tháng và nhật ký trên trang tổng quan, quyền URL/service, CRUD không xóa, mã trùng, CSRF, decimal chấm/phẩy/giới hạn, khóa tham chiếu ngừng hoạt động, không overpost tồn, tổng tồn thực theo vị trí, giá tham khảo không đổi giá vốn, khóa đơn vị sau phát sinh, bảo vệ dữ liệu đang dùng, lịch sử NCC, rowversion, chống đổi route id/loại danh mục, phân trang/lọc, HTML encoding, claim giả, kho có nghiệp vụ mở và hai thao tác đồng thời tạo cùng mã. Không kiểm tra nghiệp vụ xác nhận nhập/xuất chưa được triển khai ở giai đoạn 5.

Kết quả ngày 30/11/2026: **34 nhóm đạt**, mã thoát 0; build Release **0 warning, 0 error**. Database tạm được dọn trong `finally`, chỉ xóa đúng tên đã tạo và đã qua kiểm tra; tiến trình ứng dụng con được dừng. Nếu dọn thất bại, chương trình trả lỗi và nêu tên database tạm.

Các helper HTTP và Kestrel dùng chung mã nguồn từ project AuthTests qua compile link. Đây là kiểm thử HTTP/tầng nghiệp vụ, không thay thế kiểm tra hình ảnh hoặc JavaScript trong trình duyệt.
