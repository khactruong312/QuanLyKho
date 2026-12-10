using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class TransferLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn sản phẩm.")]
    public int ProductId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vị trí đi.")]
    public int FromLocationId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vị trí đến.")]
    public int ToLocationId { get; set; }
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal Quantity { get; set; }
}
public sealed class TransferEdit
{
    public int Id { get; set; }
    [StringLength(24)] public string? RowVersion { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn kho đi.")]
    public int FromWarehouseId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn kho đến.")]
    public int ToWarehouseId { get; set; }
    [StringLength(2000, ErrorMessage = "Ghi chú tối đa 2.000 ký tự.")]
    public string? Notes { get; set; }
    [MinLength(1, ErrorMessage = "Phiếu cần ít nhất một dòng hàng."), MaxLength(100, ErrorMessage = "Mỗi phiếu tối đa 100 dòng.")]
    public List<TransferLineInput> Lines { get; set; } = [];
    [BindNever, ValidateNever] public string? Code { get; set; }
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Products { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<WarehouseLocationChoice> Locations { get; set; } = [];
}
public sealed class TransferRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public int FromWarehouseId { get; init; }
    public int ToWarehouseId { get; init; }
    public string FromWarehouse { get; init; } = "";
    public string ToWarehouse { get; init; } = "";
    public TrangThaiChungTu Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ConfirmedAt { get; init; }
    public int LineCount { get; init; }
    public decimal Total { get; init; }
}
public sealed class TransferList
{
    public string? Search { get; init; }
    public int? WarehouseId { get; init; }
    public TrangThaiChungTu? Status { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public PageResult<TransferRow> Results { get; init; } = new();
}
public sealed record TransferDetailLine(int ProductId, string Code, string Name, string Unit, string FromLocation, string ToLocation, decimal Quantity, decimal Price, decimal Total);
public sealed class TransferDetails
{
    public TransferRow Header { get; init; } = new();
    public string RowVersion { get; init; } = "";
    public string? Notes { get; init; }
    public string Creator { get; init; } = "";
    public string? Confirmer { get; init; }
    public IReadOnlyList<TransferDetailLine> Lines { get; init; } = [];
    public IReadOnlyList<WarehouseDocumentEvent> Events { get; init; } = [];
    public bool CanEdit { get; init; }
    /// <summary>Phiếu chuyển chỉ có nháp, đã xác nhận và đã hủy (nháp).</summary>
    public static readonly TrangThaiChungTu[] Statuses = [TrangThaiChungTu.Nhap, TrangThaiChungTu.DaXacNhan, TrangThaiChungTu.DaHuy];
}
/// <summary>Một dòng hàng khi xuất Excel danh sách phiếu chuyển kho.</summary>
public sealed record TransferExportLine(string Code, DateTimeOffset CreatedAt, DateTimeOffset? ConfirmedAt, string FromWarehouse, string ToWarehouse,
    TrangThaiChungTu Status, string ProductCode, string ProductName, string Unit, string FromLocation, string ToLocation, decimal Quantity, decimal Price, decimal Total);
