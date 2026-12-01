namespace QuanLyKhoKCN.Models.Entities;

public class NhatKyHoatDong
{
    public long Id { get; set; }
    public string? NguoiThucHienId { get; set; }
    public DateTimeOffset ThoiGian { get; set; } = DateTimeOffset.UtcNow;
    public string LoaiThaoTac { get; set; } = string.Empty;
    public string LoaiDoiTuong { get; set; } = string.Empty;
    public string? KhoaDoiTuong { get; set; }
    public string? DuLieuThayDoi { get; set; }
    public bool ThanhCong { get; set; }
    public string? ThongDiep { get; set; }
    public string? DiaChiIp { get; set; }
}
