namespace QuanLyKhoKCN.Models.Entities;

public class TonKho : Entity
{
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public decimal SoLuong { get; set; }
    public decimal DonGiaBinhQuan { get; set; }
    public decimal GiaTriTon { get; private set; }
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
}
