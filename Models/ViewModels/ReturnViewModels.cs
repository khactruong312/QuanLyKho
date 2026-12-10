using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

public static class ReturnLabels
{
    public static string Kind(LoaiPhieuTra kind) => kind == LoaiPhieuTra.BoPhanTraLai ? "Bộ phận trả lại" : "Trả nhà cung cấp";
    public static string Status(TrangThaiChungTu status) => status == TrangThaiChungTu.DaHuySauXacNhan ? "Đã hủy" : "Đã xác nhận";
    public static string SourceController(LoaiPhieuTra kind) => kind == LoaiPhieuTra.BoPhanTraLai ? "Issues" : "Receipts";
    public const int ReasonLength = 500;
}

/// <summary>Số trả cho một dòng của phiếu gốc; để trống hoặc 0 là không trả dòng đó.</summary>
public sealed class ReturnLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Dòng hàng không hợp lệ. Hãy tải lại trang.")]
    public int SourceLineId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vị trí.")]
    public int LocationId { get; set; }
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal? Quantity { get; set; }
}

/// <summary>Một dòng của phiếu gốc kèm số đã trả (phiếu trả chưa hủy) và số còn trả được.</summary>
public sealed record ReturnSourceLine(int SourceLineId, int ProductId, string ProductCode, string ProductName, string Unit, int SourceLocationId, string SourceLocation,
    decimal Original, decimal Returned, decimal Price)
{
    public decimal Returnable => Math.Max(0m, Original - Returned);
}

public sealed class ReturnEdit
{
    [BindNever, ValidateNever] public LoaiPhieuTra Kind { get; set; }
    [BindNever, ValidateNever] public int SourceId { get; set; }
    [Required(ErrorMessage = "Vui lòng ghi lý do trả hàng.")]
    [StringLength(ReturnLabels.ReasonLength, ErrorMessage = "Lý do tối đa 500 ký tự.")]
    public string? Reason { get; set; }
    [MaxLength(100, ErrorMessage = "Mỗi phiếu tối đa 100 dòng.")]
    public List<ReturnLineInput> Lines { get; set; } = [];
    [BindNever, ValidateNever] public string SourceCode { get; set; } = "";
    [BindNever, ValidateNever] public string Warehouse { get; set; } = "";
    [BindNever, ValidateNever] public string Partner { get; set; } = "";
    [BindNever, ValidateNever] public IReadOnlyList<ReturnSourceLine> Sources { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Locations { get; set; } = [];
    /// <summary>Tồn hiện tại theo (sản phẩm, vị trí) để Thủ kho thấy trước khi trả nhà cung cấp.</summary>
    [BindNever, ValidateNever] public IReadOnlyDictionary<(int Product, int Location), decimal> Stock { get; set; } = new Dictionary<(int, int), decimal>();
}

public sealed class ReturnRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public LoaiPhieuTra Kind { get; init; }
    public TrangThaiChungTu Status { get; init; }
    public int WarehouseId { get; init; }
    public string Warehouse { get; init; } = "";
    public int SourceId { get; init; }
    public string SourceCode { get; init; } = "";
    public string Partner { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public int LineCount { get; init; }
    public decimal Total { get; init; }
}

public sealed class ReturnList
{
    public string? Search { get; init; }
    public LoaiPhieuTra? Kind { get; init; }
    public int? WarehouseId { get; init; }
    public TrangThaiChungTu? Status { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public PageResult<ReturnRow> Results { get; init; } = new();
    public static readonly TrangThaiChungTu[] Statuses = [TrangThaiChungTu.DaXacNhan, TrangThaiChungTu.DaHuySauXacNhan];
}

public sealed record ReturnDetailLine(int ProductId, string Code, string Name, string Unit, string Location, decimal Quantity, decimal Price, decimal Total);

public sealed class ReturnDetails
{
    public ReturnRow Header { get; init; } = new();
    public string RowVersion { get; init; } = "";
    public string Reason { get; init; } = "";
    public string Creator { get; init; } = "";
    public IReadOnlyList<ReturnDetailLine> Lines { get; init; } = [];
    public IReadOnlyList<WarehouseDocumentEvent> Events { get; init; } = [];
    public bool CanCancel { get; init; }
    public string? CancelledBy { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public string? CancelReason { get; init; }
}

/// <summary>Một phiếu trả hiện trên trang phiếu nhập/xuất gốc.</summary>
public sealed record ReturnSummary(int Id, string Code, TrangThaiChungTu Status, DateTimeOffset CreatedAt, decimal Total);

/// <summary>Một dòng hàng khi xuất Excel danh sách phiếu trả hàng.</summary>
public sealed record ReturnExportLine(string Code, DateTimeOffset CreatedAt, LoaiPhieuTra Kind, TrangThaiChungTu Status, string Warehouse, string SourceCode, string Partner,
    string ProductCode, string ProductName, string Unit, string Location, decimal Quantity, decimal Price, decimal Total);
