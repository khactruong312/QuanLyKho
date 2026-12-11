using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPermissions.ManageProducts)]
public sealed class SuppliersController(SupplierCatalogService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool? active, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(search, active, page, ct));
    }
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await service.EditorAsync(0, ct));
    [HttpPost]
    public async Task<IActionResult> Create(SupplierEditViewModel model, CancellationToken ct)
    {
        if (model.Id != 0) return BadRequest();
        return await Save(model, ct);
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var model = id <= 0 ? null : await service.EditorAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, SupplierEditViewModel model, CancellationToken ct)
    {
        if (id <= 0 || id != model.Id) return BadRequest();
        return await Save(model, ct);
    }
    [HttpGet]
    public async Task<IActionResult> History(int id, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        var model = await service.HistoryAsync(id, page, ct);
        return model is null ? NotFound() : View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct)
    {
        var model = await service.ReceiptAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
    private async Task<IActionResult> Save(SupplierEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.SaveAsync(model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã lưu nhà cung cấp thành công.";
                return RedirectToAction(nameof(History), new { id = result.Id });
            }
            ShowErrors(result);
        }
        return View("Edit", model);
    }
}
