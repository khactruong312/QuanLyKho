using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;

namespace QuanLyKhoKCN.Security;

/// <summary>Vai trò và quyền đang có hiệu lực của một tài khoản, đọc từ database.</summary>
public sealed record UserAccess(string UserId, string RoleId, string Role, IReadOnlySet<string> Permissions)
{
    public bool IsAdmin => Role == AppRoles.Admin;
    public bool Has(string permission) => Permissions.Contains(permission);
    public bool HasAny(params string[] permissions) => permissions.Any(Permissions.Contains);
    public bool Allows(string policy) => AppPolicies.Allows(policy, this);
    public string RoleLabel => AppRoles.DisplayName(Role);
}

/// <summary>
/// Đọc vai trò và quyền của tài khoản. Tài khoản ngừng hoạt động, đang bị khóa, không có hoặc có nhiều hơn một vai trò thì
/// không có quyền nào (null). Trong một request, mỗi tài khoản chỉ đọc database một lần (<see cref="ForAsync"/>);
/// service ghi dữ liệu dùng <see cref="LoadAsync"/> để đọc lại trong chính transaction ghi.
/// </summary>
public sealed class UserAccessService(ApplicationDbContext db, TimeProvider clock, IHttpContextAccessor http, ILogger<UserAccessService> logger)
{
    private readonly Dictionary<string, UserAccess?> cache = new(StringComparer.Ordinal);
    private bool unavailable;

    /// <summary>Quyền của người đang gửi request.</summary>
    public Task<UserAccess?> CurrentAsync(CancellationToken ct = default) => ForAsync(http.HttpContext?.User, ct);

    /// <summary>
    /// Như <see cref="CurrentAsync"/> nhưng không ném lỗi, cho menu và thanh trên cùng: trang báo lỗi lúc mất kết nối database vẫn
    /// hiện được (menu trống). Lỗi lần đầu thì các lần gọi sau trong cùng request trả null ngay, không chờ kết nối lại.
    /// </summary>
    public async Task<UserAccess?> TryCurrentAsync(CancellationToken ct = default)
    {
        if (unavailable) return null;
        try { return await CurrentAsync(ct); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            unavailable = true;
            logger.LogWarning(exception, "Không đọc được vai trò và quyền của người dùng để hiện menu.");
            return null;
        }
    }

    /// <summary>Bỏ bản đã nhớ của một tài khoản, sau khi chính request này đổi vai trò hoặc quyền.</summary>
    public void Forget(string userId) => cache.Remove(userId);

    /// <summary>Bỏ mọi bản đã nhớ, sau khi chính request này đổi quyền của một vai trò.</summary>
    public void ForgetAll() => cache.Clear();

    public async Task<UserAccess?> ForAsync(ClaimsPrincipal? principal, CancellationToken ct = default)
    {
        if (principal?.Identity?.IsAuthenticated != true) return null;
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(id)) return null;
        if (cache.TryGetValue(id, out var known)) return known;
        var access = await LoadAsync(id, ct);
        cache[id] = access;
        return access;
    }

    /// <summary>Đọc thẳng từ database, không dùng bản đã nhớ trong request.</summary>
    public async Task<UserAccess?> LoadAsync(string userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var roles = await (from user in db.Users.AsNoTracking()
            join membership in db.UserRoles.AsNoTracking() on user.Id equals membership.UserId
            join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id
            where user.Id == userId && user.DangHoatDong && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now)
            select new { role.Id, role.Name }).ToListAsync(ct);
        if (roles.Count != 1 || string.IsNullOrEmpty(roles[0].Name)) return null;
        var (roleId, roleName) = (roles[0].Id, roles[0].Name!);
        var claims = await db.RoleClaims.AsNoTracking()
            .Where(claim => claim.RoleId == roleId && (claim.ClaimType == AppPermissions.ClaimType || claim.ClaimType == AppPermissions.SavedClaimType))
            .Select(claim => new { claim.ClaimType, claim.ClaimValue }).ToListAsync(ct);
        var permissions = AppPermissions.Effective(roleName, claims.Any(claim => claim.ClaimType == AppPermissions.SavedClaimType),
            claims.Where(claim => claim.ClaimType == AppPermissions.ClaimType && claim.ClaimValue != null).Select(claim => claim.ClaimValue!));
        return new(userId, roleId, roleName, permissions);
    }
}

/// <summary>Yêu cầu của một policy trong <see cref="AppPolicies"/>; xét bằng <see cref="AppPolicies.Allows"/>.</summary>
public sealed class PolicyRequirement(string policy) : IAuthorizationRequirement
{
    public string Policy { get; } = policy;
}

public sealed class PolicyRequirementHandler(UserAccessService access) : AuthorizationHandler<PolicyRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PolicyRequirement requirement)
    {
        // Xét đúng tài khoản được hỏi (lúc đăng nhập, đó là tài khoản vừa nhập mật khẩu, chưa phải người gửi request).
        var user = await access.ForAsync(context.User);
        if (user is not null && AppPolicies.Allows(requirement.Policy, user)) context.Succeed(requirement);
    }
}
