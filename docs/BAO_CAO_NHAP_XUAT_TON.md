# Hướng dẫn báo cáo nhập–xuất–tồn

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Menu **Báo cáo & Thống kê** — `/Reports`.

Báo cáo tổng hợp **tất cả sản phẩm** trong một kỳ. Admin và Thủ kho được xem, in và xuất Excel. Nhân viên không được xem vì báo cáo có giá trị tồn. Trang chỉ đọc, không sửa dữ liệu.

## Cách xem

1. Mặc định là từ ngày đầu tháng này đến hôm nay, theo giờ Việt Nam. Có thể chọn nhanh **Tháng này**, **Tháng trước**, **Năm nay** hoặc nhập khoảng ngày (gồm cả ngày đầu và ngày cuối).
2. Nếu chỉ nhập **Từ ngày**, kỳ kết thúc hôm nay (hoặc đúng ngày đó nếu ngày ở tương lai). Nếu chỉ nhập **Đến ngày**, kỳ bắt đầu từ ngày đầu của tháng đó.
3. Lọc theo kho, danh mục, hoặc mã/tên/barcode sản phẩm. Bấm tên sản phẩm để mở [thẻ kho](THE_KHO.md) cùng kỳ và cùng kho.
4. Mặc định ẩn sản phẩm không có tồn đầu kỳ và không có thay đổi trong kỳ. Sản phẩm có thay đổi bù nhau (ví dụ thừa 2 rồi thiếu 2) vẫn được hiện.

## Cách tính

```text
Tồn cuối kỳ = Tồn đầu kỳ + Nhập − Xuất + Bộ phận trả − Trả NCC + Điều chỉnh + Chuyển kho
```

- **Xuất** gồm xuất trực tiếp và xuất theo yêu cầu cấp phát.
- **Điều chỉnh** là kiểm kê thừa trừ kiểm kê thiếu, nên có thể âm.
- **Bộ phận trả** là hàng bộ phận trả lại kho (theo giá đã xuất); **Trả NCC** là hàng trả nhà cung cấp (theo giá mua). Cột **Nhập** và **Xuất** giữ nguyên số của phiếu gốc. Hủy phiếu trả được trừ vào đúng cột đó. Thẻ tổng **Trả lại (bộ phận trả − trả NCC)** chỉ hiện khi kỳ có trả hàng. Xem [trả hàng](TRA_HANG.md).
- **Nhập** và **Xuất** đã trừ phiếu bị hủy sau xác nhận trong kỳ.
- **Chuyển kho** là hàng chuyển đến trừ hàng chuyển đi, nên có thể âm. Xem toàn công ty thì số lượng chuyển bằng 0. Thẻ tổng **Chuyển kho (đến − đi)** chỉ hiện khi lọc theo kho hoặc khi tổng khác 0. Xem [chuyển kho](CHUYEN_KHO_VA_HUY_PHIEU.md).
- Mỗi ô có số lượng ở trên và giá trị (đ) ở dưới. Dòng tổng **chỉ cộng giá trị**, vì số lượng có đơn vị tính khác nhau.
- Dòng tổng tính **mọi sản phẩm theo bộ lọc**, không chỉ trang đang xem. Mỗi trang có 50 sản phẩm.
- Giá trị lấy từ mức thay đổi giá trị tồn đã lưu. Do giá vốn bình quân được làm tròn, số này có thể lệch nhẹ so với thành tiền trên phiếu.
- Tên, danh mục và đơn vị tính là thông tin **hiện tại** của sản phẩm, kể cả khi xem kỳ cũ.

## In, PDF và Excel

- **Bản in / PDF:** mở bản in khổ A4 ngang, bấm **In hoặc lưu PDF**, rồi chọn máy in hoặc **Save as PDF** trong hộp thoại của trình duyệt. Tiêu đề cột lặp lại ở mỗi trang, dòng tổng nằm ở cuối.
- **Xuất Excel:** số lượng và giá trị nằm ở các cột riêng. Cuối tệp ghi kỳ báo cáo và bộ lọc đã dùng.
- Cả hai đều gồm **mọi trang** của báo cáo.

## Cảnh báo lệch dữ liệu

Với các sản phẩm theo bộ lọc, hệ thống so tổng số lượng của **toàn bộ lịch sử** với **tồn hiện tại** trong kho đã chọn, không phụ thuộc kỳ báo cáo. Nếu lệch, trang web, bản in và Excel đều có cảnh báo, kể cả khi sản phẩm bị ẩn khỏi bảng.

Hãy tải lại trang, vì có thể vừa có phiếu được xác nhận. Nếu vẫn lệch, hãy mở thẻ kho và tìm nguyên nhân trước khi dùng số liệu. Không sửa trực tiếp trong SQL Server. Cảnh báo này không so giá trị và không phát hiện các sai lệch bù nhau trong cùng phạm vi.

## Ghi chú kỹ thuật

- `StockReportService.GetAsync` là nguồn số liệu chung của trang web, bản in và Excel. Các cột số được tính trong một câu lệnh SQL trên `LichSuKho`; dòng tổng được cộng từ chính các dòng của báo cáo.
- Kiểm thử so sánh báo cáo với thẻ kho cho mọi sản phẩm ở nhiều kỳ và kho.
- Mỗi lần mở trang, hệ thống tính toàn bộ báo cáo theo bộ lọc rồi mới chia trang. Cần đo lại tốc độ khi có nhiều dữ liệu thật.
- Quyền: **Xem báo cáo** (`XemBaoCao`); service đọc lại quyền trong database. Không có migration mới.
