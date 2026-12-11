using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class UserAdministrationService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IAuthorizationService authorization,
    IHttpContextAccessor httpContextAccessor,
    ILogger<UserAdministrationService> logger) : IUserAdministrationService
{
    public async Task<UserListViewModel> ListAsync(string? search, string? role, bool? isActive, int page, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        var roleNames = await RoleNamesAsync(cancellationToken);
        search = search?.Trim();
        if (search?.Length > 200) search = search[..200];
        role = roleNames.Contains(role, StringComparer.Ordinal) ? role : null;
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(search))
            query = query.Where(user => user.HoTen.Contains(search) || (user.UserName != null && user.UserName.Contains(search)) || (user.Email != null && user.Email.Contains(search)));
        if (role is not null)
            query = query.Where(user => db.UserRoles.Any(link => link.UserId == user.Id && db.Roles.Any(r => r.Id == link.RoleId && r.Name == role)));
        if (isActive.HasValue) query = query.Where(user => user.DangHoatDong == isActive.Value);
        var total = await query.CountAsync(cancellationToken);
        const int pageSize = 20;
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var now = DateTimeOffset.UtcNow;
        var items = await query.OrderBy(user => user.UserName).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(user => new UserListItemViewModel
            {
                Id = user.Id, UserName = user.UserName ?? string.Empty, HoTen = user.HoTen,
                Email = user.Email ?? string.Empty, TenBoPhan = user.BoPhan == null ? null : user.BoPhan.TenBoPhan,
                DangHoatDong = user.DangHoatDong, IsLockedOut = user.LockoutEnabled && user.LockoutEnd > now
            }).ToListAsync(cancellationToken);
        var ids = items.Select(item => item.Id).ToArray();
        var roleRows = await (from link in db.UserRoles.AsNoTracking()
                              join r in db.Roles.AsNoTracking() on link.RoleId equals r.Id
                              where ids.Contains(link.UserId)
                              select new { link.UserId, r.Name }).ToListAsync(cancellationToken);
        foreach (var item in items)
            item.Role = roleNames.FirstOrDefault(candidate => roleRows.Any(row => row.UserId == item.Id && row.Name == candidate)) ?? string.Empty;
        return new UserListViewModel { Search = search, Role = role, IsActive = isActive, Page = page, PageSize = pageSize, TotalCount = total, Items = items, Roles = RoleChoices(roleNames) };
    }

    public async Task<UserCreateViewModel> GetCreateAsync(CancellationToken cancellationToken = default)
    {
        var model = new UserCreateViewModel();
        await PopulateChoicesAsync(model, cancellationToken);
        return model;
    }

    public async Task<UserEditViewModel?> GetEditAsync(string id, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128) return null;
        var user = await users.FindByIdAsync(id);
        if (user is null) return null;
        var roles = await users.GetRolesAsync(user);
        var model = new UserEditViewModel
        {
            Id = user.Id, UserName = user.UserName ?? string.Empty, HoTen = user.HoTen, Email = user.Email ?? string.Empty,
            BoPhanId = user.BoPhanId, DangHoatDong = user.DangHoatDong, ConcurrencyStamp = user.ConcurrencyStamp ?? string.Empty,
            Role = (await RoleNamesAsync(cancellationToken)).FirstOrDefault(roles.Contains) ?? string.Empty
        };
        await PopulateChoicesAsync(model, cancellationToken);
        return model;
    }

    public async Task<UserResetPasswordViewModel?> GetResetPasswordAsync(string id, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128) return null;
        var user = await users.FindByIdAsync(id);
        return user is null ? null : new UserResetPasswordViewModel { Id = user.Id, UserName = user.UserName ?? string.Empty, HoTen = user.HoTen, ConcurrencyStamp = user.ConcurrencyStamp ?? string.Empty };
    }

    public async Task PopulateChoicesAsync(UserFormViewModel model, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        model.Roles = RoleChoices(await RoleNamesAsync(cancellationToken));
        model.Departments = await db.BoPhans.AsNoTracking().Where(department => department.DangHoatDong)
            .OrderBy(department => department.TenBoPhan)
            .Select(department => new SelectListItem(department.TenBoPhan, department.Id.ToString()))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserOperationResult> CreateAsync(UserCreateViewModel model, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        var validation = Validate(model);
        if (validation.Count != 0) return new(false, null, validation);
        return await MutateAsync(async actor =>
        {
            await ValidateRoleAndDepartmentAsync(model.Role, model.BoPhanId, cancellationToken);
            var user = new ApplicationUser
            {
                UserName = model.UserName.Trim(), HoTen = model.HoTen.Trim(), Email = model.Email.Trim(),
                BoPhanId = model.BoPhanId, DangHoatDong = true, LockoutEnabled = true
            };
            Require(await users.CreateAsync(user, model.Password));
            Require(await users.AddToRoleAsync(user, model.Role));
            Audit(actor.Id, "TaoTaiKhoan", user.Id, new { user.UserName, user.HoTen, user.Email, user.BoPhanId, Role = model.Role, user.DangHoatDong });
            return user.Id;
        }, cancellationToken);
    }

    public async Task<UserOperationResult> EditAsync(UserEditViewModel model, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        var validation = Validate(model);
        if (validation.Count != 0) return new(false, null, validation);
        return await MutateAsync(async actor =>
        {
            await ValidateRoleAndDepartmentAsync(model.Role, model.BoPhanId, cancellationToken);
            var user = await FindTargetAsync(model.Id, model.ConcurrencyStamp);
            var oldRoles = await users.GetRolesAsync(user);
            var wasAdmin = oldRoles.Contains(AppRoles.Admin);
            if (user.Id == actor.Id && (!model.DangHoatDong || model.Role != AppRoles.Admin))
                throw Failure("Bạn không thể tự vô hiệu hóa tài khoản hoặc gỡ quyền quản trị của mình.");
            var availableAdmin = oldRoles.Count == 1 && wasAdmin && user.DangHoatDong && !await users.IsLockedOutAsync(user);
            if (availableAdmin && (!model.DangHoatDong || model.Role != AppRoles.Admin) && await AvailableAdminCountAsync(cancellationToken) <= 1)
                throw Failure("Phải giữ ít nhất một quản trị viên đang hoạt động và không bị khóa.");
            var before = new { user.HoTen, user.Email, user.BoPhanId, user.DangHoatDong, Roles = oldRoles.ToArray() };
            user.HoTen = model.HoTen.Trim();
            if (!string.Equals(user.Email, model.Email.Trim(), StringComparison.OrdinalIgnoreCase)) user.EmailConfirmed = false;
            user.Email = model.Email.Trim();
            user.BoPhanId = model.BoPhanId;
            user.DangHoatDong = model.DangHoatDong;
            Require(await users.UpdateAsync(user));
            if (oldRoles.Count != 1 || oldRoles[0] != model.Role)
            {
                if (oldRoles.Count != 0) Require(await users.RemoveFromRolesAsync(user, oldRoles));
                Require(await users.AddToRoleAsync(user, model.Role));
            }
            Require(await users.UpdateSecurityStampAsync(user));
            Audit(actor.Id, "CapNhatTaiKhoan", user.Id, new { Before = before, After = new { user.HoTen, user.Email, user.BoPhanId, user.DangHoatDong, Role = model.Role } });
            return user.Id;
        }, cancellationToken);
    }

    public async Task<UserOperationResult> ResetPasswordAsync(UserResetPasswordViewModel model, CancellationToken cancellationToken = default)
    {
        await DemandAdminAsync();
        var validation = Validate(model);
        if (validation.Count != 0) return new(false, null, validation);
        return await MutateAsync(async actor =>
        {
            var user = await FindTargetAsync(model.Id, model.ConcurrencyStamp);
            var token = await users.GeneratePasswordResetTokenAsync(user);
            Require(await users.ResetPasswordAsync(user, token, model.Password));
            Require(await users.ResetAccessFailedCountAsync(user));
            Require(await users.SetLockoutEndDateAsync(user, null));
            Require(await users.UpdateSecurityStampAsync(user));
            Audit(actor.Id, "DatLaiMatKhau", user.Id, new { user.UserName, PasswordReset = true, SessionsRevoked = true });
            return user.Id;
        }, cancellationToken);
    }

    private async Task<UserOperationResult> MutateAsync(Func<ApplicationUser, Task<string>> mutation, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            // Mọi thao tác quản trị khóa cùng tập tài khoản, cùng thứ tự, trước khi kiểm tra admin cuối.
            await db.Database.SqlQueryRaw<string>("SELECT [Id] AS [Value] FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) ORDER BY [Id]").ToListAsync(cancellationToken);
            db.ChangeTracker.Clear();
            var actor = await DemandAdminAsync();
            var id = await mutation(actor);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return UserOperationResult.Success(id);
        }
        catch (UserMutationException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return new(false, null, exception.Errors, exception.NotFound, exception.Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return new(false, null, ["Tài khoản vừa được cập nhật ở nơi khác. Vui lòng tải lại trang."], Conflict: true);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            logger.LogWarning(exception, "Không lưu được thay đổi quản trị tài khoản; transaction đã rollback.");
            var duplicate = exception.InnerException is SqlException { Number: 2601 or 2627 };
            return UserOperationResult.Failure(duplicate ? "Tên đăng nhập hoặc dữ liệu duy nhất đã được sử dụng. Vui lòng kiểm tra lại." : "Không thể lưu thay đổi tài khoản. Vui lòng thử lại.");
        }
        catch (SqlException exception) when (exception.Number is 1205 or -2)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            logger.LogWarning("Thao tác quản trị tài khoản gặp xung đột SQL {Number}.", exception.Number);
            return UserOperationResult.Failure("Có thao tác quản trị khác đang thực hiện. Vui lòng thử lại.");
        }
    }

    private async Task<ApplicationUser> DemandAdminAsync()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal is null || !(await authorization.AuthorizeAsync(principal, AppPolicies.ManageUsers)).Succeeded)
            throw new UnauthorizedAccessException("Bạn không có quyền quản lý tài khoản.");
        var actorId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var actor = actorId is null ? null : await users.FindByIdAsync(actorId);
        if (actor is null || !actor.DangHoatDong || await users.IsLockedOutAsync(actor))
            throw new UnauthorizedAccessException("Bạn không có quyền quản lý tài khoản.");
        var actorRoles = await users.GetRolesAsync(actor);
        if (actorRoles.Count != 1 || actorRoles[0] != AppRoles.Admin)
            throw new UnauthorizedAccessException("Bạn không có quyền quản lý tài khoản.");
        return actor;
    }

    private async Task<ApplicationUser> FindTargetAsync(string id, string concurrencyStamp)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) throw new UserMutationException(["Không tìm thấy tài khoản."], notFound: true);
        if (!string.Equals(user.ConcurrencyStamp, concurrencyStamp, StringComparison.Ordinal))
            throw new UserMutationException(["Tài khoản vừa được cập nhật ở nơi khác. Vui lòng tải lại trang."], conflict: true);
        return user;
    }

    private async Task ValidateRoleAndDepartmentAsync(string role, int? departmentId, CancellationToken cancellationToken)
    {
        if (!(await RoleNamesAsync(cancellationToken)).Contains(role, StringComparer.Ordinal))
            throw Failure("Vai trò được chọn không hợp lệ.");
        if (departmentId.HasValue && !await db.BoPhans.AnyAsync(department => department.Id == departmentId && department.DangHoatDong, cancellationToken))
            throw Failure("Bộ phận không tồn tại hoặc đã ngừng hoạt động.");
    }

    private Task<int> AvailableAdminCountAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        return (from user in db.Users
                join link in db.UserRoles on user.Id equals link.UserId
                join role in db.Roles on link.RoleId equals role.Id
                where role.Name == AppRoles.Admin && user.DangHoatDong && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now)
                      && db.UserRoles.Count(membership => membership.UserId == user.Id) == 1
                select user.Id).Distinct().CountAsync(cancellationToken);
    }

    private void Audit(string actorId, string operation, string targetId, object changes)
        => db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = actorId, LoaiThaoTac = operation, LoaiDoiTuong = "TaiKhoan", KhoaDoiTuong = targetId,
            DuLieuThayDoi = JsonSerializer.Serialize(changes), ThanhCong = true,
            DiaChiIp = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });

    /// <summary>Mọi vai trò trong hệ thống, ba vai trò có sẵn trước; vai trò tạo ở trang Phân quyền cũng chọn được cho tài khoản.</summary>
    private async Task<List<string>> RoleNamesAsync(CancellationToken cancellationToken)
        => AppRoles.Ordered(await db.Roles.AsNoTracking().Where(r => r.Name != null).Select(r => r.Name!).ToListAsync(cancellationToken));

    private static List<SelectListItem> RoleChoices(IEnumerable<string> names) => names.Select(role => new SelectListItem(AppRoles.DisplayName(role), role)).ToList();
    private static List<string> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.Select(result => result.ErrorMessage ?? "Dữ liệu không hợp lệ.").ToList();
    }
    private static UserMutationException Failure(string error) => new([error]);
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new UserMutationException(result.Errors.Select(error => error.Description).ToArray());
    }
    private sealed class UserMutationException(IReadOnlyList<string> errors, bool notFound = false, bool conflict = false) : Exception
    {
        public IReadOnlyList<string> Errors { get; } = errors;
        public bool NotFound { get; } = notFound;
        public bool Conflict { get; } = conflict;
    }
}
