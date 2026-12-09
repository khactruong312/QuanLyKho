# Cần đặt hàng và xuất Excel các danh sách

Tài liệu này mô tả hai chức năng thêm ngày 09/12/2026:

- **Cần đặt hàng:** trang liệt kê sản phẩm sắp hết, gợi ý số cần mua thêm, nhà cung cấp và tiền ước tính.
- **Xuất Excel** ở các trang danh sách: phiếu nhập, phiếu xuất, chuyển kho, tồn kho, yêu cầu cấp phát.

Không có migration mới. Cài bản mới chỉ cần chạy lại script cài đặt như mọi lần.

## Cần đặt hàng

Menu **5.3. Cần đặt hàng** (đường dẫn `/Reorders`). Quản trị viên và Thủ kho được xem; Nhân viên không thấy và không mở được vì trang có giá. Trang chỉ đọc, không ghi gì vào database.

### Sản phẩm nào được kiểm tra

Chỉ sản phẩm **đang sử dụng** và có đặt **Tồn kho tối thiểu** hoặc **Điểm đặt hàng lại** (lớn hơn 0). Sản phẩm không đặt hai mức này thì không bao giờ hiện ở đây.

### Cách tính

```
Dự kiến còn = Tồn hiện tại (mọi kho) − Đã duyệt cấp phát nhưng chưa xuất + Số trên phiếu nhập nháp
```

- **Đã duyệt nhưng chưa xuất:** cộng (số được duyệt − số đã cấp) của các yêu cầu đang ở trạng thái Đã duyệt hoặc Đang cấp phát. Yêu cầu Chờ duyệt, Từ chối, Đã hủy, Đã đóng không tính.
- **Phiếu nhập nháp:** hàng đã lập phiếu nhưng chưa xác nhận, coi như sắp về.
- Sản phẩm **cần đặt** khi Dự kiến còn ≤ Điểm đặt hàng lại, hoặc Dự kiến còn < Tồn kho tối thiểu.
- **Mức đặt hàng** = số lớn hơn giữa Điểm đặt hàng lại và Tồn kho tối thiểu.
- **Gợi ý đặt thêm** = Tồn kho tối đa − Dự kiến còn. Sản phẩm chưa có Tồn kho tối đa (hoặc tối đa không lớn hơn mức đặt hàng) thì gợi ý chỉ đưa lên mức đặt hàng, và trang ghi "Chưa có tồn kho tối đa".

Ví dụ: tồn 15, đã duyệt cấp 3 chưa xuất, phiếu nhập nháp 4 → dự kiến còn 16. Điểm đặt hàng lại 20, tối đa 50 → cần đặt, gợi ý 34.

### Nhà cung cấp và giá

| Thông tin | Lấy từ | Khi không có |
|---|---|---|
| Nhà cung cấp | **Nhà cung cấp ưu tiên** của sản phẩm | Nhà cung cấp của lần nhập gần nhất đã xác nhận; không có nữa thì ghi "Chưa có" |
| Đơn giá | Đơn giá của lần nhập gần nhất đã xác nhận | **Giá nhập tham khảo** của sản phẩm (nếu lớn hơn 0); không có nữa thì "Chưa có giá" |

**Tiền ước tính** = Gợi ý đặt thêm × Đơn giá. Sản phẩm chưa có giá không được cộng vào tổng; thẻ **Chưa có giá** cho biết có bao nhiêu sản phẩm như vậy.

### Dùng trang

1. Lọc theo mã/tên/barcode, **Danh mục** hoặc **Nhà cung cấp**. Lọc theo nhà cung cấp để có danh sách gửi cho từng nơi.
2. Bấm **Xuất Excel** để lưu danh sách đang lọc (17 cột, có dòng tổng tiền và dòng giải thích cách tính).
3. Hàng về thì bấm **Lập phiếu nhập** ở dòng đó: phiếu nhập mới mở sẵn sản phẩm.

Sản phẩm thiếu nhiều nhất so với mức đặt hàng nằm trên cùng.

## Xuất Excel các danh sách

| Trang | Ai xuất được | Mỗi dòng Excel là | Tên tệp |
|---|---|---|---|
| 3. Nhập kho | Admin, Thủ kho | một dòng hàng của phiếu | `phieu-nhap-…xlsx` |
| 4. Xuất kho | Admin, Thủ kho | một dòng hàng của phiếu (có cột Yêu cầu cấp phát) | `phieu-xuat-…xlsx` |
| 4.1. Chuyển kho | Admin, Thủ kho | một dòng hàng của phiếu | `chuyen-kho-…xlsx` |
| 5. Tồn kho | Admin, Thủ kho | một sản phẩm; cuối tệp ghi phạm vi kho/vị trí và tổng giá trị | `ton-kho-…xlsx` |
| 5.3. Cần đặt hàng | Admin, Thủ kho | một sản phẩm cần đặt | `can-dat-hang-…xlsx` |
| 9. Yêu cầu cấp phát | Mọi vai trò | một dòng vật tư của yêu cầu; Nhân viên chỉ nhận yêu cầu của mình; không có giá | `yeu-cau-cap-phat-…xlsx` |

- Nút **Xuất Excel** dùng đúng bộ lọc đang xem và lấy **mọi trang**, không chỉ trang đang mở.
- Số lượng và tiền là ô số trong Excel (cộng, lọc được); tệp không có công thức.
- Giá xuất và giá chuyển kho chỉ chốt khi xác nhận, nên phiếu nháp hoặc đã hủy khi còn nháp để trống hai cột giá. Phiếu nhập luôn có đơn giá đã nhập.
- Cột **Còn phải cấp** của yêu cầu chỉ có số khi yêu cầu đang Đã duyệt hoặc Đang cấp phát.
- Mỗi lần xuất tối đa **20.000 dòng**. Nhiều hơn thì web không tạo tệp mà báo lại ngay trên danh sách; hãy lọc theo kho hoặc khoảng ngày ngắn hơn rồi xuất từng phần.
- Xuất Excel ở các trang này không ghi nhật ký hoạt động (chỉ xuất nhật ký mới ghi).

## Kiểm thử

InventoryTests có thêm 2 nhóm, chạy trên database tạm:

- Cần đặt hàng: quyền (khách, Nhân viên bị chặn cả URL lẫn service); chọn đúng sản phẩm (bỏ sản phẩm còn trên mức, không đặt mức, ngừng sử dụng); dự kiến còn trừ số chờ xuất, cộng phiếu nhập nháp, không tính yêu cầu chờ duyệt; gợi ý lên tồn tối đa hoặc mức đặt hàng; nguồn nhà cung cấp/giá; lọc danh mục/nhà cung cấp; thứ tự; thẻ tổng; menu; nút Lập phiếu nhập; Excel 17 cột có dòng tổng.
- Xuất Excel: năm trang xuất đúng bộ lọc và quyền; ô số là số; không có công thức; phiếu xuất nháp để trống giá; Nhân viên chỉ xuất yêu cầu của mình; nút Xuất Excel giữ bộ lọc đang xem.
