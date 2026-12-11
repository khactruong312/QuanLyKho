using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Security;

public sealed class ActiveUserSignInManager(
    UserManager<ApplicationUser> users, IHttpContextAccessor context,
    IUserClaimsPrincipalFactory<ApplicationUser> claims, IOptions<IdentityOptions> options,
    ILogger<SignInManager<ApplicationUser>> logger, IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation)
    : SignInManager<ApplicationUser>(users, context, claims, options, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user)
        => user.DangHoatDong && await HasApplicationRole(user) && await base.CanSignInAsync(user);

    public override async Task<bool> ValidateSecurityStampAsync(ApplicationUser? user, string? securityStamp)
        => user is not null && user.DangHoatDong
           && !await UserManager.IsLockedOutAsync(user)
           && await HasApplicationRole(user)
           && await base.ValidateSecurityStampAsync(user, securityStamp);

    // Mọi vai trò trong database đều do ứng dụng tạo (ba vai trò có sẵn và vai trò tạo ở trang Phân quyền).
    private async Task<bool> HasApplicationRole(ApplicationUser user)
        => (await UserManager.GetRolesAsync(user)).Count == 1;
}

public sealed class ApplicationClaimsPrincipalFactory(
    UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("full_name", user.HoTen));
        return identity;
    }
}
