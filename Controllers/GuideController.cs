using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Trang "Hướng dẫn sử dụng": mỗi vai trò một bản, in được để phát cho người mới.</summary>
[Authorize(Policy = AppPolicies.AccessApplication)]
public sealed class GuideController(UserAccessService accessService) : Controller
{
    /// <summary>Quyền làm việc trong kho: có một trong các quyền này thì xem được bản hướng dẫn cho Thủ kho.</summary>
    private static readonly string[] WarehouseWork = [AppPermissions.ViewStock, AppPermissions.Receipts, AppPermissions.Issues,
        AppPermissions.Transfers, AppPermissions.Returns, AppPermissions.CountStock, AppPermissions.ManageProducts, AppPermissions.ViewReports];

    /// <param name="role">
    /// Bản muốn xem. Quản trị viên và Thủ kho được xem bản của vai trò thấp hơn để hướng dẫn người khác;
    /// giá trị khác (hoặc không có) thì mở bản của chính mình. Vai trò tự tạo có quyền làm việc trong kho xem được bản của Thủ kho.
    /// </param>
    [HttpGet]
    public async Task<IActionResult> Index(string? role, CancellationToken ct)
    {
        var access = await accessService.CurrentAsync(ct);
        if (access is null) return Forbid();
        string[] audiences = access.IsAdmin ? [AppRoles.NhanVien, AppRoles.ThuKho, AppRoles.Admin]
            : access.HasAny(WarehouseWork) ? [AppRoles.NhanVien, AppRoles.ThuKho]
            : [AppRoles.NhanVien];
        var audience = audiences.Contains(role, StringComparer.Ordinal) ? role! : audiences[^1];
        return View(new GuidePage(audience, audiences));
    }
}
