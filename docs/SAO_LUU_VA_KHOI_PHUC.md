# Sao lưu và khôi phục

Ngày cập nhật: **03/12/2026** (Asia/Saigon). Các script nằm trong `scripts/backup` và chạy được bằng Windows PowerShell 5.1, không cần cài thêm gì.

Mỗi bản sao lưu gồm **database** và **thư mục `App_Data`** (ảnh sản phẩm). Database chỉ lưu tên tệp ảnh, nên thiếu một trong hai thì không khôi phục đầy đủ được.

## Cài lịch sao lưu hằng ngày

1. Cắm ổ ngoài (USB hoặc ổ cứng ngoài) và xem ký tự ổ trong File Explorer, ví dụ `E:`.
2. Mở PowerShell trong thư mục dự án rồi chạy:

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\backup\Install-BackupTask.ps1 -Destination E:\QuanLyKhoKCN-SaoLuu -RunNow
   ```

   - `-Time 22:00` (mặc định): giờ chạy hằng ngày.
   - `-RunNow`: chạy thử một lần ngay sau khi cài.
   - Chạy lại lệnh này để đổi giờ hoặc ổ. Gỡ lịch bằng `-Remove`.
   - Nếu web đã cài chạy trong mạng nội bộ ([hướng dẫn](CHAY_TREN_MANG_NOI_BO.md)), script tự sao lưu `C:\QuanLyKhoKCN\app\App_Data` của bản đang chạy; dòng kết quả in ra thư mục được dùng.
3. Kiểm tra: trang **Tổng quan** của Admin hiện **"Sao lưu tự động đang hoạt động"**, và trong `E:\QuanLyKhoKCN-SaoLuu` có thư mục mang tên ngày giờ.

Script được chép vào `%LOCALAPPDATA%\QuanLyKhoKCN\SaoLuu`, nên lịch vẫn chạy khi đổi nhánh Git trong dự án. **Nếu sửa script trong dự án, hãy chạy lại `Install-BackupTask.ps1`.**

Không cần quyền quản trị Windows. Lịch chạy bằng tài khoản Windows đang dùng và **chỉ khi tài khoản đó đang đăng nhập**; hệ thống không lưu mật khẩu Windows. Nếu đúng giờ đó máy tắt hoặc chưa đăng nhập, lịch sẽ chạy bù khi có thể. Nếu cài trên máy chủ không ai đăng nhập, cần đổi sang chạy bằng tài khoản dịch vụ (làm ở bước cài máy chủ).

## Mỗi lần sao lưu làm gì

1. Kiểm tra ổ đích và chỗ trống.
2. Sao lưu database (có CHECKSUM), rồi `RESTORE VERIFYONLY`.
3. **Khôi phục thử** vào một database tạm, chạy `DBCC CHECKDB`, so số dòng 26 bảng với database đang dùng, rồi xóa database tạm. Nếu có người nhập liệu trong lúc sao lưu, số dòng có thể lệch; khi đó chỉ ghi cảnh báo.
4. Nén `App_Data` thành `App_Data.zip` (trừ log và tệp trạng thái), rồi kiểm tra lại số tệp.
5. Ghi `manifest.json` (kích thước, SHA256, số dòng từng bảng). Chỉ khi mọi bước đạt, thư mục mới được đổi sang tên chính thức `yyyyMMdd-HHmmss`.
6. Xóa bản cũ: giữ **14 bản mới nhất** và **bản đầu tiên của mỗi tháng trong 12 tháng gần nhất**. Chỉ xóa thư mục đúng mẫu tên và có `manifest.json`.
7. Ghi log vào `logs\sao-luu-yyyyMM.log` trên ổ sao lưu, và ghi trạng thái vào `App_Data\backup-status.json` để trang Tổng quan đọc.

Trang **Tổng quan** chỉ hiện trạng thái sao lưu cho Admin, và cảnh báo khi chưa có bản sao lưu, lần gần nhất bị lỗi hoặc **quá 2 ngày** chưa sao lưu thành công.

Hai lần sao lưu không chạy cùng lúc: lần sau sẽ tự bỏ qua. Trên ổ NTFS, script cấp cho tài khoản dịch vụ SQL Server quyền ghi **vào thư mục của lần sao lưu đó**. Ổ FAT32/exFAT không có phân quyền nên không cần cấp. **Lưu ý:** FAT32 không chứa được tệp lớn hơn 4 GB.

## Khôi phục

**Luôn khôi phục thử ra database mới trước.** Cách này không đụng tới database và ảnh đang dùng:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\backup\Restore-QuanLyKhoKCN.ps1 -BackupFolder E:\QuanLyKhoKCN-SaoLuu\20261203-220000 -ContentRoot C:\QuanLyKhoKCN\app
```

`-ContentRoot` là thư mục chứa `App_Data` của web đang chạy: `C:\QuanLyKhoKCN\app` nếu đã cài theo [hướng dẫn mạng nội bộ](CHAY_TREN_MANG_NOI_BO.md), hoặc thư mục dự án nếu chưa cài.

- Script kiểm tra SHA256 của từng tệp; nếu tệp đã thay đổi, script dừng và không khôi phục.
- Database được khôi phục thành `QuanLyKhoKCN_KhoiPhuc_<ngày giờ>`, hoặc tên đặt bằng `-TargetDatabase`. Ảnh được giải nén vào `App_Data.khoi-phuc-<ngày giờ>`.

**Ghi đè dữ liệu đang dùng**, chỉ khi chắc chắn:

1. Tắt web: `powershell -ExecutionPolicy Bypass -File C:\QuanLyKhoKCN\Stop-QuanLyKhoKCN.ps1` (sau khi khôi phục, bật lại bằng `Start-ScheduledTask -TaskName 'QuanLyKhoKCN - Web'`).
2. Chạy lệnh trên kèm `-ReplaceLive`, rồi gõ đúng `KHOI PHUC`.
3. Trước khi ghi đè, script sao lưu bản hiện tại vào `truoc-khoi-phuc-<ngày giờ>` cạnh thư mục sao lưu, và đổi tên `App_Data` hiện tại thành `App_Data.truoc-khoi-phuc-<ngày giờ>`. Nếu khôi phục nhầm, vẫn quay lại được.
4. Mọi dữ liệu nhập sau thời điểm của bản sao lưu sẽ không còn trong database đang dùng.

Hãy thử khôi phục ra database mới **ít nhất mỗi tháng một lần**, rồi xóa database thử khi không cần nữa.

## Lưu ý

- Bản sao lưu chứa toàn bộ dữ liệu kho và tài khoản (đã băm mật khẩu). Hãy cất ổ sao lưu ở nơi an toàn, tách khỏi máy chạy web.
- Nên có thêm một bản ở nơi khác (ổ thứ hai, đổi ổ định kỳ, hoặc lưu ngoài văn phòng) để không mất cả hai khi có cháy, trộm hoặc mã độc.
- Bản sao lưu **chưa được mã hóa**. Nếu ổ có thể bị mất, hãy bật BitLocker To Go cho ổ đó.
- Các tệp `.bak` tạo tay trước đây trong thư mục Backup của SQL Server không thuộc lịch này và không bị tự xóa.
