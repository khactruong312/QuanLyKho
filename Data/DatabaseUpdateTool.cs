using Microsoft.EntityFrameworkCore;

namespace QuanLyKhoKCN.Data;

/// <summary>
/// Lệnh --pending-migrations (chỉ xem) và --update-database (áp dụng): đưa cấu trúc database về đúng các migration có trong bản web này.
/// scripts/lan/Install-LanHosting.ps1 gọi lệnh từ bản web mới, sau khi sao lưu và trước khi thay bản web đang chạy.
/// Luôn đăng nhập SQL bằng tài khoản Windows đang chạy lệnh (xem <see cref="AdminDatabase"/>).
/// Không tạo database mới, không đụng database chưa có migration nào và không chạy khi database mới hơn bản web.
/// </summary>
internal static class DatabaseUpdateTool
{
    public const int UpToDate = 0;
    public const int Failed = AdminDatabase.Failed;
    public const int Pending = 2;

    public static async Task<int> RunAsync(IConfiguration configuration, bool apply, TextWriter output)
    {
        var settings = AdminDatabase.Settings(configuration, "QuanLyKhoKCN - cap nhat cau truc database", output);
        if (settings is null) return Failed;
        var database = settings.InitialCatalog;
        try
        {
            if (!await AdminDatabase.ExistsAsync(settings)) return AdminDatabase.Fail(output, $"Không có database {database}. Không có thay đổi nào.");

            await using var db = AdminDatabase.Context(settings);
            var state = await AdminDatabase.MigrationsAsync(db);
            if (state.Applied.Count == 0) return AdminDatabase.Fail(output, AdminDatabase.NotWebDatabase(database));
            if (state.Unknown.Count > 0) return AdminDatabase.Fail(output, AdminDatabase.NewerDatabase(state.Unknown));
            if (state.Pending.Count == 0)
            {
                output.WriteLine("Cấu trúc database đã đúng với bản web này.");
                return UpToDate;
            }
            foreach (var migration in state.Pending) output.WriteLine("Cần áp dụng migration: " + migration);
            if (!apply) return Pending;

            // Mỗi migration chạy trong transaction riêng: lỗi giữa chừng thì migration đó được hoàn tác.
            await db.Database.MigrateAsync();
            var remaining = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (remaining.Count > 0) return AdminDatabase.Fail(output, "Vẫn còn migration chưa áp dụng: " + string.Join(", ", remaining));
            output.WriteLine($"Đã cập nhật cấu trúc database ({state.Pending.Count} migration).");
            return UpToDate;
        }
        catch (Exception exception)
        {
            return AdminDatabase.Fail(output, $"{(apply ? "Cập nhật" : "Kiểm tra")} cấu trúc database thất bại: {exception.Message}");
        }
    }
}
