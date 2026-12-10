using System.Collections.Concurrent;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Giữ tạm tệp Excel đã kiểm tra không lỗi trong bộ nhớ, chờ người tải lên bấm "Xác nhận nhập" (tối đa 30 phút).
/// Chỉ đúng người đã tải lên mới dùng được mã của tệp. Khởi động lại web thì phải tải lên lại.
/// </summary>
public sealed class ImportUploadStore(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private const int MaxEntries = 20;
    private readonly ConcurrentDictionary<Guid, Entry> entries = new();

    public Guid Add(string owner, byte[] data, string fileName)
    {
        Prune();
        while (entries.Count >= MaxEntries && entries.OrderBy(item => item.Value.Expires).FirstOrDefault() is { Key: var oldest })
            entries.TryRemove(oldest, out _);
        var token = Guid.NewGuid();
        entries[token] = new(owner, data, fileName, clock.GetUtcNow() + Lifetime);
        return token;
    }

    public (byte[] Data, string FileName)? Get(Guid token, string owner)
    {
        Prune();
        return entries.TryGetValue(token, out var entry) && string.Equals(entry.Owner, owner, StringComparison.Ordinal)
            ? (entry.Data, entry.FileName) : null;
    }

    public void Remove(Guid token) => entries.TryRemove(token, out _);

    private void Prune()
    {
        var now = clock.GetUtcNow();
        foreach (var item in entries.Where(item => item.Value.Expires <= now).ToList()) entries.TryRemove(item.Key, out _);
    }

    private sealed record Entry(string Owner, byte[] Data, string FileName, DateTimeOffset Expires);
}
