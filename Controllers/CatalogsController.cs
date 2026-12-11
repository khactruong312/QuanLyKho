using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ViewCatalogs)]
public sealed class CatalogsController(MasterCatalogService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CatalogKind kind = CatalogKind.Categories, string? search = null,
        bool? active = null, int? warehouseId = null, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(kind)) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(kind, search, active, warehouseId, page, ct));
    }

    [Authorize(Policy = AppPermissions.ManageCatalogs), HttpGet]
    public async Task<IActionResult> Create(CatalogKind kind = CatalogKind.Categories, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(kind)) return BadRequest();
        return View("Edit", await service.EditorAsync(kind, 0, ct));
    }

    [Authorize(Policy = AppPermissions.ManageCatalogs), HttpPost]
    public async Task<IActionResult> Create([FromQuery] CatalogKind kind, CatalogEditViewModel model, CancellationToken ct)
    {
        if (!Enum.IsDefined(kind) || model.Kind != kind || model.Id != 0) return BadRequest();
        return await Save(kind, model, ct);
    }

    [Authorize(Policy = AppPermissions.ManageCatalogs), HttpGet]
    public async Task<IActionResult> Edit(int id, CatalogKind kind = CatalogKind.Categories, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(kind) || id <= 0) return NotFound();
        var model = await service.EditorAsync(kind, id, ct);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Policy = AppPermissions.ManageCatalogs), HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromQuery] CatalogKind kind, CatalogEditViewModel model, CancellationToken ct)
    {
        if (!Enum.IsDefined(kind) || model.Kind != kind || id <= 0 || id != model.Id) return BadRequest();
        return await Save(kind, model, ct);
    }

    private async Task<IActionResult> Save(CatalogKind kind, CatalogEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.SaveAsync(kind, model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã lưu dữ liệu thành công.";
                return RedirectToAction(nameof(Index), new { kind });
            }
            ShowErrors(result);
        }
        await service.PopulateAsync(model, ct);
        return View("Edit", model);
    }
}
