# Thông báo trong web và báo cáo tiêu hao theo bộ phận

Tài liệu này mô tả hai chức năng thêm ngày 09/12/2026:

- **Thông báo:** chuông ở thanh trên cùng cho biết việc đang chờ và thay đổi trên yêu cầu cấp phát của chính mình.
- **Tiêu hao theo bộ phận:** mỗi bộ phận đã nhận bao nhiêu vật tư, trị giá bao nhiêu, theo tháng, so với tháng trước.

Cần migration `NotificationSeen`: thêm một cột `ThongBaoDaXemLuc` (có thể trống) vào bảng `AspNetUsers`, không đổi dữ liệu cũ. Lần cài đặt có migration này, `Install-LanHosting.ps1` tự sao lưu database trước khi áp dụng.

## Thông báo

Mọi vai trò đều có chuông ở thanh trên cùng (đường dẫn `/Notifications`). Thông báo chỉ hiện trong web: không gửi email, không cần Internet.

### Con số trên chuông

Số trên chuông = số việc đang chờ cần làm + số tin mới trên yêu cầu của mình. Không có việc hay tin mới thì chuông không có số. Từ 100 trở lên hiện `99+`.

### Việc đang chờ

Tính theo trạng thái hiện tại, nên tự mất khi đã xử lý xong.

| Vai trò | Việc | Mở danh sách |
|---|---|---|
| Quản trị viên | Yêu cầu cấp phát chờ duyệt | Yêu cầu cấp phát, lọc Chờ duyệt |
| Quản trị viên | Phiếu kiểm kê chờ duyệt | Kiểm kê kho, lọc Chờ duyệt |
| Thủ kho | Yêu cầu đã duyệt, chờ xuất hàng | Yêu cầu cấp phát, lọc Đã duyệt |
| Thủ kho | Yêu cầu mới xuất một phần | Yêu cầu cấp phát, lọc Đang cấp phát |
| Quản trị viên, Thủ kho | Sản phẩm cần đặt hàng (nhãn **Để biết**) | Cần đặt hàng |

Dòng **cần đặt hàng** không tính vào số trên chuông, vì nó còn hiện cho đến khi hàng về.

### Tin về yêu cầu của mình

Mọi người (kể cả Quản trị viên, Thủ kho khi tự gửi yêu cầu) nhận tin khi yêu cầu của mình:

- được duyệt (ghi rõ nếu duyệt ít hơn số đề nghị);
- bị từ chối (kèm lý do);
- được xuất hàng (kèm mã phiếu xuất);
- có phiếu xuất bị hủy sau khi xác nhận (số đã cấp được trả lại yêu cầu);
- bị đóng, không cấp phần còn lại (kèm lý do).

Quy tắc:

- Chỉ lấy thay đổi trong **30 ngày** gần nhất, tối đa 50 tin.
- Việc do chính mình làm không thành tin (ví dụ Thủ kho tự xuất hàng cho yêu cầu của mình).
- **Mở trang Thông báo là đã xem.** Web lưu thời điểm mở trang vào `AspNetUsers.ThongBaoDaXemLuc`. Lần sau, chỉ tin xảy ra sau thời điểm đó mới có nhãn **Mới** và được tính vào số trên chuông. Vì lưu trong database nên xem trên điện thoại thì máy tính cũng hết số.
- Bấm vào một tin để mở yêu cầu đó.

## Tiêu hao theo bộ phận

Menu **Tiêu hao theo bộ phận** (đường dẫn `/Consumption`). Quản trị viên và Thủ kho được xem; Nhân viên không thấy và không mở được vì báo cáo có giá trị. Trang chỉ đọc.

### Cách tính

- Lấy từ lịch sử kho, giống cột **Xuất** của báo cáo nhập–xuất–tồn: phiếu xuất đã xác nhận, theo **giá vốn lúc xuất**, tính vào tháng xác nhận (giờ Việt Nam).
- Phiếu xuất bị hủy sau khi xác nhận được **trừ lại ở tháng hủy**. Số của tháng đã qua vì vậy không đổi; một tháng có thể có số âm nếu hủy phiếu của tháng trước.
- Chuyển kho và kiểm kê không phải tiêu hao nên không tính.
- Bộ phận trả lại vật tư thừa (từ 10/12/2026, xem [trả hàng](TRA_HANG.md)) được **trừ ở tháng trả**, cho bộ phận trên phiếu xuất gốc, theo giá đã xuất. Hủy phiếu trả thì cộng lại ở tháng hủy.
- Xem cùng tháng, cùng kho và danh mục thì tổng tiêu hao bằng giá trị cột Xuất trừ cột Bộ phận trả của báo cáo nhập–xuất–tồn cho cả tháng đó.
- **Số phiếu xuất**: phiếu xác nhận trong tháng và chưa bị hủy.

### Dùng trang

1. Chọn **Tháng** (hoặc bấm **Tháng này**, **Tháng trước**), lọc **Kho**, **Bộ phận**, **Danh mục** nếu cần, rồi bấm **Xem báo cáo**.
2. **Theo bộ phận**: giá trị tháng, tháng trước, chênh lệch (kèm %), tỷ lệ trong tổng. Bấm tên bộ phận để xem riêng bộ phận đó.
3. **6 tháng gần nhất**: giá trị từng tháng của mỗi bộ phận. Bấm tên tháng để xem tháng đó.
4. **Chi tiết vật tư**: số lượng và giá trị từng vật tư mỗi bộ phận nhận, tháng này và tháng trước.
5. **Xuất Excel** (`tieu-hao-bo-phan-yyyyMM.xlsx`): chi tiết vật tư, bảng tổng theo bộ phận, bảng 6 tháng và bộ lọc đã dùng. Số là ô số, không có công thức.

Bộ phận đã ngừng sử dụng vẫn hiện nếu có số liệu trong 6 tháng.

## Kiểm thử

InventoryTests có thêm 4 nhóm, chạy trên database tạm:

- Thông báo của nhân viên: tin duyệt (ghi rõ duyệt ít hơn), từ chối kèm lý do, xuất hàng; tự gửi không thành tin; số trên chuông; mở trang thì hết **Mới** và lưu thời điểm.
- Thông báo: tin hủy phiếu xuất và đóng yêu cầu; bỏ tin quá 30 ngày và tin do chính mình làm; việc đang chờ của Quản trị viên và Thủ kho khớp số liệu; hàng cần đặt không tính vào chuông.
- Tiêu hao: quyền; giá trị theo tháng xác nhận; phiếu hủy trừ ở tháng hủy (cả hủy phiếu của tháng trước); so với tháng trước; 6 tháng; khớp cột Xuất của báo cáo nhập–xuất–tồn; lọc tháng và bộ phận.
- Tiêu hao: trang, menu đúng vai trò; từ chối tháng không hợp lệ; Excel có chi tiết, tổng theo bộ phận và 6 tháng.

Nhóm cập nhật cấu trúc database kiểm tra thêm migration `NotificationSeen` (3 migration từ bản cũ).
