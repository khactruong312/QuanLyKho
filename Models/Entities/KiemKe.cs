namespace QuanLyKhoKCN.Models.Entities;

public class KiemKe : Entity
{
    public string MaKiemKe { get; set; } = string.Empty;
    public int KhoId { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string LyDo { get; set; } = string.Empty;
    public TrangThaiKiemKe TrangThai { get; set; }
    public DateTimeOffset? NgayChotSoLieu { get; set; }
    public string? NguoiDuyetId { get; set; }
    public DateTimeOffset? NgayDuyet { get; set; }
    public Kho Kho { get; set; } = null!;
    public ICollection<ChiTietKiemKe> ChiTiets { get; set; } = [];
}
