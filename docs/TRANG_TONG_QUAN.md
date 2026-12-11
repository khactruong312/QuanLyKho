# Trang tổng quan

Cập nhật 10/12/2026. Không cần migration.

Trang hiện theo quyền của vai trò (xem [Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md)). Các thẻ số liệu và biểu đồ cần quyền Xem tồn kho hoặc Xem báo cáo. Mỗi dòng việc cần làm chỉ hiện cho người làm được việc đó; nút và liên kết dẫn tới trang không có quyền thì không hiện. Vai trò không có phần nào trên trang thấy dòng nhắc rằng các chức năng nằm ở menu bên trái.

## Thủ kho và Quản trị viên

- **Việc cần làm** (đầu trang): yêu cầu cấp phát chờ duyệt, chờ xuất, đang cấp dở; phiếu kiểm kê chờ duyệt; phiếu nhập và phiếu xuất nháp chưa xác nhận. Mỗi dòng mở danh sách đã lọc đúng trạng thái. Không có việc gì thì ghi "Không có việc nào đang chờ".
- **Phiếu nhập / Phiếu xuất**: số lớn là số phiếu **đã xác nhận** trong kỳ. Dòng dưới ghi số phiếu nháp tạo trong kỳ.
- **Giá trị nhập / xuất** và **biểu đồ 6 tháng** tính từ lịch sử kho, giống báo cáo nhập–xuất–tồn: phiếu đã xác nhận rồi bị hủy thì giá trị bị trừ ở tháng hủy, tháng cũ giữ nguyên. Biểu đồ bỏ đường "Trung bình Nhập - Xuất".
- **Dưới mức tối thiểu** (trước đây "Cảnh báo Min-Stock"): nút **Nhập hàng** mở phiếu nhập đã chọn sẵn sản phẩm.
- **Hoạt động gần đây**: mã phiếu, yêu cầu, sản phẩm bấm được để mở trang chi tiết.
- Nút **Tải 6 chỉ số (.csv)** tải 6 con số ở hàng thẻ (trước đây ghi "Xuất Excel").

## Nhân viên

Trang chủ hiện **Yêu cầu cấp phát của bạn**: 5 yêu cầu mới nhất kèm trạng thái, nút **Tạo yêu cầu cấp phát** và liên kết xem tất cả. Ô **Tìm vật tư** giữ nguyên.

## Kiểm thử

- CatalogTests: giá trị biểu đồ và kỳ lọc lấy từ lịch sử kho; hủy phiếu ở tháng sau trừ vào tháng hủy, tháng cũ không đổi.
- InventoryTests (nhóm mới): việc cần làm đếm đúng và dẫn tới danh sách đã lọc; nhân viên thấy yêu cầu của mình, không thấy của người khác; nhật ký có liên kết; nút Nhập hàng chọn sẵn sản phẩm; không còn nhãn cũ.
