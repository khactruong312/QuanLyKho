namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Loại việc đang chờ; trang Thông báo đổi thành chữ và đường dẫn.</summary>
public enum NotificationTaskKind { ApproveRequests, ApproveCounts, IssueRequests, FinishRequests, Reorder }

/// <summary>Việc đang chờ người xem. <paramref name="Counted"/> = tính vào số trên chuông.</summary>
public sealed record NotificationTask(NotificationTaskKind Kind, int Count, bool Counted);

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
