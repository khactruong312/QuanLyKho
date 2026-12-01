namespace QuanLyKhoKCN.Models.Entities;

public class SanPham : Entity
{
    public string MaSanPham { get; set; } = string.Empty;
    public string TenSanPham { get; set; } = string.Empty;
    public Guid MaQuet { get; set; }
    public int DanhMucId { get; set; }
    public int DonViTinhId { get; set; }
    public int? NhaCungCapId { get; set; }
    public decimal GiaNhap { get; set; }
    public decimal TonKhoToiThieu { get; set; }
    public string? HangSanXuat { get; set; }
    public string? ModelNhaSanXuat { get; set; }
    public string? QuyCach { get; set; }
    public string? MoTa { get; set; }
    public int? KhoMacDinhId { get; set; }
    public int? ViTriMacDinhId { get; set; }
    public decimal? TonKhoToiDa { get; set; }
    public decimal? DiemDatHangLai { get; set; }
    public string? Barcode { get; set; }
    public string? TenTepAnh { get; set; }
    public bool TheoDoiLo { get; set; }
    public bool TheoDoiHanSuDung { get; set; }
    public bool TheoDoiSerial { get; set; }
    public bool DangHoatDong { get; set; } = true;
    public DanhMuc DanhMuc { get; set; } = null!;
    public DonViTinh DonViTinh { get; set; } = null!;
    public NhaCungCap? NhaCungCap { get; set; }
    public Kho? KhoMacDinh { get; set; }
    public ViTriKho? ViTriMacDinh { get; set; }
    public ICollection<TonKho> TonKhos { get; set; } = [];
}
