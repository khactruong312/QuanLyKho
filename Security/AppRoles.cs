namespace QuanLyKhoKCN.Security;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string ThuKho = "ThuKho";
    public const string NhanVien = "NhanVien";
    public static readonly string[] All = [Admin, ThuKho, NhanVien];

    public static string DisplayName(string? role) => role switch
    {
        Admin => "Quản trị viên", ThuKho => "Thủ kho", NhanVien => "Nhân viên", _ => "Chưa phân quyền"
    };
}
