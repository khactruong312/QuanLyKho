# Trả hàng

Thêm ngày 10/12/2026. Cần migration `ReturnDocuments`; lần cài đặt có migration này, `Install-LanHosting.ps1` tự sao lưu database trước khi áp dụng.

Có hai loại phiếu trả hàng:

- **Bộ phận trả lại:** bộ phận mang vật tư đã nhận nhưng dùng không hết trả lại kho. Phiếu lập từ một **phiếu xuất** đã xác nhận.
- **Trả nhà cung cấp:** kho trả hàng lỗi, sai quy cách cho nhà cung cấp. Phiếu lập từ một **phiếu nhập** đã xác nhận.

Quản trị viên và Thủ kho lập được phiếu trả. Nhân viên không thấy và không mở được.

## Lập phiếu trả

1. Mở phiếu gốc đang **Đã xác nhận**: phiếu xuất (ở **Xuất kho**) hoặc phiếu nhập (ở **Nhập kho**).
2. Bấm **Nhận trả lại** (phiếu xuất) hoặc **Trả nhà cung cấp** (phiếu nhập). Nút chỉ hiện khi phiếu còn dòng chưa trả hết.
3. Bảng hiện từng dòng của phiếu gốc: **Trên phiếu gốc**, **Đã trả** (các phiếu trả chưa hủy), **Còn trả được** và **Đơn giá**.
4. Ghi **Số trả** ở dòng có hàng trả; để trống dòng không trả. Chọn vị trí: bộ phận trả lại thì là vị trí cất hàng; trả nhà cung cấp thì là vị trí lấy hàng ra (mặc định là vị trí trên phiếu gốc, chọn được vị trí khác trong cùng kho).
5. Ghi lý do (bắt buộc, tối đa 500 ký tự) rồi bấm **Lưu và nhận trả lại** hoặc **Lưu và trả nhà cung cấp**.

Phiếu được lập và xác nhận cùng lúc, không có bước nháp. Tồn kho thay đổi ngay khi lưu.

Menu **Trả hàng** (`/Returns`, nằm dưới Chuyển kho) liệt kê mọi phiếu trả, lọc theo mã phiếu trả hoặc mã phiếu gốc, loại, kho, trạng thái và ngày lập; có nút **Xuất Excel**. Trang phiếu gốc có thêm bảng các phiếu trả đã lập từ phiếu đó.

## Giá trị hàng trả

- **Bộ phận trả lại:** hàng vào kho theo **đúng giá đã xuất** cho bộ phận trên dòng phiếu xuất. Vị trí nhận tính lại giá vốn bình quân như khi nhập hàng với giá đó.
- **Trả nhà cung cấp:** hàng ra khỏi kho theo **đúng giá mua** trên dòng phiếu nhập. Giá trị tồn bớt đúng thành tiền của dòng trả, phần còn lại chia cho số còn lại (giống hủy phiếu nhập). Giá vốn làm tròn 4 chữ số thập phân, nên cột **Trả NCC** trên báo cáo có thể lệch thành tiền của phiếu vài phần chục nghìn đồng.
- **Số đã cấp** của yêu cầu cấp phát không đổi khi bộ phận trả lại: hàng đã được cấp, bộ phận chỉ dùng không hết.

## Giới hạn

- Mỗi dòng không trả quá **số trên phiếu gốc trừ số đã trả** bằng các phiếu trả chưa hủy. Hai người lập phiếu trả cùng lúc cho cùng một phiếu gốc thì người sau phải chờ người trước lưu xong, rồi web kiểm tra lại số còn trả được.
- Trả nhà cung cấp: vị trí chọn phải đang có đủ hàng. Không đủ thì web báo vị trí và số đang có, không lưu gì.
- Vị trí phải đang sử dụng và thuộc kho của phiếu gốc.
- **Phiếu gốc có phiếu trả hàng chưa hủy thì không hủy được.** Hủy các phiếu trả trước, rồi mới hủy phiếu gốc.

## Hủy phiếu trả

Chỉ **Quản trị viên** thấy nút **Hủy phiếu trả hàng** trên trang chi tiết phiếu trả. Ghi lý do (bắt buộc, tối đa 500 ký tự) rồi bấm nút:

- Bộ phận trả lại: trừ lại số đã nhận trả, với đúng giá đã nhận. Vị trí không còn đủ hàng (hàng đã xuất đi tiếp) thì không hủy được; hủy phiếu xuất sau trước hoặc kiểm kê.
- Trả nhà cung cấp: cộng lại số đã trả, với đúng giá mua.
- Phiếu chuyển sang **Đã hủy**, được giữ lại để tra cứu cùng người hủy, thời điểm và lý do. Số đã trả của phiếu gốc giảm tương ứng, nên lập lại được phiếu trả đúng.
- Bấm hủy lần hai không làm thay đổi gì thêm.

## Thẻ kho, báo cáo và tiêu hao

- **Thẻ kho** có bốn loại mới: **Bộ phận trả lại** (tăng), **Trả nhà cung cấp** (giảm), **Hủy phiếu bộ phận trả** (giảm), **Hủy phiếu trả NCC** (tăng). Bấm mã phiếu để mở phiếu trả.
- **Báo cáo nhập–xuất–tồn** có hai cột riêng: **Bộ phận trả** (hàng vào kho) và **Trả NCC** (hàng ra khỏi kho). Cột **Nhập** và **Xuất** giữ nguyên số của phiếu gốc. Hủy phiếu trả được trừ vào đúng cột đó (giống hủy phiếu nhập/xuất).

  ```
  Tồn cuối kỳ = Tồn đầu kỳ + Nhập − Xuất + Bộ phận trả − Trả NCC + Điều chỉnh + Chuyển kho
  ```

  Bản Excel có thêm bốn cột (số lượng và giá trị của hai cột trên), tổng cộng 20 cột. Thẻ tổng **Trả lại (bộ phận trả − trả NCC)** chỉ hiện khi kỳ báo cáo có trả hàng.
- **Chốt sổ tháng** lưu thêm hai cột này. Bản chốt lập trước khi có chức năng trả hàng đọc hai cột là 0, nên vẫn khớp nếu tháng đó không có trả hàng.
- **Tiêu hao theo bộ phận** trừ phần bộ phận trả lại vào **tháng trả**, cho bộ phận ghi trên phiếu xuất gốc, theo giá đã xuất. Vì vậy tiêu hao = cột **Xuất** − cột **Bộ phận trả** của báo cáo nhập–xuất–tồn cùng kỳ.

## Database

| Bảng / cột | Nội dung |
| --- | --- |
| `PhieuTraHang` | Mã (`TH-yyyyMMdd-…`), loại (1 bộ phận trả lại, 2 trả nhà cung cấp), kho, phiếu xuất **hoặc** phiếu nhập gốc (CHECK đúng một theo loại, FK cùng kho), trạng thái (1 đã xác nhận, 3 đã hủy), người lập/xác nhận, lý do (bắt buộc), người/thời điểm/lý do hủy. |
| `ChiTietPhieuTra` | Phiếu trả, sản phẩm, vị trí (FK cùng kho), dòng phiếu xuất **hoặc** dòng phiếu nhập gốc (FK buộc cùng sản phẩm), số lượng > 0, đơn giá ≥ 0, thành tiền tính toán. Mỗi dòng gốc chỉ xuất hiện một lần trong một phiếu trả. |
| `LichSuKho` | Thêm `ChiTietPhieuTraId` (FK buộc cùng sản phẩm và vị trí với dòng trả). Loại biến động mới: 8 bộ phận trả lại (dương), 9 trả nhà cung cấp (âm), 10 hủy bộ phận trả lại (âm), 11 hủy trả nhà cung cấp (dương). CHECK nguồn chứng từ được viết lại: mỗi bản ghi có đúng một chứng từ nguồn đúng với loại. |

Migration chỉ thêm bảng, cột, khóa và ràng buộc; không sửa dữ liệu cũ. Tài khoản SQL của web dùng quyền đọc/ghi chung nên dùng được bảng mới mà không phải cấp thêm quyền. Lệnh xóa dữ liệu thử cũng xóa hai bảng mới.

## Kiểm thử

Nhóm kiểm thử kho có thêm 7 nhóm: quyền và dữ liệu sai; bộ phận trả lại (form, tồn, giá vốn, lịch sử, nhật ký); trả nhà cung cấp (giá mua, vị trí không đủ hàng); chặn hủy phiếu gốc, trang và Excel; báo cáo, thẻ kho và tiêu hao; hai phiếu trả đồng thời; hủy phiếu trả.
