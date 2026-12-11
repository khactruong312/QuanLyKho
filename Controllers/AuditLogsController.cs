using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPermissions.ViewAudit)]
public sealed class AuditLogsController(AuditLogService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(AuditLogFilter filter, CancellationToken ct)
        => Valid(filter) ? View(await service.PageAsync(filter, ct)) : BadRequest("Bộ lọc/ngày không hợp lệ.");

    // POST vì mỗi lần xuất ghi thêm một dòng nhật ký; liên kết hoặc tải trước trang không được tự kích hoạt.
    [HttpPost]
    public async Task<IActionResult> Export(AuditLogFilter filter, CancellationToken ct)
    {
        if (!Valid(filter)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        var export = await service.ExportAsync(filter, ct);
        if (export.TooMany)
        {
            TempData["Error"] = $"Có hơn {AuditLogService.MaxExportRows:N0} dòng phù hợp nên chưa xuất. Hãy chọn khoảng ngày ngắn hơn hoặc lọc thêm.";
            return RedirectToAction(nameof(Index), new
            {
                filter.Search, filter.ActorId, filter.Type, filter.Success,
                From = filter.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), To = filter.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            });
        }
        string[] headers = ["ID", "Thời gian", "Kết quả", "Loại", "Đối tượng", "Thao tác", "Nội dung", "Người thực hiện", "Tên đăng nhập", "Địa chỉ IP", "Dữ liệu"];
        var rows = export.Rows.Select(item => (IReadOnlyList<object?>)
        [
            (decimal)item.Row.Id, item.Row.At.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            item.Row.Success ? "Thành công" : "Thất bại", item.Row.TypeLabel, item.Row.ObjectText, item.Row.ActionLabel, item.Row.Message,
            item.Row.Actor, item.Row.Login, item.Row.Ip, Summary(item)
        ]);
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        return File(SimpleXlsx.Create("Nhat ky", headers, rows), SimpleXlsx.ContentType, $"nhat-ky-{now:yyyyMMdd-HHmmss}.xlsx");
    }

    private static string? Summary(AuditLogDetails item)
    {
        var text = string.Join("\n", item.Comparison
            ? item.Changes.Where(change => change.Changed).Select(change => $"{change.Field}: {change.Before} → {change.After}")
            : item.Changes.Select(change => $"{change.Field}: {change.After}"));
        // Excel chỉ nhận tối đa 32.767 ký tự trong một ô.
        return text.Length == 0 ? null : text.Length > 32_000 ? text[..32_000] + "…" : text;
    }

    private bool Valid(AuditLogFilter filter)
        => ModelState.IsValid && !(filter.From > filter.To) && (string.IsNullOrEmpty(filter.Type) || AuditCatalog.Types.Contains(filter.Type));
}
