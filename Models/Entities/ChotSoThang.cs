namespace QuanLyKhoKCN.Models.Entities;

/// <summary>
/// Bản chốt sổ một tháng: số liệu nhập–xuất–tồn của tháng tại lúc chốt (NgayTao), để làm bằng chứng và đối chiếu sau này.
/// Sau khi chốt, web từ chối mọi thay đổi tồn có thời điểm rơi vào tháng đã chốt hoặc trước đó (khi đồng hồ máy chủ bị chỉnh lùi).
/// </summary>
public class ChotSoThang : Entity
{
    /// <summary>Ngày đầu tháng được chốt (giờ Việt Nam).</summary>
    public DateOnly Thang { get; set; }
    public string NguoiChotId { get; set; } = string.Empty;
    /// <summary>Số liệu từng sản phẩm × kho (JSON), xem <c>MonthCloseService</c>.</summary>
    public string SoLieu { get; set; } = string.Empty;
    public int SoDong { get; set; }
    public decimal GiaTriNhap { get; set; }
    public decimal GiaTriXuat { get; set; }
    public decimal GiaTriTonCuoi { get; set; }
}
