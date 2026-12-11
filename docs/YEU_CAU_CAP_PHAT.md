# Hướng dẫn yêu cầu cấp phát vật tư

Ngày cập nhật: **06/12/2026** (Asia/Saigon). Menu **Yêu cầu cấp phát** — `/SupplyRequests`.

## Quy trình

```text
Tạo yêu cầu → Admin duyệt hoặc từ chối → Thủ kho xuất một hoặc nhiều lần → Đủ số được duyệt: Hoàn thành
                                                         ↘ Không xuất tiếp: Admin đóng yêu cầu
```

| Việc | Nhân viên | Thủ kho | Admin |
| --- | --- | --- | --- |
| Tạo yêu cầu | Có, theo bộ phận của tài khoản | Có, được chọn bộ phận | Có, được chọn bộ phận |
| Xem yêu cầu | Chỉ của mình | Tất cả | Tất cả |
| Hủy khi đang chờ duyệt | Của mình | Của mình | Của mình |
| Duyệt/từ chối | Không | Không | Có, trừ yêu cầu do chính mình tạo |
| Lập, sửa, hủy, xác nhận phiếu xuất của yêu cầu | Không | Có | Không |
| Đóng yêu cầu đã duyệt mà chưa xuất đủ | Không | Không | Có |

- Nhân viên cần có bộ phận đang hoạt động mới tạo được yêu cầu. Admin gán bộ phận ở **Quản lý người dùng**.
- Nếu Admin tạo yêu cầu, cần một Admin khác duyệt.
- Trang yêu cầu không hiển thị giá. Nhân viên không thấy tồn theo kho ở trang này.
- Xuất trực tiếp tại **Xuất kho → Tạo phiếu** vẫn dùng được cho Admin và Thủ kho, không cần yêu cầu cấp phát.

## Trạng thái

| Trạng thái | Ý nghĩa |
| --- | --- |
| Chờ duyệt | Người tạo có thể hủy; Admin có thể duyệt hoặc từ chối. |
| Chờ xuất kho | Đã duyệt, chưa xác nhận phiếu xuất nào. Người tạo không hủy được; Admin có thể đóng. |
| Đang cấp phát | Đã xuất một phần. Nếu kho thiếu hàng, yêu cầu ở trạng thái này để xuất tiếp, hoặc Admin đóng nếu không xuất nữa. |
| Hoàn thành | Mọi dòng đã xuất đủ số được duyệt. |
| Đã đóng | Admin đã đóng khi chưa xuất đủ. Số đã cấp giữ nguyên, phần còn lại không được xuất nữa. Có lý do đóng. |
| Từ chối / Đã hủy | Kết thúc, không mở lại. Từ chối phải có lý do. |

Admin có thể duyệt ít hơn số đề nghị, kể cả duyệt 0 cho một số dòng, nhưng phải có ít nhất một dòng lớn hơn 0. Yêu cầu đã gửi không sửa được; nếu nhập sai, hãy hủy và tạo lại.

Yêu cầu **Chờ duyệt**, **Chờ xuất kho** và **Đang cấp phát** ngăn ngừng sử dụng sản phẩm, kho và bộ phận liên quan. Yêu cầu đã đóng không còn ngăn.

## Đóng yêu cầu

Dùng khi yêu cầu đã duyệt nhưng sẽ không xuất tiếp phần còn lại, ví dụ hết hàng, nhà cung cấp ngừng bán, hoặc bộ phận không cần nữa.

1. Nếu yêu cầu còn **phiếu xuất nháp**, Thủ kho xác nhận hoặc hủy các phiếu đó trước. Khi còn phiếu nháp, trang yêu cầu hiện lời nhắc thay cho nút đóng.
2. Admin mở yêu cầu, bấm **Đóng yêu cầu…**, nhập **lý do** (bắt buộc, tối đa 1.000 ký tự), rồi bấm **Xác nhận đóng** và chọn **OK**.
3. Yêu cầu chuyển sang **Đã đóng**:
   - mỗi dòng vẫn hiện số đã duyệt, đã cấp và số **không cấp**;
   - trang yêu cầu hiện người đóng, thời điểm và lý do;
   - nhật ký ghi thao tác "Đóng yêu cầu";
   - tồn kho không thay đổi.

Yêu cầu đã đóng không mở lại được. Nếu bộ phận vẫn cần hàng, hãy tạo yêu cầu mới.

## Xuất hàng theo yêu cầu

1. Thủ kho mở yêu cầu và chọn **Lập phiếu xuất kho**. Kho và bộ phận lấy theo yêu cầu. Hệ thống gợi ý vị trí theo số tồn hiện có; Thủ kho có thể thay đổi.
2. Lưu phiếu nháp. Phiếu nháp **chưa trừ tồn và không giữ chỗ hàng trong kho**, nhưng **được tính vào số đã duyệt** để các phiếu khác của cùng yêu cầu không vượt mức. Hủy phiếu nháp sẽ trả lại phần này.
3. Xác nhận phiếu. Tồn kho, giá vốn, lịch sử kho, số đã cấp, trạng thái yêu cầu và nhật ký được ghi trong cùng một giao dịch. Nếu có lỗi hoặc thiếu tồn, tất cả được hoàn tác.

Quy tắc luôn được kiểm tra trên máy chủ khi lưu và xác nhận:

```text
Đã cấp + các phiếu nháp khác + phiếu đang lưu ≤ Số được duyệt
```

## Ghi chú kỹ thuật

- `SupplyRequestService` xử lý tạo, xem, hủy, duyệt, từ chối và đóng. `InventoryDocumentService` là nơi duy nhất trừ tồn và tăng `SoLuongDaCap`.
- Thứ tự khóa bắt buộc: **chứng từ → yêu cầu cấp phát → tồn kho** (`CatalogOperations.LockAsync`). Không đổi thứ tự này để tránh deadlock.
  - Đóng yêu cầu chỉ giữ khóa yêu cầu. Lập hoặc xác nhận phiếu của cùng yêu cầu cũng cần khóa này, nên không thể chen vào giữa lúc đóng.
  - Không đóng khi còn phiếu nháp, vì vậy không bao giờ có phiếu nháp của yêu cầu đã đóng.
- Id của yêu cầu nguồn lấy từ đường dẫn khi tạo phiếu và từ database khi sửa, không lấy từ form. Không gỡ hoặc đổi được liên kết của phiếu đã lưu.
- Quyền ([Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md)): **Gửi yêu cầu** `GuiYeuCau` (mặc định cả ba vai trò có sẵn), **Duyệt yêu cầu** `DuyetYeuCau` (Quản trị viên; gồm từ chối và đóng yêu cầu), **Xuất hàng theo yêu cầu** `XuatTheoYeuCau` (Thủ kho; cần kèm Xuất kho). Người có quyền duyệt hoặc xuất thấy mọi yêu cầu; người chỉ có quyền gửi thấy yêu cầu của mình. Duyệt và xuất không giao cho cùng một vai trò. Service đọc lại quyền trong database.
- Migration `20261206041649_SupplyRequestClose`:
  - thêm trạng thái `DaDong = 6`;
  - thêm cột `NguoiDongId`, `NgayDong`, `LyDoDong` (đều để trống được);
  - thêm ràng buộc `CK_YeuCauCapPhat_Dong`: chỉ yêu cầu đã đóng mới có người, thời điểm (không trước lúc duyệt) và lý do đóng.

  Migration chỉ thêm cột và ràng buộc, dữ liệu cũ giữ nguyên. Khi chạy lại `Install-LanHosting.ps1`, script tự sao lưu rồi áp dụng migration (xem [CHAY_TREN_MANG_NOI_BO.md](CHAY_TREN_MANG_NOI_BO.md)).

  `Data/Sql/SupplyRequestClose.review.sql` là SQL do EF sinh, **chỉ để đọc rà soát**. Không chạy tệp này bằng SSMS/sqlcmd: các lệnh nằm chung một lô nên SQL Server báo lỗi cột chưa có và không áp dụng gì.
