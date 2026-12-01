namespace QuanLyKhoKCN.Models.Entities;

public class DanhMuc : Entity
{
    public string MaDanhMuc { get; set; } = string.Empty;
    public string TenDanhMuc { get; set; } = string.Empty;
    public string? MoTa { get; set; }
    public bool DangHoatDong { get; set; } = true;
    public ICollection<SanPham> SanPhams { get; set; } = [];
}
