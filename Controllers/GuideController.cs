using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Trang "Hướng dẫn sử dụng": mỗi vai trò một bản, in được để phát cho người mới.</summary>
[Authorize(Policy = AppPolicies.AccessApplication)]
public sealed class GuideController : Controller
{
    /// <param name="role">
    /// Bản muốn xem. Quản trị viên và Thủ kho được xem bản của vai trò thấp hơn để hướng dẫn người khác;
    /// giá trị khác (hoặc không có) thì mở bản của chính mình.
    /// </param>
    [HttpGet]
    public IActionResult Index(string? role)
    {
        string[] audiences = User.IsInRole(AppRoles.Admin) ? [AppRoles.NhanVien, AppRoles.ThuKho, AppRoles.Admin]
            : User.IsInRole(AppRoles.ThuKho) ? [AppRoles.NhanVien, AppRoles.ThuKho]
            : [AppRoles.NhanVien];
        var audience = audiences.Contains(role, StringComparer.Ordinal) ? role! : audiences[^1];
        return View(new GuidePage(audience, audiences));
    }
}
