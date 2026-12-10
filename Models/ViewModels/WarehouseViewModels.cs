using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

public enum WarehouseDocumentKind { Receipt, Issue }
public static class WarehouseLabels
{
    public static string Name(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt ? "Nhập kho" : "Xuất kho";
    public static string Controller(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt ? "Receipts" : "Issues";
    public static string Status(TrangThaiChungTu status) => status switch
    { TrangThaiChungTu.Nhap => "Nháp", TrangThaiChungTu.DaXacNhan => "Đã xác nhận", TrangThaiChungTu.DaHuy => "Đã hủy",
      TrangThaiChungTu.DaHuySauXacNhan => "Đã hủy sau xác nhận", _ => "Không hợp lệ" };
    /// <summary>Phiếu đã ghi vào tồn kho ít nhất một lần (có giá xuất, có lịch sử).</summary>
    public static bool Posted(TrangThaiChungTu status) => status is TrangThaiChungTu.DaXacNhan or TrangThaiChungTu.DaHuySauXacNhan;
}
public sealed class WarehouseLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn sản phẩm.")]
    public int ProductId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vị trí.")]
    public int LocationId { get; set; }
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal Quantity { get; set; }
    [DecimalValue(14, 4), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal Price { get; set; }
}
public sealed record WarehouseLocationChoice(int Id, int WarehouseId, string Name);
public sealed class WarehouseDocumentEdit
{
    public int Id { get; set; }
    [StringLength(24)] public string? RowVersion { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn kho.")]
    public int WarehouseId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn nhà cung cấp hoặc bộ phận.")]
    public int PartnerId { get; set; }
    [StringLength(2000, ErrorMessage = "Ghi chú tối đa 2.000 ký tự.")]
    public string? Notes { get; set; }
    [MinLength(1, ErrorMessage = "Phiếu cần ít nhất một dòng hàng."), MaxLength(100, ErrorMessage = "Mỗi phiếu tối đa 100 dòng.")]
    public List<WarehouseLineInput> Lines { get; set; } = [];
    [BindNever, ValidateNever] public WarehouseDocumentKind Kind { get; set; }
    [BindNever, ValidateNever] public string? Code { get; set; }
    /// <summary>Mã phiếu cũ khi tạo lại phiếu từ phiếu đã hủy; chỉ để hiện thông báo.</summary>
    [BindNever, ValidateNever] public string? CopiedFrom { get; set; }
    /// <summary>Yêu cầu nguồn của phiếu xuất. Lấy từ đường dẫn hoặc database, không lấy từ dữ liệu form.</summary>
    [BindNever, ValidateNever] public int? RequestId { get; set; }
    [BindNever, ValidateNever] public string? RequestCode { get; set; }
    [BindNever, ValidateNever] public IReadOnlyList<SupplyRequestLine> RequestLines { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Partners { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Products { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<WarehouseLocationChoice> Locations { get; set; } = [];
}
/// <summary>Kết quả tra mã quét. Chỉ để chọn sản phẩm trên form; không ghi dữ liệu.</summary>
public sealed record DocumentScanResult(bool Ok, int ProductId, string Name, string Message);
public sealed class WarehouseDocumentRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public int WarehouseId { get; init; }
    public string Warehouse { get; init; } = "";
    public string Partner { get; init; } = "";
    public TrangThaiChungTu Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ConfirmedAt { get; init; }
    public decimal Total { get; init; }
}
public sealed class WarehouseDocumentList
{
    public WarehouseDocumentKind Kind { get; init; }
    public string? Search { get; init; }
    public int? WarehouseId { get; init; }
    public TrangThaiChungTu? Status { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public PageResult<WarehouseDocumentRow> Results { get; init; } = new();
}
public sealed record WarehouseDocumentLine(int ProductId, string Code, string Name, string Unit, string Location, decimal Quantity, decimal Price, decimal Total);
public sealed record WarehouseDocumentEvent(DateTimeOffset At, string Actor, string Action);
public sealed class WarehouseDocumentDetails
{
    public WarehouseDocumentKind Kind { get; init; }
    public WarehouseDocumentRow Header { get; init; } = new();
    public string RowVersion { get; init; } = "";
    public string? Notes { get; init; }
    public string Creator { get; init; } = "";
    public string? Confirmer { get; init; }
    public IReadOnlyList<WarehouseDocumentLine> Lines { get; init; } = [];
    public IReadOnlyList<WarehouseDocumentEvent> Events { get; init; } = [];
    public bool CanEdit { get; init; }
    public bool CanCancelConfirmed { get; init; }
    public bool CanCopy { get; init; }
    /// <summary>Phiếu đã xác nhận và còn dòng chưa trả hết: hiện nút "Nhận trả lại" (phiếu xuất) hoặc "Trả nhà cung cấp" (phiếu nhập).</summary>
    public bool CanReturn { get; init; }
    /// <summary>Các phiếu trả hàng lập từ phiếu này, kể cả phiếu đã hủy.</summary>
    public IReadOnlyList<ReturnSummary> Returns { get; init; } = [];
    public string? CancelledBy { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public string? CancelReason { get; init; }
    public int? RequestId { get; init; }
    public string? RequestCode { get; init; }
}
public sealed class StockRow
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Barcode { get; init; }
    public string Unit { get; init; } = "";
    public string Category { get; init; } = "";
    public decimal Quantity { get; init; }
    public decimal Minimum { get; init; }
    public decimal Value { get; init; }
    public bool Active { get; init; }
}
public sealed class StockList
{
    public string? Search { get; init; }
    public int? WarehouseId { get; init; }
    public int? LocationId { get; init; }
    public bool LowOnly { get; init; }
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public IReadOnlyList<WarehouseLocationChoice> Locations { get; init; } = [];
    public PageResult<StockRow> Results { get; init; } = new();
}
public sealed record StockPositionRow(string Warehouse, string Location, decimal Quantity, decimal AveragePrice, decimal Value);
public sealed class StockDetails
{
    public StockRow Product { get; init; } = new();
    public IReadOnlyList<StockPositionRow> Positions { get; init; } = [];
}
/// <summary>Một dòng hàng khi xuất Excel danh sách phiếu nhập/xuất (mỗi dòng hàng một dòng Excel).</summary>
public sealed record WarehouseExportLine(string Code, DateTimeOffset CreatedAt, DateTimeOffset? ConfirmedAt, string Warehouse, string Partner, string? Request,
    TrangThaiChungTu Status, string ProductCode, string ProductName, string Unit, string Location, decimal Quantity, decimal Price, decimal Total);
/// <summary>Tồn kho để xuất Excel; Rows null khi vượt giới hạn số dòng.</summary>
public sealed record StockExport(IReadOnlyList<StockRow>? Rows, string? Warehouse, string? Location);
