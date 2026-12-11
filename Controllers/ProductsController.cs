using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPermissions.ViewProducts)]
public sealed class ProductsController(ProductCatalogService service, ProductImageStore images) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? categoryId, int? supplierId, bool? active,
        int? warehouseId, ProductStockFilter? stock, bool lowOnly = false, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(search, categoryId, supplierId, active, lowOnly, page, ct, warehouseId, stock, pageSize));
    }
    [HttpGet]
    public async Task<IActionResult> Export(string? search, int? categoryId, int? supplierId, bool? active,
        int? warehouseId, ProductStockFilter? stock, bool lowOnly = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        var (products, includePrice) = await service.ExportAsync(search, categoryId, supplierId, active, lowOnly, warehouseId, stock, ct);
        var headers = new List<string> { "Mã sản phẩm", "Barcode", "Tên sản phẩm", "Quy cách", "Danh mục", "Đơn vị tính", "Nhà cung cấp", "Tồn kho", "Tồn tối thiểu", "Tồn tối đa", "Trạng thái" };
        if (includePrice) headers.Add("Giá nhập tham khảo (đ)");
        var rows = products.Select(row =>
        {
            var cells = new List<object?> { row.Code, row.Barcode, row.Name, row.Specification, row.Category, row.Unit, row.Supplier,
                row.Quantity, row.Minimum, row.Maximum, row.Active ? "Đang dùng" : "Ngừng dùng" };
            if (includePrice) cells.Add(row.Price);
            return (IReadOnlyList<object?>)cells;
        });
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        return File(SimpleXlsx.Create("San pham", headers, rows), SimpleXlsx.ContentType, $"san-pham-{today:yyyyMMdd-HHmm}.xlsx");
    }
    [HttpGet]
    public async Task<IActionResult> Labels([FromQuery] int[] ids, LabelSize size = LabelSize.Large, LabelCode code = LabelCode.Both, int copies = 1, CancellationToken ct = default)
    {
        ids = ids.Distinct().ToArray();
        if (!ModelState.IsValid || ids.Length is < 1 or > 100 || copies is < 1 or > 50 || ids.Length * copies > 500)
            return BadRequest("Chọn 1-100 sản phẩm, mỗi sản phẩm 1-50 tem và tổng cộng tối đa 500 tem.");
        var products = await service.LabelsAsync(ids, ct);
        return products.Count == 0 ? NotFound() : View(new ProductLabelsViewModel { Products = products, Size = size, Code = code, Copies = copies });
    }
    [Authorize(Policy = AppPermissions.ManageProducts), HttpPost]
    public async Task<IActionResult> SetActive([FromRoute] int id, bool? active, string? rowVersion, string? returnUrl, CancellationToken ct)
    {
        if (id <= 0 || active is null || !ModelState.IsValid) return BadRequest();
        var result = await service.SetActiveAsync(id, active.Value, rowVersion, ct);
        if (result.NotFound) return NotFound();
        if (result.Succeeded) TempData["Success"] = active.Value ? "Sản phẩm đã được dùng lại." : "Đã ngừng sử dụng sản phẩm.";
        else TempData["Error"] = string.Join(" ", result.Errors);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Image(int id, CancellationToken ct)
    {
        if (id <= 0) return NotFound();
        var (fileName, _) = await service.MediaAsync(id, ct);
        var path = images.PathFor(fileName);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, ProductImageStore.ContentType(fileName!));
    }
    [HttpGet]
    public async Task<IActionResult> QrCode(int id, bool label = false, CancellationToken ct = default)
    {
        if (id <= 0) return NotFound();
        var (_, scanCode) = await service.MediaAsync(id, ct);
        if (scanCode == Guid.Empty) return NotFound();
        // Tem in dùng mã cố định để không hỏng khi đổi địa chỉ website.
        var content = label ? LabelCodes.QrText(scanCode) : Url.Action(nameof(Details), "Products", new { id }, Request.Scheme);
        if (content is null) return NotFound();
        return Svg(LabelCodes.Qr(content, label ? "#000000" : "#00236f"));
    }
    [HttpGet]
    public async Task<IActionResult> Barcode(int id, CancellationToken ct)
    {
        var product = id <= 0 ? null : (await service.LabelsAsync([id], ct)).SingleOrDefault();
        var svg = product is null ? null : LabelCodes.Barcode(product.BarcodeText);
        return svg is null ? NotFound() : Svg(svg);
    }
    private ContentResult Svg(string svg)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Content(svg, "image/svg+xml");
    }
    [Authorize(Policy = AppPermissions.ManageProducts), HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await service.EditorAsync(0, ct));
    [Authorize(Policy = AppPermissions.ManageProducts), HttpPost]
    public async Task<IActionResult> Create(ProductEditViewModel model, CancellationToken ct)
    {
        if (model.Id != 0) return BadRequest();
        return await Save(model, ct);
    }
    [Authorize(Policy = AppPermissions.ManageProducts), HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var model = id <= 0 ? null : await service.EditorAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
    [Authorize(Policy = AppPermissions.ManageProducts), HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, ProductEditViewModel model, CancellationToken ct)
    {
        if (id <= 0 || id != model.Id) return BadRequest();
        return await Save(model, ct);
    }
    private async Task<IActionResult> Save(ProductEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.SaveAsync(model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã lưu sản phẩm. Số lượng tồn được quản lý qua chứng từ kho.";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ShowErrors(result);
        }
        await service.PopulateAsync(model, ct);
        return View("Edit", model);
    }
}
