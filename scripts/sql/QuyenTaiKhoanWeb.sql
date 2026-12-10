-- Quyền của tài khoản SQL mà web dùng, chạy trong database của web bằng tài khoản quản trị SQL.
-- {{USER}} và {{LOGIN}} được script thay bằng tên thật (chỉ chữ, số, gạch dưới).
-- Dùng chung cho scripts/sql/Set-WebSqlLogin.ps1 (bản chạy thật) và tests (AppServer khi QLK_TEST_WEB_SQL_LOGIN=1).
-- Chạy lại nhiều lần không sao.

IF USER_ID(N'{{USER}}') IS NULL
    CREATE USER [{{USER}}] FOR LOGIN [{{LOGIN}}] WITH DEFAULT_SCHEMA = dbo;

-- Chỉ đọc/ghi dữ liệu: không tạo, sửa, xóa bảng; không TRUNCATE; không đổi quyền; không chạm database khác.
-- Bảng mới do migration tạo sau này tự có quyền đọc/ghi qua hai role này.
ALTER ROLE db_datareader ADD MEMBER [{{USER}}];
ALTER ROLE db_datawriter ADD MEMBER [{{USER}}];

-- Lịch sử kho và nhật ký hoạt động chỉ được thêm, không được sửa hay xóa,
-- kể cả khi web có lỗi hoặc bị chiếm quyền. Khi thêm bảng chỉ-ghi-thêm mới, bổ sung vào đây.
DENY UPDATE, DELETE ON OBJECT::dbo.LichSuKho TO [{{USER}}];
DENY UPDATE, DELETE ON OBJECT::dbo.NhatKyHoatDong TO [{{USER}}];

-- Lịch sử migration chỉ do quản trị viên ghi khi cập nhật cấu trúc database.
DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.__EFMigrationsHistory TO [{{USER}}];
