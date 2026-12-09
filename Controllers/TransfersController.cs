using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Phiếu chuyển kho: Quản trị viên và Thủ kho lập, xác nhận một lần.</summary>
[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class TransfersController(TransferService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || (status.HasValue && !TransferDetails.Statuses.Contains(status.Value)) || (from.HasValue && to.HasValue && from > to))
            return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return View(await service.ListAsync(search, warehouseId, status, from, to, page, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await service.EditorAsync(0, ct));

    [HttpPost]
    public async Task<IActionResult> Create(TransferEdit model, CancellationToken ct)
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
    public async Task<IActionResult> Edit([FromRoute] int id, TransferEdit model, CancellationToken ct)
    {
        if (id <= 0 || id != model.Id) return BadRequest();
        return await Save(model, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Confirm([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.ConfirmAsync(id, rowVersion, ct), "Đã xác nhận phiếu chuyển. Hàng đã trừ ở vị trí đi và cộng ở vị trí đến.", ct);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.CancelAsync(id, rowVersion, ct), "Đã hủy phiếu nháp.", ct);
    }

    private async Task<IActionResult> Save(TransferEdit model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.SaveAsync(model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded) { TempData["Success"] = "Đã lưu phiếu nháp. Tồn kho chỉ thay đổi khi xác nhận."; return RedirectToAction(nameof(Details), new { id = result.Id }); }
            ShowErrors(result);
        }
        await service.PopulateAsync(model, ct);
        return View("Edit", model);
    }

    private async Task<IActionResult> Complete(int id, CatalogResult result, string message, CancellationToken ct)
    {
        if (result.NotFound) return NotFound();
        if (result.Succeeded) { TempData["Success"] = message; return RedirectToAction(nameof(Details), new { id }); }
        ShowErrors(result);
        return View("Details", await service.DetailsAsync(id, ct));
    }
}
