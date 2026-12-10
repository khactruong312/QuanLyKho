using System.ComponentModel.DataAnnotations;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class AuditLogFilter
{
    /// <summary>Giá trị <see cref="ActorId"/> để lọc các dòng không gắn với tài khoản nào.</summary>
    public const string NoActor = "-";
    [StringLength(200)] public string? Search { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    [StringLength(128)] public string? ActorId { get; set; }
    [StringLength(100)] public string? Type { get; set; }
    public bool? Success { get; set; }
    public int Page { get; set; } = 1;
    public long? Selected { get; set; }
}
public sealed class AuditLogRow
{
    public long Id { get; init; }
    public DateTimeOffset At { get; init; }
    public string Action { get; init; } = "";
    public string Type { get; init; } = "";
    public string? Key { get; init; }
    public bool Success { get; init; }
    public string? Message { get; init; }
    public string? Ip { get; init; }
    /// <summary>JSON gốc. Không hiển thị trực tiếp; luôn đọc qua <see cref="AuditData"/> để ẩn trường nhạy cảm.</summary>
    public string? Data { get; init; }
    public string? ActorId { get; init; }
    public string? ActorName { get; init; }
    public string? ActorLogin { get; init; }
    /// <summary>Mã hiện tại của đối tượng; null khi không tìm thấy.</summary>
    public string? Code { get; set; }

    public string ActionLabel => AuditCatalog.ActionLabel(Action);
    public string TypeLabel => AuditCatalog.Kind(Type).Label;
    /// <summary>Đăng nhập sai chưa chứng minh được người thao tác là chủ tài khoản.</summary>
    public bool Unverified => Action == AuditCatalog.Login && !Success;
    public string Actor => Unverified ? "Chưa xác thực" : ActorName ?? "Không xác định";
    public string? Login => Unverified ? null : ActorLogin;
    public string ObjectText => Code ?? (Key is null ? "—" : "#" + Key);
}
/// <param name="Before">null khi bản ghi không có dữ liệu trước khi sửa.</param>
public sealed record AuditChange(string Field, string? Before, string? After, bool Changed);
public sealed class AuditLogDetails
{
    public AuditLogRow Row { get; init; } = new();
    /// <summary>true: so sánh trước/sau; false: chỉ là dữ liệu được ghi lúc thao tác.</summary>
    public bool Comparison { get; init; }
    public IReadOnlyList<AuditChange> Changes { get; init; } = [];
}
public sealed record AuditLogStats(int Today, int FailedToday, int FailedLogins, int ActorsToday);
public sealed record AuditActor(string Id, string Name);
public sealed class AuditLogPage
{
    public AuditLogFilter Filter { get; init; } = new();
    public DateOnly Today { get; init; }
    public AuditLogStats Stats { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<AuditActor> Actors { get; init; } = [];
    public PageResult<AuditLogRow> Results { get; init; } = new();
    public AuditLogDetails? Selected { get; init; }
}
/// <param name="TooMany">Vượt giới hạn: không xuất và không ghi nhật ký.</param>
public sealed record AuditLogExport(IReadOnlyList<AuditLogDetails> Rows, bool TooMany);
