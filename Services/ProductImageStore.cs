using Microsoft.AspNetCore.Http;

namespace QuanLyKhoKCN.Services;

public sealed class ProductImageStore(IHostEnvironment environment)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    private readonly string directory = FolderFor(environment.ContentRootPath);

    public static string FolderFor(string contentRoot) => Path.Combine(contentRoot, "App_Data", "ProductImages");

    /// <summary>Tên tệp do <see cref="SaveAsync"/> tạo: GUID 32 ký tự và đuôi .jpg, .png hoặc .webp, không có thư mục.</summary>
    public static bool IsStoredName(string? fileName)
    {
        if (fileName is null || fileName.Length is < 36 or > 37 || fileName != Path.GetFileName(fileName)) return false;
        if (Path.GetExtension(fileName) is not (".jpg" or ".png" or ".webp")) return false;
        return Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _);
    }

    public async Task<(string? FileName, string? Error)> SaveAsync(IFormFile? upload, CancellationToken ct)
    {
        if (upload is null) return (null, null);
        if (upload.Length == 0) return (null, "Ảnh sản phẩm không được để trống.");
        if (upload.Length > MaxBytes) return (null, "Ảnh sản phẩm không được vượt quá 5 MB.");
        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            return (null, "Chỉ chấp nhận ảnh JPG, PNG hoặc WebP.");

        await using var input = upload.OpenReadStream();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (memory.Length + count > MaxBytes) return (null, "Ảnh sản phẩm không được vượt quá 5 MB.");
            memory.Write(buffer, 0, count);
        }
        var bytes = memory.ToArray();
        var matches = extension switch
        {
            ".jpg" or ".jpeg" => bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff,
            ".png" => bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
            ".webp" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        if (!matches) return (null, "Nội dung ảnh không khớp định dạng JPG, PNG hoặc WebP.");
        var fileName = Guid.NewGuid().ToString("N") + (extension == ".jpeg" ? ".jpg" : extension);
        var path = Path.Combine(directory, fileName);
        try
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(path, bytes, ct);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (File.Exists(path)) File.Delete(path);
            return (null, "Không thể lưu ảnh sản phẩm. Vui lòng thử lại hoặc liên hệ quản trị viên.");
        }
        return (fileName, null);
    }

    public void Delete(string fileName)
    {
        var path = PathFor(fileName);
        if (path is not null && File.Exists(path)) File.Delete(path);
    }

    // Windows khóa tệp khi ảnh đang được gửi cho trình duyệt, nên thử lại ngắn trước khi bỏ qua.
    public async Task<bool> TryDeleteAsync(string fileName)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Delete(fileName);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (attempt == 5) return false;
                await Task.Delay(100);
            }
        }
    }

    public string? PathFor(string? fileName) => IsStoredName(fileName) ? Path.Combine(directory, fileName!) : null;

    public static string ContentType(string fileName) => Path.GetExtension(fileName) switch
    {
        ".jpg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => "application/octet-stream"
    };
}
