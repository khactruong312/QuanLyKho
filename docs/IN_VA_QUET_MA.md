# Hướng dẫn trang In & Quét Barcode/QR

Ngày cập nhật: **06/12/2026** (Asia/Saigon). Menu **In & Quét Barcode/QR** — `/Barcodes`. Dành cho Admin và Thủ kho.

Trang **chỉ để xem**: không tự lưu phiếu và không thay đổi tồn. Trang có hai thẻ: **Quét mã** và **In tem hàng loạt**.

## Quét mã

Dùng khi cần biết nhanh một món hàng là gì, đang ở vị trí nào, rồi lập phiếu.

1. Mở menu **In & Quét Barcode/QR**. Con trỏ đã nằm sẵn trong ô quét.
2. Quét tem bằng đầu đọc mã. Khi không có máy quét, gõ barcode hoặc mã sản phẩm rồi nhấn Enter.
3. Trang hiện:
   - mã, tên, danh mục, đơn vị tính và mã in trên tem;
   - tồn hiện tại, tồn tối thiểu, vị trí mặc định;
   - **tồn theo từng vị trí** đang có hàng.
4. Bấm nút cần dùng:

| Nút | Tác dụng |
| --- | --- |
| Lập phiếu nhập | Mở phiếu nhập mới có sẵn một dòng của sản phẩm: số lượng 1, vị trí mặc định của sản phẩm (nếu có) và kho của vị trí đó. Còn phải chọn nhà cung cấp, sửa số lượng và nhập đơn giá. |
| Xuất từ vị trí này | Nút nằm trong bảng tồn theo vị trí. Mở phiếu xuất mới có sẵn sản phẩm, vị trí, kho đó và số lượng 1. Còn phải chọn bộ phận và sửa số lượng. |
| Thẻ kho | Xem các lần nhập, xuất, kiểm kê của sản phẩm. |
| In tem | Mở bản in tem của sản phẩm ở thẻ mới. |
| Chi tiết sản phẩm | Mở trang chi tiết sản phẩm. |

Phiếu chỉ được tạo khi bấm **Lưu phiếu nháp**, và tồn chỉ thay đổi khi **xác nhận** phiếu, giống như tạo phiếu bình thường.

Sau mỗi lần quét, ô quét lại trống và sẵn sàng; cứ quét tiếp để xem sản phẩm khác. Nếu lỡ bấm ra chỗ khác (ví dụ một nút), cứ quét: trang tự đưa con trỏ về ô quét.

| Tình huống | Trang báo |
| --- | --- |
| Không tìm thấy mã | Báo không tìm thấy. Kiểm tra lại tem, **tắt Unikey/EVKey** (chuyển sang tiếng Anh) rồi quét lại. |
| Một mã trùng nhiều sản phẩm | Liệt kê các sản phẩm đó, không chọn sẵn sản phẩm nào. Nên sửa barcode hoặc mã sản phẩm để mỗi mã chỉ thuộc một sản phẩm. |
| Sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng | Vẫn hiện thông tin, tồn, nút thẻ kho và in tem, nhưng không có nút lập phiếu. |
| Vị trí hoặc kho đã ngừng sử dụng | Vẫn hiện số tồn ở vị trí đó, nhưng không có nút xuất. |

Mã phải khớp hoàn toàn với **barcode**, **mã QR trên tem** hoặc **mã sản phẩm**, không phân biệt chữ hoa/thường, giống ô quét trong phiếu ([QUET_MA.md](QUET_MA.md)). QR ở trang chi tiết sản phẩm chứa địa chỉ web nên không dùng ở đây.

## In tem hàng loạt

1. Chọn thẻ **In tem hàng loạt**.
2. Lọc sản phẩm theo từ khóa (mã, tên, barcode, thông số), **danh mục**, **kho đang có hàng**, và chọn có lấy cả sản phẩm ngừng sử dụng hay không. Bấm **Lọc**.
3. Mọi sản phẩm trên trang đã được đánh dấu sẵn. Bỏ dấu những sản phẩm không cần in.
4. Chọn loại mã, khổ tem và số tem mỗi sản phẩm. Trang hiện số sản phẩm và tổng số tem đã chọn.
5. Bấm **Mở bản in**. Bản in mở ở thẻ mới. Trong hộp thoại in, chọn đúng khổ giấy, tỷ lệ 100% và không lề.

- Mỗi trang có tối đa **100 sản phẩm**, mỗi lần in tối đa **500 tem**. Nếu nhiều hơn, in từng trang: in xong trang 1 rồi chuyển sang trang 2.
- Tem không có giá. Sản phẩm chưa có barcode thì tem dùng mã sản phẩm.

## Ghi chú kỹ thuật

- `BarcodesController` (`/Barcodes`, `/Barcodes/Labels`) yêu cầu quyền **Xem tồn kho** (`XemTonKho`, luôn đi kèm Xem sản phẩm). `BarcodeService` đọc lại quyền trong database. Nút lập phiếu nhập/xuất chỉ hiện khi có quyền Nhập kho/Xuất kho. Hai trang chỉ đọc dữ liệu.
- Cách khớp mã nằm ở `ProductCodeLookup`, dùng chung với ô quét trong phiếu (`InventoryDocumentService.ScanAsync`).
- Nút lập phiếu dùng `GET /Receipts/Create?productId=…` và `GET /Issues/Create?productId=…&locationId=…`. `InventoryDocumentService.StarterAsync` chỉ điền sẵn khi sản phẩm (cả danh mục, đơn vị tính), vị trí và kho đều đang dùng; nếu không, mở phiếu trống. Khi lưu, máy chủ vẫn kiểm tra toàn bộ phiếu.
- Danh sách in tem dùng cùng cách tìm và thứ tự với trang Quản lý sản phẩm (`ProductCatalogService.LabelPageAsync`) và không đọc giá. Bản in vẫn là `Products/Labels`.
- `wwwroot/js/barcodes.js` đưa con trỏ về ô quét và đếm số tem. Phần trình duyệt **không nằm trong bộ kiểm thử tự động**; cần thử bằng máy quét thật.
- Không có migration mới.
