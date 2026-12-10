using Microsoft.AspNetCore.Identity;

namespace QuanLyKhoKCN.Models.Entities;

public class ApplicationUser : IdentityUser
{
    public string HoTen { get; set; } = string.Empty;
    public int? BoPhanId { get; set; }
    public bool DangHoatDong { get; set; } = true;
    public DateTimeOffset NgayTao { get; set; } = DateTimeOffset.UtcNow;
    /// <summary>Lần cuối người dùng mở trang Thông báo; thay đổi sau thời điểm này được đánh dấu Mới.</summary>
    public DateTimeOffset? ThongBaoDaXemLuc { get; set; }
    public BoPhan? BoPhan { get; set; }
}
