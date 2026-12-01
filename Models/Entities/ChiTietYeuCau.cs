namespace QuanLyKhoKCN.Models.Entities;

public class ChiTietYeuCau : Entity
{
    public int YeuCauCapPhatId { get; set; }
    public int SanPhamId { get; set; }
    public decimal SoLuongDeNghi { get; set; }
    public decimal SoLuongDuyet { get; set; }
    public decimal SoLuongDaCap { get; set; }
    public YeuCauCapPhat YeuCauCapPhat { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
}
