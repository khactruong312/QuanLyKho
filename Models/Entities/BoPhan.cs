namespace QuanLyKhoKCN.Models.Entities;

public class BoPhan : Entity
{
    public string MaBoPhan { get; set; } = string.Empty;
    public string TenBoPhan { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; } = true;
}
