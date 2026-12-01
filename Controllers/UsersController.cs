using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ManageUsers)]
public sealed class UsersController(IUserAdministrationService service) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var result = await next();
        if (result.Exception is UnauthorizedAccessException)
        {
            // Quyền có thể vừa bị thu hồi sau khi Authorize kiểm tra cookie.
            result.ExceptionHandled = true;
            result.Result = Forbid();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? role, bool? isActive, int page = 1, CancellationToken cancellationToken = default)
        => View(await service.ListAsync(search, role, isActive, page, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
        => View(await service.GetCreateAsync(cancellationToken));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(model, cancellationToken);
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã tạo tài khoản và phân quyền thành công.";
                return RedirectToAction(nameof(Index));
            }
            AddErrors(result);
        }
        await service.PopulateChoicesAsync(model, cancellationToken);
        model.Password = model.ConfirmPassword = string.Empty;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var model = await service.GetEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, model.Id, StringComparison.Ordinal)) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await service.EditAsync(model, cancellationToken);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã cập nhật tài khoản. Các phiên đăng nhập cũ của tài khoản đã được thu hồi.";
                return RedirectToAction(nameof(Index));
            }
            AddErrors(result);
        }
        var current = await service.GetEditAsync(id, cancellationToken);
        if (current is null) return NotFound();
        model.UserName = current.UserName;
        // Giữ phiên bản đã gửi khi có xung đột; người dùng phải tải lại trước khi ghi đè.
        await service.PopulateChoicesAsync(model, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var model = await service.GetResetPasswordAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, UserResetPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, model.Id, StringComparison.Ordinal)) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await service.ResetPasswordAsync(model, cancellationToken);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã đặt lại mật khẩu và thu hồi các phiên đăng nhập cũ.";
                return RedirectToAction(nameof(Index));
            }
            AddErrors(result);
        }
        var current = await service.GetResetPasswordAsync(id, cancellationToken);
        if (current is null) return NotFound();
        model.UserName = current.UserName;
        model.HoTen = current.HoTen;
        model.Password = model.ConfirmPassword = string.Empty;
        return View(model);
    }

    private void AddErrors(UserOperationResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
    }
}
