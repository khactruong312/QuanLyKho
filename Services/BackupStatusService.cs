using System.Text.Json;

namespace QuanLyKhoKCN.Services;

public enum BackupState { Ok, Overdue, Failed, Missing, Unreadable }

/// <param name="Message">Thông báo do script sao lưu ghi lại; chỉ Admin thấy.</param>
public sealed record BackupStatus(BackupState State, DateTimeOffset? LastSuccess, DateTimeOffset? LastAttempt, string? Message, string? Folder);

/// <summary>
/// Đọc tệp trạng thái do scripts/backup/Backup-QuanLyKhoKCN.ps1 ghi (mặc định App_Data/backup-status.json)
/// để trang Tổng quan cảnh báo Admin khi sao lưu lỗi hoặc quá hạn. Không chạy sao lưu.
/// </summary>
public sealed class BackupStatusService(IWebHostEnvironment environment, IConfiguration configuration, TimeProvider clock)
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(2);

    /// <summary>Đường dẫn tệp trạng thái; Backup:StatusFile chỉ dùng khi kiểm thử. Lệnh xóa dữ liệu thử cũng đọc tệp này.</summary>
    public static string StatusFilePath(IConfiguration configuration, string contentRoot)
        => configuration["Backup:StatusFile"] is { Length: > 0 } configured ? configured : Path.Combine(contentRoot, "App_Data", "backup-status.json");

    public BackupStatus Get()
    {
        var path = StatusFilePath(configuration, environment.ContentRootPath);
        string json;
        try
        {
            if (!File.Exists(path)) return new(BackupState.Missing, null, null, null, null);
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return new(BackupState.Unreadable, null, null, null, null); }
        return Evaluate(json, clock.GetUtcNow());
    }

    public static BackupStatus Evaluate(string json, DateTimeOffset now)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            // Tệp hỏng (mảng, chuỗi...) không được làm lỗi trang Tổng quan.
            if (root.ValueKind != JsonValueKind.Object) return new(BackupState.Unreadable, null, null, null, null);
            DateTimeOffset? Time(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(value.GetString(), out var time) ? time : null;
            string? Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            var ok = root.TryGetProperty("ok", out var flag) && flag.ValueKind == JsonValueKind.True;
            var lastSuccess = Time("lastSuccess");
            // Lần chạy cuối thành công nhưng đã quá 2 ngày (máy tắt, rút ổ, lịch bị gỡ...) vẫn phải cảnh báo.
            var state = !ok ? BackupState.Failed : lastSuccess is null || now - lastSuccess > MaxAge ? BackupState.Overdue : BackupState.Ok;
            return new(state, lastSuccess, Time("lastAttempt"), Text("message"), Text("folder"));
        }
        catch (JsonException) { return new(BackupState.Unreadable, null, null, null, null); }
    }
}
