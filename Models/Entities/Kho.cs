namespace QuanLyKhoKCN.Models.Entities;

public class Kho : Entity
{
    public string MaKho { get; set; } = string.Empty;
    public string TenKho { get; set; } = string.Empty;
    public string? DiaChi { get; set; }
    public bool DangHoatDong { get; set; } = true;
    public ICollection<ViTriKho> ViTris { get; set; } = [];
}
