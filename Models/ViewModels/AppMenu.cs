namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Ai thấy một mục menu.</summary>
public enum MenuAudience { SignedIn, Manager, Admin }

public sealed record MenuItem(string Controller, string Text, string Icon, MenuAudience Audience, IReadOnlyList<MenuItem> Children)
{
    public MenuItem(string controller, string text, string icon, MenuAudience audience) : this(controller, text, icon, audience, []) { }
}

public sealed record MenuSection(string Title, IReadOnlyList<MenuItem> Items);

/// <summary>
/// Menu bên trái, dùng chung cho _Sidebar.cshtml và trang Hướng dẫn ("Trên menu: ...") để tên mục luôn khớp nhau.
/// Quyền thật vẫn do policy của từng controller quyết định; ở đây chỉ ẩn mục người dùng không mở được.
/// </summary>
public static class AppMenu
{
    public static readonly IReadOnlyList<MenuSection> Sections =
    [
        new("Nghiệp vụ kho",
        [
            new("Home", "Tổng quan", "speed", MenuAudience.SignedIn),
            new("Products", "Quản lý sản phẩm", "inventory_2", MenuAudience.SignedIn),
            new("Receipts", "Nhập kho", "move_to_inbox", MenuAudience.Manager),
            new("Issues", "Xuất kho", "outbox", MenuAudience.Manager),
            new("Transfers", "Chuyển kho", "sync_alt", MenuAudience.Manager),
            new("Returns", "Trả hàng", "assignment_return", MenuAudience.Manager),
            new("Stocks", "Tồn kho", "shelves", MenuAudience.Manager,
            [
                new("StockCounts", "Kiểm kê kho", "checklist", MenuAudience.Manager),
                new("StockCards", "Thẻ kho", "receipt_long", MenuAudience.Manager),
                new("Reorders", "Cần đặt hàng", "add_shopping_cart", MenuAudience.Manager),
            ]),
            new("SupplyRequests", "Yêu cầu cấp phát", "assignment", MenuAudience.SignedIn),
            new("Barcodes", "In & Quét Barcode/QR", "barcode_scanner", MenuAudience.Manager),
        ]),
        new("Báo cáo & đối tác",
        [
            new("Suppliers", "Nhà cung cấp", "local_shipping", MenuAudience.Manager),
            new("Reports", "Báo cáo & Thống kê", "bar_chart", MenuAudience.Manager,
            [
                new("Consumption", "Tiêu hao theo bộ phận", "pie_chart", MenuAudience.Manager),
                new("MonthCloses", "Chốt sổ tháng", "lock_clock", MenuAudience.Admin),
            ]),
        ]),
        new("Quản trị & hệ thống",
        [
            new("Catalogs", "Danh mục, đơn vị & kho", "category", MenuAudience.Manager),
            new("DataImports", "Nhập dữ liệu từ Excel", "upload_file", MenuAudience.Admin),
            new("AuditLogs", "Nhật ký hoạt động", "history", MenuAudience.Admin),
            new("Users", "Quản lý người dùng", "manage_accounts", MenuAudience.Admin),
        ]),
    ];

    public static bool CanSee(MenuAudience audience, bool signedIn, bool manager, bool admin) => audience switch
    {
        MenuAudience.Admin => admin,
        MenuAudience.Manager => manager,
        _ => signedIn
    };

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
