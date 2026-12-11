# Hiệu ứng chuyển động

Ngày cập nhật: **11/12/2026** (Asia/Saigon). Mọi hiệu ứng nằm trong `wwwroot/css/motion.css` (nạp ở `_Layout` và `_AuthLayout`) và hai đoạn trong `wwwroot/js/site.js`. Không dùng thư viện ngoài, không cần migration.

## Có gì

| Hiệu ứng | Ở đâu | Cách làm |
|---|---|---|
| Chuyển trang | Mọi trang | Nội dung cũ mờ đi (0,12 giây), nội dung mới trượt lên và hiện ra (0,24 giây). Menu trái và thanh trên đứng yên. Dùng View Transitions giữa hai trang (`@view-transition`), chỉ cần CSS. |
| Hiện dần khi vào trang | Mọi trang làm việc, trang đăng nhập | Các khối trong nội dung (tiêu đề, bộ lọc, bảng, thẻ) hiện lần lượt từ dưới lên, cả trang xong trong khoảng 0,5 giây. Thông báo sau khi lưu trượt xuống. Thẻ số liệu và thẻ yêu cầu/kiểm kê hiện từng thẻ. |
| Menu thả xuống | Menu tài khoản và các menu thả xuống | Mở ra kiểu phóng nhẹ (0,16 giây). |
| Khi bấm và rê chuột | Nút, dòng bảng, thẻ bấm được, menu trái | Nút hơi lún khi bấm; dòng bảng đổi màu mượt. Chỉ máy có chuột: thẻ bấm được nhấc lên, biểu tượng menu nhích sang phải. |
| Cuộn mượt | Mọi trang | Bấm liên kết trong trang (mục lục Hướng dẫn, nút Lên đầu trang) thì trang trôi tới chỗ cần đến, chừa chỗ cho thanh trên. |
| Nút **Lên đầu trang** | Trang làm việc | Hiện ở góc dưới bên phải khi đã cuộn xuống hơn một màn hình. Bấm thì lên đầu trang và đưa tiêu điểm bàn phím về đầu nội dung. |
| Parallax | Chỉ trang đăng nhập, máy có chuột | Hình kệ hàng (lớp xa), xe nâng (lớp giữa) và máy quét (lớp gần) dịch theo chuột với độ lệch khác nhau, tạo chiều sâu. Chữ giới thiệu đứng yên. |

Không dùng cuộn có quán tính (kiểu thư viện Lenis): trong bảng dài, trang trôi thêm sau khi dừng tay làm khó dừng đúng dòng và dễ trượt khi quét mã.

## Trình duyệt

- Chuyển trang: Chrome và Edge 126 trở lên, Safari 18.2 trở lên. Trình duyệt khác (Firefox) chuyển trang như bình thường, các hiệu ứng còn lại vẫn có.
- Hiệu ứng dùng thuộc tính `translate`, `scale` riêng: trình duyệt từ năm 2022 trở về sau đều có.

## Nguyên tắc khi sửa

- Chỉ đổi `opacity`, `translate`, `scale`. **Không dùng `transform`** trong `motion.css`: Bootstrap đặt vị trí menu thả xuống bằng `transform`, và hai bên sẽ đè nhau. Bộ kiểm thử Identity báo lỗi nếu thấy `transform:`.
- Hiệu ứng vào trang dùng `animation-fill-mode: backwards`: chạy xong, khối không còn dịch chuyển, nên hộp thoại (`position: fixed`) và phần dính (`sticky`) bên trong vẫn đúng chỗ.
- Giữ ngắn: thủ kho dùng cả ngày, không phải chờ hiệu ứng.
- Máy bật **giảm chuyển động** (Windows: Cài đặt → Trợ năng → Hiệu ứng hình ảnh → tắt Hiệu ứng động): mọi hiệu ứng và chuyển trang tắt. Khi in: không có gì bị ẩn hay mờ, nút Lên đầu trang không in ra.
- Không viết JavaScript trong trang (CSP chặn): parallax và nút Lên đầu trang nằm trong `site.js`, chỉ chạy khi trang có phần tử tương ứng.
