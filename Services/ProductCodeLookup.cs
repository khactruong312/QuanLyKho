using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Tìm sản phẩm theo đúng mã quét: barcode, nội dung QR trên tem (MaQuet) hoặc mã sản phẩm.
/// Chỉ bỏ qua khác biệt chữ hoa/thường, không tìm gần đúng. Dùng chung cho ô quét trong phiếu và trang In &amp; Quét.
/// </summary>
internal static class ProductCodeLookup
{
    public const int MaxLength = 200;

    /// <summary>Mọi sản phẩm khớp mã, kể cả sản phẩm đã ngừng: một mã trỏ tới hai sản phẩm thì nơi gọi không được tự chọn.</summary>
    public static async Task<IReadOnlyList<ProductCodeMatch>> FindAsync(ApplicationDbContext db, string code, CancellationToken ct)
    {
        var scanCode = Guid.TryParse(code, out var parsed) && parsed != Guid.Empty ? parsed : (Guid?)null;
        var candidates = await db.SanPhams.AsNoTracking()
            .Where(row => row.Barcode == code || row.MaSanPham == code || (scanCode != null && row.MaQuet == scanCode))
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, row.Barcode, row.MaQuet, Active = row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong })
            .ToListAsync(ct);
        // SQL có thể coi một số ký tự khác nhau là bằng nhau; so lại để chỉ bỏ qua khác biệt chữ hoa/thường.
        return candidates.Where(row => string.Equals(row.Barcode, code, StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.MaSanPham, code, StringComparison.OrdinalIgnoreCase) || (scanCode is not null && row.MaQuet == scanCode))
            .OrderBy(row => row.MaSanPham, StringComparer.Ordinal)
            .Select(row => new ProductCodeMatch(row.Id, row.MaSanPham, row.TenSanPham, row.Active)).ToList();
    }

    public static string NotFound(string code) => $"Không tìm thấy mã “{code}”. Nếu đang bật Unikey/EVKey, hãy chuyển sang tiếng Anh rồi quét lại.";
    public const string TooLong = "Mã quá dài. Hãy quét lại từng tem.";
    public const string Empty = "Chưa có mã để tìm.";
}
