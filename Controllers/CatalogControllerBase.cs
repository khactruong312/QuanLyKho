using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

public abstract class CatalogControllerBase : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Forbid();
        }
    }

    protected void ShowErrors(CatalogResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        if (result.Conflict)
        {
            Response.StatusCode = StatusCodes.Status409Conflict;
            ViewData["Conflict"] = true;
        }
    }

    /// <summary>Tệp Excel quá lớn: quay lại danh sách với đúng bộ lọc đang dùng và báo cần lọc bớt.</summary>
    protected IActionResult TooManyRows()
    {
        TempData["Error"] = $"Có hơn {CatalogOperations.MaxExportRows:N0} dòng cần xuất. Hãy lọc bớt (kho, trạng thái, khoảng ngày...) rồi bấm Xuất Excel lại.";
        return Redirect(Url.Action("Index") + Request.QueryString);
    }

    /// <summary>Tệp Excel tên <paramref name="file"/>-ngày-giờ (giờ Việt Nam).</summary>
    protected FileContentResult Excel(string sheet, string file, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
        => File(SimpleXlsx.Create(sheet, headers, rows), SimpleXlsx.ContentType, $"{file}-{DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)):yyyyMMdd-HHmm}.xlsx");

    /// <summary>Thời điểm theo giờ Việt Nam để ghi vào ô Excel.</summary>
    protected static string? Time(DateTimeOffset? value) => value?.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
}
