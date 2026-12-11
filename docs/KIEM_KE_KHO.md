# Hướng dẫn kiểm kê kho

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Menu **Kiểm kê kho** — `/StockCounts`.

## Quy trình

```text
Thủ kho tạo phiếu (chốt số tồn) → Đếm và nhập số → Gửi duyệt → Admin duyệt hoặc trả lại → Điều chỉnh tồn
```

| Việc | Nhân viên | Thủ kho | Admin |
| --- | --- | --- | --- |
| Xem phiếu kiểm kê | Không | Có | Có |
| Tạo phiếu, nhập số đếm, thêm dòng, chốt lại, gửi duyệt | Không | Có | Không |
| Duyệt | Không | Không | Có, trừ phiếu do chính mình tạo |
| Trả lại để đếm lại (phải có lý do) | Không | Không | Có |
| Hủy khi chưa duyệt | Không | Có | Có |

Mọi Thủ kho đều có thể cùng nhập số đếm trên một phiếu. Nếu hai người cùng sửa, người lưu sau sẽ được yêu cầu tải lại.

## Thủ kho

1. **Tạo phiếu:** chọn kho, lý do và vị trí. Không chọn vị trí nghĩa là toàn bộ kho. Hệ thống chốt số của các dòng có tồn lớn hơn 0. Mỗi phiếu tối đa 300 dòng; nếu nhiều hơn, hãy chia theo vị trí.
2. **Nhập số đếm:** để trống nghĩa là **chưa đếm**; nhập `0` nghĩa là **đã đếm và không còn hàng**. Nút nào trên phiếu đang đếm (trừ **Hủy phiếu**) cũng lưu số đếm trước; nếu thao tác bị lỗi, lần lưu đó cũng được hoàn tác và số vừa nhập vẫn nằm trên màn hình. Khi có xung đột, trang hiện dữ liệu mới nhất nên cần nhập lại.
3. **Thêm hàng tìm thấy:** chọn sản phẩm và vị trí trong cùng kho, kể cả khi hệ thống đang ghi tồn bằng 0.
4. **Gửi duyệt:** cần đếm đủ mọi dòng. Nếu có chênh lệch, phải nhập giải thích.

Khi phiếu đang chờ duyệt, số đếm bị khóa. Nếu Admin trả lại, số đếm cũ được giữ để Thủ kho kiểm tra và sửa.

## Khi có nhập hoặc xuất trong lúc kiểm kê

Nhập/xuất không bị chặn. Dòng nào có tồn thay đổi sau khi chốt số sẽ bị đánh dấu, **kể cả khi số lượng trở về như cũ**:

- Phiếu **đang đếm:** bấm **Chốt lại số tồn**. Hệ thống lấy số tồn mới và xóa số đếm cũ của riêng các dòng này để đếm lại.
- Phiếu **chờ duyệt:** không duyệt được. Admin trả lại phiếu để Thủ kho chốt lại và đếm lại.

Chỉ cần một dòng trong phiếu bị thay đổi, kể cả dòng không có chênh lệch, thì không dòng nào được điều chỉnh.

## Cách tính giá khi duyệt

| Trường hợp | Giá sử dụng |
| --- | --- |
| Thiếu hàng | Giữ giá vốn hiện tại tại vị trí đó |
| Thừa hàng, đang còn tồn và có giá vốn | Giữ giá vốn hiện tại tại vị trí đó |
| Thừa hàng, tồn đang bằng 0 (kể cả khi còn lưu giá vốn cũ) | Giá lớn hơn 0 do Admin nhập, kèm lý do |
| Thừa hàng, còn tồn nhưng giá vốn bằng 0 | Phần thừa dùng giá Admin nhập, sau đó tính bình quân với số đang có |

Giá trị trên phiếu chờ duyệt là **dự tính**. Sau khi duyệt, phiếu hiển thị giá trị điều chỉnh lấy từ lịch sử kho. Giá và lý do Admin nhập được lưu trong lịch sử kho.

Phiếu đã duyệt không sửa hoặc hủy được. Nếu sai, hãy lập phiếu kiểm kê mới. Dòng khớp không tạo biến động trong lịch sử kho.

## Ghi chú kỹ thuật

- `StockCountService.ApproveAsync` là nơi duy nhất điều chỉnh tồn theo kiểm kê. Service dùng cùng khóa `Stock:{sản phẩm}:{vị trí}` và cùng thứ tự với phiếu nhập/xuất, sau đó so `PhienBanTonKho` với rowversion hiện tại. `PhienBanTonKho` rỗng nghĩa là lúc chốt chưa có dòng tồn.
- Tồn, lịch sử kho, trạng thái phiếu và nhật ký được ghi trong cùng một giao dịch. Bấm duyệt lặp không điều chỉnh tồn lần nữa.
- Đọc số tồn lúc chốt dùng `READCOMMITTED` để không giữ khóa dòng tồn; việc kiểm tra chính xác được thực hiện dưới khóa khi duyệt.
- Phạm vi phiếu, giải thích chênh lệch và lý do trả lại được lưu trong `NhatKyHoatDong.ThongDiep`. Khi có chênh lệch, nhật ký ghi số đếm của tối đa 100 dòng để đối chiếu giữa các lần gửi.
- Quyền ([Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md)): **Kiểm kê** `KiemKe` (mặc định Thủ kho) tạo phiếu và nhập số đếm; **Duyệt kiểm kê** `DuyetKiemKe` (Quản trị viên) duyệt hoặc trả lại. Ai có một trong hai quyền thì xem và hủy được phiếu chưa duyệt. Hai quyền này không giao cho cùng một vai trò. Service đọc lại quyền trong database.
- Phiếu mới bắt đầu ngay ở trạng thái **Đang đếm**, không dùng trạng thái `Nhap`. Không có migration mới.
