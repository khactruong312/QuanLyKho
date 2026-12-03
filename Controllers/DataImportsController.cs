using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Nhập sản phẩm và tồn đầu kỳ từ Excel: tải mẫu → tải lên để kiểm tra → xác nhận nhập. Chỉ Admin.</summary>
[Authorize(Policy = AppPolicies.ManageCatalogs)]
public sealed class DataImportsController(DataImportService service) : CatalogControllerBase
{
    private const long RequestLimit = DataImportService.MaxFileBytes + 1024 * 1024;

    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Template(CancellationToken ct)
        => File(await service.TemplateAsync(ct), SimpleXlsx.ContentType, "mau-nhap-du-lieu.xlsx");

    [HttpPost, RequestSizeLimit(RequestLimit), RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    public async Task<IActionResult> Preview(IFormFile? file, CancellationToken ct)
        => View(await service.PreviewAsync(file, ct));

    [HttpPost]
    public async Task<IActionResult> Confirm(Guid token, CancellationToken ct)
    {
        if (token == Guid.Empty) return BadRequest();
        var (result, imported) = await service.ImportAsync(token, ct);
        if (result.Succeeded && imported is not null)
        {
            TempData["Success"] = $"Đã nhập xong: {imported.Products:N0} sản phẩm mới, {imported.Categories:N0} danh mục mới, {imported.Units:N0} đơn vị tính mới, "
                + $"{imported.OpeningLines:N0} dòng tồn đầu kỳ ({imported.Receipts.Count:N0} phiếu nhập).";
            return RedirectToAction(nameof(Done), new { receipts = string.Join(',', imported.Receipts.Select(item => item.Id)) });
        }
        ShowErrors(result);
        // Hiện lại kết quả kiểm tra mới nhất nếu tệp còn giữ; nếu không, quay về trang tải lên kèm lỗi.
        var preview = await service.ReviewAsync(token, ct);
        if (preview is null)
        {
            TempData["Error"] = string.Join(" ", result.Errors);
            return RedirectToAction(nameof(Index));
        }
        return View(nameof(Preview), preview);
    }

    [HttpGet]
    public IActionResult Done(string? receipts)
    {
        var ids = (receipts ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => int.TryParse(text, out var id) ? id : 0).Where(id => id > 0).Take(100).ToList();
        return View(ids);
    }
}
