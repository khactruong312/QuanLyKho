# Hướng dẫn thẻ kho

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Menu **Thẻ kho** — `/StockCards`. Có thể mở nhanh từ trang **Tồn kho**.

Thẻ kho cho biết tồn của **một sản phẩm** đã thay đổi qua phiếu nào, lúc nào và do ai thực hiện. Trang chỉ đọc, không sửa dữ liệu. Admin và Thủ kho được xem; Nhân viên không được xem vì trang có giá trị tồn.

## Cách xem

1. Chọn sản phẩm. Có thể lọc thêm kho, vị trí, loại thay đổi và khoảng ngày theo giờ Việt Nam, gồm cả ngày đầu và ngày cuối.
2. Bấm vào mã phiếu để mở phiếu nhập, phiếu xuất, phiếu chuyển kho hoặc phiếu kiểm kê gốc.
3. Bấm **Xuất Excel** để tải tệp theo bộ lọc của trang đang xem. Tệp gồm mọi trang, tối đa 20.000 thay đổi trong kỳ (tính cả các loại đang ẩn). Nếu nhiều hơn, hãy chọn khoảng ngày ngắn hơn.

| Loại | Ý nghĩa |
| --- | --- |
| Nhập kho | Phiếu nhập đã xác nhận |
| Xuất kho | Phiếu xuất trực tiếp đã xác nhận |
| Xuất theo yêu cầu | Phiếu xuất gắn với yêu cầu cấp phát |
| Kiểm kê thừa / thiếu | Điều chỉnh khi phiếu kiểm kê được duyệt |
| Chuyển đi / Chuyển đến | Phiếu chuyển kho đã xác nhận: trừ ở vị trí đi, cộng ở vị trí đến |
| Hủy phiếu nhập / Hủy phiếu xuất | Quản trị viên hủy phiếu đã xác nhận; tồn trở về như trước khi xác nhận |
| Bộ phận trả lại / Trả nhà cung cấp | Phiếu trả hàng: bộ phận trả vật tư thừa (tăng), trả hàng lỗi cho nhà cung cấp (giảm). Xem [trả hàng](TRA_HANG.md) |
| Hủy phiếu bộ phận trả / Hủy phiếu trả NCC | Quản trị viên hủy phiếu trả hàng; tồn trở về như trước khi trả |

## Cách tính

```text
Tồn cuối kỳ = Tồn đầu kỳ + Tổng tăng − Tổng giảm
Tổng tăng  = Nhập + Kiểm kê thừa + Chuyển đến + Hủy phiếu xuất + Bộ phận trả + Hủy trả NCC
Tổng giảm  = Xuất + Kiểm kê thiếu + Chuyển đi + Hủy phiếu nhập + Trả NCC + Hủy bộ phận trả
```

- Nếu không chọn **Từ ngày**, tồn đầu kỳ bằng 0 và thẻ kho tính từ thay đổi đầu tiên.
- **Tồn sau** được cộng dồn trong phạm vi kho/vị trí đang xem. Khi xem nhiều vị trí, đây là tổng tồn của các vị trí đó.
- **Loại thay đổi chỉ ẩn bớt dòng.** Bốn số tổng hợp, cột tồn sau và dòng tổng trong Excel vẫn tính đủ mọi loại.
- Giá trị thay đổi lấy từ giá trị tồn trước và sau đã lưu. Vì giá vốn bình quân được làm tròn, số này có thể lệch nhẹ so với thành tiền trên phiếu.

## Kiểm tra dữ liệu

Trang so **tổng số lượng trong toàn bộ lịch sử** với **tồn hiện tại** trong kho/vị trí đã chọn, không phụ thuộc bộ lọc ngày và loại:

- **Màu xanh:** tổng số lượng khớp. Trang không so giá trị và không phát hiện hai sai lệch bù nhau trong cùng phạm vi.
- **Màu đỏ:** hai số không khớp. Hãy tải lại trang, vì có thể vừa có phiếu được xác nhận. Nếu vẫn lệch, có thể dữ liệu đã bị sửa trực tiếp trong SQL Server. Không tự sửa lại trong SQL; hãy sao lưu và kiểm tra nguyên nhân trước.

## Ghi chú kỹ thuật

- `LichSuKho.SoLuongSau` là tồn của riêng một vị trí nên không dùng cho thẻ kho nhiều vị trí. `StockCardService` cộng dồn `SoLuongBienDong` và `GiaTriBienDong` theo `NgayTao`, sau đó theo `Id`.
- Trang web tính tồn sau bằng truy vấn cho tối đa 20 dòng mỗi trang. Excel đọc toàn bộ dòng trong kỳ rồi cộng dồn một lần. Kiểm thử so sánh kết quả của hai cách.
- Quyền: **Xem tồn kho** (`XemTonKho`); service đọc lại quyền trong database. Không có migration mới.
