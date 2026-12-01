namespace QuanLyKhoKCN.Models.Entities;

public class PhieuNhap : Entity
{
    public string MaPhieuNhap { get; set; } = string.Empty;
    public int KhoId { get; set; }
    public int NhaCungCapId { get; set; }
    public TrangThaiChungTu TrangThai { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string? NguoiXacNhanId { get; set; }
    public DateTimeOffset? NgayXacNhan { get; set; }
    public string? GhiChu { get; set; }
    public Kho Kho { get; set; } = null!;
    public NhaCungCap NhaCungCap { get; set; } = null!;
    public ICollection<ChiTietPhieuNhap> ChiTiets { get; set; } = [];
}
