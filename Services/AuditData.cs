using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Đọc JSON trong nhật ký để hiển thị. Giá trị của trường nhạy cảm luôn bị ẩn, kể cả trong đối tượng lồng nhau.</summary>
public sealed class AuditData
{
    public const string Hidden = "[Đã ẩn]";
    // Lớp bảo vệ dự phòng: hiện code không ghi các trường này vào nhật ký.
    private static readonly string[] SensitiveWords = ["password", "matkhau", "passwd", "hash", "stamp", "token", "secret", "connectionstring", "apikey", "cookie"];
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["Id"] = "ID", ["Code"] = "Mã", ["Name"] = "Tên", ["Extra"] = "Thông tin thêm", ["Active"] = "Đang sử dụng", ["DangHoatDong"] = "Đang hoạt động",
        ["UserName"] = "Tên đăng nhập", ["HoTen"] = "Họ tên", ["Email"] = "Email", ["Role"] = "Vai trò", ["TenVaiTro"] = "Tên vai trò", ["Quyen"] = "Quyền", ["PasswordReset"] = "Đã đặt lại mật khẩu", ["SessionsRevoked"] = "Đã thu hồi phiên đăng nhập",
        ["BoPhanId"] = "Bộ phận", ["KhoId"] = "Kho", ["WarehouseId"] = "Kho", ["PartnerId"] = "Nhà cung cấp / Bộ phận", ["KhoMacDinhId"] = "Kho mặc định", ["ViTriMacDinhId"] = "Vị trí mặc định",
        ["DanhMucId"] = "Danh mục", ["DonViTinhId"] = "Đơn vị tính", ["NhaCungCapId"] = "Nhà cung cấp",
        ["Status"] = "Trạng thái", ["TrangThai"] = "Trạng thái", ["Lines"] = "Số dòng", ["Total"] = "Tổng tiền (₫)", ["Different"] = "Dòng chênh lệch [ID dòng, số đếm]",
        ["MaKiemKe"] = "Mã kiểm kê", ["MaYeuCau"] = "Mã yêu cầu", ["PhieuXuat"] = "Phiếu xuất",
        ["MaPhieuChuyen"] = "Mã phiếu chuyển", ["MaPhieuTra"] = "Mã phiếu trả", ["PhieuGoc"] = "Phiếu gốc", ["KhoDiId"] = "Kho đi", ["KhoDenId"] = "Kho đến", ["Quantity"] = "Tổng số lượng", ["LyDoHuy"] = "Lý do hủy", ["LyDo"] = "Lý do",
        ["MaSanPham"] = "Mã sản phẩm", ["TenSanPham"] = "Tên sản phẩm", ["GiaNhap"] = "Giá nhập (₫)", ["TonKhoToiThieu"] = "Tồn tối thiểu", ["TonKhoToiDa"] = "Tồn tối đa", ["DiemDatHangLai"] = "Điểm đặt hàng lại",
        ["HangSanXuat"] = "Hãng sản xuất", ["ModelNhaSanXuat"] = "Model", ["QuyCach"] = "Quy cách", ["MoTa"] = "Mô tả", ["TenTepAnh"] = "Tệp ảnh",
        ["TheoDoiLo"] = "Theo dõi lô", ["TheoDoiHanSuDung"] = "Theo dõi hạn dùng", ["TheoDoiSerial"] = "Theo dõi serial",
        ["MaNhaCungCap"] = "Mã nhà cung cấp", ["TenNhaCungCap"] = "Tên nhà cung cấp", ["DienThoai"] = "Điện thoại", ["DiaChi"] = "Địa chỉ", ["MaSoThue"] = "Mã số thuế",
        ["TuNgay"] = "Từ ngày", ["DenNgay"] = "Đến ngày", ["NguoiThucHien"] = "Người thực hiện", ["Loai"] = "Loại", ["KetQua"] = "Thành công", ["TimKiem"] = "Tìm kiếm", ["SoDong"] = "Số dòng",
        ["TaiKhoanWindows"] = "Tài khoản Windows", ["May"] = "Máy",
        ["DaXoa"] = "Số dòng đã xóa", ["TongSoDong"] = "Tổng số dòng đã xóa", ["AnhSanPham"] = "Ảnh sản phẩm xóa kèm", ["TaiKhoanGiuLai"] = "Tài khoản giữ lại",
        ["BoGanBoPhan"] = "Tài khoản bỏ gán bộ phận", ["BanSaoLuu"] = "Bản sao lưu trước khi xóa"
    };

    private readonly record struct Entry(string Field, JsonNode? Before, JsonNode? After);
    private readonly string type;
    private readonly List<Entry> entries = [];
    public bool Comparison { get; }

    public AuditData(string type, string? json)
    {
        this.type = type;
        if (string.IsNullOrWhiteSpace(json)) return;
        JsonNode? root;
        try { root = JsonNode.Parse(json); }
        catch (JsonException) { return; }
        if (root is not JsonObject data) { entries.Add(new("Dữ liệu", null, root)); return; }
        if (data["After"] is not JsonObject after)
        {
            entries.AddRange(data.Select(pair => new Entry(pair.Key, null, pair.Value)));
            return;
        }
        if (data["Before"] is not JsonObject before)
        {
            entries.AddRange(after.Select(pair => new Entry(pair.Key, null, pair.Value)));
            return;
        }
        Comparison = true;
        // Nhật ký tài khoản lưu "Roles" (mảng) trước khi sửa và "Role" (chữ) sau khi sửa.
        static Dictionary<string, JsonNode?> Fields(JsonObject source) => source.ToDictionary(
            pair => pair.Key == "Roles" ? "Role" : pair.Key,
            pair => pair.Key == "Roles" && pair.Value is JsonArray { Count: 1 } roles ? roles[0] : pair.Value);
        var (old, current) = (Fields(before), Fields(after));
        foreach (var field in current.Keys.Union(old.Keys))
            entries.Add(new(field, old.GetValueOrDefault(field), current.GetValueOrDefault(field)));
    }

    /// <summary>Các khóa liên kết cần đổi thành mã, theo (loại đối tượng, khóa).</summary>
    public IEnumerable<(string Type, string Key)> References()
        => from entry in entries
            let target = ReferenceType(entry.Field)
            where target is not null
            from node in new[] { entry.Before, entry.After }
            where node?.GetValueKind() == JsonValueKind.Number
            select (target, node.ToJsonString());

    public IReadOnlyList<AuditChange> Changes(IReadOnlyDictionary<(string Type, string Key), string> codes)
        => entries.Select(entry => new AuditChange(Labels.GetValueOrDefault(entry.Field, entry.Field),
            Comparison ? Format(entry.Field, entry.Before, codes) : null, Format(entry.Field, entry.After, codes),
            Comparison && !JsonNode.DeepEquals(entry.Before, entry.After))).ToList();

    private string? ReferenceType(string field) => field switch
    {
        "BoPhanId" => nameof(CatalogKind.Departments),
        "KhoId" or "WarehouseId" or "KhoMacDinhId" or "KhoDiId" or "KhoDenId" => nameof(CatalogKind.Warehouses),
        "ViTriMacDinhId" => nameof(CatalogKind.Locations),
        "DanhMucId" => nameof(CatalogKind.Categories),
        "DonViTinhId" => nameof(CatalogKind.Units),
        "NhaCungCapId" => "NhaCungCap",
        "PartnerId" => type == "PhieuNhap" ? "NhaCungCap" : nameof(CatalogKind.Departments),
        _ => null
    };

    private string Format(string field, JsonNode? node, IReadOnlyDictionary<(string Type, string Key), string> codes)
    {
        if (node is null) return "—";
        var kind = node.GetValueKind();
        if (kind is JsonValueKind.True or JsonValueKind.False) return kind == JsonValueKind.True ? "Có" : "Không";
        if (IsSensitive(field)) return Hidden;
        if (kind == JsonValueKind.Number)
        {
            var raw = node.ToJsonString();
            if (ReferenceType(field) is { } target) return codes.TryGetValue((target, raw), out var code) ? $"{code} (#{raw})" : "#" + raw;
            if (field is "Status" or "TrangThai" && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var status) && StatusLabel(status) is { } label) return label;
            if (field == "Id") return raw;
            return decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number.ToString("#,##0.####", Vietnamese) : raw;
        }
        return node switch
        {
            JsonArray array => array.Count == 0 ? "—" : string.Join("; ", array.Select(item => item is JsonArray inner ? $"[{string.Join(", ", inner.Select(value => Format("", value, codes)))}]" : Format(field, item, codes))),
            JsonObject item => item.Count == 0 ? "—" : string.Join("; ", item.Select(pair => $"{Labels.GetValueOrDefault(pair.Key, pair.Key)}: {Format(pair.Key, pair.Value, codes)}")),
            _ => Text(field, node.GetValue<string>())
        };
    }

    private static string Text(string field, string value)
        => string.IsNullOrEmpty(value) ? "—" : field switch
        {
            "Role" => AppRoles.DisplayName(value),
            "Quyen" => AppPermissions.Label(value),
            _ => value
        };

    private string? StatusLabel(int status) => type switch
    {
        "PhieuNhap" or "PhieuXuat" or "PhieuChuyenKho" or ReturnService.AuditType => WarehouseLabels.Status((TrangThaiChungTu)status),
        "KiemKe" => StockCountLabels.Status((TrangThaiKiemKe)status),
        "YeuCauCapPhat" => SupplyLabels.Status((TrangThaiYeuCau)status),
        _ => null
    };

    private static bool IsSensitive(string field)
        => SensitiveWords.Any(word => field.Replace("_", "").Replace("-", "").Contains(word, StringComparison.OrdinalIgnoreCase));
}
