using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.AccessApplication)]
public sealed class AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users,
    ApplicationDbContext db, AccountSecurityService accountSecurity, LoginThrottle throttle, TimeProvider clock,
    ILogger<AccountController> logger) : Controller
{
    private const string InvalidLogin = "Tên đăng nhập hoặc mật khẩu không đúng, hoặc tài khoản hiện chưa được phép đăng nhập. Vui lòng thử lại sau nếu đã nhập sai nhiều lần.";
    private static readonly ApplicationUser TimingUser = new();
    private static readonly PasswordHasher<ApplicationUser> TimingHasher = new();
    private static readonly string TimingHash = TimingHasher.HashPassword(TimingUser, Guid.NewGuid().ToString("N"));

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(SafeReturnUrl(returnUrl));
        return View(new LoginViewModel { ReturnUrl = SafeReturnUrl(returnUrl) });
    }

    [AllowAnonymous, HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        model.ReturnUrl = SafeReturnUrl(model.ReturnUrl);
        if (!ModelState.IsValid) return View(model);
        var login = model.Login.Trim();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var keys = LoginThrottle.LoginKeys(login, ip);
        var blocked = throttle.IsBlocked(keys);
        var user = await users.FindByNameAsync(login) ?? await users.FindByEmailAsync(login);
        // Luôn kiểm tra mật khẩu trước rồi mới xét trạng thái tài khoản, để thời gian trả lời gần như nhau
        // và không dò được tài khoản nào tồn tại, bị ngừng hay đang bị chặn.
        var passwordOk = false;
        if (user is null) TimingHasher.VerifyHashedPassword(TimingUser, TimingHash, model.Password);
        else passwordOk = await users.CheckPasswordAsync(user, model.Password);
        // Không dùng khóa tài khoản của Identity khi nhập sai: khóa tài khoản sẽ đẩy cả chủ tài khoản đang làm việc ra ngoài.
        var succeeded = passwordOk && !blocked && await signIn.CanSignInAsync(user!) && !await users.IsLockedOutAsync(user!);
        if (succeeded)
        {
            throttle.Reset(keys[0].Key);
            await signIn.SignInAsync(user!, SessionLifetime.Create(model.RememberMe, clock.GetUtcNow()), "pwd");
        }
        else if (!passwordOk) throttle.Fail(keys);

        // Không ghi mật khẩu hoặc nội dung form vào log/nhật ký.
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = user?.Id, LoaiThaoTac = "DangNhap", LoaiDoiTuong = "TaiKhoan",
            KhoaDoiTuong = user?.Id, ThanhCong = succeeded,
            ThongDiep = succeeded ? "Đăng nhập thành công." : blocked ? "Đăng nhập bị tạm chặn do nhập sai nhiều lần." : "Đăng nhập không thành công.",
            DiaChiIp = ip
        });
        try { await db.SaveChangesAsync(); }
        catch
        {
            if (succeeded) await signIn.SignOutAsync();
            throw;
        }
        if (succeeded)
        {
            logger.LogInformation("Đăng nhập thành công cho tài khoản {UserId}.", user!.Id);
            return LocalRedirect(model.ReturnUrl);
        }
        ModelState.AddModelError(string.Empty, InvalidLogin);
        model.Password = string.Empty;
        ModelState.Remove(nameof(LoginViewModel.Password));
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        var userId = users.GetUserId(User);
        // Đổi mã bảo mật để mọi cookie của tài khoản (kể cả cookie bị sao chép, phiên trên máy khác) hết hiệu lực ngay.
        if (await users.GetUserAsync(User) is { } current) await users.UpdateSecurityStampAsync(current);
        await signIn.SignOutAsync();
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = userId, LoaiThaoTac = "DangXuat", LoaiDoiTuong = "TaiKhoan",
            KhoaDoiTuong = userId, ThanhCong = true, ThongDiep = "Người dùng đăng xuất.",
            DiaChiIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync();
        TempData["Success"] = "Bạn đã đăng xuất an toàn.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        IdentityResult result;
        try { result = await accountSecurity.ChangePasswordAsync(User, model.CurrentPassword, model.NewPassword); }
        catch (UnauthorizedAccessException)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }
        if (result.Succeeded)
        {
            var user = await users.GetUserAsync(User);
            if (user is null) return Challenge();
            await signIn.RefreshSignInAsync(user);
            TempData["Success"] = "Đổi mật khẩu thành công. Các phiên đăng nhập khác đã được thu hồi.";
            return RedirectToAction(nameof(ChangePassword));
        }
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
        return View(model);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private string SafeReturnUrl(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Content("~/");
}
