using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

public static class SupplyLabels
{
    public static string Status(TrangThaiYeuCau status) => status switch
    {
        TrangThaiYeuCau.ChoDuyet => "Chờ duyệt", TrangThaiYeuCau.DaDuyet => "Chờ xuất kho", TrangThaiYeuCau.TuChoi => "Từ chối",
        TrangThaiYeuCau.DangCapPhat => "Đang cấp phát", TrangThaiYeuCau.HoanThanh => "Hoàn thành", TrangThaiYeuCau.DaHuy => "Đã hủy",
        TrangThaiYeuCau.DaDong => "Đã đóng", _ => "Không hợp lệ"
    };
    /// <summary>Rút gọn phần định danh dài để dễ đọc; mã đầy đủ vẫn có trong tooltip và trang chi tiết.</summary>
    public static string ShortCode(string code) => code.Length > 20 ? code[..20].ToUpperInvariant() : code;
    public static string Css(TrangThaiYeuCau status) => status switch
    {
        TrangThaiYeuCau.ChoDuyet => "pending", TrangThaiYeuCau.DaDuyet => "approved", TrangThaiYeuCau.DangCapPhat => "issuing",
        TrangThaiYeuCau.HoanThanh => "done", TrangThaiYeuCau.TuChoi => "rejected", TrangThaiYeuCau.DaDong => "closed", _ => "cancelled"
    };
}
public sealed class SupplyLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn sản phẩm.")]
    public int ProductId { get; set; }
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal Quantity { get; set; }
}
public sealed class SupplyRequestCreate
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn kho.")]
    public int WarehouseId { get; set; }
    /// <summary>Chỉ Admin/Thủ kho được chọn. Nhân viên luôn dùng bộ phận của tài khoản.</summary>
    public int? DepartmentId { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập mục đích sử dụng."), StringLength(2000, ErrorMessage = "Mục đích sử dụng tối đa 2.000 ký tự.")]
    public string? Reason { get; set; }
    [MinLength(1, ErrorMessage = "Yêu cầu cần ít nhất một dòng vật tư."), MaxLength(100, ErrorMessage = "Mỗi yêu cầu tối đa 100 dòng.")]
    public List<SupplyLineInput> Lines { get; set; } = [];
    [BindNever, ValidateNever] public bool CanChooseDepartment { get; set; }
    [BindNever, ValidateNever] public string? OwnDepartment { get; set; }
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Warehouses { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Departments { get; set; } = [];
    [BindNever, ValidateNever] public IReadOnlyList<ChoiceItem> Products { get; set; } = [];
}
public sealed class SupplyApprovalLine
{
    [Range(1, int.MaxValue, ErrorMessage = "Dòng vật tư không hợp lệ.")]
    public int LineId { get; set; }
    [DecimalValue(15, 3), ModelBinder(BinderType = typeof(DecimalInputBinder))]
    public decimal Quantity { get; set; }
}
public sealed class SupplyApproval
{
    [StringLength(24)] public string? RowVersion { get; set; }
    [MaxLength(100, ErrorMessage = "Mỗi yêu cầu tối đa 100 dòng.")]
    public List<SupplyApprovalLine> Lines { get; set; } = [];
}
public sealed class SupplyRequestRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string RequesterId { get; init; } = "";
    public string Requester { get; init; } = "";
    public int DepartmentId { get; init; }
    public string Department { get; init; } = "";
    public int WarehouseId { get; init; }
    public string Warehouse { get; init; } = "";
    public string Reason { get; init; } = "";
    public TrangThaiYeuCau Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public int LineCount { get; init; }
}
public sealed class SupplyRequestFilter
{
    [StringLength(200)] public string? Search { get; set; }
    public int? DepartmentId { get; set; }
    public TrangThaiYeuCau? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int? Selected { get; set; }
}
public sealed class SupplyRequestList
{
    public SupplyRequestFilter Filter { get; init; } = new();
    public bool ShowAll { get; init; }
    public IReadOnlyDictionary<TrangThaiYeuCau, int> Counts { get; init; } = new Dictionary<TrangThaiYeuCau, int>();
    public IReadOnlyList<ChoiceItem> Departments { get; init; } = [];
    public PageResult<SupplyRequestRow> Results { get; init; } = new();
    public SupplyRequestDetails? Selected { get; init; }
}
public sealed class SupplyRequestLine
{
    public int Id { get; init; }
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Unit { get; init; } = "";
    public decimal Requested { get; init; }
    public decimal Approved { get; init; }
    public decimal Issued { get; init; }
    /// <summary>Số lượng trong các phiếu xuất nháp của yêu cầu này.</summary>
    public decimal Draft { get; set; }
    /// <summary>Tồn tại kho của yêu cầu; chỉ có giá trị với Admin/Thủ kho.</summary>
    public decimal? Stock { get; set; }
    public decimal Remaining => Approved - Issued - Draft;
}
public sealed record SupplyIssueRow(int Id, string Code, TrangThaiChungTu Status, DateTimeOffset CreatedAt, DateTimeOffset? ConfirmedAt);
public sealed class SupplyRequestDetails
{
    public SupplyRequestRow Header { get; init; } = new();
    public string RowVersion { get; init; } = "";
    public string? RejectReason { get; init; }
    public string? Approver { get; init; }
    public DateTimeOffset? ApprovedAt { get; init; }
    public string? CloseReason { get; init; }
    public string? Closer { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public IReadOnlyList<SupplyRequestLine> Lines { get; init; } = [];
    public IReadOnlyList<SupplyIssueRow> Issues { get; init; } = [];
    public IReadOnlyList<WarehouseDocumentEvent> Events { get; init; } = [];
    public bool CanApprove { get; init; }
    public bool CanCancel { get; init; }
    public bool CanIssue { get; init; }
    /// <summary>Admin đóng được yêu cầu đã duyệt mà chưa xuất đủ, khi không còn phiếu xuất nháp.</summary>
    public bool CanClose { get; init; }
    /// <summary>Admin muốn đóng nhưng yêu cầu còn phiếu xuất nháp.</summary>
    public bool CloseBlockedByDrafts { get; init; }
    public bool CanOpenIssues { get; init; }
    /// <summary>Admin đang xem yêu cầu do chính mình tạo nên không được tự duyệt.</summary>
    public bool OwnPendingForAdmin { get; init; }
}
/// <summary>Một dòng vật tư khi xuất Excel danh sách yêu cầu cấp phát.</summary>
public sealed record SupplyExportLine(string Code, DateTimeOffset CreatedAt, string Department, string Requester, string Warehouse, string Reason,
    TrangThaiYeuCau Status, string ProductCode, string ProductName, string Unit, decimal Requested, decimal Approved, decimal Issued);
