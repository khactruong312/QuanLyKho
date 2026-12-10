namespace QuanLyKhoKCN.Models.Entities;

public class LichSuKho
{
    public long Id { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public LoaiBienDongKho LoaiBienDong { get; set; }
    public int? ChiTietPhieuNhapId { get; set; }
    public int? ChiTietPhieuXuatId { get; set; }
    public int? ChiTietKiemKeId { get; set; }
    public int? ChiTietPhieuChuyenId { get; set; }
    public int? ChiTietPhieuTraId { get; set; }
    public decimal SoLuongTruoc { get; set; }
    public decimal SoLuongBienDong { get; set; }
    public decimal SoLuongSau { get; set; }
    public decimal GiaTriTonTruoc { get; set; }
    public decimal GiaTriTonSau { get; set; }
    public decimal GiaTriBienDong { get; private set; }
    public string LyDo { get; set; } = string.Empty;
    public string NguoiThucHienId { get; set; } = string.Empty;
    public DateTimeOffset NgayTao { get; set; } = DateTimeOffset.UtcNow;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
    public ChiTietPhieuNhap? ChiTietPhieuNhap { get; set; }
    public ChiTietPhieuXuat? ChiTietPhieuXuat { get; set; }
    public ChiTietKiemKe? ChiTietKiemKe { get; set; }
    public ChiTietPhieuChuyen? ChiTietPhieuChuyen { get; set; }
    public ChiTietPhieuTra? ChiTietPhieuTra { get; set; }
}
