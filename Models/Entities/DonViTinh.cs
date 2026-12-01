namespace QuanLyKhoKCN.Models.Entities;

public class DonViTinh : Entity
{
    public string MaDonViTinh { get; set; } = string.Empty;
    public string TenDonViTinh { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; } = true;
    public ICollection<SanPham> SanPhams { get; set; } = [];
}
