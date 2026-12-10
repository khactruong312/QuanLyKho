# Hướng dẫn nhập, xuất và tra cứu tồn kho

Ngày cập nhật: **11/11/2026** (Asia/Saigon). Chức năng giai đoạn 5 dành cho Admin và Thủ kho. Nhân viên tiếp tục xem sản phẩm và số tồn qua `/Products`.

## Chuẩn bị

Tạo dữ liệu thật theo thứ tự: danh mục/đơn vị tính → kho/vị trí → nhà cung cấp/bộ phận → sản phẩm. Tài khoản Admin quản lý danh mục chung; Admin và Thủ kho có thể quản lý sản phẩm, nhà cung cấp và chứng từ.

Database ứng dụng chưa có dữ liệu hàng hóa ở thời điểm nghiệm thu. Không có dữ liệu mẫu được tự động đưa vào database thật. Nếu cần ghi nhận hàng đang có ban đầu, phải lập chứng từ có căn cứ và ghi chú rõ nguồn gốc; không sửa số tồn trong hồ sơ sản phẩm.

Nếu ứng dụng đang chạy phiên bản cũ, dừng đúng tiến trình đó rồi chạy lại từ thư mục dự án:

```powershell
dotnet run --project QuanLyKhoKCN.csproj --launch-profile http
```

Mở `http://localhost:5161` và đăng nhập bằng tài khoản hiện có. Không khởi tạo lại Admin hoặc database.

## Nhập kho — `/Receipts`

1. Chọn **Tạo phiếu**, kho và nhà cung cấp đang sử dụng.
2. Mỗi dòng chọn sản phẩm, vị trí thuộc kho, số lượng dương và đơn giá không âm. Có thể thêm/xóa dòng trước khi lưu; tối đa 100 dòng. Cùng sản phẩm tại hai vị trí được phép; cùng cặp sản phẩm/vị trí phải gộp thành một dòng.
3. Nhập ghi chú nếu cần rồi **Lưu phiếu nháp**. Mã phiếu được sinh tự động, có tiền tố `PN`, ngày Việt Nam và phần định danh duy nhất.
4. Kiểm tra trang chi tiết. Phiếu nháp có thể sửa hoặc hủy, chưa tăng tồn. Kho của phiếu đã lưu được giữ cố định; nếu chọn nhầm kho, hủy nháp và lập phiếu mới.
5. Chọn **Xác nhận nhập kho**. Hệ thống kiểm tra lại quyền, dữ liệu tham chiếu và phiên bản phiếu, sau đó cập nhật tồn, giá vốn, lịch sử và trạng thái cùng một giao dịch.
6. Phiếu đã xác nhận được khóa nội dung. Mở **Bản in** để xem và dùng nút **In phiếu** mở hộp thoại in của trình duyệt.

Nhà cung cấp ưu tiên trong hồ sơ sản phẩm không bắt buộc phải là nhà cung cấp của mọi phiếu nhập. Lịch sử cung ứng lấy từ phiếu nhập đã xác nhận.

## Xuất kho — `/Issues`

1. Chọn **Tạo phiếu**, kho và bộ phận nhận vật tư.
2. Chọn sản phẩm, vị trí và số lượng cần xuất. Giá xuất không nhập từ người dùng; hệ thống chốt giá vốn bình quân của vị trí tại thời điểm xác nhận.
3. Lưu nháp để kiểm tra. Phiếu nháp chưa giữ chỗ hoặc trừ tồn; số tồn có thể thay đổi trước khi xác nhận.
4. Chọn **Xác nhận xuất kho**. Nếu một dòng thiếu tồn, toàn bộ phiếu bị từ chối và vẫn là nháp; các dòng khác không bị trừ riêng lẻ.
5. Xem chi tiết, lịch sử xử lý hoặc bản in. Mã xuất bắt đầu bằng `PX`.

Hai phiếu cùng xuất một lượng tồn được xử lý tuần tự trên các cặp sản phẩm/vị trí liên quan. Ví dụ tồn 10, hai phiếu cùng xuất 7: chỉ một phiếu thành công, tồn còn 3. Xác nhận lặp một phiếu đã xác nhận không trừ thêm tồn.

Phần này hướng dẫn xuất trực tiếp cho bộ phận. Phiếu gắn với yêu cầu cấp phát chỉ do Thủ kho lập, sửa, hủy và xác nhận; xem [hướng dẫn yêu cầu cấp phát](YEU_CAU_CAP_PHAT.md).

Có thể chọn nhanh sản phẩm bằng máy quét khi lập phiếu nhập hoặc xuất; xem [hướng dẫn quét mã](QUET_MA.md).

## Tồn kho — `/Stocks`

- Tìm theo mã/tên/barcode sản phẩm, lọc kho và vị trí, phân trang 20 dòng.
- Xem số tồn, mức tối thiểu và giá trị tồn; mở **Theo vị trí** để xem lượng, giá vốn bình quân và giá trị tại từng vị trí.
- Bộ lọc **Dưới mức tối thiểu** gồm cả sản phẩm đang sử dụng chưa có dòng tồn, với số lượng 0.
- Ngưỡng tối thiểu hiện đặt cho sản phẩm trên toàn hệ thống. Khi lọc kho/vị trí, số tồn trong phạm vi lọc được so với cùng ngưỡng này; chưa có mức tối thiểu riêng cho từng kho.
- Không có chức năng sửa trực tiếp số tồn. Điều chỉnh tồn bằng [phiếu kiểm kê](KIEM_KE_KHO.md) đã được duyệt.

## Số thập phân và định giá

Nhập `1,25` hoặc `1.25` đều là 1,25; không dùng dấu phân cách hàng nghìn trong ô nhập. Dấu chấm có đúng 3 chữ số phía sau (`1.500`, `25.000`) không rõ là 1500 hay 1,5 nên bị báo lỗi ngay tại ô và tại server, giống [nhập Excel](NHAP_EXCEL.md); số lẻ 3 chữ số gõ bằng dấu phẩy (`1,255`). Số lượng tối đa 3 chữ số thập phân, đơn giá tối đa 4. Tổng tiền được tính lại tại server từ các dòng hợp lệ; tổng dự tính trên form chỉ để tham khảo.

Phương pháp `MovingWeightedAverage` áp dụng riêng từng sản phẩm/vị trí:

```text
Giá vốn mới = (Giá trị tồn trước + Thành tiền nhập) / Số lượng tồn sau nhập
```

Giá vốn và giá trị làm tròn đến 4 chữ số thập phân, điểm giữa làm tròn lên với số không âm. Phép tính dùng số nguyên có scale để khớp cột computed decimal của SQL Server, tránh sai số kiểu double và phép nhân decimal vượt độ chính xác. Số lượng tồn phải dưới 10^15, đơn giá dưới 10^14; thành tiền, tổng phiếu và giá trị một dòng tồn dưới 10^24.

Ví dụ: nhập 10 cái × 100, sau đó 10 cái × 200 tại cùng vị trí → tồn 20, giá vốn 150. Xuất 4 → giá xuất lưu 150, thành tiền 600, tồn còn 16. Giá tham khảo trong hồ sơ sản phẩm và lần nhập sau không sửa giá xuất đã chốt.

Do giá vốn được lưu 4 chữ số thập phân, giá trị tồn sau phép nhân có thể có chênh lệch làm tròn so với tổng tiền nhập. Ví dụ 1 × 10 rồi 2 × 20 → giá vốn 16,6667, giá trị tồn 50,0001. Lịch sử lưu giá trị trước/sau thực tế; báo cáo giá trị nhập–xuất–tồn ở giai đoạn 7 cần đối soát cả chênh lệch làm tròn này.

## Khi gặp thông báo

| Thông báo/tình huống | Cách xử lý |
| --- | --- |
| Dữ liệu đã được cập nhật | Tải lại, xem các dòng mới nhất rồi lưu/xác nhận lại. |
| Không đủ tồn | Kiểm tra vị trí, giảm lượng xuất hoặc nhập bổ sung; phiếu vẫn là nháp. |
| Kho/vị trí/sản phẩm đã ngừng | Chọn lại dữ liệu hợp lệ hoặc xử lý trạng thái danh mục theo quyền. |
| Phiếu/tồn đang được xử lý | Đợi thao tác khác kết thúc, tải lại và kiểm tra trạng thái trước khi thử lại. |
| Đã xác nhận | Xác nhận lặp không ghi tồn thêm; không sửa phiếu đã xác nhận. Lập sai thì Quản trị viên hủy phiếu rồi bấm **Tạo lại phiếu** ([chi tiết](CHUYEN_KHO_VA_HUY_PHIEU.md#hủy-phiếu-đã-xác-nhận)). |
| Đã hủy sau xác nhận | Tồn kho đã trở về như trước khi xác nhận; phiếu giữ để tra cứu. |
| Đã hủy | Giữ phiếu để tra cứu; lập phiếu mới nếu cần thực hiện lại. |

Bản in phiếu nháp/hủy được đánh dấu rõ là chưa ghi nhận nhập/xuất. Bộ lọc ngày trên danh sách áp dụng ngày tạo phiếu theo múi giờ Việt Nam, bao gồm cả ngày bắt đầu và kết thúc.

Kiểm thử tự động đã kiểm tra HTTP, nghiệp vụ và SQL. Cần kiểm tra trực quan giao diện, hộp xác nhận, thêm/xóa dòng và bố cục giấy in trên trình duyệt/máy in thực tế.
