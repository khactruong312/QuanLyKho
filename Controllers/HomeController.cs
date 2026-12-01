using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models;
using QuanLyKhoKCN.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.AccessApplication)]
public class HomeController(IDashboardService dashboard) : Controller
{
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken cancellationToken,
        DashboardPeriod period = DashboardPeriod.Today)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(period)
            || (period == DashboardPeriod.Custom && !DashboardService.IsValidRange(from, to)))
            return BadRequest("Kỳ thống kê hoặc ngày không hợp lệ.");
        return View(await dashboard.GetAsync(User, cancellationToken, period, from, to));
    }

    [AllowAnonymous]
    [HttpGet]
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

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
