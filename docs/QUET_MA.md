# Hướng dẫn quét mã trong phiếu nhập/xuất

Ngày cập nhật: **01/12/2026** (Asia/Saigon). Dùng khi tạo hoặc sửa phiếu nháp nhập/xuất, gồm phiếu xuất theo yêu cầu cấp phát. Dành cho Admin và Thủ kho; phiếu cấp phát chỉ dành cho Thủ kho.

Quét mã chỉ **chọn sản phẩm và số lượng trên màn hình**. Thao tác này không tự lưu hoặc xác nhận phiếu và không thay đổi tồn.

Muốn tra nhanh một mã (tồn ở từng vị trí) hoặc in tem cho nhiều sản phẩm, dùng menu **In & Quét Barcode/QR** ([hướng dẫn](IN_VA_QUET_MA.md)).

## Chuẩn bị

1. Dùng máy quét hoạt động như bàn phím (USB hoặc Bluetooth), đọc được Code 128. Cần máy đọc 2D nếu quét QR.
2. Cài máy quét **gửi phím Enter sau mỗi mã**. Đây thường là cài đặt mặc định; nếu không, xem hướng dẫn của máy.
3. **Tắt bộ gõ tiếng Việt (Unikey/EVKey)** hoặc chuyển sang tiếng Anh. Kiểu gõ Telex có thể đổi `DD` trong mã QR thành `Đ`.
4. In thử và quét một tem trước khi in nhiều.

## Cách dùng

Đặt con trỏ vào ô **Quét barcode/QR hoặc gõ mã rồi nhấn Enter**, sau đó quét. Khi chưa có máy quét, gõ mã rồi nhấn Enter. Kết quả của 8 lần xử lý gần nhất hiện bên dưới ô quét.

| Tình huống | Kết quả |
| --- | --- |
| Sản phẩm chưa có trong phiếu | Thêm dòng có số lượng 1. Người dùng chọn vị trí; phiếu nhập còn phải nhập đơn giá (ô giá được để trống) |
| Đang có một dòng của sản phẩm | Cộng thêm 1 |
| Đang có nhiều dòng của sản phẩm | Không cộng; đánh dấu các dòng để người dùng tự sửa |
| Không tìm thấy mã, mã trùng nhiều sản phẩm hoặc hàng đã ngừng | Báo lỗi, không thay đổi phiếu |
| Phiếu cấp phát: sản phẩm không được duyệt hoặc sẽ vượt số còn được cấp | Báo lỗi, không thay đổi phiếu |
| Mất mạng hoặc hết phiên đăng nhập | Báo lỗi, không thay đổi phiếu |

- Mã phải khớp hoàn toàn với **barcode**, **mã QR trên tem** hoặc **mã sản phẩm**; không phân biệt chữ hoa và chữ thường. QR ở trang chi tiết sản phẩm chứa địa chỉ web nên không dùng được trong ô quét.
- Phiếu cấp phát được điền sẵn số lượng theo số còn được cấp và tồn hiện có. Muốn đếm bằng máy quét từ đầu, hãy giảm số lượng hoặc xóa dòng trước khi quét.
- Khi quét liên tục, mã được xử lý theo thứ tự. Nút **Lưu phiếu nháp** bị khóa cho đến khi xử lý xong.
- Sau khi sửa số lượng hoặc đơn giá, nhấn Enter để về ô quét.
- Khi lưu và xác nhận, máy chủ vẫn kiểm tra toàn bộ phiếu như trước.

## Khi quét nhầm vào ô khác

Nếu con trỏ ở ô khác trong phiếu, trang nhận ra kiểu gõ nhanh của máy quét (từ 4 ký tự, các phím cách nhau tối đa 50 ms và kết thúc bằng Enter). Trang trả lại giá trị cũ của ô và xử lý mã như một lần quét.

Đây chỉ là lớp bảo vệ thêm. Máy quét chậm, kết nối Bluetooth không ổn định, mã dưới 4 ký tự hoặc máy không gửi Enter có thể không được nhận ra. **Luôn đặt con trỏ vào ô quét và kiểm tra số lượng trước khi lưu.**

## Giới hạn

- Chưa quét bằng camera điện thoại. Chức năng này thường cần HTTPS.
- Chưa dùng quét mã trong phiếu kiểm kê hoặc form tạo yêu cầu cấp phát.
- Không đọc số lô, hạn dùng, serial hoặc số lượng trong mã.

## Ghi chú kỹ thuật

- `GET /Receipts/Scan` và `GET /Issues/Scan` gọi `InventoryDocumentService.ScanAsync`. Hai địa chỉ này chỉ đọc, yêu cầu quyền Nhập kho (`NhapKho`) hoặc Xuất kho (`XuatKho`) theo loại phiếu và đọc lại quyền trong database. Service đọc cả sản phẩm đã ngừng để phát hiện mã trùng, sau đó so lại theo từng ký tự, không phân biệt chữ hoa/thường.
- `wwwroot/js/document-scan.js` xử lý hàng đợi, dòng hàng và việc quét nhầm ô. Phần chặn số còn được cấp trên trình duyệt chỉ để báo sớm; `ValidateRequestAsync` trên máy chủ mới là lớp kiểm tra bắt buộc.
- Bộ kiểm thử tự động kiểm tra phần máy chủ. Phần trình duyệt đã được thử bằng sự kiện bàn phím trong Chrome nhưng **không nằm trong bộ kiểm thử của dự án**. Khi sửa script, cần thử lại các tình huống ở trên. Trước khi sử dụng, cần thử bằng máy quét thật.
- Không có migration mới.
