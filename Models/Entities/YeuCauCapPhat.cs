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
    /// <summary>Người, thời điểm và lý do đóng yêu cầu khi chưa xuất đủ (trạng thái DaDong).</summary>
    public string? NguoiDongId { get; set; }
    public DateTimeOffset? NgayDong { get; set; }
    public string? LyDoDong { get; set; }
    public Kho Kho { get; set; } = null!;
    public BoPhan BoPhan { get; set; } = null!;
    public ICollection<ChiTietYeuCau> ChiTiets { get; set; } = [];
}
