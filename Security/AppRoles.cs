using System.Globalization;

namespace QuanLyKhoKCN.Security;

/// <summary>
/// Ba vai trò có sẵn. Quản trị viên tạo thêm vai trò trên trang Phân quyền; tên vai trò mới chính là tên hiển thị.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string ThuKho = "ThuKho";
    public const string NhanVien = "NhanVien";
    public static readonly string[] BuiltIn = [Admin, ThuKho, NhanVien];

    public static bool IsBuiltIn(string? role) => role is Admin or ThuKho or NhanVien;

    public static string DisplayName(string? role) => role switch
    {
        Admin => "Quản trị viên", ThuKho => "Thủ kho", NhanVien => "Nhân viên",
        null or "" => "Chưa phân quyền",
        _ => role
    };

    /// <summary>So sánh tên vai trò theo thứ tự chữ cái tiếng Việt, không phân biệt hoa thường.</summary>
    public static readonly StringComparer NameOrder = StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), ignoreCase: true);

    /// <summary>Vị trí trong danh sách: ba vai trò có sẵn trước (theo thứ tự trên), vai trò tự tạo sau.</summary>
    public static int Rank(string role) => Array.IndexOf(BuiltIn, role) is var index and >= 0 ? index : BuiltIn.Length;

    /// <summary>Ba vai trò có sẵn trước, sau đó vai trò tự tạo theo tên.</summary>
    public static List<string> Ordered(IEnumerable<string> roles) => roles.OrderBy(Rank).ThenBy(role => role, NameOrder).ToList();
}
