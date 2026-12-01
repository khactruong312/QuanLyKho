using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class AccountSecurityService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IAuthorizationService authorization, IHttpContextAccessor accessor)
{
    public async Task<IdentityResult> ChangePasswordAsync(ClaimsPrincipal principal, string currentPassword, string newPassword)
    {
        if (!(await authorization.AuthorizeAsync(principal, AppPolicies.AccessApplication)).Succeeded)
            throw new UnauthorizedAccessException("Bạn không có quyền thay đổi mật khẩu.");
        var user = await users.GetUserAsync(principal);
        if (user is null || !user.DangHoatDong || await users.IsLockedOutAsync(user))
            throw new UnauthorizedAccessException("Phiên đăng nhập không còn hợp lệ.");
        if (currentPassword == newPassword)
            return IdentityResult.Failed(new IdentityError { Code = "PasswordUnchanged", Description = "Mật khẩu mới phải khác mật khẩu hiện tại." });

        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded) return result;
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = user.Id, LoaiThaoTac = "DoiMatKhau", LoaiDoiTuong = "TaiKhoan",
            KhoaDoiTuong = user.Id, ThanhCong = true, ThongDiep = "Người dùng đổi mật khẩu.",
            DiaChiIp = accessor.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return IdentityResult.Success;
    }
}
