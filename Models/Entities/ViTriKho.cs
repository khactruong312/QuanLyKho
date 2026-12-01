namespace QuanLyKhoKCN.Models.Entities;

public class ViTriKho : Entity
{
    public int KhoId { get; set; }
    public string MaViTri { get; set; } = string.Empty;
    public string TenViTri { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; } = true;
    public Kho Kho { get; set; } = null!;
    public ICollection<TonKho> TonKhos { get; set; } = [];
}
