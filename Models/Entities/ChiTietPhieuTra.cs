namespace QuanLyKhoKCN.Models.Entities;

/// <summary>
/// Một dòng trả: gắn với đúng một dòng phiếu xuất (bộ phận trả) hoặc dòng phiếu nhập (trả nhà cung cấp), cùng sản phẩm.
/// Vị trí có thể khác vị trí của dòng gốc nhưng phải thuộc kho của phiếu. Đơn giá lấy từ dòng gốc.
/// </summary>
public class ChiTietPhieuTra : Entity
{
    public int PhieuTraHangId { get; set; }
    public int KhoId { get; set; }
    public int SanPhamId { get; set; }
    public int ViTriKhoId { get; set; }
    public int? ChiTietPhieuXuatId { get; set; }
    public int? ChiTietPhieuNhapId { get; set; }
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; private set; }
    public PhieuTraHang PhieuTraHang { get; set; } = null!;
    public SanPham SanPham { get; set; } = null!;
    public ViTriKho ViTriKho { get; set; } = null!;
    public ChiTietPhieuXuat? ChiTietPhieuXuat { get; set; }
    public ChiTietPhieuNhap? ChiTietPhieuNhap { get; set; }
}
