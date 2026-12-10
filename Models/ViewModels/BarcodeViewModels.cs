using System.ComponentModel.DataAnnotations;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Sản phẩm khớp một mã quét. Usable: sản phẩm, danh mục và đơn vị tính đều đang sử dụng (lập phiếu được).</summary>
public sealed record ProductCodeMatch(int Id, string Code, string Name, bool Usable);

/// <summary>Một vị trí đang có hàng. LocationActive: vị trí và kho của nó đang sử dụng, nên lập phiếu xuất từ đây được.</summary>
public sealed record BarcodePosition(int LocationId, string Warehouse, string Location, decimal Quantity, bool LocationActive);

/// <summary>Kết quả tra một mã ở trang In &amp; Quét. Chỉ để xem, không ghi dữ liệu.</summary>
public sealed class BarcodeLookupPage
{
    /// <summary>Mã vừa quét (đã bỏ khoảng trắng thừa); null khi chưa quét.</summary>
    public string? Code { get; init; }
    /// <summary>Lý do không ra đúng một sản phẩm: không thấy, mã quá dài hoặc mã trùng nhiều sản phẩm.</summary>
    public string? Message { get; init; }
    /// <summary>Các sản phẩm cùng mang mã này, khi có từ hai sản phẩm trở lên.</summary>
    public IReadOnlyList<ProductCodeMatch> Matches { get; init; } = [];
    /// <summary>Thông tin công khai của sản phẩm tìm thấy, không có giá.</summary>
    public ProductRow? Product { get; init; }
    public bool Usable { get; init; }
    public IReadOnlyList<BarcodePosition> Positions { get; init; } = [];
}

public sealed class BarcodeLabelFilter
{
    [StringLength(200, ErrorMessage = "Từ khóa tối đa 200 ký tự.")]
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    /// <summary>Chỉ lấy sản phẩm đang có hàng trong kho này.</summary>
    public int? WarehouseId { get; set; }
    /// <summary>Lấy cả sản phẩm đã ngừng sử dụng.</summary>
    public bool Inactive { get; set; }
    public int Page { get; set; } = 1;
}

public sealed class BarcodeLabelPage
{
    public BarcodeLabelFilter Filter { get; init; } = new();
    public PageResult<ProductRow> Results { get; init; } = new();
    public IReadOnlyList<ChoiceItem> Categories { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
}
