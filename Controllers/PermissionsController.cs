using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Trang Phân quyền: bảng quyền theo vai trò, thêm vai trò, sửa quyền, xóa vai trò tự tạo. Chỉ Quản trị viên.</summary>
[Authorize(Policy = AppPolicies.ManageUsers)]
public sealed class PermissionsController(RolePermissionService service) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var result = await next();
        if (result.Exception is UnauthorizedAccessException)
        {
            // Quyền có thể vừa bị thu hồi sau khi Authorize kiểm tra.
            result.ExceptionHandled = true;
            result.Result = Forbid();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await service.MatrixAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await service.EditorAsync(null, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleEditViewModel model, CancellationToken ct)
    {
        model.Id = null;
        return await SaveAsync(model, "Đã thêm vai trò. Vào Quản lý người dùng để chọn vai trò này cho tài khoản.", ct);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var model = await service.EditorAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, RoleEditViewModel model, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, model.Id, StringComparison.Ordinal)) return BadRequest();
        return await SaveAsync(model, "Đã lưu quyền. Người dùng vai trò này thấy thay đổi ngay ở lần bấm tiếp theo.", ct);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id, string? concurrencyStamp, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var result = await service.DeleteAsync(id, concurrencyStamp, ct);
        if (result.NotFound) return NotFound();
        if (result.Succeeded)
        {
            TempData["Success"] = "Đã xóa vai trò.";
            return RedirectToAction(nameof(Index));
        }
        var model = await service.EditorAsync(id, ct);
        if (model is null) return NotFound();
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        return View("Edit", model);
    }

    private async Task<IActionResult> SaveAsync(RoleEditViewModel model, string success, CancellationToken ct)
    {
        var result = await service.SaveAsync(model, ct);
        if (result.NotFound) return NotFound();
        if (result.Succeeded)
        {
            TempData["Success"] = success;
            return RedirectToAction(nameof(Index));
        }
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        // Giữ tên, quyền và phiên bản đã gửi; khi có xung đột người dùng phải tải lại trang trước khi lưu đè.
        if (!await service.RefillAsync(model, ct)) return NotFound();
        return View("Edit", model);
    }
}
