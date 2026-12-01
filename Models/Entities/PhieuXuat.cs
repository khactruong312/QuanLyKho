namespace QuanLyKhoKCN.Models.Entities;

public class PhieuXuat : Entity
{
    public string MaPhieuXuat { get; set; } = string.Empty;
    public int KhoId { get; set; }
    public int BoPhanId { get; set; }
    public int? YeuCauCapPhatId { get; set; }
    public TrangThaiChungTu TrangThai { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string? NguoiXacNhanId { get; set; }
    public DateTimeOffset? NgayXacNhan { get; set; }
    public string? GhiChu { get; set; }
    public Kho Kho { get; set; } = null!;
    public BoPhan BoPhan { get; set; } = null!;
    public YeuCauCapPhat? YeuCauCapPhat { get; set; }
    public ICollection<ChiTietPhieuXuat> ChiTiets { get; set; } = [];
}
