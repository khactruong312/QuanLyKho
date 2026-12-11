using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.UseStockCounts)]
public sealed class StockCountsController(StockCountService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(StockCountFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || (filter.Status.HasValue && !Enum.IsDefined(filter.Status.Value)) || filter.From > filter.To)
            return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return View(await service.ListAsync(filter, ct));
    }

    [HttpGet, Authorize(Policy = AppPermissions.CountStock)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new StockCountCreate();
        await service.PopulateAsync(model, ct);
        return View(model);
    }

    [HttpPost, Authorize(Policy = AppPermissions.CountStock)]
    public async Task<IActionResult> Create(StockCountCreate model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(model, ct);
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã chốt số tồn. Hãy đếm hàng thực tế và nhập số đếm.";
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

    [HttpPost, Authorize(Policy = AppPermissions.CountStock)]
    public async Task<IActionResult> Update([FromRoute] int id, StockCountInput model, StockCountCommand command, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        if (!ModelState.IsValid) return await Reload(id, ct);
        return await Complete(id, await service.UpdateAsync(id, model, command, ct), command switch
        {
            StockCountCommand.AddLine => "Đã lưu số đếm và thêm dòng mới.",
            StockCountCommand.Refresh => "Đã chốt lại số tồn. Hãy đếm lại các dòng đang trống.",
            StockCountCommand.Submit => "Đã gửi duyệt. Tồn kho chỉ thay đổi khi quản trị viên duyệt.",
            _ => "Đã lưu số đếm."
        }, ct);
    }

    [HttpPost, Authorize(Policy = AppPermissions.ApproveCounts)]
    public async Task<IActionResult> Approve([FromRoute] int id, StockCountApproval model, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        if (!ModelState.IsValid) return await Reload(id, ct);
        return await Complete(id, await service.ApproveAsync(id, model, ct), "Đã duyệt kiểm kê. Các dòng chênh lệch đã được điều chỉnh tồn một lần.", ct);
    }

    [HttpPost, Authorize(Policy = AppPermissions.ApproveCounts)]
    public async Task<IActionResult> Return([FromRoute] int id, string? rowVersion, string? reason, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.ReturnAsync(id, rowVersion, reason, ct), "Đã trả phiếu cho Thủ kho đếm lại.", ct);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await service.CancelAsync(id, rowVersion, ct), "Đã hủy phiếu kiểm kê. Tồn kho không thay đổi.", ct);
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
