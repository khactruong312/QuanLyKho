namespace QuanLyKhoKCN.Models.Entities;

public class ChiTietPhieuChuyen : Entity
{
    public int PhieuChuyenKhoId { get; set; }
    public int KhoDiId { get; set; }
    public int KhoDenId { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriDiId { get; set; }
    public int ViTriDenId { get; set; }
    public decimal SoLuong { get; set; }
    /// <summary>Giá vốn bình quân tại vị trí đi, chốt khi xác nhận.</summary>
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; private set; }
    public PhieuChuyenKho PhieuChuyenKho { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriDi { get; set; } = null!;
    public ViTriKho ViTriDen { get; set; } = null!;
}
