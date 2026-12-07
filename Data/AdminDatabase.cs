using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace QuanLyKhoKCN.Data;

/// <summary>
/// Kết nối cho các lệnh quản trị chạy trên máy chủ (--update-database, --clear-trial-data...).
/// Luôn đăng nhập SQL bằng tài khoản Windows đang chạy lệnh: tài khoản SQL riêng của web cố ý không có quyền sửa cấu trúc
/// hay xóa lịch sử kho/nhật ký. Chuỗi kết nối của web chỉ dùng để biết máy chủ và database.
/// </summary>
internal static class AdminDatabase
{
    public const int Failed = 1;

    /// <summary>Trạng thái migration: đã áp dụng, có trong database nhưng bản web này không biết (bản mới hơn), còn chờ áp dụng.</summary>
    public sealed record MigrationState(IReadOnlyList<string> Applied, IReadOnlyList<string> Unknown, IReadOnlyList<string> Pending);

    /// <summary>Chuỗi kết nối dùng tài khoản Windows. Trả về null và in LỖI nếu chuỗi kết nối thiếu hoặc sai.</summary>
    public static SqlConnectionStringBuilder? Settings(IConfiguration configuration, string applicationName, TextWriter output)
    {
        var configured = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(configured)) { Fail(output, "Chưa cấu hình ConnectionStrings:DefaultConnection."); return null; }
        SqlConnectionStringBuilder settings;
        try { settings = new SqlConnectionStringBuilder(configured); }
        catch (Exception exception) when (exception is ArgumentException or FormatException or KeyNotFoundException)
        {
            Fail(output, "Chuỗi kết nối database không hợp lệ.");
            return null;
        }
        if (string.IsNullOrWhiteSpace(settings.DataSource) || string.IsNullOrWhiteSpace(settings.InitialCatalog))
        {
            Fail(output, "Chuỗi kết nối phải có Server và Database.");
            return null;
        }

        // Bỏ tài khoản SQL của web (nếu có), dùng tài khoản Windows của người chạy lệnh.
        settings.Remove("User ID");
        settings.Remove("Password");
        settings.Remove("Authentication");
        settings.IntegratedSecurity = true;
        settings.ApplicationName = applicationName;
        output.WriteLine($"Database {settings.InitialCatalog} trên {settings.DataSource}, đăng nhập bằng tài khoản Windows {Environment.UserDomainName}\\{Environment.UserName}.");
        return settings;
    }

    /// <summary>Kiểm tra trên master để không bao giờ tạo database mới vì gõ sai tên.</summary>
    public static async Task<bool> ExistsAsync(SqlConnectionStringBuilder settings)
    {
        var master = new SqlConnectionStringBuilder(settings.ConnectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @name;";
        command.Parameters.Add("@name", System.Data.SqlDbType.NVarChar, 128).Value = settings.InitialCatalog;
        return (int)(await command.ExecuteScalarAsync())! > 0;
    }

    public static ApplicationDbContext Context(SqlConnectionStringBuilder settings)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(settings.ConnectionString, sql => sql.CommandTimeout(600)).Options);

    public static async Task<MigrationState> MigrationsAsync(ApplicationDbContext db)
    {
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        var unknown = applied.Except(db.Database.GetMigrations()).ToList();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        return new(applied, unknown, pending);
    }

    public static string NotWebDatabase(string database) => $"Database {database} chưa có migration nào nên không phải database của web. Không có thay đổi nào.";

    public static string NewerDatabase(IEnumerable<string> unknown)
        => $"Database đã được cập nhật bởi bản web mới hơn bản này (migration {string.Join(", ", unknown)}). Không có thay đổi nào. Hãy cài đúng bản web mới nhất.";

    public static int Fail(TextWriter output, string message)
    {
        output.WriteLine("LỖI: " + message);
        return Failed;
    }
}
