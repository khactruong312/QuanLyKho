# Chốt sổ tháng và bản in yêu cầu cấp phát

Tài liệu này mô tả hai chức năng thêm ngày 09/12/2026:

- **Chốt sổ tháng:** quản trị viên lưu lại số liệu nhập–xuất–tồn của một tháng đã qua để làm bằng chứng và đối chiếu về sau.
- **Bản in yêu cầu cấp phát:** in phiếu yêu cầu có chỗ ký để làm giấy tờ khi nhận hàng.

Cần migration `MonthClose`: thêm bảng `ChotSoThang`, không đổi dữ liệu cũ. Lần cài đặt có migration này, `Install-LanHosting.ps1` tự sao lưu database trước khi áp dụng.

## Chốt sổ tháng

### Vì sao không phải "khóa sổ"

Mọi thay đổi tồn (xác nhận phiếu, hủy phiếu, duyệt kiểm kê, chuyển kho) đều lấy giờ máy chủ lúc bấm nút. Không ai lập được phiếu lùi ngày vào tháng cũ, nên số của tháng đã qua vốn không đổi. Hủy phiếu của tháng trước được trừ ở tháng hủy.

Vì vậy chốt sổ dùng để **lưu bằng chứng** và **phát hiện số liệu bị sửa**, không cần khóa thêm thao tác nào trong web.

### Dùng trang

Menu **Chốt sổ tháng** (đường dẫn `/MonthCloses`). Chỉ Quản trị viên thấy và mở được.

1. Trang liệt kê 12 tháng gần nhất và mọi tháng đã chốt. Mỗi tháng có trạng thái **Đã chốt**, **Chưa chốt** hoặc **Đang diễn ra**. Chỉ tháng gần nhất chưa chốt có nút màu chính; tháng trước khi có biến động kho ghi "Chưa có biến động kho". Giá trị của tháng đã chốt lấy từ bản chốt; cột **Đối chiếu** so với số tính lại lúc mở trang.
2. Bấm **Chốt sổ tháng MM/yyyy** ở tháng đã kết thúc rồi bấm **OK**. Web lưu số liệu từng sản phẩm ở từng kho: tồn đầu, nhập, xuất, điều chỉnh kiểm kê, chuyển kho, tồn cuối (số lượng và giá trị), cùng người chốt và thời điểm chốt.
3. Bấm **Xem bản chốt** để xem tổng theo kho và kết quả đối chiếu. Bấm **Tải bản đã chốt (Excel)** (`chot-so-yyyyMM.xlsx`) để lưu ra tệp: 20 cột (có Bộ phận trả và Trả NCC từ 10/12/2026), dòng tổng giá trị, tháng, người chốt và kết quả đối chiếu. Số là ô số, không có công thức.
4. Cần chốt lại: ghi **Lý do mở lại** (bắt buộc, tối đa 500 ký tự), bấm **Mở lại sổ tháng MM/yyyy**. Bản chốt bị xóa; lý do và số liệu tổng cũ được ghi vào nhật ký. Lý do không hợp lệ thì web báo ngay dưới ô và giữ nguyên chữ đã gõ.

Quy tắc:

- Chỉ chốt được tháng đã kết thúc (theo giờ Việt Nam). Mỗi tháng chốt một lần.
- Số liệu bản chốt tính cùng cách với báo cáo nhập–xuất–tồn. Xem báo cáo trọn tháng, toàn công ty, thì tổng nhập và tổng xuất bằng bản chốt.

### Đối chiếu

Mỗi lần mở trang chốt sổ, bản chốt hoặc báo cáo trọn một tháng đã chốt, web tính lại số liệu từ lịch sử kho và so với bản chốt. Trang danh sách tính mọi tháng đã chốt trong một lần đọc lịch sử, không đọc lại cho từng tháng.

- **Khớp:** báo cáo của tháng đó ghi "Tháng MM/yyyy đã chốt sổ lúc … bởi …. Số liệu khớp bản đã chốt." (cả bản in và Excel).
- **Lệch N dòng:** có người sửa thẳng database. Web nêu tối đa 5 sản phẩm bị lệch (mã và kho). Cần kiểm tra ngay, đối chiếu với tệp Excel đã lưu và bản sao lưu.

Thủ kho xem được dòng "đã chốt sổ" trên báo cáo nhưng không mở được trang chốt sổ.

### Chặn ghi tồn vào tháng đã chốt

Nếu đồng hồ máy chủ bị lùi về một tháng đã chốt, web từ chối mọi thay đổi tồn với thông báo "Sổ kho đã chốt đến hết tháng MM/yyyy, nhưng giờ máy chủ đang nằm trong tháng đã chốt…". Phiếu vẫn ở trạng thái nháp, tồn không đổi. Chỉnh lại giờ máy chủ rồi xác nhận lại.

### Nhật ký

Mục **Chốt sổ tháng** trong **Nhật ký hoạt động** ghi hai thao tác: **Chốt sổ tháng** (số dòng, tổng nhập, tổng xuất, tồn cuối) và **Mở lại sổ tháng** (lý do, số liệu của bản chốt bị xóa, người chốt và lúc chốt cũ).

### Database

Bảng `ChotSoThang`:

| Cột | Kiểu | Ghi chú |
|---|---|---|
| `Id`, `NgayTao` | int, datetimeoffset | `NgayTao` là lúc chốt |
| `Thang` | date | Ngày 1 của tháng; duy nhất; CHECK `DAY([Thang]) = 1` |
| `NguoiChotId` | nvarchar(128) | FK `AspNetUsers`, bắt buộc |
| `SoLieu` | nvarchar(max) | JSON: mỗi sản phẩm × kho một dòng |
| `SoDong` | int | CHECK `>= 0` |
| `GiaTriNhap`, `GiaTriXuat`, `GiaTriTonCuoi` | decimal(28,4) | Tổng để hiện nhanh và ghi nhật ký |

Lệnh xóa dữ liệu thử cũng xóa bảng này ("Bản chốt sổ tháng").

## Bản in yêu cầu cấp phát

Mở một yêu cầu ở **Yêu cầu cấp phát**, bấm **Bản in** (mở thẻ mới), rồi bấm **In phiếu**. Đường dẫn `/SupplyRequests/Print/{id}`.

- Ai xem được yêu cầu thì in được: Nhân viên chỉ in yêu cầu của mình; Thủ kho và Quản trị viên in mọi yêu cầu.
- Bản in có mã yêu cầu, trạng thái, bộ phận, người đề nghị và lúc gửi, kho cấp, mục đích sử dụng, người duyệt; mỗi vật tư một dòng với số đề nghị, số duyệt, số đã xuất; danh sách phiếu xuất đã ghi nhận.
- Bốn chỗ ký: **Người đề nghị**, **Người duyệt**, **Thủ kho**, **Người nhận hàng**.
- Yêu cầu chưa duyệt (chờ duyệt, từ chối, đã hủy) ghi rõ "CHƯA ĐƯỢC DUYỆT, KHÔNG DÙNG ĐỂ NHẬN HÀNG".
- Bản in không có giá. Phiếu in khổ A4 dọc (các phiếu nhập, xuất, chuyển kho vẫn in khổ ngang).

## Kiểm thử

InventoryTests có thêm 5 nhóm, chạy trên database tạm:

- Bản in yêu cầu: đủ thông tin và 4 chỗ ký; ghi rõ khi chưa duyệt; nhân viên khác không mở được; không lộ giá, mục đích được HTML encode.
- Chốt sổ: chỉ Admin, có mã chống giả mạo; chỉ chốt tháng đã qua, không chốt hai lần; số liệu bản chốt đúng và khớp báo cáo; trang, Excel và báo cáo tháng ghi đã chốt.
- Chốt sổ: chốt hai tháng liền nhau, mỗi tháng đúng số riêng; chỉ tháng gần nhất chưa chốt có nút chính.
- Chốt sổ: sửa thẳng lịch sử kho của tháng đã chốt thì trang và báo cáo báo lệch; chặn ghi tồn khi giờ máy chủ nằm trong tháng đã chốt.
- Chốt sổ: mở lại cần lý do, báo lỗi tại ô và giữ chữ đã gõ, chỉ Admin; nhật ký ghi chốt và mở lại; menu chỉ Admin thấy.

Nhóm cập nhật cấu trúc database kiểm tra thêm migration `MonthClose` (4 migration từ bản cũ).
