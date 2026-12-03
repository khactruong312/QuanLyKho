# Nhập dữ liệu từ Excel

Dùng khi bắt đầu đưa hệ thống vào sử dụng: nhập danh sách sản phẩm và số tồn đang có trong kho (tồn đầu kỳ) từ một tệp Excel. Chỉ **Admin** dùng được, ở menu **Dữ liệu dùng chung → Nhập dữ liệu từ Excel**.

## Các bước

1. **Tạo kho và vị trí trước** ở mục **Danh mục, đơn vị & kho**. Tệp Excel không tạo kho hay vị trí.
2. Bấm **Tải tệp mẫu**. Tệp có 4 trang:
   - **HuongDan**: giải thích từng cột.
   - **SanPham**: mỗi dòng một sản phẩm.
   - **TonDauKy**: mỗi dòng là số lượng của một sản phẩm tại một vị trí.
   - **MaHienCo**: mã kho, vị trí, đơn vị tính, danh mục và nhà cung cấp đang dùng, để tra cứu khi điền.
3. Điền trang **SanPham** và/hoặc **TonDauKy**. Không đổi tên trang và dòng tiêu đề. Có thể đổi thứ tự cột.
4. Chọn tệp rồi bấm **Kiểm tra tệp**. Hệ thống đọc toàn bộ tệp và liệt kê lỗi theo **trang, dòng, cột**. Bước này **chưa ghi gì**.
5. Sửa lỗi trong Excel, lưu lại, rồi tải lên lần nữa cho đến khi không còn lỗi.
6. Khi tệp hợp lệ, đầu trang có khung viền xanh **"Tệp hợp lệ — CHƯA ghi gì vào hệ thống"**. Xem lại tóm tắt bên dưới: số sản phẩm sẽ tạo, sản phẩm đã có, đơn vị tính và danh mục sẽ tạo mới, tổng tồn theo kho. Sau đó bấm **Xác nhận nhập** trong khung đó, rồi chọn **OK** ở hộp thoại hỏi lại. Chỉ khi thấy trang **"Đã nhập dữ liệu"** thì dữ liệu mới được ghi.
   - Hệ thống kiểm tra lại lần nữa rồi ghi tất cả cùng lúc.
   - Nếu trong lúc đó có người vừa thay đổi dữ liệu và tệp có lỗi mới, hệ thống **không ghi gì** và hiện lỗi.

Tệp đã kiểm tra được giữ **30 phút**, chỉ người đã tải lên mới xác nhận được. Nếu quá thời gian hoặc web vừa khởi động lại, hãy tải tệp lên lại.

## Quy tắc

### Trang SanPham

| Cột | Bắt buộc | Ghi chú |
|---|---|---|
| Mã sản phẩm | Có | Tối đa 50 ký tự, không trùng trong tệp (không phân biệt hoa thường). |
| Tên sản phẩm | Có | Tối đa 200 ký tự. |
| Đơn vị tính | Có | Ghi tên (ví dụ `Cái`) hoặc mã. Nếu chưa có thì hệ thống tạo mới. |
| Danh mục | Có | Ghi tên hoặc mã. Nếu chưa có thì hệ thống tạo mới. |
| Mã nhà cung cấp | Không | Phải có sẵn và đang dùng. |
| Giá nhập tham khảo | Không | Số không âm, tối đa 4 chữ số thập phân. |
| Tồn tối thiểu / Tồn tối đa / Điểm đặt hàng lại | Không | Số không âm, tối đa 3 chữ số thập phân. Tối đa phải lớn hơn hoặc bằng tối thiểu; điểm đặt hàng lại không được lớn hơn tối đa. |
| Hãng sản xuất, Model, Quy cách, Mô tả | Không | |
| Barcode | Không | Chữ không dấu, số, `. _ / -`. Không trùng với sản phẩm khác. |

- **Mã đã có trong hệ thống: giữ nguyên, không sửa.** Muốn sửa sản phẩm thì sửa trên web.
- Đơn vị tính và danh mục chưa có được tạo với mã viết hoa, không dấu (ví dụ `Văn phòng phẩm` có mã `VAN-PHONG-PHAM`). Ở bước kiểm tra, hãy xem kỹ danh sách này để tránh tạo trùng do gõ sai.
- Đơn vị tính, danh mục hoặc nhà cung cấp đã **ngừng sử dụng** sẽ bị báo lỗi. Hãy dùng lại chúng trên web, hoặc chọn cái khác.

### Trang TonDauKy

| Cột | Ghi chú |
|---|---|
| Mã sản phẩm | Sản phẩm có sẵn (đang dùng), hoặc là dòng hợp lệ ở trang SanPham của cùng tệp. |
| Mã kho, Mã vị trí | Phải có sẵn và đang dùng; vị trí phải thuộc kho đó. |
| Số lượng | Lớn hơn 0, tối đa 3 chữ số thập phân. |
| Đơn giá | Giá vốn một đơn vị, lớn hơn hoặc bằng 0, tối đa 4 chữ số thập phân. Không có giá thì ghi `0`. |

- Mỗi cặp sản phẩm–vị trí chỉ được xuất hiện một lần trong tệp. Nếu trùng, hãy gộp số lượng.
- Chỉ nhập được cho sản phẩm **chưa từng có tồn hoặc phiếu** tại vị trí đó. Vì vậy nhập lại cùng một tệp sẽ bị chặn, tồn không bị cộng hai lần. Hàng đã có biến động thì dùng **phiếu nhập** hoặc **kiểm kê**.

### Cách ghi số

- Nên gõ số như bình thường trong Excel (ô số).
- Nếu ô là chữ thì dùng kiểu Việt Nam: `1.234,5` (dấu chấm ngăn nghìn, dấu phẩy thập phân). Ví dụ: `15000`, `12,5`, `1.000.000`.
- Chữ như `1.500` không rõ là 1,5 hay 1.500 nên bị báo lỗi. Hãy viết `1,5` hoặc `1500`, hoặc gõ thành ô số.

### Giới hạn

- Chỉ nhận tệp `.xlsx`. Với tệp `.xls` (Excel cũ) hoặc `.csv`, hãy mở bằng Excel rồi lưu lại dạng `.xlsx`.
- Tệp tối đa 5 MB, mỗi trang tối đa 5.000 dòng. Nhiều hơn thì chia thành nhiều tệp.
- Bảng lỗi hiện tối đa 300 lỗi đầu tiên.

## Sau khi nhập

- Mỗi kho có tồn đầu kỳ được tạo **một phiếu nhập đã xác nhận**:
  - nhà cung cấp là `TONDAUKY` ("Tồn đầu kỳ (nhập từ Excel)"); nhà cung cấp này ở trạng thái ngừng sử dụng nên không hiện khi lập phiếu thường;
  - ghi chú có tên tệp.
- Tồn kho, giá vốn bình quân, thẻ kho và lịch sử kho được ghi giống hệt khi xác nhận phiếu nhập thường. Thẻ kho và báo cáo dùng các số này làm số dư ban đầu.
  - Trong báo cáo nhập–xuất–tồn của **kỳ có ngày nhập**, số này hiện ở cột **Nhập**.
  - Từ kỳ sau, số này nằm trong **tồn đầu kỳ**.
- Phiếu tồn đầu kỳ đã xác nhận nên không sửa hay hủy được. Nếu nhập sai, hãy điều chỉnh bằng **kiểm kê** (hoặc phiếu xuất), giống như mọi chứng từ đã xác nhận khác.
- **Nhật ký hoạt động** ghi:
  - một dòng "Nhập dữ liệu từ Excel" (tên tệp, mã SHA256, số lượng từng loại, mã các phiếu);
  - mỗi sản phẩm, đơn vị tính, danh mục được tạo;
  - mỗi phiếu tồn đầu kỳ.

## Lưu ý vận hành

- **Sao lưu database trước khi nhập** một tệp lớn (xem [SAO_LUU_VA_KHOI_PHUC.md](SAO_LUU_VA_KHOI_PHUC.md)).
- Một tệp tối đa (5.000 sản phẩm và 5.000 dòng tồn) mất khoảng 15–25 giây để ghi trên máy chủ thử, tùy máy đang bận hay rảnh. Trình duyệt sẽ chờ; đừng bấm lại hay đóng trang. Trong lúc đó, các thao tác nhập/xuất khác có thể phải chờ hoặc báo "đang được xử lý, hãy thử lại". Nên nhập ngoài giờ làm việc.
- Không mở trang kiểm tra hai lần rồi bấm xác nhận cả hai. Lần thứ hai sẽ bị chặn vì tồn đầu kỳ đã có.

## Kiểm thử

Nhóm "Nhập Excel" trong `tests/QuanLyKhoKCN.InventoryTests` kiểm tra:

- quyền chỉ Admin và CSRF;
- tệp mẫu;
- báo lỗi theo dòng/cột mà không ghi gì;
- tệp như Excel thật (chuỗi dùng chung, chữ nhiều định dạng, số nhị phân);
- dữ liệu sau khi xác nhận (sản phẩm, đơn vị tính, danh mục, phiếu, tồn, lịch sử, nhật ký);
- token chỉ người tải lên dùng được, và chỉ một lần;
- chặn nhập lại cùng tệp;
- tệp hỏng hoặc độc hại (`.csv`, không phải zip, DTD, zip bomb, quá số dòng, quá dung lượng);
- tệp tối đa 5.000 + 5.000 dòng;
- cách đọc số.
