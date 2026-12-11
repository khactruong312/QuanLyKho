using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Tên hiển thị, mã và liên kết của các đối tượng trong nhật ký. Dùng chung cho Tổng quan và trang Nhật ký.</summary>
public static class AuditCatalog
{
    public const string Account = "TaiKhoan";
    public const string Role = "VaiTro";
    public const string Log = "NhatKy";
    public const string Login = "DangNhap";
    public const string ExportLog = "XuatNhatKy";
    public const string Import = "NhapDuLieu";
    public const string ImportExcel = "NhapExcel";
    public const string OpeningStock = "TonDauKyExcel";
    public const string Maintenance = "HeThong";
    public const string ClearTrialData = "XoaDuLieuThu";

    public static readonly string[] Types =
    [
        "PhieuNhap", "PhieuXuat", "PhieuChuyenKho", ReturnService.AuditType, "KiemKe", "YeuCauCapPhat", MonthCloseService.AuditType, "SanPham", "NhaCungCap", Account, Role,
        nameof(CatalogKind.Categories), nameof(CatalogKind.Units), nameof(CatalogKind.Warehouses),
        nameof(CatalogKind.Locations), nameof(CatalogKind.Departments), Import, Log, Maintenance
    ];

    private static readonly Dictionary<string, string> Actions = new()
    {
        ["ThemMoi"] = "Thêm mới", ["CapNhat"] = "Cập nhật", ["TaoTaiKhoan"] = "Tạo tài khoản", ["CapNhatTaiKhoan"] = "Cập nhật tài khoản",
        ["DatLaiMatKhau"] = "Đặt lại mật khẩu", ["DoiMatKhau"] = "Đổi mật khẩu", [Login] = "Đăng nhập", ["DangXuat"] = "Đăng xuất",
        ["KhoiTaoAdmin"] = "Khởi tạo quản trị viên", [ExportLog] = "Xuất nhật ký",
        ["TaoVaiTro"] = "Tạo vai trò", ["CapNhatQuyen"] = "Cập nhật quyền", ["XoaVaiTro"] = "Xóa vai trò",
        [ImportExcel] = "Nhập dữ liệu từ Excel", [OpeningStock] = "Tồn đầu kỳ từ Excel", [ClearTrialData] = "Xóa dữ liệu thử"
    };

    public static string ActionLabel(string action) => Actions.GetValueOrDefault(action, action);

    /// <summary>Các mã thao tác có tên hiển thị chứa từ khóa, để tìm được theo chữ người dùng nhìn thấy.</summary>
    public static string[] ActionsMatching(string search)
        => Actions.Where(pair => pair.Value.Contains(search, StringComparison.CurrentCultureIgnoreCase)).Select(pair => pair.Key).ToArray();

    public static (string Label, string Key, string Icon, string Badge) Kind(string type) => type switch
    {
        "PhieuNhap" => ("Nhập kho", "receipt", "move_to_inbox", "success"),
        "PhieuXuat" => ("Xuất kho", "issue", "outbox", "warning"),
        "PhieuChuyenKho" => ("Chuyển kho", "transfer", "swap_horiz", "info"),
        ReturnService.AuditType => ("Trả hàng", "return", "assignment_return", "warning"),
        MonthCloseService.AuditType => ("Chốt sổ tháng", "close", "lock", "secondary"),
        "KiemKe" => ("Kiểm kê", "audit", "checklist", "info"),
        "YeuCauCapPhat" => ("Cấp phát vật tư", "allocation", "assignment_turned_in", "primary"),
        "SanPham" => ("Sản phẩm", "product", "inventory_2", "primary"),
        "NhaCungCap" => ("Nhà cung cấp", "supplier", "local_shipping", "info"),
        Account => ("Tài khoản", "account", "manage_accounts", "secondary"),
        Role => ("Vai trò", "account", "admin_panel_settings", "secondary"),
        Log => ("Nhật ký", "log", "history", "secondary"),
        Import => ("Nhập dữ liệu Excel", "import", "upload_file", "primary"),
        Maintenance => ("Hệ thống", "other", "settings", "secondary"),
        nameof(CatalogKind.Categories) => ("Danh mục", "catalog", "category", "info"),
        nameof(CatalogKind.Units) => ("Đơn vị tính", "catalog", "category", "info"),
        nameof(CatalogKind.Warehouses) => ("Kho", "catalog", "category", "info"),
        nameof(CatalogKind.Locations) => ("Vị trí kho", "catalog", "category", "info"),
        nameof(CatalogKind.Departments) => ("Bộ phận", "catalog", "category", "info"),
        _ => ("Hoạt động khác", "other", "history", "secondary")
    };

    /// <summary>Trang chi tiết của đối tượng và policy cần có để mở trang đó; null nếu loại này không có trang riêng.</summary>
    public static (string Controller, string Action, string? Kind, string Policy)? Link(string type) => type switch
    {
        "PhieuNhap" => ("Receipts", "Details", null, AppPermissions.Receipts),
        "PhieuXuat" => ("Issues", "Details", null, AppPermissions.Issues),
        "PhieuChuyenKho" => ("Transfers", "Details", null, AppPermissions.Transfers),
        ReturnService.AuditType => ("Returns", "Details", null, AppPermissions.Returns),
        MonthCloseService.AuditType => ("MonthCloses", "Details", null, AppPermissions.CloseMonths),
        "KiemKe" => ("StockCounts", "Details", null, AppPolicies.UseStockCounts),
        "YeuCauCapPhat" => ("SupplyRequests", "Details", null, AppPolicies.UseSupplyRequests),
        "SanPham" => ("Products", "Details", null, AppPermissions.ViewProducts),
        "NhaCungCap" => ("Suppliers", "Edit", null, AppPermissions.ManageProducts),
        Account => ("Users", "Edit", null, AppPolicies.ManageUsers),
        Role => ("Permissions", "Edit", null, AppPolicies.ManageUsers),
        _ when Enum.TryParse<CatalogKind>(type, out var kind) && kind.ToString() == type => ("Catalogs", "Edit", type, AppPermissions.ManageCatalogs),
        _ => null
    };

    /// <summary>Như <see cref="Link"/>, nhưng null khi người xem không mở được trang đó.</summary>
    public static (string Controller, string Action, string? Kind, string Policy)? LinkFor(string type, UserAccess? access)
        => Link(type) is { } link && access?.Allows(link.Policy) == true ? link : null;

    /// <summary>Đổi khóa nội bộ trong nhật ký thành mã người dùng nhận biết được.</summary>
    public static async Task<Dictionary<string, string>> CodesAsync(ApplicationDbContext db, string type, string[] keys, CancellationToken cancellationToken)
    {
        if (type == Account)
            return await db.Users.AsNoTracking().Where(row => keys.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.UserName ?? row.HoTen, cancellationToken);
        if (type == Role)
            return (await db.Roles.AsNoTracking().Where(row => keys.Contains(row.Id)).Select(row => new { row.Id, row.Name }).ToListAsync(cancellationToken))
                .ToDictionary(row => row.Id, row => AppRoles.DisplayName(row.Name));
        if (type == MonthCloseService.AuditType)
        {
            // Khóa là tháng yyyy-MM; chỉ tháng còn bản chốt mới có liên kết (đã mở lại thì không).
            var months = keys.Select(key => MonthCloseService.TryMonth(key, out var month) ? month : (DateOnly?)null).OfType<DateOnly>().ToArray();
            var closed = await db.ChotSoThangs.AsNoTracking().Where(row => months.Contains(row.Thang)).Select(row => row.Thang).ToListAsync(cancellationToken);
            return closed.ToDictionary(MonthCloseService.Key, month => "Tháng " + MonthCloseService.Label(month));
        }

        var ids = keys.Select(key => int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .Where(id => id > 0).ToArray();
        var rows = type switch
        {
            "PhieuNhap" => db.PhieuNhaps.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuNhap }),
            "PhieuXuat" => db.PhieuXuats.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuXuat }),
            "PhieuChuyenKho" => db.PhieuChuyenKhos.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuChuyen }),
            ReturnService.AuditType => db.PhieuTraHangs.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuTra }),
            "KiemKe" => db.KiemKes.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaKiemKe }),
            "YeuCauCapPhat" => db.YeuCauCapPhats.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaYeuCau }),
            "SanPham" => db.SanPhams.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaSanPham }),
            "NhaCungCap" => db.NhaCungCaps.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaNhaCungCap }),
            nameof(CatalogKind.Categories) => db.DanhMucs.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaDanhMuc }),
            nameof(CatalogKind.Units) => db.DonViTinhs.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaDonViTinh }),
            nameof(CatalogKind.Warehouses) => db.Khos.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaKho }),
            nameof(CatalogKind.Locations) => db.ViTriKhos.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaViTri }),
            nameof(CatalogKind.Departments) => db.BoPhans.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaBoPhan }),
            _ => null
        };
        return rows is null
            ? new Dictionary<string, string>()
            : await rows.ToDictionaryAsync(row => row.Id.ToString(CultureInfo.InvariantCulture), row => row.Code, cancellationToken);
    }
}
