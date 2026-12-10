using System.Globalization;
using Microsoft.AspNetCore.Authentication;

namespace QuanLyKhoKCN.Security;

/// <summary>
/// Thời hạn tuyệt đối của một lần đăng nhập. Cookie vẫn tự gia hạn khi đang dùng,
/// nhưng không vượt quá mốc này; khi hết hạn phải đăng nhập lại.
/// </summary>
public static class SessionLifetime
{
    public static readonly TimeSpan Maximum = TimeSpan.FromHours(12);
    // Lưu trong AuthenticationProperties nên giữ nguyên khi cookie tự gia hạn hoặc khi đổi mật khẩu.
    private const string Key = ".qlk.expires";

    public static AuthenticationProperties Create(bool persistent, DateTimeOffset now)
    {
        var properties = new AuthenticationProperties { IsPersistent = persistent };
        properties.Items[Key] = (now + Maximum).ToString("O", CultureInfo.InvariantCulture);
        return properties;
    }

    /// <summary>Phiên không có mốc (đăng nhập trước bản cập nhật này) cũng bị coi là hết hạn.</summary>
    public static bool IsValid(AuthenticationProperties properties, DateTimeOffset now)
        => properties.Items.TryGetValue(Key, out var text)
           && DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expires)
           && now < expires && expires - now <= Maximum;
}
