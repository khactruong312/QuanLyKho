namespace QuanLyKhoKCN.Security;

/// <summary>Một quyền bật/tắt được cho vai trò trên trang Phân quyền.</summary>
/// <param name="Requires">Quyền phải có kèm; thiếu thì không lưu được.</param>
/// <param name="RequiresAny">Cần ít nhất một trong các quyền này (rỗng: không cần).</param>
public sealed record PermissionInfo(string Code, string Name, string Description, IReadOnlyList<string> Requires, IReadOnlyList<string> RequiresAny);

public sealed record PermissionGroup(string Title, IReadOnlyList<PermissionInfo> Items);

/// <summary>Hai quyền không giao cho cùng một vai trò: người làm và người duyệt phải là hai người khác nhau.</summary>
public sealed record PermissionConflict(string First, string Second, string Reason);

/// <summary>
/// Danh sách quyền của trang Phân quyền. Mỗi quyền cũng là một policy cùng tên (<see cref="AppPolicies"/>).
/// Quyền của một vai trò lưu trong bảng AspNetRoleClaims (loại <see cref="ClaimType"/>), đọc lại ở mỗi request.
/// Quản trị viên luôn có <see cref="AdminPermissions"/>, không sửa được. Thủ kho và Nhân viên dùng quyền mặc định
/// (đúng như trước khi có trang Phân quyền) cho đến khi Quản trị viên lưu quyền cho vai trò đó lần đầu.
/// </summary>
public static class AppPermissions
{
    /// <summary>Loại claim của vai trò lưu một quyền; giá trị là mã quyền.</summary>
    public const string ClaimType = "QuyenChucNang";
    /// <summary>Đánh dấu vai trò đã được lưu trên trang Phân quyền, kể cả khi bỏ hết quyền.</summary>
    public const string SavedClaimType = "QuyenDaLuu";

    public const string ViewStock = "XemTonKho";
    public const string Receipts = "NhapKho";
    public const string Issues = "XuatKho";
    public const string Transfers = "ChuyenKho";
    public const string Returns = "TraHang";
    public const string CountStock = "KiemKe";
    public const string ApproveCounts = "DuyetKiemKe";
    public const string CancelConfirmed = "HuyPhieuDaXacNhan";
    public const string RequestSupplies = "GuiYeuCau";
    public const string ApproveSupplies = "DuyetYeuCau";
    public const string IssueSupplies = "XuatTheoYeuCau";
    public const string ViewProducts = "XemSanPham";
    public const string ManageProducts = "QuanLySanPham";
    public const string ManageCatalogs = "QuanLyDanhMuc";
    public const string ImportData = "NhapExcel";
    public const string ViewReports = "XemBaoCao";
    public const string CloseMonths = "ChotSo";
    public const string ViewAudit = "XemNhatKy";

    private static PermissionInfo Item(string code, string name, string description, string[]? requires = null, string[]? requiresAny = null)
        => new(code, name, description, requires ?? [], requiresAny ?? []);

    public static readonly IReadOnlyList<PermissionGroup> Groups =
    [
        new("Kho hàng",
        [
            Item(ViewStock, "Xem tồn kho", "Trang Tồn kho, Thẻ kho, Cần đặt hàng, In & Quét Barcode/QR; xem (không sửa) danh mục, kho và vị trí.", [ViewProducts]),
            Item(Receipts, "Nhập kho", "Lập, sửa, xác nhận phiếu nhập; hủy phiếu nhập còn nháp."),
            Item(Issues, "Xuất kho", "Lập, sửa, xác nhận phiếu xuất cho bộ phận; hủy phiếu xuất còn nháp."),
            Item(Transfers, "Chuyển kho", "Lập và xác nhận phiếu chuyển hàng giữa các kho, vị trí."),
            Item(Returns, "Trả hàng", "Nhận vật tư bộ phận trả lại; trả hàng lỗi cho nhà cung cấp."),
            Item(CountStock, "Kiểm kê (đếm hàng)", "Tạo phiếu kiểm kê, nhập số đếm thực tế, gửi duyệt.", [ViewStock]),
            Item(ApproveCounts, "Duyệt kiểm kê", "Duyệt hoặc trả lại phiếu kiểm kê; tồn kho được điều chỉnh khi duyệt.", [ViewStock]),
            Item(CancelConfirmed, "Hủy phiếu đã xác nhận", "Hủy phiếu nhập, xuất hoặc trả hàng đã xác nhận vì lập sai; tồn trở về như trước.",
                requiresAny: [Receipts, Issues, Returns]),
        ]),
        new("Yêu cầu cấp phát",
        [
            Item(RequestSupplies, "Gửi yêu cầu cấp phát", "Tạo yêu cầu, xem và hủy yêu cầu của chính mình."),
            Item(ApproveSupplies, "Duyệt yêu cầu", "Xem mọi yêu cầu; duyệt, từ chối, đóng yêu cầu (trừ yêu cầu của chính mình)."),
            Item(IssueSupplies, "Xuất hàng theo yêu cầu", "Xem mọi yêu cầu; lập và xác nhận phiếu xuất cho yêu cầu đã duyệt.", [Issues]),
        ]),
        new("Sản phẩm & danh mục",
        [
            Item(ViewProducts, "Xem sản phẩm", "Danh sách, chi tiết sản phẩm và in tem (không có giá)."),
            Item(ManageProducts, "Quản lý sản phẩm", "Thêm, sửa, ngừng dùng sản phẩm; xem giá nhập; quản lý nhà cung cấp.", [ViewProducts]),
            Item(ManageCatalogs, "Quản lý danh mục", "Thêm, sửa danh mục, đơn vị tính, kho, vị trí và bộ phận."),
            Item(ImportData, "Nhập dữ liệu từ Excel", "Nhập hàng loạt danh mục, sản phẩm và tồn đầu kỳ từ tệp Excel.", [ManageCatalogs]),
        ]),
        new("Báo cáo",
        [
            Item(ViewReports, "Xem báo cáo", "Báo cáo nhập - xuất - tồn, tiêu hao theo bộ phận, xuất Excel."),
            Item(CloseMonths, "Chốt sổ tháng", "Chốt và mở lại sổ một tháng.", [ViewReports]),
        ]),
        new("Hệ thống",
        [
            Item(ViewAudit, "Xem nhật ký hoạt động", "Tra cứu và xuất Excel nhật ký: ai làm gì, lúc nào."),
        ]),
    ];

    public static readonly IReadOnlyList<PermissionInfo> All = Groups.SelectMany(group => group.Items).ToList();

    private static readonly Dictionary<string, PermissionInfo> ByCode = All.ToDictionary(item => item.Code, StringComparer.Ordinal);

    public static PermissionInfo? Find(string? code) => code is not null && ByCode.TryGetValue(code, out var item) ? item : null;

    /// <summary>Tên hiển thị của quyền; mã lạ thì giữ nguyên mã.</summary>
    public static string Label(string code) => Find(code)?.Name ?? code;

    public static readonly IReadOnlyList<PermissionConflict> Conflicts =
    [
        new(ApproveSupplies, IssueSupplies, "người duyệt yêu cầu không tự xuất hàng cho yêu cầu đó."),
        new(CountStock, ApproveCounts, "người đếm hàng không tự duyệt kết quả kiểm kê của mình."),
    ];

    private static IReadOnlySet<string> Set(IEnumerable<string> codes) => new HashSet<string>(codes, StringComparer.Ordinal);

    /// <summary>Quản trị viên: mọi quyền trừ phần việc của Thủ kho cần người khác duyệt (đếm hàng, xuất theo yêu cầu).</summary>
    public static readonly IReadOnlySet<string> AdminPermissions = Set(All.Select(item => item.Code).Where(code => code is not (CountStock or IssueSupplies)));

    /// <summary>Quyền của Thủ kho trước khi có trang Phân quyền.</summary>
    public static readonly IReadOnlySet<string> WarehouseDefaults = Set([ViewStock, Receipts, Issues, Transfers, Returns, CountStock,
        RequestSupplies, IssueSupplies, ViewProducts, ManageProducts, ViewReports]);

    /// <summary>Quyền của Nhân viên trước khi có trang Phân quyền.</summary>
    public static readonly IReadOnlySet<string> EmployeeDefaults = Set([RequestSupplies, ViewProducts]);

    private static readonly IReadOnlySet<string> None = Set([]);

    /// <summary>Quyền của vai trò chưa từng được lưu trên trang Phân quyền. Vai trò mới tạo luôn được lưu ngay nên không dùng giá trị này.</summary>
    public static IReadOnlySet<string> Defaults(string role) => role switch
    {
        AppRoles.Admin => AdminPermissions,
        AppRoles.ThuKho => WarehouseDefaults,
        AppRoles.NhanVien => EmployeeDefaults,
        _ => None
    };

    /// <summary>Quyền đang có hiệu lực của vai trò. Mã quyền lạ trong database bị bỏ qua.</summary>
    /// <param name="saved">Vai trò có claim <see cref="SavedClaimType"/>.</param>
    /// <param name="stored">Giá trị các claim <see cref="ClaimType"/> của vai trò.</param>
    public static IReadOnlySet<string> Effective(string role, bool saved, IEnumerable<string> stored)
        => role == AppRoles.Admin ? AdminPermissions
            : saved ? Set(stored.Where(ByCode.ContainsKey))
            : Defaults(role);

    /// <summary>Lỗi của một tập quyền định lưu: mã lạ, thiếu quyền đi kèm, hai quyền không được đi cùng nhau.</summary>
    public static IReadOnlyList<string> Validate(IReadOnlyCollection<string> codes)
    {
        var errors = new List<string>();
        if (codes.Any(code => !ByCode.ContainsKey(code))) errors.Add("Có quyền không hợp lệ. Hãy tải lại trang rồi chọn lại.");
        var chosen = Set(codes.Where(ByCode.ContainsKey));
        foreach (var item in All.Where(item => chosen.Contains(item.Code)))
        {
            foreach (var required in item.Requires.Where(required => !chosen.Contains(required)))
                errors.Add($"Quyền “{item.Name}” cần có kèm quyền “{Label(required)}”.");
            if (item.RequiresAny.Count > 0 && !item.RequiresAny.Any(chosen.Contains))
                errors.Add($"Quyền “{item.Name}” cần có kèm ít nhất một trong các quyền: {string.Join(", ", item.RequiresAny.Select(code => $"“{Label(code)}”"))}.");
        }
        foreach (var conflict in Conflicts.Where(conflict => chosen.Contains(conflict.First) && chosen.Contains(conflict.Second)))
            errors.Add($"Không giao cùng lúc “{Label(conflict.First)}” và “{Label(conflict.Second)}”: {conflict.Reason}");
        return errors;
    }
}
