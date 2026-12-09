# Chuyển kho và hủy phiếu đã xác nhận

Tài liệu này mô tả hai chức năng thêm ngày 09/12/2026:

- **Chuyển kho:** đưa hàng từ một vị trí sang vị trí khác, cùng kho hoặc khác kho, bằng một phiếu.
- **Hủy phiếu đã xác nhận:** Quản trị viên hủy một phiếu nhập hoặc phiếu xuất đã xác nhận nhưng lập sai. Tồn kho trở về như trước khi xác nhận phiếu đó.

Cả hai cần migration `DocumentCancelAndTransfer`. Lần cài đặt có migration này, `Install-LanHosting.ps1` tự sao lưu database trước khi áp dụng.

## Chuyển kho

Menu **4.1. Chuyển kho** (đường dẫn `/Transfers`). Quản trị viên và Thủ kho được dùng; Nhân viên không thấy và không mở được.

1. Bấm **+ Tạo phiếu chuyển**, chọn **Kho đi** và **Kho đến**. Chỉ đổi vị trí trong một kho thì chọn cùng một kho ở cả hai ô.
2. Mỗi dòng gồm sản phẩm, **Vị trí đi**, **Vị trí đến** và **Số lượng**. Vị trí đi phải thuộc kho đi, vị trí đến phải thuộc kho đến, hai vị trí phải khác nhau. Tối đa 100 dòng; không lặp lại cùng sản phẩm với cùng cặp vị trí.
3. **Lưu phiếu nháp** chưa làm thay đổi tồn kho. Kho của phiếu đã lưu không đổi được.
4. **Xác nhận chuyển kho** trừ hàng ở vị trí đi và cộng ở vị trí đến trong cùng một giao dịch. Một dòng không đủ hàng thì cả phiếu không được xác nhận.
5. Phiếu nháp hủy được bằng **Hủy phiếu nháp**. Phiếu chuyển đã xác nhận không hủy được; chuyển nhầm thì lập phiếu chuyển ngược lại.

### Giá trị hàng chuyển

- Hàng chuyển mang theo **giá vốn bình quân của vị trí đi** tại lúc xác nhận. Giá này được lưu ở cột giá vốn của từng dòng.
- Vị trí đi giữ nguyên giá vốn. Vị trí đến tính lại giá vốn bình quân như khi nhập hàng với giá đó.
- Tổng giá trị tồn của công ty không đổi, chỉ có thể lệch vài đồng lẻ do làm tròn giá vốn 4 chữ số thập phân.

### Thẻ kho và báo cáo

- Thẻ kho có hai loại mới: **Chuyển đi** (giảm) và **Chuyển đến** (tăng). Bấm mã phiếu để mở phiếu chuyển.
- Báo cáo nhập–xuất–tồn có cột **Chuyển kho** = hàng chuyển đến − hàng chuyển đi. Xem một kho thì cột này cho biết kho đó nhận thêm hay chuyển bớt bao nhiêu. Xem toàn công ty thì số lượng chuyển bằng 0. Bản Excel có thêm hai cột **Chuyển kho - SL** và **Chuyển kho - Giá trị (đ)**.
- Chuyển kho **không** được tính vào cột Nhập hay Xuất.

## Hủy phiếu đã xác nhận

Chỉ **Quản trị viên** thấy nút này, trên trang chi tiết của phiếu nhập hoặc phiếu xuất đang ở trạng thái **Đã xác nhận**.

1. Ghi **Lý do hủy phiếu (bắt buộc)**, tối đa 500 ký tự.
2. Bấm **Hủy phiếu đã xác nhận**. Mọi dòng của phiếu được trả ngược lại:
   - Phiếu nhập: trừ lại số đã nhập ở từng vị trí, bỏ phần giá trị của phiếu ra khỏi giá vốn bình quân.
   - Phiếu xuất: cộng lại số đã xuất với đúng giá đã xuất.
3. Phiếu chuyển sang **Đã hủy sau xác nhận**. Phiếu cũ không bị xóa: người hủy, thời điểm và lý do hiện trên phiếu, bản in và nhật ký hoạt động.
4. Bấm **Tạo lại phiếu** để mở phiếu nháp mới đã điền sẵn kho, đối tác, ghi chú và các dòng. Sửa chỗ sai rồi lưu và xác nhận như bình thường.

### Giới hạn

- **Không hủy được phiếu nhập** khi một vị trí của phiếu không còn đủ hàng (hàng đã xuất đi một phần). Web báo vị trí và số đang có. Hủy các phiếu xuất sau trước, hoặc dùng phiếu kiểm kê.
- **Phiếu xuất theo yêu cầu cấp phát:** hủy phiếu thì trừ lại **số đã cấp** của từng dòng yêu cầu. Yêu cầu trở về **Đã duyệt** (nếu chưa cấp gì) hoặc **Đang cấp phát**; yêu cầu đã đóng thì giữ nguyên trạng thái. Phiếu này không có nút **Tạo lại phiếu**; lập phiếu mới từ yêu cầu.
- Hủy lần hai cùng một phiếu không làm thay đổi gì thêm.
- Thủ kho bấm thử đường dẫn hủy sẽ nhận lỗi không có quyền.

### Thẻ kho và báo cáo

- Thẻ kho có hai loại mới: **Hủy phiếu nhập** (giảm) và **Hủy phiếu xuất** (tăng), ghi chú "Hủy <mã phiếu>: <lý do>".
- Báo cáo nhập–xuất–tồn trừ phiếu đã hủy khỏi cột tương ứng: hủy phiếu nhập làm giảm cột **Nhập**, hủy phiếu xuất làm giảm cột **Xuất**. Nếu phiếu và lần hủy nằm trong cùng kỳ thì hai số bù nhau.
- Trang Tổng quan và lịch sử nhà cung cấp chỉ tính phiếu đang **Đã xác nhận**, nên phiếu đã hủy không còn được tính.

## Database

| Bảng / cột | Nội dung |
| --- | --- |
| `PhieuNhap`, `PhieuXuat` | Thêm `NguoiHuyId`, `NgayHuy`, `LyDoHuy`. Trạng thái `3` = đã hủy sau xác nhận. CHECK bắt buộc đủ ba cột khi trạng thái là 3 và cấm khi khác 3. |
| `PhieuChuyenKho` | Mã, kho đi, kho đến, trạng thái (0 nháp, 1 đã xác nhận, 2 đã hủy), người tạo/xác nhận, ghi chú. |
| `ChiTietPhieuChuyen` | Sản phẩm, vị trí đi (thuộc kho đi), vị trí đến (thuộc kho đến), số lượng, giá vốn, thành tiền tính toán. CHECK hai vị trí khác nhau. |
| `LichSuKho` | Thêm `ChiTietPhieuChuyenId`. Loại biến động mới: 4 hủy nhập (âm), 5 hủy xuất (dương), 6 chuyển đi (âm), 7 chuyển đến (dương). Mỗi dòng chứng từ chỉ có một bản ghi cho mỗi loại. |

Migration chỉ thêm cột, bảng, khóa và ràng buộc; không sửa dữ liệu cũ. Xem SQL tại `Data/Sql/DocumentCancelAndTransfer.review.sql`. Tài khoản SQL của web dùng quyền đọc/ghi chung nên dùng được bảng mới mà không phải cấp thêm quyền. Lệnh xóa dữ liệu thử cũng xóa hai bảng mới.
