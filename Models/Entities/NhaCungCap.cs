namespace QuanLyKhoKCN.Models.Entities;

public class NhaCungCap : Entity
{
    public string MaNhaCungCap { get; set; } = string.Empty;
    public string TenNhaCungCap { get; set; } = string.Empty;
    public string? DiaChi { get; set; }
    public string? SoDienThoai { get; set; }
    public string? Email { get; set; }
    public string? NguoiLienHe { get; set; }
    public bool DangHoatDong { get; set; } = true;
}
