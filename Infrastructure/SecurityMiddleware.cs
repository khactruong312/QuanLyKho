using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace QuanLyKhoKCN.Infrastructure;

/// <summary>Thêm các tiêu đề bảo vệ của trình duyệt cho mọi phản hồi, kể cả CSS/JS/ảnh.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    // Toàn bộ JavaScript nằm trong tệp .js của website, nên không cho chạy mã viết trực tiếp trong HTML.
    // style-src cần 'unsafe-inline' vì một số trang và Chart.js dùng thuộc tính style.
    // Font chữ và biểu tượng đang tải từ Google Fonts.
    private readonly string policy = string.Join("; ",
        "default-src 'self'", "script-src 'self'", "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
        "font-src 'self' https://fonts.gstatic.com", "img-src 'self' data:",
        // dotnet watch tự làm mới trang qua WebSocket localhost khi phát triển.
        "connect-src 'self'" + (environment.IsDevelopment() ? " ws://localhost:* wss://localhost:*" : ""),
        "form-action 'self'", "frame-ancestors 'self'", "base-uri 'self'", "object-src 'none'");

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = policy;
            headers.XFrameOptions = "SAMEORIGIN";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            return Task.CompletedTask;
        });
        return next(context);
    }
}

/// <summary>
/// Người dùng rời trang khi máy chủ đang đọc database làm SQL Server hủy lệnh và báo lỗi.
/// Đây không phải lỗi của hệ thống nên không ghi là "fail" vào log, để lỗi thật dễ thấy hơn.
/// </summary>
public sealed class ClientDisconnectMiddleware(RequestDelegate next, ILogger<ClientDisconnectMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (Exception exception) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Người dùng đã rời trang {Path} trước khi máy chủ trả lời; bỏ qua {Type}.", context.Request.Path, exception.GetType().Name);
            if (!context.Response.HasStarted) context.Response.StatusCode = 499;
        }
    }
}

/// <summary>Đổi lỗi 400 dạng một dòng chữ thành trang thông báo cùng giao diện website.</summary>
public sealed class FriendlyBadRequestFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is BadRequestObjectResult { Value: string message } && context.Controller is Controller controller)
            context.Result = new ViewResult
            {
                ViewName = "~/Views/Home/Status.cshtml", StatusCode = StatusCodes.Status400BadRequest,
                ViewData = new(controller.ViewData) { Model = new Models.ViewModels.StatusPageModel(StatusCodes.Status400BadRequest, message) }
            };
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
