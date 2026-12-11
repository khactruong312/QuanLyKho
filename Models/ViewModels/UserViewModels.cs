using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class UserListViewModel
{
    public string? Search { get; set; }
    public string? Role { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public List<UserListItemViewModel> Items { get; set; } = [];
    public List<SelectListItem> Roles { get; set; } = [];
}

public sealed class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? TenBoPhan { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; }
    public bool IsLockedOut { get; set; }
    public string RoleDisplayName => UserRoleLabels.Get(Role);
}

public abstract class UserFormViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(200, ErrorMessage = "Họ tên tối đa 200 ký tự.")]
    [Display(Name = "Họ và tên")]
    public string HoTen { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
    [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn vai trò.")]
    [StringLength(50)]
    [Display(Name = "Vai trò")]
    public string Role { get; set; } = "NhanVien";

    [Display(Name = "Bộ phận")]
    public int? BoPhanId { get; set; }

    [ValidateNever]
    public List<SelectListItem> Roles { get; set; } = [];
    [ValidateNever]
    public List<SelectListItem> Departments { get; set; } = [];
}

public sealed class UserCreateViewModel : UserFormViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [StringLength(256, MinimumLength = 3, ErrorMessage = "Tên đăng nhập từ 3 đến 256 ký tự.")]
    [Display(Name = "Tên đăng nhập")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Mật khẩu từ 12 đến 128 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu ban đầu")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    [DataType(DataType.Password)]
    [Display(Name = "Xác nhận mật khẩu")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class UserEditViewModel : UserFormViewModel
{
    [Required]
    [StringLength(128)]
    public string Id { get; set; } = string.Empty;
    [ValidateNever]
    public string UserName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Thiếu phiên bản tài khoản. Vui lòng tải lại trang.")]
    [StringLength(256)]
    public string ConcurrencyStamp { get; set; } = string.Empty;
    [Display(Name = "Đang hoạt động")]
    public bool DangHoatDong { get; set; } = true;
}

public sealed class UserResetPasswordViewModel
{
    [Required]
    [StringLength(128)]
    public string Id { get; set; } = string.Empty;
    [ValidateNever]
    public string UserName { get; set; } = string.Empty;
    [ValidateNever]
    public string HoTen { get; set; } = string.Empty;
    [Required(ErrorMessage = "Thiếu phiên bản tài khoản. Vui lòng tải lại trang.")]
    [StringLength(256)]
    public string ConcurrencyStamp { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Mật khẩu từ 12 đến 128 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu mới")]
    public string Password { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    [DataType(DataType.Password)]
    [Display(Name = "Xác nhận mật khẩu mới")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public static class UserRoleLabels
{
    /// <summary>Tên hiển thị của vai trò; vai trò tạo trên trang Phân quyền hiện đúng tên đã đặt.</summary>
    public static string Get(string? role) => QuanLyKhoKCN.Security.AppRoles.DisplayName(role);
}
