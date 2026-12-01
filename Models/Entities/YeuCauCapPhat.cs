namespace QuanLyKhoKCN.Models.Entities;

public class YeuCauCapPhat : Entity
{
    public string MaYeuCau { get; set; } = string.Empty;
    public int KhoId { get; set; }
    public int BoPhanId { get; set; }
    public string NguoiYeuCauId { get; set; } = string.Empty;
    public string LyDoSuDung { get; set; } = string.Empty;
    public TrangThaiYeuCau TrangThai { get; set; }
    public string? NguoiDuyetId { get; set; }
    public DateTimeOffset? NgayDuyet { get; set; }
    public string? LyDoTuChoi { get; set; }
    public Kho Kho { get; set; } = null!;
    public BoPhan BoPhan { get; set; } = null!;
    public ICollection<ChiTietYeuCau> ChiTiets { get; set; } = [];
}
