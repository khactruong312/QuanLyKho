namespace QuanLyKhoKCN.Models.Entities;

public class ChiTietPhieuNhap : Entity
{
    public int PhieuNhapId { get; set; }
    public int KhoId { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; private set; }
    public PhieuNhap PhieuNhap { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
}
