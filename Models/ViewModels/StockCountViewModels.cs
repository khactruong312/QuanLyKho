using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Các nút trên phiếu đang đếm. Nút nào cũng lưu số đếm đang nhập trước để không mất dữ liệu.</summary>
public enum StockCountCommand { Save, AddLine, Refresh, Submit }
public static class StockCountLabels
{
    public static string Status(TrangThaiKiemKe status) => status switch
    {
        TrangThaiKiemKe.Nhap => "Nháp", TrangThaiKiemKe.DangKiemKe => "Đang đếm", TrangThaiKiemKe.ChoDuyet => "Chờ duyệt",
        TrangThaiKiemKe.DaDuyet => "Đã duyệt", TrangThaiKiemKe.DaHuy => "Đã hủy", _ => "Không hợp lệ"
    };
    /// <summary>Dùng chung màu trạng thái trong supply-requests.css.</summary>
    public static string Css(TrangThaiKiemKe status) => status switch
    {
        TrangThaiKiemKe.DangKiemKe => "issuing", TrangThaiKiemKe.ChoDuyet => "pending", TrangThaiKiemKe.DaDuyet => "done", _ => "cancelled"
    };
}
public sealed class StockCountCreate
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn kho.")]
    public int WarehouseId { get; set; }
    /// <summary>Để trống nghĩa là toàn bộ vị trí của kho.</summary>
    public List<int> LocationIds { get; set; } = [];
    [Required(ErrorMessage = "Vui lòng nhập lý do kiểm kê."), StringLength(1000, ErrorMessage = "Lý do kiểm kê tối đa 1.000 ký tự.")]
    public string? Reason { get; set; }
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<WarehouseLocationChoice> Locations { get; set; } = [];
}
public sealed class StockCountLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Dòng kiểm kê không hợp lệ.")]
    public int LineId { get; set; }
    /// <summary>Trống nghĩa là chưa đếm, khác với đếm được 0.</summary>
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal? Quantity { get; set; }
}
public sealed class StockCountInput
{
    [StringLength(24)] public string? RowVersion { get; set; }
    public List<StockCountLineInput> Lines { get; set; } = [];
    [StringLength(1000, ErrorMessage = "Giải thích chênh lệch tối đa 1.000 ký tự.")]
    public string? Explanation { get; set; }
    public int? ProductId { get; set; }
    public int? LocationId { get; set; }
}
public sealed class StockCountPrice
{
    [Range(1, int.MaxValue, ErrorMessage = "Dòng kiểm kê không hợp lệ.")]
    public int LineId { get; set; }
    [DecimalValue(14, 4), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal? Price { get; set; }
    [StringLength(500, ErrorMessage = "Lý do của đơn giá tối đa 500 ký tự.")]
    public string? Reason { get; set; }
}
public sealed class StockCountApproval
{
    [StringLength(24)] public string? RowVersion { get; set; }
    public List<StockCountPrice> Prices { get; set; } = [];
}
public sealed class StockCountRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public int WarehouseId { get; init; }
    public string Warehouse { get; init; } = "";
    public string Reason { get; init; } = "";
    public string CreatorId { get; init; } = "";
    public string Creator { get; init; } = "";
    public TrangThaiKiemKe Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public int LineCount { get; init; }
    public int CountedLines { get; init; }
    public int DifferentLines { get; init; }
}
public sealed class StockCountFilter
{
    [StringLength(200)] public string? Search { get; set; }
    public int? WarehouseId { get; set; }
    public TrangThaiKiemKe? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
}
public sealed class StockCountList
{
    public StockCountFilter Filter { get; init; } = new();
    public IReadOnlyDictionary<TrangThaiKiemKe, int> Counts { get; init; } = new Dictionary<TrangThaiKiemKe, int>();
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public PageResult<StockCountRow> Results { get; init; } = new();
    public bool CanCreate { get; init; }
}
public sealed class StockCountLine
{
    public int Id { get; init; }
    public int ProductId { get; init; }
    public int LocationId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Unit { get; init; } = "";
    public string Location { get; init; } = "";
    public decimal Book { get; init; }
    public decimal? Actual { get; init; }
    public decimal BookPrice { get; init; }
    public byte[]? Version { get; init; }
    /// <summary>Tồn đã thay đổi sau khi chốt số; chỉ tính khi phiếu chưa kết thúc.</summary>
    public bool Stale { get; set; }
    /// <summary>Giá trị điều chỉnh thực tế, chỉ có sau khi duyệt.</summary>
    public decimal? AdjustedValue { get; set; }
    public string? AdjustedReason { get; set; }
    public decimal? Difference => Actual - Book;
    /// <summary>Hàng thừa nhưng tồn bằng 0 hoặc chưa có giá vốn: Admin phải nhập giá.</summary>
    public bool NeedsPrice => Difference > 0 && (Book == 0 || BookPrice == 0);
}
public sealed class StockCountDetails
{
    public StockCountRow Header { get; init; } = new();
    public string RowVersion { get; init; } = "";
    public DateTimeOffset? SnapshotAt { get; init; }
    public string? Approver { get; init; }
    public DateTimeOffset? ApprovedAt { get; init; }
    public IReadOnlyList<StockCountLine> Lines { get; init; } = [];
    public IReadOnlyList<WarehouseDocumentEvent> Events { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Products { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Locations { get; init; } = [];
    public bool CanCount { get; init; }
    public bool CanApprove { get; init; }
    public bool CanReturn { get; init; }
    public bool CanCancel { get; init; }
    /// <summary>Admin đang xem phiếu do chính mình tạo (khi còn là Thủ kho) nên không được duyệt.</summary>
    public bool OwnPendingForAdmin { get; init; }
}
