namespace QuanLyKhoKCN.Security;

/// <summary>
/// Tên policy dùng trong [Authorize] và trong service. Ngoài các policy dưới đây, mỗi mã quyền của
/// <see cref="AppPermissions"/> cũng là một policy: người dùng qua được khi vai trò của họ có quyền đó.
/// Quyền được đọc từ database ở mỗi request (<see cref="UserAccessService"/>), nên đổi quyền có hiệu lực ngay.
/// </summary>
public static class AppPolicies
{
    /// <summary>Đã đăng nhập, tài khoản đang hoạt động, không bị khóa và có đúng một vai trò.</summary>
    public const string AccessApplication = "AccessApplication";
    /// <summary>Quản lý tài khoản và phân quyền: chỉ vai trò Quản trị viên.</summary>
    public const string ManageUsers = "ManageUsers";
    /// <summary>Xem trang Danh mục, đơn vị &amp; kho; sửa cần quyền <see cref="AppPermissions.ManageCatalogs"/>.</summary>
    public const string ViewCatalogs = "ViewCatalogs";
    /// <summary>Vào trang Yêu cầu cấp phát: gửi, duyệt hoặc xuất hàng theo yêu cầu.</summary>
    public const string UseSupplyRequests = "UseSupplyRequests";
    /// <summary>Vào trang Kiểm kê: đếm hàng hoặc duyệt.</summary>
    public const string UseStockCounts = "UseStockCounts";

    /// <summary>Mọi policy cần đăng ký khi khởi động web.</summary>
    public static IEnumerable<string> Names => [AccessApplication, ManageUsers, ViewCatalogs, UseSupplyRequests, UseStockCounts, .. AppPermissions.All.Select(item => item.Code)];

    /// <summary>Người dùng có qua được policy không. Tên policy lạ luôn bị từ chối.</summary>
    public static bool Allows(string policy, UserAccess access) => policy switch
    {
        AccessApplication => true,
        ManageUsers => access.IsAdmin,
        ViewCatalogs => access.HasAny(AppPermissions.ManageCatalogs, AppPermissions.ViewStock),
        UseSupplyRequests => access.HasAny(AppPermissions.RequestSupplies, AppPermissions.ApproveSupplies, AppPermissions.IssueSupplies),
        UseStockCounts => access.HasAny(AppPermissions.CountStock, AppPermissions.ApproveCounts),
        _ => AppPermissions.Find(policy) is not null && access.Has(policy)
    };
}
