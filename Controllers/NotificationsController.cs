using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Trang Thông báo (chuông trên thanh trên cùng). Mọi vai trò; mỗi người chỉ thấy việc và yêu cầu của mình.</summary>
[Authorize(Policy = AppPolicies.RequestSupplies)]
public sealed class NotificationsController(NotificationService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        // Trang thay đổi theo lần xem (đánh dấu Mới), nên không cho trình duyệt dùng lại bản cũ.
        Response.Headers.CacheControl = "no-store";
        return View(await service.PageAsync(ct));
    }
}
