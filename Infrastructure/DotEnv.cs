namespace QuanLyKhoKCN.Infrastructure;

/// <summary>Nạp tệp .env vào biến môi trường của tiến trình trước khi tạo cấu hình ứng dụng.</summary>
public static class DotEnv
{
    /// <remarks>
    /// Không ghi đè biến đã có. Bộ kiểm thử và máy chủ truyền kết nối bằng biến môi trường;
    /// nếu .env ghi đè, kiểm thử có thể chạy nhầm vào database thật.
    /// </remarks>
    public static void Load(string path)
    {
        if (!File.Exists(path)) return;
        var number = 0;
        foreach (var source in File.ReadLines(path))
        {
            number++;
            var line = source.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            // Chỉ tách ở dấu = đầu tiên vì chuỗi kết nối cũng chứa dấu =.
            var separator = line.IndexOf('=');
            var key = separator < 0 ? string.Empty : line[..separator].Trim();
            // Không đưa nội dung dòng vào thông báo lỗi vì có thể chứa mật khẩu.
            if (key.Length == 0) throw new FormatException($"Tệp .env sai ở dòng {number}. Mỗi dòng cần có dạng TEN=gia_tri.");
            var value = line[(separator + 1)..].Trim();
            var quoted = value.Length >= 2 && value[0] == value[^1] && (value[0] == '"' || value[0] == '\'');
            if (quoted) value = value[1..^1];
            if (Environment.GetEnvironmentVariable(key) is null) Environment.SetEnvironmentVariable(key, value);
        }
    }
}
