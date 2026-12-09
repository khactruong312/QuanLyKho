namespace QuanLyKhoKCN.Security;

public static class AppPolicies
{
    public const string AccessApplication = "AccessApplication";
    public const string ManageUsers = "ManageUsers";
    public const string ManageWarehouse = "ManageWarehouse";
    public const string RequestSupplies = "RequestSupplies";
    public const string ApproveSupplies = "ApproveSupplies";
    public const string IssueSupplies = "IssueSupplies";
    public const string CountStock = "CountStock";
    public const string ApproveCounts = "ApproveCounts";
    public const string ViewAudit = "ViewAudit";
    public const string ViewProducts = "ViewProducts";
    public const string ManageCatalogs = "ManageCatalogs";
    /// <summary>Hủy phiếu nhập/xuất đã xác nhận (trả tồn về như trước): chỉ Quản trị viên.</summary>
    public const string CancelConfirmedDocuments = "CancelConfirmedDocuments";
    /// <summary>Chốt sổ và mở lại sổ một tháng: chỉ Quản trị viên.</summary>
    public const string CloseMonths = "CloseMonths";
}
