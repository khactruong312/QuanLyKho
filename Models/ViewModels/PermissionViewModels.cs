using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Một cột của bảng phân quyền: một vai trò, số tài khoản đang dùng và các quyền đang có hiệu lực.</summary>
public sealed record RoleColumn(string Id, string Name, int Members, IReadOnlySet<string> Permissions)
{
    public string Label => AppRoles.DisplayName(Name);
    public bool IsAdmin => Name == AppRoles.Admin;
    public bool IsBuiltIn => AppRoles.IsBuiltIn(Name);
}

/// <summary>Trang Phân quyền: quyền theo nhóm (hàng) và vai trò (cột).</summary>
public sealed class PermissionMatrix
{
    public IReadOnlyList<RoleColumn> Roles { get; init; } = [];
}

/// <summary>
/// Form thêm vai trò hoặc sửa quyền của một vai trò. Service tự kiểm tra tên và quyền, nên MVC không kiểm tra ở đây
/// (vai trò có sẵn không gửi tên).
/// </summary>
public sealed class RoleEditViewModel
{
    /// <summary>null khi thêm vai trò mới.</summary>
    [ValidateNever] public string? Id { get; set; }
    [ValidateNever] public string? Name { get; set; }
    [ValidateNever] public string? ConcurrencyStamp { get; set; }
    /// <summary>Mã các quyền được tích.</summary>
    [ValidateNever] public List<string> Permissions { get; set; } = [];

    /// <summary>Tên vai trò lưu trong database (Admin, ThuKho, NhanVien hoặc tên tự đặt); không nhận từ form.</summary>
    [BindNever, ValidateNever] public string? StoredName { get; set; }
    [BindNever, ValidateNever] public int Members { get; set; }

    public bool IsNew => Id is null;
    public bool IsBuiltIn => AppRoles.IsBuiltIn(StoredName);
    public bool IsAdmin => StoredName == AppRoles.Admin;
    public string Label => IsNew ? "Vai trò mới" : AppRoles.DisplayName(StoredName);
}

public sealed record RoleOperationResult(bool Succeeded, string? Id, IReadOnlyList<string> Errors, bool NotFound = false, bool Conflict = false)
{
    public static RoleOperationResult Success(string id) => new(true, id, []);
}
