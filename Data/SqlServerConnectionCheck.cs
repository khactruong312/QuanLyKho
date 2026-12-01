using Microsoft.Data.SqlClient;

namespace QuanLyKhoKCN.Data;

/// <summary>
/// Kiểm tra kết nối chỉ đọc; không tạo database, bảng hoặc chạy migration.
/// </summary>
internal static class SqlServerConnectionCheck
{
    public static async Task<int> RunAsync(IConfiguration configuration, TextWriter output)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await output.WriteLineAsync(
                "Chưa cấu hình ConnectionStrings:DefaultConnection. Hãy dùng User Secrets (Development) hoặc biến môi trường ConnectionStrings__DefaultConnection.");
            return 1;
        }

        try
        {
            var settings = new SqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(settings.DataSource)
                || string.IsNullOrWhiteSpace(settings.InitialCatalog))
            {
                await output.WriteLineAsync("Chuỗi kết nối phải có Server và Database.");
                return 1;
            }

            var databaseName = settings.InitialCatalog;
            var serverSettings = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 5
            };

            await using var server = new SqlConnection(serverSettings.ConnectionString);
            await server.OpenAsync();
            await output.WriteLineAsync("Kết nối SQL Server thành công.");

            await using var command = server.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @databaseName;";
            command.CommandTimeout = 5;
            command.Parameters.Add("@databaseName", System.Data.SqlDbType.NVarChar, 128).Value = databaseName;
            var databaseCount = (int)(await command.ExecuteScalarAsync())!;

            if (databaseCount == 0)
            {
                await output.WriteLineAsync(
                    "Database đích chưa tồn tại hoặc tài khoản chưa có quyền xem. Không có thay đổi nào được thực hiện. Hãy kiểm tra quyền hoặc chuẩn bị database ở giai đoạn 2 sau khi duyệt migration.");
                return 2;
            }

            settings.ConnectTimeout = 5;
            await using var database = new SqlConnection(settings.ConnectionString);
            await database.OpenAsync();
            await using var ping = database.CreateCommand();
            ping.CommandText = "SELECT 1;";
            ping.CommandTimeout = 5;
            await ping.ExecuteScalarAsync();
            await output.WriteLineAsync("Kết nối database đích thành công. Kiểm tra chỉ đọc đã hoàn tất.");
            return 0;
        }
        catch (ArgumentException)
        {
            await output.WriteLineAsync("Chuỗi kết nối SQL Server không hợp lệ. Nội dung chuỗi kết nối không được ghi ra log.");
            return 1;
        }
        catch (SqlException exception)
        {
            await output.WriteLineAsync(
                $"Không thể kết nối SQL Server/database (mã lỗi SQL: {exception.Number}). Kiểm tra dịch vụ SQL Server, tên instance, quyền Windows/SQL và cấu hình TLS. Không có thay đổi nào được thực hiện.");
            return 1;
        }
        catch (InvalidOperationException)
        {
            await output.WriteLineAsync("Không thể mở kết nối với cấu hình hiện tại. Hãy kiểm tra chuỗi kết nối và phương thức xác thực.");
            return 1;
        }
    }
}
