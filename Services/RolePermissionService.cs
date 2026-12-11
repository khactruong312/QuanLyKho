using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Trang Phân quyền: Quản trị viên tạo vai trò, tích quyền cho từng vai trò và xóa vai trò tự tạo không còn ai dùng.
/// Quyền lưu thành claim của vai trò (bảng AspNetRoleClaims có sẵn, không cần migration). Vai trò Quản trị viên không sửa được;
/// Thủ kho và Nhân viên giữ quyền như trước cho đến lần đầu được lưu ở đây. Mọi thay đổi được ghi nhật ký.
/// </summary>
public sealed class RolePermissionService(
    ApplicationDbContext db,
    RoleManager<IdentityRole> roles,
    CatalogOperations operations,
    UserAccessService accessService,
    ILogger<RolePermissionService> logger)
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 50;
    private const string AdminLocked = "Vai trò Quản trị viên luôn giữ đủ quyền quản trị, không sửa được.";
    private const string Changed = "Vai trò vừa được sửa ở nơi khác. Hãy tải lại trang rồi làm lại.";

    /// <summary>Tên không đặt được cho vai trò tự tạo: mã và tên hiển thị của ba vai trò có sẵn, và nhãn "Chưa phân quyền".</summary>
    private static readonly string[] ReservedNames = [.. AppRoles.BuiltIn, .. AppRoles.BuiltIn.Select(AppRoles.DisplayName), AppRoles.DisplayName(null)];

    private sealed record LoadedRole(string Id, string Name, string? Stamp, int Members, IReadOnlySet<string> Permissions)
    {
        public RoleColumn Column => new(Id, Name, Members, Permissions);
    }

    public async Task<PermissionMatrix> MatrixAsync(CancellationToken ct)
    {
        await DemandAdminAsync(ct);
        return new() { Roles = (await LoadAsync(null, ct)).Select(role => role.Column).ToList() };
    }

    /// <summary>Form thêm vai trò (id null) hoặc sửa quyền; null nếu không có vai trò này.</summary>
    public async Task<RoleEditViewModel?> EditorAsync(string? id, CancellationToken ct)
    {
        await DemandAdminAsync(ct);
        if (id is null) return new();
        if (!ValidId(id)) return null;
        var role = (await LoadAsync(id, ct)).SingleOrDefault();
        return role is null ? null : new()
        {
            Id = role.Id, Name = AppRoles.IsBuiltIn(role.Name) ? null : role.Name, ConcurrencyStamp = role.Stamp,
            Permissions = InCatalogOrder(role.Permissions), StoredName = role.Name, Members = role.Members
        };
    }

    /// <summary>Điền lại phần chỉ để xem khi form có lỗi; giữ tên, quyền và phiên bản người dùng đã gửi. false nếu vai trò không còn.</summary>
    public async Task<bool> RefillAsync(RoleEditViewModel model, CancellationToken ct)
    {
        await DemandAdminAsync(ct);
        if (model.Id is null) return true;
        if (!ValidId(model.Id) || (await LoadAsync(model.Id, ct)).SingleOrDefault() is not { } role) return false;
        model.StoredName = role.Name;
        model.Members = role.Members;
        if (AppRoles.IsBuiltIn(role.Name)) model.Name = null;
        // Quản trị viên không sửa được: trang chỉ xem luôn hiện quyền thật, không hiện ô người dùng vừa gửi.
        if (role.Name == AppRoles.Admin) model.Permissions = InCatalogOrder(role.Permissions);
        return true;
    }

    /// <summary>Thêm vai trò (Id null) hoặc lưu quyền và tên của vai trò đã có. Vai trò có sẵn không đổi tên được.</summary>
    public async Task<RoleOperationResult> SaveAsync(RoleEditViewModel model, CancellationToken ct)
    {
        await DemandAdminAsync(ct);
        if (model.Id is not null && !ValidId(model.Id)) return new(false, null, ["Không tìm thấy vai trò."], NotFound: true);
        var codes = InCatalogOrder((model.Permissions ?? []).Where(code => !string.IsNullOrEmpty(code)).ToHashSet(StringComparer.Ordinal));
        var unknown = (model.Permissions ?? []).Any(code => !string.IsNullOrEmpty(code) && AppPermissions.Find(code) is null);
        var permissionErrors = unknown ? ["Có quyền không hợp lệ. Hãy tải lại trang rồi chọn lại."] : AppPermissions.Validate(codes);
        return await MutateAsync(async actor =>
        {
            if (model.Id is null)
            {
                var name = CleanName(model.Name);
                Fail([.. await NameErrorsAsync(name, null, ct), .. permissionErrors]);
                var created = new IdentityRole(name);
                Require(await roles.CreateAsync(created));
                ReplaceClaims(created.Id, codes, []);
                Audit(actor, "TaoVaiTro", created.Id, new { TenVaiTro = name, Quyen = codes });
                return created.Id;
            }

            var role = await roles.FindByIdAsync(model.Id) ?? throw new RoleMutationException(["Không tìm thấy vai trò."], notFound: true);
            if (role.Name == AppRoles.Admin) throw new RoleMutationException([AdminLocked]);
            if (!string.Equals(role.ConcurrencyStamp, model.ConcurrencyStamp, StringComparison.Ordinal)) throw new RoleMutationException([Changed], conflict: true);
            var claims = await db.RoleClaims.Where(claim => claim.RoleId == role.Id
                && (claim.ClaimType == AppPermissions.ClaimType || claim.ClaimType == AppPermissions.SavedClaimType)).ToListAsync(ct);
            var before = InCatalogOrder(Effective(role.Name!, claims));
            var beforeName = AppRoles.DisplayName(role.Name);
            if (AppRoles.IsBuiltIn(role.Name)) Fail(permissionErrors);
            else
            {
                var name = CleanName(model.Name);
                Fail([.. await NameErrorsAsync(name, role.Id, ct), .. permissionErrors]);
                role.Name = name;
            }
            // Đổi phiên bản của vai trò, kể cả khi chỉ đổi quyền: hai người cùng sửa thì người lưu sau phải tải lại.
            Require(await roles.UpdateAsync(role));
            ReplaceClaims(role.Id, codes, claims);
            Audit(actor, "CapNhatQuyen", role.Id, new
            {
                Before = new { TenVaiTro = beforeName, Quyen = before },
                After = new { TenVaiTro = AppRoles.DisplayName(role.Name), Quyen = codes }
            });
            return role.Id;
        }, ct);
    }

    /// <summary>Xóa vai trò tự tạo khi không còn tài khoản nào dùng (kể cả tài khoản ngừng hoạt động).</summary>
    public async Task<RoleOperationResult> DeleteAsync(string id, string? concurrencyStamp, CancellationToken ct)
    {
        await DemandAdminAsync(ct);
        if (!ValidId(id)) return new(false, null, ["Không tìm thấy vai trò."], NotFound: true);
        return await MutateAsync(async actor =>
        {
            var role = await roles.FindByIdAsync(id) ?? throw new RoleMutationException(["Không tìm thấy vai trò."], notFound: true);
            if (AppRoles.IsBuiltIn(role.Name)) throw new RoleMutationException(["Không xóa được vai trò có sẵn (Quản trị viên, Thủ kho, Nhân viên)."]);
            if (!string.Equals(role.ConcurrencyStamp, concurrencyStamp, StringComparison.Ordinal)) throw new RoleMutationException([Changed], conflict: true);
            var members = await db.UserRoles.CountAsync(link => link.RoleId == role.Id, ct);
            if (members > 0)
                throw new RoleMutationException([$"Còn {members} tài khoản đang dùng vai trò này. Hãy chọn vai trò khác cho các tài khoản đó ở trang Quản lý người dùng rồi xóa lại."]);
            var claims = await db.RoleClaims.Where(claim => claim.RoleId == role.Id).ToListAsync(ct);
            var before = InCatalogOrder(Effective(role.Name!, claims));
            db.RoleClaims.RemoveRange(claims);
            Require(await roles.DeleteAsync(role));
            Audit(actor, "XoaVaiTro", role.Id, new { TenVaiTro = role.Name, Quyen = before });
            return role.Id;
        }, ct);
    }

    private async Task<List<LoadedRole>> LoadAsync(string? onlyId, CancellationToken ct)
    {
        var query = db.Roles.AsNoTracking().Where(role => role.Name != null);
        if (onlyId is not null) query = query.Where(role => role.Id == onlyId);
        var rows = await query.Select(role => new { role.Id, Name = role.Name!, role.ConcurrencyStamp, Members = db.UserRoles.Count(link => link.RoleId == role.Id) })
            .ToListAsync(ct);
        var ids = rows.Select(role => role.Id).ToArray();
        var claims = await db.RoleClaims.AsNoTracking()
            .Where(claim => ids.Contains(claim.RoleId) && (claim.ClaimType == AppPermissions.ClaimType || claim.ClaimType == AppPermissions.SavedClaimType))
            .ToListAsync(ct);
        return rows.OrderBy(role => AppRoles.Rank(role.Name)).ThenBy(role => role.Name, AppRoles.NameOrder)
            .Select(role => new LoadedRole(role.Id, role.Name, role.ConcurrencyStamp, role.Members,
                Effective(role.Name, claims.Where(claim => claim.RoleId == role.Id))))
            .ToList();
    }

    private static IReadOnlySet<string> Effective(string role, IEnumerable<IdentityRoleClaim<string>> claims)
    {
        var list = claims.ToList();
        return AppPermissions.Effective(role, list.Any(claim => claim.ClaimType == AppPermissions.SavedClaimType),
            list.Where(claim => claim.ClaimType == AppPermissions.ClaimType && claim.ClaimValue != null).Select(claim => claim.ClaimValue!));
    }

    /// <summary>Thay toàn bộ quyền đã lưu của vai trò; claim đánh dấu "đã lưu" giữ cho vai trò có sẵn không quay về quyền mặc định.</summary>
    private void ReplaceClaims(string roleId, IReadOnlyList<string> codes, IReadOnlyList<IdentityRoleClaim<string>> old)
    {
        db.RoleClaims.RemoveRange(old);
        db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = AppPermissions.SavedClaimType, ClaimValue = "1" });
        foreach (var code in codes)
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = AppPermissions.ClaimType, ClaimValue = code });
    }

    /// <summary>Bỏ khoảng trắng thừa; dạng Unicode dựng sẵn (NFC) để "Kế toán" gõ bằng bộ gõ nào cũng là một tên.</summary>
    private static string CleanName(string? name)
        => string.Join(' ', (name ?? string.Empty).Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private async Task<List<string>> NameErrorsAsync(string name, string? exceptId, CancellationToken ct)
    {
        if (name.Length == 0) return ["Vui lòng nhập tên vai trò."];
        if (name.Length is < NameMinLength or > NameMaxLength) return [$"Tên vai trò dài từ {NameMinLength} đến {NameMaxLength} ký tự."];
        if (name.Any(char.IsControl)) return ["Tên vai trò có ký tự không hợp lệ."];
        if (ReservedNames.Any(reserved => string.Equals(reserved, name, StringComparison.OrdinalIgnoreCase)))
            return ["Tên này trùng với vai trò có sẵn. Hãy đặt tên khác."];
        var others = await db.Roles.AsNoTracking().Where(role => role.Id != exceptId && role.Name != null).Select(role => role.Name!).ToListAsync(ct);
        return others.Any(other => string.Equals(other.Normalize(NormalizationForm.FormC), name, StringComparison.OrdinalIgnoreCase))
            ? ["Đã có vai trò tên này. Hãy đặt tên khác."]
            : [];
    }

    private async Task<RoleOperationResult> MutateAsync(Func<string, Task<string>> mutation, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Cùng khóa, cùng thứ tự với trang Quản lý người dùng: gán vai trò cho tài khoản và xóa vai trò không chạy chen nhau.
            await db.Database.SqlQueryRaw<string>("SELECT [Id] AS [Value] FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) ORDER BY [Id]").ToListAsync(ct);
            db.ChangeTracker.Clear();
            var actor = await DemandAdminAsync(ct);
            var id = await mutation(actor);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            accessService.ForgetAll();
            return RoleOperationResult.Success(id);
        }
        catch (RoleMutationException exception)
        {
            await RollbackAsync(transaction);
            return new(false, null, exception.Errors, exception.NotFound, exception.Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(transaction);
            return new(false, null, [Changed], Conflict: true);
        }
        catch (DbUpdateException exception)
        {
            await RollbackAsync(transaction);
            logger.LogWarning("Không lưu được phân quyền; lỗi database {Type}.", exception.InnerException?.GetType().Name);
            var duplicate = exception.InnerException is SqlException { Number: 2601 or 2627 };
            return new(false, null, [duplicate ? "Đã có vai trò tên này. Hãy đặt tên khác." : "Không lưu được phân quyền. Hãy tải lại trang rồi thử lại."]);
        }
        catch (Exception exception) when (IsTransientSql(exception))
        {
            await RollbackAsync(transaction);
            return new(false, null, ["Có thao tác quản trị khác đang chạy. Hãy tải lại trang rồi thử lại."], Conflict: true);
        }
    }

    private async Task RollbackAsync(IDbContextTransaction transaction)
    {
        db.ChangeTracker.Clear();
        // SQL Server tự rollback transaction bị chọn làm deadlock victim.
        if (transaction.GetDbTransaction().Connection is null) return;
        try { await transaction.RollbackAsync(CancellationToken.None); }
        catch (InvalidOperationException) when (transaction.GetDbTransaction().Connection is null) { }
    }

    private static bool IsTransientSql(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is SqlException { Number: 1205 or -2 }) return true;
        return false;
    }

    private async Task<string> DemandAdminAsync(CancellationToken ct) => (await operations.DemandActorAsync(AppPolicies.ManageUsers, ct)).Id;

    private void Audit(string actorId, string operation, string roleId, object changes)
        => db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = actorId, LoaiThaoTac = operation, LoaiDoiTuong = AuditCatalog.Role, KhoaDoiTuong = roleId,
            DuLieuThayDoi = JsonSerializer.Serialize(changes), ThanhCong = true, DiaChiIp = operations.ClientIp
        });

    private static List<string> InCatalogOrder(IReadOnlySet<string> codes) => AppPermissions.All.Select(item => item.Code).Where(codes.Contains).ToList();
    private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128;

    private static void Fail(IReadOnlyList<string> errors)
    {
        if (errors.Count != 0) throw new RoleMutationException(errors);
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new RoleMutationException(result.Errors.Select(error => error.Description).ToArray());
    }

    private sealed class RoleMutationException(IReadOnlyList<string> errors, bool notFound = false, bool conflict = false) : Exception
    {
        public IReadOnlyList<string> Errors { get; } = errors;
        public bool NotFound { get; } = notFound;
        public bool Conflict { get; } = conflict;
    }
}
