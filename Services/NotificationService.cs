using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Thông báo trong web, tính từ dữ liệu hiện có (không gửi email, không cần Internet).
/// Việc đang chờ theo vai trò lấy theo trạng thái hiện tại nên tự hết khi đã xử lý; thay đổi trên yêu cầu của chính mình
/// lấy trong <see cref="Days"/> ngày gần nhất và được đánh dấu Mới nếu xảy ra sau lần cuối mở trang Thông báo.
/// </summary>
public sealed class NotificationService(ApplicationDbContext db, CatalogOperations operations, ReorderService reorders, TimeProvider clock)
{
    public const int Days = 30;
    public const int MaxEvents = 50;

    /// <summary>Số hiện trên chuông: việc đang chờ cần làm + thay đổi mới trên yêu cầu của mình.</summary>
    public async Task<int> BadgeAsync(CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.AccessApplication, ct);
        var seen = await SeenAsync(actor.Id, ct);
        var tasks = await TasksAsync(actor, reorder: false, ct);
        var events = await EventsAsync(actor.Id, seen, ct);
        return tasks.Where(task => task.Counted).Sum(task => task.Count) + events.Count(item => item.IsNew);
    }

    /// <summary>Nội dung trang Thông báo. Mở trang = đã xem: lưu thời điểm để lần sau chỉ thay đổi mới được đánh dấu.</summary>
    public async Task<NotificationPage> PageAsync(CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.AccessApplication, ct);
        var seen = await SeenAsync(actor.Id, ct);
        var page = new NotificationPage { Tasks = await TasksAsync(actor, reorder: true, ct), Events = await EventsAsync(actor.Id, seen, ct), SeenBefore = seen, Days = Days };
        var now = clock.GetUtcNow();
        await db.Users.Where(user => user.Id == actor.Id).ExecuteUpdateAsync(set => set.SetProperty(user => user.ThongBaoDaXemLuc, now), ct);
        return page;
    }

    /// <summary>Việc đang chờ cho trang Tổng quan: như chuông, cộng phiếu nhập/xuất nháp chưa xác nhận (người có quyền nhập, xuất kho). Không đánh dấu đã xem.</summary>
    public async Task<IReadOnlyList<NotificationTask>> WorkAsync(CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.AccessApplication, ct);
        var tasks = (await TasksAsync(actor, reorder: false, ct)).ToList();
        if (actor.Has(AppPermissions.Receipts))
            tasks.Add(new(NotificationTaskKind.ConfirmReceipts, await db.PhieuNhaps.CountAsync(row => row.TrangThai == TrangThaiChungTu.Nhap, ct), false));
        if (actor.Has(AppPermissions.Issues))
            tasks.Add(new(NotificationTaskKind.ConfirmIssues, await db.PhieuXuats.CountAsync(row => row.TrangThai == TrangThaiChungTu.Nhap, ct), false));
        return tasks.Where(task => task.Count > 0).ToList();
    }

    private Task<DateTimeOffset?> SeenAsync(string userId, CancellationToken ct)
        => db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.ThongBaoDaXemLuc).SingleAsync(ct);

    private async Task<IReadOnlyList<NotificationTask>> TasksAsync(CatalogActor actor, bool reorder, CancellationToken ct)
    {
        var tasks = new List<NotificationTask>();
        if (actor.Has(AppPermissions.ApproveSupplies))
            tasks.Add(new(NotificationTaskKind.ApproveRequests, await db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.ChoDuyet, ct), true));
        if (actor.Has(AppPermissions.ApproveCounts))
            tasks.Add(new(NotificationTaskKind.ApproveCounts, await db.KiemKes.CountAsync(row => row.TrangThai == TrangThaiKiemKe.ChoDuyet, ct), true));
        if (actor.Has(AppPermissions.IssueSupplies))
        {
            tasks.Add(new(NotificationTaskKind.IssueRequests, await db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.DaDuyet, ct), true));
            tasks.Add(new(NotificationTaskKind.FinishRequests, await db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.DangCapPhat, ct), true));
        }
        // Hàng cần đặt chỉ để biết, không tính lên chuông: còn hiện cho đến khi hàng về.
        if (reorder && actor.Has(AppPermissions.ViewStock))
            tasks.Add(new(NotificationTaskKind.Reorder, (await reorders.ExportAsync(new(), ct)).Count, false));
        return tasks.Where(task => task.Count > 0).ToList();
    }

    private async Task<IReadOnlyList<NotificationEvent>> EventsAsync(string userId, DateTimeOffset? seen, CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-Days);
        bool New(DateTimeOffset at) => seen is null || at > seen;
        var events = new List<NotificationEvent>();

        var requests = await db.YeuCauCapPhats.AsNoTracking()
            .Where(row => row.NguoiYeuCauId == userId && ((row.NgayDuyet >= since && row.NguoiDuyetId != userId) || (row.NgayDong >= since && row.NguoiDongId != userId)))
            .Select(row => new
            {
                row.Id, row.MaYeuCau, row.TrangThai, row.NguoiDuyetId, row.NgayDuyet, row.LyDoTuChoi, row.NguoiDongId, row.NgayDong, row.LyDoDong,
                Requested = row.ChiTiets.Sum(line => line.SoLuongDeNghi), Approved = row.ChiTiets.Sum(line => line.SoLuongDuyet)
            }).ToListAsync(ct);
        foreach (var request in requests)
        {
            if (request.NgayDuyet is { } decided && decided >= since && request.NguoiDuyetId != userId)
            {
                if (request.TrangThai == TrangThaiYeuCau.TuChoi)
                    events.Add(new(decided, NotificationEventKind.Rejected, request.Id, request.MaYeuCau, null, request.LyDoTuChoi, false, New(decided)));
                else if (request.TrangThai is not (TrangThaiYeuCau.ChoDuyet or TrangThaiYeuCau.DaHuy))
                    events.Add(new(decided, NotificationEventKind.Approved, request.Id, request.MaYeuCau, null, null, request.Approved < request.Requested, New(decided)));
            }
            if (request.TrangThai == TrangThaiYeuCau.DaDong && request.NgayDong is { } closed && closed >= since && request.NguoiDongId != userId)
                events.Add(new(closed, NotificationEventKind.Closed, request.Id, request.MaYeuCau, null, request.LyDoDong, false, New(closed)));
        }

        var issues = await db.PhieuXuats.AsNoTracking()
            .Where(row => row.YeuCauCapPhatId != null && row.YeuCauCapPhat!.NguoiYeuCauId == userId
                && ((row.NgayXacNhan >= since && row.NguoiXacNhanId != userId) || (row.NgayHuy >= since && row.NguoiHuyId != userId)))
            .Select(row => new { row.MaPhieuXuat, RequestId = row.YeuCauCapPhatId!.Value, row.YeuCauCapPhat!.MaYeuCau, row.TrangThai, row.NgayXacNhan, row.NguoiXacNhanId, row.NgayHuy, row.NguoiHuyId, row.LyDoHuy })
            .ToListAsync(ct);
        foreach (var issue in issues)
        {
            if (issue.TrangThai is (TrangThaiChungTu.DaXacNhan or TrangThaiChungTu.DaHuySauXacNhan) && issue.NgayXacNhan is { } issued && issued >= since && issue.NguoiXacNhanId != userId)
                events.Add(new(issued, NotificationEventKind.Issued, issue.RequestId, issue.MaYeuCau, issue.MaPhieuXuat, null, false, New(issued)));
            if (issue.TrangThai == TrangThaiChungTu.DaHuySauXacNhan && issue.NgayHuy is { } cancelled && cancelled >= since && issue.NguoiHuyId != userId)
                events.Add(new(cancelled, NotificationEventKind.IssueCancelled, issue.RequestId, issue.MaYeuCau, issue.MaPhieuXuat, issue.LyDoHuy, false, New(cancelled)));
        }
        return events.OrderByDescending(item => item.At).ThenBy(item => item.RequestCode, StringComparer.Ordinal).Take(MaxEvents).ToList();
    }
}
