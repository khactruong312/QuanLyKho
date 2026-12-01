using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Http;

namespace QuanLyKhoKCN.Models.ViewModels;

public enum CatalogKind { Categories, Units, Warehouses, Locations, Departments }

public static class CatalogNames
{
    public static string Label(CatalogKind kind) => kind switch
    {
        CatalogKind.Categories => "Danh mục sản phẩm", CatalogKind.Units => "Đơn vị tính",
        CatalogKind.Warehouses => "Kho hàng", CatalogKind.Locations => "Vị trí kho",
        CatalogKind.Departments => "Bộ phận", _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}

public sealed record ChoiceItem(int Id, string Name);
public sealed class PageResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public abstract class VersionedForm
{
    public int Id { get; set; }
    [StringLength(24, ErrorMessage = "Phiên bản dữ liệu không hợp lệ. Hãy tải lại trang.")]
    public string? RowVersion { get; set; }
    [Display(Name = "Đang sử dụng")]
    public bool Active { get; set; } = true;
}

public sealed class CatalogEditViewModel : VersionedForm
{
    public CatalogKind Kind { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập mã.")]
    [StringLength(50, ErrorMessage = "Mã tối đa 50 ký tự.")]
    [Display(Name = "Mã")]
    public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập tên.")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự.")]
    [Display(Name = "Tên")]
    public string Name { get; set; } = string.Empty;
    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1.000 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }
    [StringLength(500, ErrorMessage = "Địa chỉ tối đa 500 ký tự.")]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }
    [Display(Name = "Kho hàng")]
    public int? WarehouseId { get; set; }
    [ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
}

public sealed class CatalogRow
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Extra { get; init; }
    public int? WarehouseId { get; init; }
    public bool Active { get; init; }
}

public sealed class CatalogListViewModel
{
    public CatalogKind Kind { get; init; }
    public string? Search { get; init; }
    public bool? Active { get; init; }
    public int? WarehouseId { get; init; }
    public bool CanManage { get; init; }
    public PageResult<CatalogRow> Results { get; init; } = new();
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
}

public sealed class ProductEditViewModel : VersionedForm, IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập mã sản phẩm.")]
    [StringLength(50, ErrorMessage = "Mã sản phẩm tối đa 50 ký tự.")]
    [Display(Name = "Mã sản phẩm")]
    public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập tên sản phẩm.")]
    [StringLength(200, ErrorMessage = "Tên sản phẩm tối đa 200 ký tự.")]
    [Display(Name = "Tên sản phẩm")]
    public string Name { get; set; } = string.Empty;
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục.")]
    [Display(Name = "Danh mục")]
    public int CategoryId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn đơn vị tính.")]
    [Display(Name = "Đơn vị tính")]
    public int UnitId { get; set; }
    [Display(Name = "Nhà cung cấp ưu tiên")]
    public int? SupplierId { get; set; }
    [DecimalValue(14, 4)]
    [ModelBinder(BinderType = typeof(QuanLyKhoKCN.Infrastructure.DecimalInputBinder))]
    [Display(Name = "Giá nhập tham khảo")]
    public decimal Price { get; set; }
    [DecimalValue(15, 3)]
    [ModelBinder(BinderType = typeof(QuanLyKhoKCN.Infrastructure.DecimalInputBinder))]
    [Display(Name = "Tồn kho tối thiểu")]
    public decimal Minimum { get; set; }
    [StringLength(200, ErrorMessage = "Hãng sản xuất tối đa 200 ký tự.")]
    [Display(Name = "Hãng sản xuất")]
    public string? Manufacturer { get; set; }
    [StringLength(100, ErrorMessage = "Model tối đa 100 ký tự.")]
    [Display(Name = "Model / mã linh kiện nhà sản xuất")]
    public string? ManufacturerModel { get; set; }
    [StringLength(2000, ErrorMessage = "Quy cách tối đa 2.000 ký tự.")]
    [Display(Name = "Quy cách / thông số kỹ thuật")]
    public string? Specification { get; set; }
    [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự.")]
    [Display(Name = "Mô tả sản phẩm")]
    public string? Description { get; set; }
    [Display(Name = "Kho mặc định")]
    public int? DefaultWarehouseId { get; set; }
    [Display(Name = "Vị trí lưu trữ mặc định")]
    public int? DefaultLocationId { get; set; }
    [DecimalValue(15, 3)]
    [ModelBinder(BinderType = typeof(QuanLyKhoKCN.Infrastructure.DecimalInputBinder))]
    [Display(Name = "Tồn kho tối đa")]
    public decimal? Maximum { get; set; }
    [DecimalValue(15, 3)]
    [ModelBinder(BinderType = typeof(QuanLyKhoKCN.Infrastructure.DecimalInputBinder))]
    [Display(Name = "Điểm đặt hàng lại")]
    public decimal? ReorderPoint { get; set; }
    [StringLength(100, ErrorMessage = "Barcode tối đa 100 ký tự.")]
    [RegularExpression("^[A-Za-z0-9._/-]+$", ErrorMessage = "Barcode chỉ gồm chữ không dấu, số, dấu chấm, gạch dưới, gạch ngang hoặc gạch chéo.")]
    [Display(Name = "Barcode")]
    public string? Barcode { get; set; }
    [ValidateNever]
    [Display(Name = "Hình ảnh sản phẩm")]
    public IFormFile? ImageUpload { get; set; }
    [Display(Name = "Theo dõi số lô")]
    public bool TrackLot { get; set; }
    [Display(Name = "Theo dõi hạn sử dụng")]
    public bool TrackExpiry { get; set; }
    [Display(Name = "Theo dõi serial")]
    public bool TrackSerial { get; set; }
    [ValidateNever] public string? ExistingImageUrl { get; set; }
    [ValidateNever] public IReadOnlyList<ChoiceItem> Categories { get; set; } = [];
    [ValidateNever] public IReadOnlyList<ChoiceItem> Units { get; set; } = [];
    [ValidateNever] public IReadOnlyList<ChoiceItem> Suppliers { get; set; } = [];
    [ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
    [ValidateNever] public IReadOnlyList<LocationChoiceItem> Locations { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DefaultLocationId.HasValue && !DefaultWarehouseId.HasValue)
            yield return new ValidationResult("Hãy chọn kho trước khi chọn vị trí mặc định.", [nameof(DefaultLocationId)]);
        if (Maximum.HasValue && Maximum.Value < Minimum)
            yield return new ValidationResult("Tồn kho tối đa phải lớn hơn hoặc bằng tồn kho tối thiểu.", [nameof(Maximum)]);
        if (Maximum.HasValue && ReorderPoint > Maximum)
            yield return new ValidationResult("Điểm đặt hàng lại không được lớn hơn tồn kho tối đa.", [nameof(ReorderPoint)]);
    }
}

public sealed record LocationChoiceItem(int Id, string Name, int WarehouseId);

public sealed class ProductRow
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public Guid ScanCode { get; init; }
    public string Category { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string Unit { get; init; } = string.Empty;
    public string? Supplier { get; init; }
    public string? Manufacturer { get; init; }
    public string? ManufacturerModel { get; init; }
    public string? Specification { get; init; }
    public string? Description { get; init; }
    public string? Barcode { get; init; }
    public string? ImageFileName { get; init; }
    public string? DefaultWarehouse { get; init; }
    public string? DefaultLocation { get; init; }
    public decimal? Maximum { get; init; }
    public decimal? ReorderPoint { get; init; }
    public bool TrackLot { get; init; }
    public bool TrackExpiry { get; init; }
    public bool TrackSerial { get; init; }
    public int? SupplierId { get; init; }
    public decimal? Price { get; init; } // null khi người xem không có quyền xem giá.
    public decimal Quantity { get; init; }
    public decimal Minimum { get; init; }
    public string? FirstLocation { get; init; }
    public int LocationCount { get; init; }
    public bool Active { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public byte[] RowVersion { get; init; } = [];
    /// <summary>Nội dung mã vạch trên tem: barcode nếu có, nếu không thì mã sản phẩm.</summary>
    public string BarcodeText => Barcode ?? Code;
}

public enum ProductStockFilter { Safe, Low, Out, High }
public enum LabelSize { Large, Small }
public enum LabelCode { Both, Barcode, Qr }
public sealed record ProductPosition(int ProductId, string Warehouse, string Location, decimal Quantity);
public sealed record WarehouseProductCount(int Id, string Code, int Products);

public sealed class ProductLabelsViewModel
{
    public IReadOnlyList<ProductRow> Products { get; init; } = [];
    public LabelSize Size { get; init; }
    public LabelCode Code { get; init; }
    public int Copies { get; init; }
}

public sealed class ProductListViewModel
{
    public static readonly int[] PageSizes = [10, 20, 50, 100];
    public int? WarehouseId { get; init; }
    public ProductStockFilter? Stock { get; init; }
    public int WarehouseCount { get; init; }
    public int ProductsWithBarcode { get; init; }
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public IReadOnlyList<WarehouseProductCount> WarehouseProducts { get; init; } = [];
    public ILookup<int, ProductPosition> Positions { get; init; } = Array.Empty<ProductPosition>().ToLookup(row => row.ProductId);
    public string? Search { get; init; }
    public int? CategoryId { get; init; }
    public int? SupplierId { get; init; }
    public bool? Active { get; init; }
    public bool LowOnly { get; init; }
    public bool CanManage { get; init; }
    public int TotalProducts { get; init; }
    public int ActiveProducts { get; init; }
    public int LowStockProducts { get; init; }
    public int ProductsWithScanCode { get; init; }
    public decimal? StockValue { get; init; } // null khi người xem không có quyền xem giá trị tồn.
    public PageResult<ProductRow> Results { get; init; } = new();
    public IReadOnlyList<ChoiceItem> Categories { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Suppliers { get; init; } = [];
}

public sealed record StockPosition(string Warehouse, string Location, decimal Quantity);
public sealed class ProductDetailsViewModel
{
    public ProductRow Product { get; init; } = new();
    public bool CanManage { get; init; }
    public IReadOnlyList<StockPosition> Positions { get; init; } = [];
}

public sealed class SupplierEditViewModel : VersionedForm
{
    [Required(ErrorMessage = "Vui lòng nhập mã nhà cung cấp.")]
    [StringLength(50, ErrorMessage = "Mã tối đa 50 ký tự.")]
    [Display(Name = "Mã nhà cung cấp")]
    public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập tên nhà cung cấp.")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự.")]
    [Display(Name = "Tên nhà cung cấp")]
    public string Name { get; set; } = string.Empty;
    [StringLength(500, ErrorMessage = "Địa chỉ tối đa 500 ký tự.")]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [StringLength(30, ErrorMessage = "Số điện thoại tối đa 30 ký tự.")]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(254, ErrorMessage = "Email tối đa 254 ký tự.")]
    [Display(Name = "Email")]
    public string? Email { get; set; }
    [StringLength(200, ErrorMessage = "Người liên hệ tối đa 200 ký tự.")]
    [Display(Name = "Người liên hệ")]
    public string? Contact { get; set; }
}

public sealed class SupplierRow
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Address { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Contact { get; init; }
    public bool Active { get; init; }
}
public sealed class SupplierListViewModel
{
    public string? Search { get; init; }
    public bool? Active { get; init; }
    public PageResult<SupplierRow> Results { get; init; } = new();
}
public sealed record SupplyReceiptRow(int Id, string Code, string Warehouse, DateTimeOffset? ConfirmedAt, decimal Total);
public sealed class SupplierHistoryViewModel
{
    public SupplierRow Supplier { get; init; } = new();
    public PageResult<SupplyReceiptRow> Results { get; init; } = new();
}
public sealed record SupplyLine(string Code, string Name, string Unit, string Location, decimal Quantity, decimal Price, decimal Total);
public sealed class SupplyReceiptViewModel
{
    public SupplierRow Supplier { get; init; } = new();
    public string Code { get; init; } = string.Empty;
    public string Warehouse { get; init; } = string.Empty;
    public DateTimeOffset? ConfirmedAt { get; init; }
    public IReadOnlyList<SupplyLine> Lines { get; init; } = [];
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class DecimalValueAttribute(int integerDigits, int scale) : ValidationAttribute
{
    public int Scale { get; } = scale;
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null) return ValidationResult.Success;
        var limit = 1m;
        for (var index = 0; index < integerDigits; index++) limit *= 10m;
        return value is decimal number && number >= 0 && number < limit && decimal.Round(number, Scale) == number
            ? ValidationResult.Success
            : new ValidationResult($"{validationContext.DisplayName} phải không âm, có tối đa {integerDigits} chữ số phần nguyên và {Scale} chữ số thập phân.");
    }
}
