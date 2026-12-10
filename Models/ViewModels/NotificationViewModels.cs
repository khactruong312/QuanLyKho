using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Loại việc đang chờ; trang Thông báo và trang Tổng quan đổi thành chữ và đường dẫn. Hai loại phiếu nháp chỉ hiện ở Tổng quan.</summary>
public enum NotificationTaskKind { ApproveRequests, ApproveCounts, IssueRequests, FinishRequests, Reorder, ConfirmReceipts, ConfirmIssues }

/// <summary>Việc đang chờ người xem. <paramref name="Counted"/> = tính vào số trên chuông.</summary>
public sealed record NotificationTask(NotificationTaskKind Kind, int Count, bool Counted);

/// <summary>Chữ, biểu tượng và danh sách đã lọc của một việc đang chờ.</summary>
public static class NotificationTaskText
{
    public static (string Icon, string Text, string Controller, int? Status) View(NotificationTask task) => task.Kind switch
    {
        NotificationTaskKind.ApproveRequests => ("pending_actions", $"{task.Count} yêu cầu cấp phát chờ bạn duyệt", "SupplyRequests", (int)TrangThaiYeuCau.ChoDuyet),
        NotificationTaskKind.ApproveCounts => ("fact_check", $"{task.Count} phiếu kiểm kê chờ bạn duyệt", "StockCounts", (int)TrangThaiKiemKe.ChoDuyet),
        NotificationTaskKind.IssueRequests => ("assignment_turned_in", $"{task.Count} yêu cầu đã duyệt, chờ xuất hàng", "SupplyRequests", (int)TrangThaiYeuCau.DaDuyet),
        NotificationTaskKind.FinishRequests => ("forklift", $"{task.Count} yêu cầu mới xuất một phần, còn phải cấp tiếp", "SupplyRequests", (int)TrangThaiYeuCau.DangCapPhat),
        NotificationTaskKind.ConfirmReceipts => ("edit_note", $"{task.Count} phiếu nhập nháp chưa xác nhận", "Receipts", (int)TrangThaiChungTu.Nhap),
        NotificationTaskKind.ConfirmIssues => ("edit_note", $"{task.Count} phiếu xuất nháp chưa xác nhận", "Issues", (int)TrangThaiChungTu.Nhap),
        _ => ("shopping_cart", $"{task.Count} sản phẩm sắp hết, cần đặt hàng", "Reorders", null)
    };
}

public enum NotificationEventKind { Approved, Rejected, Issued, IssueCancelled, Closed }

/// <summary>Thay đổi trên yêu cầu cấp phát của chính người xem, do người khác làm.</summary>
public sealed record NotificationEvent(DateTimeOffset At, NotificationEventKind Kind, int RequestId, string RequestCode, string? IssueCode, string? Reason, bool Partial, bool IsNew);

public sealed class NotificationPage
{
    public IReadOnlyList<NotificationTask> Tasks { get; init; } = [];
    public IReadOnlyList<NotificationEvent> Events { get; init; } = [];
    /// <summary>Lần xem trước (trước lần mở trang này); null = chưa xem lần nào.</summary>
    public DateTimeOffset? SeenBefore { get; init; }
    public int Days { get; init; }
}
