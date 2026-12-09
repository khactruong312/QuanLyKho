# Kiểm thử nhập/xuất/tồn/cấp phát/kiểm kê/thẻ kho/báo cáo/quét mã/nhật ký

Project console .NET 10, dùng SQL Server và Kestrel thật; không thêm test framework/NuGet package mới. Chạy tại thư mục gốc bằng tài khoản Windows có quyền tạo/xóa database kiểm thử trên SQL Server cục bộ:

```powershell
dotnet restore tests/QuanLyKhoKCN.InventoryTests/QuanLyKhoKCN.InventoryTests.csproj --locked-mode
dotnet build tests/QuanLyKhoKCN.InventoryTests/QuanLyKhoKCN.InventoryTests.csproj --configuration Release --no-restore --warnaserror
dotnet tests/QuanLyKhoKCN.InventoryTests/bin/Release/net10.0/QuanLyKhoKCN.InventoryTests.dll --isolated-database
```

Đọc cấu hình User Secrets/môi trường để xác định instance cục bộ, chỉ chấp nhận Windows Authentication và không chấp nhận AttachDBFilename. Luôn thay tên database thành `QuanLyKhoKCN_InventoryTests_<GUID32>`; tên phải khớp regex chính xác, không được tồn tại trước khi chạy. Migration hiện có được áp dụng chỉ vào database này.

Tài khoản kiểm thử, mật khẩu ngẫu nhiên và connection string được giữ trong bộ nhớ. Kestrel nhận kết nối tạm qua biến môi trường và dùng cổng localhost riêng. Helper HTTP/AppServer được compile-link từ AuthTests. Không đưa fixture vào `QuanLyKhoKCN`.

Kết quả ngày **11/11/2026**: **23 nhóm đạt**, mã thoát 0. Bao gồm:

1. Schema không đổi và fixture trong database riêng.
2. Quyền URL ba vai trò/khách.
3. Lưu nháp HTTP không thay đổi tồn; bỏ qua trạng thái, người tạo và tổng tiền giả mạo.
4. Sửa riêng dòng hàng vẫn đổi rowversion header; ngăn ghi đè từ bản cũ.
5. Số lượng không hợp lệ, dòng trùng/rỗng/quá 100, vị trí khác kho.
6. Decimal dấu phẩy trong dòng hàng và từ chối xác nhận bản cũ.
7. Tràn tiền rollback; phép tính C# khớp SQL ở biên lớn và điểm làm tròn.
8. CSRF, POST và quyền xác nhận.
9. Nhập đúng một lần, không sửa/hủy sau xác nhận.
10. Bình quân di động, giá xuất chốt tại server, giá xuất lịch sử không đổi khi nhập thêm.
11. Thiếu tồn/lỗi dòng sau không lưu từng phần.
12. Hủy nháp giữ chứng từ, không cho xác nhận lại.
13. Dữ liệu tham chiếu được kiểm tra lại khi xác nhận.
14. Tồn 10, hai phiếu đồng thời xuất 7: một phiếu thành công, tồn 3.
15. Hai request đồng thời xác nhận một phiếu chỉ ghi tồn/lịch sử một lần.
16. Hai phiếu nhập đồng thời tạo đúng một dòng tồn mới.
17. Hủy và xác nhận cạnh tranh chỉ cho một chuyển trạng thái.
18. Tổng tồn vượt precision bị từ chối dù từng dòng nhập hợp lệ.
19. SaveChangesInterceptor gây lỗi sau khi flush tồn/lịch sử và trước lưu audit; kiểm tra toàn bộ transaction rollback.
20. Trang chi tiết/bản in/tồn/bộ lọc, validation ngày và HTML encoding.
21. Lọc tồn theo vị trí, cảnh báo tồn 0, phân trang chứng từ.
22. Service từ chối claim Admin giả khi vai trò thật là Nhân viên.
23. Đối soát toàn bộ số lượng, giá trị và chuỗi lịch sử trước/sau.

Ngày **01/12/2026** bổ sung 10 nhóm cho yêu cầu cấp phát, tổng cộng **33 nhóm đạt**:

- Dữ liệu giả mạo khi tạo yêu cầu, dữ liệu sai, phạm vi xem theo vai trò và HTML encoding.
- Chỉ Admin duyệt và không tự duyệt; duyệt một phần, từ chối, hủy.
- Chỉ Thủ kho xuất; phiếu giữ đúng yêu cầu nguồn và phiếu nháp được tính vào số đã duyệt.
- Xuất nhiều lần, xác nhận lặp, hủy phiếu nháp; hoàn tác khi thiếu tồn hoặc có lỗi giữa chừng.
- Năm vòng thao tác đồng thời; đối soát số đã cấp với các phiếu xuất đã xác nhận.

Cùng ngày bổ sung 10 nhóm cho kiểm kê, tổng cộng **43 nhóm đạt**:

- Quyền, phạm vi kiểm kê, dữ liệu sai, ô trống khác với 0, chống ghi đè, CSRF và HTML encoding.
- Đếm đủ, giải thích chênh lệch, trả lại, không tự duyệt và khóa phiếu sau khi duyệt.
- Giá vốn khi thiếu, thừa, tồn bằng 0 và giá vốn bằng 0; bấm duyệt lặp.
- Nhập/xuất sau khi chốt số (kể cả khi số lượng trở về như cũ), hai phiếu cùng dòng và hoàn tác khi có lỗi.
- Sáu vòng duyệt cùng lúc với xuất kho. Ba vòng dùng `PauseFirstSave` để phiếu xuất giữ khóa tồn trước khi ghi, nên luôn kiểm tra được cả hai thứ tự.
- Đối soát các phiếu đã duyệt với lịch sử kho.

Cùng ngày bổ sung 5 nhóm cho thẻ kho, tổng cộng **48 nhóm đạt**:

- Quyền xem/xuất, bộ lọc sai và giá trị biên.
- Cộng dồn số lượng và giá trị qua nhiều kho/vị trí, các dòng cùng thời điểm và liên kết tới phiếu gốc.
- Ranh giới ngày Việt Nam, tồn các kỳ nối tiếp nhau và các bộ lọc.
- Excel khớp màn hình, không có công thức; tồn sau nối liền giữa các trang.
- Cảnh báo khi tồn bị sửa trực tiếp; thẻ kho của mọi sản phẩm thử khớp tồn hiện tại.

Cùng ngày bổ sung 5 nhóm cho báo cáo nhập–xuất–tồn, tổng cộng **53 nhóm đạt**:

- Quyền xem/in/xuất, bộ lọc sai và giá trị biên.
- Kỳ mặc định lúc nửa đêm giờ Việt Nam, các kỳ nối tiếp và tổng giá trị khớp tồn hiện tại.
- Mọi sản phẩm khớp thẻ kho về số lượng và giá trị ở bốn kỳ/kho.
- Thay đổi bù trừ về 0, các bộ lọc, phân trang và liên kết thẻ kho.
- Bản in và Excel có đủ mọi trang; cảnh báo khi lịch sử lệch tồn.

Cùng ngày bổ sung 2 nhóm cho phần máy chủ của chức năng quét mã, tổng cộng **55 nhóm đạt**:

- Barcode, QR lấy từ hàm tạo tem, mã sản phẩm, mã gần giống, mã trùng và hàng đã ngừng.
- Quyền, kết quả JSON, không ghi dữ liệu và số còn được cấp trên phiếu cấp phát.

Bộ này không chạy JavaScript. Xem phạm vi đã thử trên trình duyệt trong [hướng dẫn quét mã](../../docs/QUET_MA.md).

Cùng ngày bổ sung 5 nhóm cho nhật ký hoạt động, tổng cộng **60 nhóm đạt**:

- Quyền, POST/CSRF, controller chỉ có chức năng xem và xuất, bộ lọc sai và giá trị biên.
- Tìm mật khẩu, hash và stamp trong toàn bộ nhật ký; ẩn trường nhạy cảm, kể cả khi lồng nhau.
- Đăng nhập sai không quy cho chủ tài khoản, so sánh trước/sau và IP của phiếu, cấp phát, kiểm kê.
- Tìm chữ có dấu, các liên kết, mốc ngày Việt Nam và phân trang.
- Excel, ghi nhật ký mỗi lần xuất, giới hạn 10.000 dòng và không xuất nếu không ghi được nhật ký.

Sau đó có thêm các nhóm cho đóng yêu cầu cấp phát, cập nhật cấu trúc database, In & Quét Barcode/QR, cảnh báo sao lưu và nhập Excel; mỗi nhóm in một dòng `PASS` khi chạy. Ngày **07/12/2026** bổ sung nhóm cuối cho lệnh [bắt đầu dùng thật](../../docs/BAT_DAU_DUNG_THAT.md), tổng cộng **76 nhóm đạt**:

- Chạy sau khi các nhóm khác đã tạo đủ loại dữ liệu; thêm ảnh sản phẩm do web tạo và tệp lạ trong thư mục ảnh.
- Xem trước (`--trial-data-summary`) không ghi gì. Lệnh xóa từ chối và không đổi dòng nào khi: thiếu hoặc sai chữ xác nhận, chưa sao lưu, sao lưu lỗi, sao lưu quá 1 giờ, sao lưu của database khác, thiếu tệp `.bak`, web còn kết nối vào database.
- Sau khi xóa: mọi bảng nghiệp vụ còn 0 dòng, nhật ký còn đúng 1 dòng **Xóa dữ liệu thử**; tài khoản, hash, stamp và vai trò giữ nguyên; tài khoản được bỏ gán bộ phận; chỉ ảnh do web tạo bị xóa.
- Chạy lại thì cảnh báo đã xóa một lần. Web khởi động lại, Admin và Nhân viên đăng nhập, mở được các trang chính và trang nhật ký lọc theo loại **Hệ thống**. Khi chỉ còn tài khoản, lệnh trả mã 3.
- Nhóm cập nhật cấu trúc database kiểm tra thêm: lệnh từ chối trên database rỗng, không tồn tại, thiếu migration hoặc mới hơn bản web.

Ngày **09/12/2026** thêm 9 nhóm cho [hủy phiếu đã xác nhận và chuyển kho](../../docs/CHUYEN_KHO_VA_HUY_PHIEU.md), tổng cộng **85 nhóm đạt**. Các nhóm này chạy trước phần đối soát toàn bộ tồn và trước lệnh xóa dữ liệu thử:

- Hủy phiếu: chỉ Admin (Thủ kho, Nhân viên bị chặn cả URL lẫn service và không thấy nút); bắt buộc lý do; chống bản cũ; trả đúng tồn và giá vốn; hủy lặp không tác động; không hủy được phiếu nhập khi hàng đã xuất bớt; hủy phiếu xuất theo yêu cầu thì trả số đã cấp; **Tạo lại phiếu** điền sẵn và lưu thành nháp.
- Chuyển kho: chỉ Admin/Thủ kho; từ chối cùng vị trí, vị trí sai kho, số 0 hoặc mơ hồ, dòng trùng; nháp không đổi tồn; xác nhận trừ/cộng đúng theo giá vốn bình quân, bấm lặp không tác động; thiếu hàng thì cả phiếu không đổi; chuyển nối tiếp trong cùng phiếu.
- Báo cáo và thẻ kho khớp nhau khi có chuyển kho và hủy phiếu, theo từng kho và toàn công ty; Excel báo cáo có 16 cột; nhật ký, danh sách, bản in và menu đúng vai trò.

Cùng ngày thêm 2 nhóm cho [Cần đặt hàng và xuất Excel](../../docs/CAN_DAT_HANG_VA_XUAT_EXCEL.md), tổng cộng **87 nhóm đạt**. Hai nhóm dùng kho và sản phẩm riêng (mã `DHX-`), chạy ngay trước phần đối soát toàn bộ tồn:

- Cần đặt hàng: chỉ Admin/Thủ kho (URL và service); dự kiến còn = tồn − số đã duyệt chưa xuất + phiếu nhập nháp, không tính yêu cầu chờ duyệt; bỏ sản phẩm còn trên mức, không đặt mức hoặc ngừng sử dụng; gợi ý lên tồn tối đa hoặc mức đặt hàng; nhà cung cấp ưu tiên trước, rồi lần nhập gần nhất; giá lần nhập gần nhất trước, rồi giá tham khảo; lọc, thứ tự, thẻ tổng, menu; Excel 17 cột có dòng tổng.
- Xuất Excel tồn kho, phiếu nhập, phiếu xuất, chuyển kho, yêu cầu cấp phát: đúng bộ lọc và quyền, ô số là số, không có công thức; phiếu xuất nháp để trống giá; Nhân viên chỉ xuất yêu cầu của mình; nút giữ bộ lọc.

Cùng ngày thêm 4 nhóm cho [thông báo và tiêu hao theo bộ phận](../../docs/THONG_BAO_VA_TIEU_HAO.md), tổng cộng **91 nhóm đạt**; nhóm cập nhật cấu trúc database nay áp dụng 3 migration (thêm `NotificationSeen`):

- Thông báo: tin duyệt (ghi rõ duyệt ít hơn), từ chối, xuất hàng, hủy phiếu xuất, đóng yêu cầu; không có tin do chính mình làm hoặc quá 30 ngày; số trên chuông; mở trang thì hết Mới; việc đang chờ của Quản trị viên và Thủ kho khớp số liệu; hàng cần đặt không tính vào chuông.
- Tiêu hao theo bộ phận: quyền; giá trị theo tháng xác nhận, phiếu hủy trừ ở tháng hủy; so với tháng trước; 6 tháng; khớp cột Xuất của báo cáo nhập–xuất–tồn; lọc; từ chối tháng sai; Excel. Lịch sử của vài phiếu được dời sang tháng trước bằng câu lệnh UPDATE trong database tạm để có số liệu nhiều tháng.

Tham số decimal trong truy vấn đối chiếu SQL khai báo rõ precision 18 và scale 3/4 để phép thử phản ánh đúng kiểu cột. Không dùng tham số decimal mặc định khi so sánh biên.

`finally` dừng tiến trình Kestrel do bộ thử tạo, dispose host/pool và xóa đúng database tạm đã tạo sau khi xác thực tên. Nếu dọn thất bại, trả lỗi và tên database cần kiểm tra; không chuyển sang xóa database khác. Đây là kiểm thử HTTP và nghiệp vụ, không thực thi JavaScript hoặc kiểm chứng hình ảnh/bố cục giấy in.
