# Quản lý danh mục, sản phẩm và nhà cung cấp

Ngày cập nhật: 11/11/2026 (Asia/Saigon). Tài liệu này hướng dẫn chức năng danh mục giai đoạn 4. Chức năng nhập/xuất/tồn giai đoạn 5 được hướng dẫn [tại đây](NHAP_XUAT_TON_KHO.md).

## Quyền truy cập

| Chức năng | Admin | Thủ kho | Nhân viên |
| --- | --- | --- | --- |
| Xem/tìm/lọc sản phẩm và tồn thực | Có | Có | Có |
| Xem giá nhập tham khảo và giá trị tồn | Có | Có | Không |
| Xuất Excel và in tem sản phẩm (tem không có giá) | Có | Có | Có |
| Tạo/sửa/ngừng sản phẩm | Có | Có | Không |
| Quản lý nhà cung cấp và xem lịch sử cung cấp | Có | Có | Không |
| Xem danh mục, đơn vị, kho/vị trí, bộ phận | Có | Có | Không |
| Thêm/sửa/ngừng các danh mục chung | Có | Không | Không |

Bảng trên là quyền mặc định của ba vai trò có sẵn. Quản trị viên đổi được trên trang [Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md): Xem sản phẩm, Quản lý sản phẩm (gồm giá nhập và nhà cung cấp), Quản lý danh mục; ai có Xem tồn kho thì xem được danh mục, kho và vị trí. Quyền được kiểm tra ở controller và service, đối chiếu tài khoản/vai trò đang có trong SQL Server. Các thao tác ghi dùng POST và anti-forgery token.

## Thứ tự nhập dữ liệu

1. Admin mở `/Catalogs`: tạo danh mục, đơn vị tính, kho, vị trí thuộc kho và bộ phận nhận vật tư.
2. Admin hoặc Thủ kho mở `/Suppliers`: tạo nhà cung cấp với mã duy nhất, tên, địa chỉ, điện thoại, email và người liên hệ.
3. Mở `/Products`: tạo sản phẩm với mã duy nhất, tên, danh mục, đơn vị tính, nhà cung cấp tùy chọn, giá nhập tham khảo và mức tồn tối thiểu.
4. Kiểm tra tìm kiếm theo mã/tên/barcode, bộ lọc trạng thái và phân trang 20 dòng. Dữ liệu ngừng sử dụng vẫn tra cứu được.

Giá và mức tồn chấp nhận dấu chấm hoặc dấu phẩy thập phân, không dùng dấu phân cách hàng nghìn; số kiểu `1.500` (dấu chấm, đúng 3 chữ số phía sau) bị báo lỗi vì không rõ là 1500 hay 1,5. Giá tối đa 4 chữ số thập phân; mức tồn tối đa 3. Giá phải không âm và dưới 10^14; mức tồn phải không âm và dưới 10^15. Hệ thống kiểm tra lại phía server.

Ba cột `TheoDoiLo`, `TheoDoiHanSuDung`, `TheoDoiSerial` vẫn có trong database nhưng form và trang chi tiết sản phẩm không còn hiện (09/12/2026): phiếu nhập, xuất chưa ghi số lô, hạn dùng hay serial, nên ô này dễ làm người dùng tưởng web đang theo dõi. Sửa sản phẩm giữ nguyên giá trị đã lưu; khi làm quản lý lô và hạn dùng thật sẽ hiện lại.

## Lọc, xuất Excel và in tem

- Danh sách lọc theo danh mục, kho đang có hàng, trạng thái tồn, nhà cung cấp và trạng thái sử dụng; mỗi trang 10, 20, 50 hoặc 100 dòng. Khi lọc theo kho, cột tồn vẫn là tổng tồn toàn hệ thống.
- **Xuất dữ liệu Excel** tạo tệp `.xlsx` của toàn bộ kết quả lọc, không chỉ trang đang xem. Tệp của Nhân viên không có cột giá.
- Đánh dấu sản phẩm trên cùng một trang rồi chọn **In tem Barcode / QR hàng loạt**. Mỗi lần in tối đa 100 sản phẩm, 50 tem mỗi sản phẩm và 500 tem tổng cộng.
- Barcode dùng Code 128. Nội dung là barcode của sản phẩm; nếu chưa gán thì dùng mã sản phẩm. Nếu mã quá dài so với khổ tem (vạch hẹp hơn 0,25 mm) hoặc có dấu tiếng Việt, tem dùng QR và trang in hiện cảnh báo.
- QR trên tem chứa mã cố định (`MaQuet`), không chứa địa chỉ website. Đặt con trỏ vào ô tìm kiếm ở trang Quản lý sản phẩm rồi quét bằng đầu đọc mã. QR ở trang chi tiết vẫn mở trang đó bằng camera điện thoại khi điện thoại truy cập được máy chủ.
- Trong hộp thoại in, chọn đúng khổ giấy, tỷ lệ 100%, không lề. Luôn in thử và quét một tem trước.

## Bảo vệ dữ liệu

- Ngừng sử dụng thay cho xóa. Mã của bản ghi ngừng sử dụng vẫn được giữ, không tái sử dụng cho bản ghi khác.
- Không sửa trực tiếp số tồn hoặc giá vốn từ form sản phẩm. Giá tham khảo không làm thay đổi giá trị tồn đang có.
- Trang chi tiết sản phẩm hiển thị tồn thực theo từng vị trí. Database chưa phát sinh nghiệp vụ sẽ hiển thị tồn 0.
- Đơn vị tính không được đổi sau khi sản phẩm có dữ liệu tồn hoặc lịch sử chứng từ/kiểm kê/yêu cầu.
- Không chuyển vị trí đã tạo sang kho khác; tạo vị trí mới ở kho đích. Mã vị trí có thể giống nhau giữa hai kho, nhưng phải duy nhất trong cùng kho.
- Không ngừng sản phẩm còn tồn hoặc có nghiệp vụ đang xử lý. Không ngừng danh mục/kho/vị trí/bộ phận/nhà cung cấp khi còn các liên kết đang sử dụng được service kiểm tra.
- Dữ liệu tham chiếu ngừng hoạt động được giữ để xem/sửa bản ghi lịch sử phù hợp; không cho chọn mới các tham chiếu không hợp lệ. Vị trí đang ngừng trong kho đã ngừng chỉ được sửa thông tin, không được kích hoạt lại.
- Nếu hai người sửa cùng bản ghi, phiên bản cũ bị từ chối. Tải lại trang và đối chiếu trước khi lưu lại.
- Các thay đổi được lưu cùng nhật ký thành công trong transaction. Nhật ký ghi các trường cốt lõi theo từng loại đối tượng; không phải bản sao đầy đủ mọi trường của form.

## Lịch sử nhà cung cấp

Từ `/Suppliers`, chọn lịch sử để xem các phiếu nhập đã xác nhận và tổng tiền thực từ chi tiết. Có trang xem phiếu chỉ đọc. Phiếu nháp không được tính là hàng đã cung cấp. Khi chưa có phiếu xác nhận, danh sách để trống; không tạo dữ liệu giả.

## Chạy và kiểm tra giao diện

```powershell
dotnet run --project QuanLyKhoKCN.csproj --launch-profile http
```

Mở `http://localhost:5161`, đăng nhập bằng tài khoản đã tạo. Nếu đang chạy bản cũ, dừng tiến trình ứng dụng đó rồi chạy lại. Không khởi tạo lại Admin hoặc database.

Cần kiểm tra trực quan bằng trình duyệt: sidebar trên điện thoại/tablet, bố cục bảng/form, xác nhận trước khi lưu, thông báo lỗi số thập phân và thao tác bàn phím. Bộ kiểm thử HTTP không thực thi JavaScript hoặc xác nhận chất lượng hình ảnh.
