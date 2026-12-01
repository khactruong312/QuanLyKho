namespace QuanLyKhoKCN.Models.Entities;

public class ChiTietKiemKe : Entity
{
    public int KiemKeId { get; set; }
    public int KhoId { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public decimal SoLuongSoSach { get; set; }
    public decimal? SoLuongThucTe { get; set; }
    public decimal DonGiaSoSach { get; set; }
    public decimal? ChenhLech { get; private set; }
    public byte[]? PhienBanTonKho { get; set; }
    public KiemKe KiemKe { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
}
