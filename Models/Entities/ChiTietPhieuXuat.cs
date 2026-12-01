namespace QuanLyKhoKCN.Models.Entities;

public class ChiTietPhieuXuat : Entity
{
    public int PhieuXuatId { get; set; }
    public int KhoId { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public int? ChiTietYeuCauId { get; set; }
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; private set; }
    public PhieuXuat PhieuXuat { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
    public ChiTietYeuCau? ChiTietYeuCau { get; set; }
}
