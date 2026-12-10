using System.Collections.Concurrent;

namespace QuanLyKhoKCN.Security;

/// <summary>
/// Tạm chặn đoán mật khẩu mà không khóa tài khoản. Nếu khóa tài khoản, người lạ chỉ cần biết tên đăng nhập
/// là có thể đẩy chủ tài khoản (kể cả Admin duy nhất) ra ngoài. Lưu trong bộ nhớ: khởi động lại web sẽ xóa bộ đếm.
/// </summary>
public sealed class LoginThrottle(TimeProvider clock)
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    /// <summary>Cùng tài khoản từ cùng IP: chặn sớm người đang đoán mà chủ tài khoản ở máy khác vẫn vào được.</summary>
    public const int PerAccountAndIp = 5;
    /// <summary>Một IP thử nhiều tài khoản (rải mật khẩu).</summary>
    public const int PerIp = 20;
    /// <summary>Một tài khoản bị thử từ nhiều IP; chỉ dùng như lớp chặn cuối.</summary>
    public const int PerAccount = 50;
    /// <summary>Sai mật khẩu hiện tại ở trang Đổi mật khẩu.</summary>
    public const int PasswordChange = 5;

    private readonly ConcurrentDictionary<string, Counter> counters = new(StringComparer.Ordinal);
    private sealed record Counter(int Count, DateTimeOffset Start);

    public static (string Key, int Limit)[] LoginKeys(string login, string? ip)
    {
        var account = login.Trim().ToUpperInvariant();
        ip ??= "khong-ro";
        return [($"login:{account}|{ip}", PerAccountAndIp), ($"login-ip:{ip}", PerIp), ($"login-account:{account}", PerAccount)];
    }

    public static (string Key, int Limit)[] PasswordChangeKeys(string userId) => [($"password:{userId}", PasswordChange)];

    public bool IsBlocked(IEnumerable<(string Key, int Limit)> keys)
    {
        var now = clock.GetUtcNow();
        return keys.Any(key => counters.TryGetValue(key.Key, out var counter) && now - counter.Start < Window && counter.Count >= key.Limit);
    }

    public void Fail(IEnumerable<(string Key, int Limit)> keys)
    {
        var now = clock.GetUtcNow();
        foreach (var (key, _) in keys)
            counters.AddOrUpdate(key, _ => new(1, now), (_, counter) => now - counter.Start >= Window ? new(1, now) : counter with { Count = counter.Count + 1 });
        if (counters.Count > 10_000)
            foreach (var (key, counter) in counters)
                if (now - counter.Start >= Window) counters.TryRemove(key, out _);
    }

    /// <summary>Đăng nhập đúng chỉ xóa bộ đếm của chính tài khoản trên IP đó, không xóa bộ đếm theo IP.</summary>
    public void Reset(string key) => counters.TryRemove(key, out _);
}
