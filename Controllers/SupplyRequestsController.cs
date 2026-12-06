using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.RequestSupplies)]
public sealed class SupplyRequestsController(SupplyRequestService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(SupplyRequestFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || (filter.Status.HasValue && !Enum.IsDefined(filter.Status.Value)) || filter.From > filter.To)
            return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return View(await service.ListAsync(filter, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new SupplyRequestCreate { Lines = [new() { Quantity = 1 }] };
        await service.PopulateAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SupplyRequestCreate model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(model, ct);
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã gửi yêu cầu cấp phát. Vui lòng chờ quản trị viên duyệt.";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ShowErrors(result);
        }
        await service.PopulateAsync(model, ct);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, Authorize(Policy = AppPolicies.ApproveSupplies)]
    public async Task<IActionResult> Approve([FromRoute] int id, SupplyApproval model, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        if (!ModelState.IsValid) return await Reload(id, ct);
        return await Complete(id, await service.ApproveAsync(id, model, ct), "Đã duyệt yêu cầu. Thủ kho có thể lập phiếu xuất.", ct);
    }

    [HttpPost, Authorize(Policy = AppPolicies.ApproveSupplies)]
    public async Task<IActionResult> Reject([FromRoute] int id, string? rowVersion, string? reason, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.RejectAsync(id, rowVersion, reason, ct), "Đã từ chối yêu cầu.", ct);
    }

    [HttpPost, Authorize(Policy = AppPolicies.ApproveSupplies)]
    public async Task<IActionResult> Close([FromRoute] int id, string? rowVersion, string? reason, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.CloseAsync(id, rowVersion, reason, ct), "Đã đóng yêu cầu. Phần chưa xuất sẽ không được cấp nữa.", ct);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.CancelAsync(id, rowVersion, ct), "Đã hủy yêu cầu.", ct);
    }

    private async Task<IActionResult> Complete(int id, CatalogResult result, string message, CancellationToken ct)
    {
        if (result.NotFound) return NotFound();
        if (result.Succeeded)
        {
            TempData["Success"] = message;
            return RedirectToAction(nameof(Details), new { id });
        }
        ShowErrors(result);
        return await Reload(id, ct);
    }

    private async Task<IActionResult> Reload(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(nameof(Details), model);
    }
}
