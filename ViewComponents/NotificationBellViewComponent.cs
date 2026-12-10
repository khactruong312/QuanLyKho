using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.ViewComponents;

/// <summary>Chuông thông báo trên thanh trên cùng. Lỗi khi đếm (mất kết nối, quyền vừa đổi) chỉ làm mất con số, không làm hỏng trang.</summary>
public sealed class NotificationBellViewComponent(NotificationService service, ILogger<NotificationBellViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var count = 0;
        try { count = await service.BadgeAsync(HttpContext.RequestAborted); }
        catch (UnauthorizedAccessException) { }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Không đếm được thông báo.");
        }
        return View(count);
    }
}
