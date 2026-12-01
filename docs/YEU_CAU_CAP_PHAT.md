# Hướng dẫn yêu cầu cấp phát vật tư

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Menu **9. Yêu cầu cấp phát** — `/SupplyRequests`.

## Quy trình

```text
Tạo yêu cầu → Admin duyệt hoặc từ chối → Thủ kho xuất một hoặc nhiều lần → Đủ số được duyệt: Hoàn thành
```

| Việc | Nhân viên | Thủ kho | Admin |
| --- | --- | --- | --- |
| Tạo yêu cầu | Có, theo bộ phận của tài khoản | Có, được chọn bộ phận | Có, được chọn bộ phận |
| Xem yêu cầu | Chỉ của mình | Tất cả | Tất cả |
| Hủy khi đang chờ duyệt | Của mình | Của mình | Của mình |
| Duyệt/từ chối | Không | Không | Có, trừ yêu cầu do chính mình tạo |
| Lập, sửa, hủy, xác nhận phiếu xuất của yêu cầu | Không | Có | Không |

- Nhân viên cần có bộ phận đang hoạt động mới tạo được yêu cầu. Admin gán bộ phận ở **11. Quản lý người dùng**.
- Nếu Admin tạo yêu cầu, cần một Admin khác duyệt.
- Trang yêu cầu không hiển thị giá. Nhân viên không thấy tồn theo kho ở trang này.
- Xuất trực tiếp tại **4. Xuất kho → Tạo phiếu** vẫn dùng được cho Admin và Thủ kho, không cần yêu cầu cấp phát.

## Trạng thái

| Trạng thái | Ý nghĩa |
| --- | --- |
| Chờ duyệt | Người tạo có thể hủy; Admin có thể duyệt hoặc từ chối. |
| Chờ xuất kho | Đã duyệt, chưa xác nhận phiếu xuất nào. Không hủy được. |
| Đang cấp phát | Đã xuất một phần. Nếu kho thiếu hàng, yêu cầu ở trạng thái này để xuất tiếp. |
| Hoàn thành | Mọi dòng đã xuất đủ số được duyệt. |
| Từ chối / Đã hủy | Kết thúc, không mở lại. Từ chối phải có lý do. |

Admin có thể duyệt ít hơn số đề nghị, kể cả duyệt 0 cho một số dòng, nhưng phải có ít nhất một dòng lớn hơn 0. Yêu cầu đã gửi không sửa được; nếu nhập sai, hãy hủy và tạo lại.

Phiên bản này chưa có cách đóng yêu cầu đang cấp phát khi không cấp phần còn lại. Yêu cầu chưa đóng cũng ngăn ngừng sử dụng sản phẩm, kho và bộ phận liên quan.

## Xuất hàng theo yêu cầu

1. Thủ kho mở yêu cầu và chọn **Lập phiếu xuất kho**. Kho và bộ phận lấy theo yêu cầu. Hệ thống gợi ý vị trí theo số tồn hiện có; Thủ kho có thể thay đổi.
2. Lưu phiếu nháp. Phiếu nháp **chưa trừ tồn và không giữ chỗ hàng trong kho**, nhưng **được tính vào số đã duyệt** để các phiếu khác của cùng yêu cầu không vượt mức. Hủy phiếu nháp sẽ trả lại phần này.
3. Xác nhận phiếu. Tồn kho, giá vốn, lịch sử kho, số đã cấp, trạng thái yêu cầu và nhật ký được ghi trong cùng một giao dịch. Nếu có lỗi hoặc thiếu tồn, tất cả được hoàn tác.

Quy tắc luôn được kiểm tra trên máy chủ khi lưu và xác nhận:

```text
Đã cấp + các phiếu nháp khác + phiếu đang lưu ≤ Số được duyệt
```

## Ghi chú kỹ thuật

- `SupplyRequestService` xử lý tạo, xem, hủy, duyệt và từ chối. `InventoryDocumentService` là nơi duy nhất trừ tồn và tăng `SoLuongDaCap`.
- Thứ tự khóa bắt buộc: **chứng từ → yêu cầu cấp phát → tồn kho** (`CatalogOperations.LockAsync`). Không đổi thứ tự này để tránh deadlock.
- Id của yêu cầu nguồn lấy từ đường dẫn khi tạo phiếu và từ database khi sửa, không lấy từ form. Không gỡ hoặc đổi được liên kết của phiếu đã lưu.
- Quyền: `RequestSupplies` (mọi vai trò), `ApproveSupplies` (Admin), `IssueSupplies` (Thủ kho). Service kiểm tra lại vai trò trong database.
- Không có migration mới.
