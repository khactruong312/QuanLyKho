using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class StocksController(StockQueryService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? warehouseId, int? locationId, bool lowOnly = false, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(search, warehouseId, locationId, lowOnly, page, ct));
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
}
