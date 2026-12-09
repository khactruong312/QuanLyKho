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
    /// <summary>Chỉ có khi phiếu đã xác nhận bị Quản trị viên hủy (TrangThai = DaHuySauXacNhan).</summary>
    public string? NguoiHuyId { get; set; }
    public DateTimeOffset? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }
    public Kho Kho { get; set; } = null!;
    public BoPhan BoPhan { get; set; } = null!;
    public YeuCauCapPhat? YeuCauCapPhat { get; set; }
    public ICollection<ChiTietPhieuXuat> ChiTiets { get; set; } = [];
}
