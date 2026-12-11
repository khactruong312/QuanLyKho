using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <param name="Policy">Policy hoặc mã quyền cần có để thấy mục; null là mọi tài khoản đang dùng được.</param>
public sealed record MenuItem(string Controller, string Text, string Icon, string? Policy, IReadOnlyList<MenuItem> Children)
{
    public MenuItem(string controller, string text, string icon, string? policy) : this(controller, text, icon, policy, []) { }
}

public sealed record MenuSection(string Title, IReadOnlyList<MenuItem> Items);

/// <summary>
/// Menu bên trái, dùng chung cho _Sidebar.cshtml và trang Hướng dẫn ("Trên menu: ...") để tên mục luôn khớp nhau.
/// Quyền thật vẫn do policy của từng controller quyết định; ở đây chỉ ẩn mục người dùng không mở được.
/// Mỗi mục dùng đúng policy của controller tương ứng, nên mục hiện ra thì mở được.
/// </summary>
public static class AppMenu
{
    public static readonly IReadOnlyList<MenuSection> Sections =
    [
        new("Nghiệp vụ kho",
        [
            new("Home", "Tổng quan", "speed", null),
            new("Products", "Quản lý sản phẩm", "inventory_2", AppPermissions.ViewProducts),
            new("Receipts", "Nhập kho", "move_to_inbox", AppPermissions.Receipts),
            new("Issues", "Xuất kho", "outbox", AppPermissions.Issues),
            new("Transfers", "Chuyển kho", "sync_alt", AppPermissions.Transfers),
            new("Returns", "Trả hàng", "assignment_return", AppPermissions.Returns),
            new("Stocks", "Tồn kho", "shelves", AppPermissions.ViewStock,
            [
                new("StockCounts", "Kiểm kê kho", "checklist", AppPolicies.UseStockCounts),
                new("StockCards", "Thẻ kho", "receipt_long", AppPermissions.ViewStock),
                new("Reorders", "Cần đặt hàng", "add_shopping_cart", AppPermissions.ViewStock),
            ]),
            new("SupplyRequests", "Yêu cầu cấp phát", "assignment", AppPolicies.UseSupplyRequests),
            new("Barcodes", "In & Quét Barcode/QR", "barcode_scanner", AppPermissions.ViewStock),
        ]),
        new("Báo cáo & đối tác",
        [
            new("Suppliers", "Nhà cung cấp", "local_shipping", AppPermissions.ManageProducts),
            new("Reports", "Báo cáo & Thống kê", "bar_chart", AppPermissions.ViewReports,
            [
                new("Consumption", "Tiêu hao theo bộ phận", "pie_chart", AppPermissions.ViewReports),
                new("MonthCloses", "Chốt sổ tháng", "lock_clock", AppPermissions.CloseMonths),
            ]),
        ]),
        new("Quản trị & hệ thống",
        [
            new("Catalogs", "Danh mục, đơn vị & kho", "category", AppPolicies.ViewCatalogs),
            new("DataImports", "Nhập dữ liệu từ Excel", "upload_file", AppPermissions.ImportData),
            new("AuditLogs", "Nhật ký hoạt động", "history", AppPermissions.ViewAudit),
            new("Users", "Quản lý người dùng", "manage_accounts", AppPolicies.ManageUsers),
            new("Permissions", "Phân quyền", "admin_panel_settings", AppPolicies.ManageUsers),
        ]),
    ];

    /// <summary>Người dùng có thấy mục này không. Chưa đăng nhập hoặc tài khoản không dùng được (null) thì không thấy mục nào.</summary>
    public static bool CanSee(MenuItem item, UserAccess? access)
        => access is not null && (item.Policy is null || access.Allows(item.Policy));

    /// <summary>Tên mục và tên mục cha (null nếu là mục cấp một) của một controller trên menu.</summary>
    public static (string Text, string? Parent) Find(string controller)
    {
        foreach (var item in Sections.SelectMany(section => section.Items))
        {
            if (item.Controller == controller) return (item.Text, null);
            if (item.Children.FirstOrDefault(child => child.Controller == controller) is { } child) return (child.Text, item.Text);
        }
        throw new ArgumentException("Không có mục menu cho " + controller, nameof(controller));
    }
}
