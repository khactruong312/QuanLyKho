using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace QuanLyKhoKCN.Data;

/// <summary>
/// Lệnh --pending-migrations (chỉ xem) và --update-database (áp dụng): đưa cấu trúc database về đúng các migration có trong bản web này.
/// scripts/lan/Install-LanHosting.ps1 gọi lệnh từ bản web mới, sau khi sao lưu và trước khi thay bản web đang chạy.
/// Luôn đăng nhập SQL bằng tài khoản Windows đang chạy lệnh: tài khoản SQL riêng của web cố ý không có quyền sửa cấu trúc.
/// Không tạo database mới, không đụng database chưa có migration nào và không chạy khi database mới hơn bản web.
/// </summary>
internal static class DatabaseUpdateTool
{
    public const int UpToDate = 0;
    public const int Failed = 1;
    public const int Pending = 2;

    public static async Task<int> RunAsync(IConfiguration configuration, bool apply, TextWriter output)
    {
        var configured = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(configured)) return Fail(output, "Chưa cấu hình ConnectionStrings:DefaultConnection.");
        SqlConnectionStringBuilder settings;
        try { settings = new SqlConnectionStringBuilder(configured); }
        catch (Exception exception) when (exception is ArgumentException or FormatException or KeyNotFoundException) { return Fail(output, "Chuỗi kết nối database không hợp lệ."); }
        if (string.IsNullOrWhiteSpace(settings.DataSource) || string.IsNullOrWhiteSpace(settings.InitialCatalog))
            return Fail(output, "Chuỗi kết nối phải có Server và Database.");

        // Bỏ tài khoản SQL của web (nếu có), dùng tài khoản Windows của người chạy lệnh.
        settings.Remove("User ID");
        settings.Remove("Password");
        settings.Remove("Authentication");
        settings.IntegratedSecurity = true;
        settings.ApplicationName = "QuanLyKhoKCN - cap nhat cau truc database";
        var database = settings.InitialCatalog;
        output.WriteLine($"Database {database} trên {settings.DataSource}, đăng nhập bằng tài khoản Windows {Environment.UserDomainName}\\{Environment.UserName}.");
        try
        {
            // Kiểm tra trên master để không bao giờ tạo database mới vì gõ sai tên.
            var master = new SqlConnectionStringBuilder(settings.ConnectionString) { InitialCatalog = "master" };
            await using (var connection = new SqlConnection(master.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @name;";
                command.Parameters.Add("@name", System.Data.SqlDbType.NVarChar, 128).Value = database;
                if ((int)(await command.ExecuteScalarAsync())! == 0) return Fail(output, $"Không có database {database}. Không có thay đổi nào.");
            }

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(settings.ConnectionString, sql => sql.CommandTimeout(600)).Options;
            await using var db = new ApplicationDbContext(options);
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            if (applied.Count == 0) return Fail(output, $"Database {database} chưa có migration nào nên không phải database của web. Không có thay đổi nào.");
            var unknown = applied.Except(db.Database.GetMigrations()).ToList();
            if (unknown.Count > 0)
                return Fail(output, $"Database đã được cập nhật bởi bản web mới hơn bản này (migration {string.Join(", ", unknown)}). Không có thay đổi nào. Hãy cài đúng bản web mới nhất.");
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count == 0)
            {
                output.WriteLine("Cấu trúc database đã đúng với bản web này.");
                return UpToDate;
            }
            foreach (var migration in pending) output.WriteLine("Cần áp dụng migration: " + migration);
            if (!apply) return Pending;

            // Mỗi migration chạy trong transaction riêng: lỗi giữa chừng thì migration đó được hoàn tác.
            await db.Database.MigrateAsync();
            var remaining = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (remaining.Count > 0) return Fail(output, "Vẫn còn migration chưa áp dụng: " + string.Join(", ", remaining));
            output.WriteLine($"Đã cập nhật cấu trúc database ({pending.Count} migration).");
            return UpToDate;
        }
        catch (Exception exception)
        {
            return Fail(output, $"{(apply ? "Cập nhật" : "Kiểm tra")} cấu trúc database thất bại: {exception.Message}");
        }
    }

    private static int Fail(TextWriter output, string message)
    {
        output.WriteLine("LỖI: " + message);
        return Failed;
    }
}
