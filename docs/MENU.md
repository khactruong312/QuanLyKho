# Menu bên trái

Cập nhật 10/12/2026. Không cần migration.

## Cách chia nhóm

Menu không còn đánh số. Các mục chia ba nhóm; ai không có quyền thì không thấy mục đó:

| Nhóm | Mục (mục con thụt vào trong) |
|---|---|
| Nghiệp vụ kho | Tổng quan, Quản lý sản phẩm, Nhập kho, Xuất kho, Chuyển kho, Trả hàng, Tồn kho (Kiểm kê kho, Thẻ kho, Cần đặt hàng), Yêu cầu cấp phát, In & Quét Barcode/QR |
| Báo cáo & đối tác | Nhà cung cấp, Báo cáo & Thống kê (Tiêu hao theo bộ phận, Chốt sổ tháng) |
| Quản trị & hệ thống | Danh mục, đơn vị & kho; Nhập dữ liệu từ Excel; Nhật ký hoạt động; Quản lý người dùng; Phân quyền |

Mỗi mục ghi quyền cần có; menu đọc quyền của vai trò ở mỗi lần mở trang, nên đổi quyền trên trang [Phân quyền](DANG_NHAP_VA_PHAN_QUYEN.md) thì menu đổi theo ngay. Danh sách nằm ở `Models/ViewModels/AppMenu.cs`. Trang Hướng dẫn lấy tên mục từ cùng danh sách này ("Trên menu: Tồn kho › Thẻ kho"), nên đổi tên ở đó là cả menu lẫn hướng dẫn cùng đổi.

## Cách dùng

- **Mục con**: bấm mũi tên cạnh Tồn kho hoặc Báo cáo & Thống kê để mở/thu. Đang xem trang con thì mục con mở sẵn.
- **Tìm kiếm chức năng** (khi menu có hơn 6 mục): gõ vài chữ, không cần dấu ("the kho"), menu chỉ còn mục khớp; Enter mở mục đầu tiên, Esc xóa ô.
- **Thu gọn menu** (máy tính): nút mũi tên cạnh tên web thu menu thành cột biểu tượng; rê chuột vào biểu tượng để xem tên. Web nhớ lựa chọn bằng cookie `qlk_sidebar` (chỉ lưu "collapsed"/"expanded").
- **Hàng tài khoản** cuối menu: chữ cái đầu của tên, họ tên, vai trò; nút bánh răng mở Đổi mật khẩu, nút cửa ra để Đăng xuất (web hỏi lại trước khi thoát). Menu tài khoản ở góc phải trên cùng vẫn giữ nguyên.
- Trên điện thoại vẫn mở menu bằng nút ba gạch như cũ.
