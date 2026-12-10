using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models;
using QuanLyKhoKCN.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.AccessApplication)]
public class HomeController(IDashboardService dashboard, BackupStatusService backups, NotificationService notifications) : Controller
{
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken cancellationToken,
        DashboardPeriod period = DashboardPeriod.Today)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(period)
            || (period == DashboardPeriod.Custom && !DashboardService.IsValidRange(from, to)))
            return BadRequest("Kỳ thống kê hoặc ngày không hợp lệ.");
        // Trạng thái sao lưu có đường dẫn và thông báo lỗi nội bộ nên chỉ Admin thấy.
        if (User.IsInRole(AppRoles.Admin)) ViewData["Backup"] = backups.Get();
        var model = await dashboard.GetAsync(User, cancellationToken, period, from, to);
        // Việc đang chờ (cùng nguồn với chuông) để người mở trang chủ biết ngay hôm nay cần làm gì.
        if (model.CanViewWarehouseMetrics) ViewData["Tasks"] = await notifications.WorkAsync(cancellationToken);
        return View(model);
    }

    // Chỉ người đã đăng nhập, có giới hạn số lần: mỗi lần gọi đều mở kết nối tới SQL Server.
    [HttpGet, EnableRateLimiting("status")]
    public async Task<IActionResult> CheckDatabaseStatus(CancellationToken cancellationToken)
    {
        var isConnected = await dashboard.CheckDatabaseAsync(cancellationToken);
        return Json(new
        {
            isConnected,
            message = isConnected ? "Trực tuyến" : "Mất kết nối",
            timestamp = DateTimeOffset.UtcNow
        });
    }

    [AllowAnonymous]
    public IActionResult Privacy()
    {
        return View();
    }

    /// <summary>Trang thông báo cho lỗi 4xx không có nội dung (404, 405, 429...). Nhận mọi phương thức vì được gọi lại từ chính yêu cầu bị lỗi.</summary>
    [AllowAnonymous, IgnoreAntiforgeryToken]
    public IActionResult Status(int code) => View(new StatusPageModel(code is >= 400 and < 600 ? code : 400, null));

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [AllowAnonymous, IgnoreAntiforgeryToken]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
