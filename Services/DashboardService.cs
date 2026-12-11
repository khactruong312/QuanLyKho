using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default,
        DashboardPeriod period = DashboardPeriod.Today, DateOnly? from = null, DateOnly? to = null);
    Task<bool> CheckDatabaseAsync(CancellationToken cancellationToken = default);
}

public sealed class DashboardService(ApplicationDbContext db, UserAccessService accessService, TimeProvider clock) : IDashboardService
{
    public async Task<bool> CheckDatabaseAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsValidRange(DateOnly? from, DateOnly? to)
        => from is { Year: >= 2000 } && to is { Year: <= 2100 } && from <= to;

    public async Task<DashboardViewModel> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default,
        DashboardPeriod period = DashboardPeriod.Today, DateOnly? from = null, DateOnly? to = null)
    {
        var access = await accessService.ForAsync(user, cancellationToken)
            ?? throw new UnauthorizedAccessException("Bạn không có quyền xem tổng quan.");

        var productCount = await db.SanPhams.CountAsync(product => product.DangHoatDong, cancellationToken);
        // Số liệu kho cho người xem được tồn kho hoặc báo cáo; người khác thấy việc cần làm và yêu cầu cấp phát của mình.
        var canViewMetrics = access.HasAny(AppPermissions.ViewStock, AppPermissions.ViewReports);

        var lowStock = db.SanPhams.AsNoTracking().Where(product => product.DangHoatDong)
            .Select(product => new LowStockItemViewModel
            {
                Code = product.MaSanPham,
                Name = product.TenSanPham,
                Minimum = product.TonKhoToiThieu,
                Quantity = product.TonKhos.Sum(stock => (decimal?)stock.SoLuong) ?? 0m
            }).Where(item => item.Quantity < item.Minimum);

        var offset = TimeSpan.FromHours(7);
        var nowUtc = clock.GetUtcNow();
        var nowLocal = nowUtc.ToOffset(offset);
        var today = DateOnly.FromDateTime(nowLocal.Date);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var (firstDay, lastDay) = period switch
        {
            DashboardPeriod.Today => (today, today),
            DashboardPeriod.Week => (today.AddDays(-6), today),
            DashboardPeriod.Month => (monthStart, today),
            DashboardPeriod.Custom when IsValidRange(from, to) => (from!.Value, to!.Value),
            _ => throw new ArgumentException("Kỳ thống kê không hợp lệ.", nameof(period))
        };
        var start = new DateTimeOffset(firstDay.ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime();
        var end = new DateTimeOffset(lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime();
        var productMonthStart = new DateTimeOffset(monthStart.ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime();

        // 6 tháng gần nhất cho biểu đồ nhập - xuất
        var monthlyTurnovers = new List<MonthlyTurnoverViewModel>();
        if (canViewMetrics)
        {
            var monthsToQuery = new List<(DateTimeOffset Start, DateTimeOffset End, string Label, int Year, int Month)>();
            for (var i = 5; i >= 0; i--)
            {
                var targetDate = nowLocal.AddMonths(-i);
                var y = targetDate.Year;
                var m = targetDate.Month;
                // Cộng tháng theo giờ Việt Nam rồi mới đổi sang UTC. Cộng trên mốc UTC
                // (17:00 ngày cuối tháng trước) làm mất các ngày cuối tháng.
                var localStart = new DateTimeOffset(new DateTime(y, m, 1), offset);
                var startMonth = localStart.ToUniversalTime();
                var endMonth = localStart.AddMonths(1).ToUniversalTime();
                var label = $"T{m}/{y}";
                monthsToQuery.Add((startMonth, endMonth, label, y, m));
            }

            var earliest = monthsToQuery[0].Start;
            var latest = monthsToQuery[^1].End;

            // Số phiếu: phiếu còn hiệu lực, theo ngày xác nhận.
            var receiptsInPeriod = await db.PhieuNhaps.AsNoTracking()
                .Where(r => r.TrangThai == TrangThaiChungTu.DaXacNhan && r.NgayXacNhan >= earliest && r.NgayXacNhan < latest)
                .Select(r => r.NgayXacNhan).ToListAsync(cancellationToken);
            var issuesInPeriod = await db.PhieuXuats.AsNoTracking()
                .Where(i => i.TrangThai == TrangThaiChungTu.DaXacNhan && i.NgayXacNhan >= earliest && i.NgayXacNhan < latest)
                .Select(i => i.NgayXacNhan).ToListAsync(cancellationToken);
            // Giá trị: từ lịch sử kho, cùng cách tính với báo cáo nhập–xuất–tồn. Phiếu hủy sau khi xác nhận được trừ ở tháng hủy,
            // nên số của tháng đã qua không đổi và khớp báo cáo, báo cáo tiêu hao, bản chốt sổ.
            var values = await db.LichSuKhos.AsNoTracking()
                .Where(row => row.NgayTao >= earliest && row.NgayTao < latest && (row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho
                    || row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho))
                .Select(row => new { Local = EF.Functions.AtTimeZone(row.NgayTao, CatalogOperations.VietnamTimeZone), row.LoaiBienDong, row.GiaTriBienDong })
                .GroupBy(row => new { row.Local.Year, row.Local.Month })
                .Select(group => new
                {
                    group.Key.Year, group.Key.Month,
                    Imports = group.Sum(row => row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho ? row.GiaTriBienDong : 0m),
                    Exports = group.Sum(row => row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho ? -row.GiaTriBienDong : 0m)
                }).ToListAsync(cancellationToken);

            foreach (var item in monthsToQuery)
            {
                var value = values.FirstOrDefault(row => row.Year == item.Year && row.Month == item.Month);
                monthlyTurnovers.Add(new MonthlyTurnoverViewModel
                {
                    MonthLabel = item.Label,
                    ImportValue = value?.Imports ?? 0m,
                    ExportValue = value?.Exports ?? 0m,
                    ImportCount = receiptsInPeriod.Count(at => at >= item.Start && at < item.End),
                    ExportCount = issuesInPeriod.Count(at => at >= item.Start && at < item.End)
                });
            }
        }

        // Danh sách cảnh báo tồn kho chi tiết (kèm vị trí và nhà cung cấp)
        var detailedLowStock = new List<DetailedLowStockItemViewModel>();
        if (canViewMetrics)
        {
            var lowProducts = await db.SanPhams.AsNoTracking()
                .Where(p => p.DangHoatDong)
                .Select(p => new
                {
                    p.Id,
                    p.MaSanPham,
                    p.TenSanPham,
                    p.TonKhoToiThieu,
                    UnitName = p.DonViTinh.TenDonViTinh,
                    SupplierName = p.NhaCungCap != null ? p.NhaCungCap.TenNhaCungCap : "Chưa gắn NCC",
                    TotalStock = p.TonKhos.Sum(t => (decimal?)t.SoLuong) ?? 0m,
                    Locations = p.TonKhos.Select(t => t.ViTriKho.MaViTri).Distinct().ToList()
                })
                .Where(p => p.TotalStock < p.TonKhoToiThieu)
                // Xếp theo tỷ lệ so với mức tối thiểu; số thiếu tuyệt đối không so được giữa các đơn vị tính.
                .OrderBy(p => p.TonKhoToiThieu == 0m ? 1m : p.TotalStock / p.TonKhoToiThieu)
                .ThenBy(p => p.MaSanPham)
                .Take(10)
                .ToListAsync(cancellationToken);

            foreach (var p in lowProducts)
            {
                var locText = p.Locations.Count switch
                {
                    0 => "Chưa xếp kệ",
                    1 => p.Locations[0],
                    _ => string.Join(", ", p.Locations.Take(2)) + (p.Locations.Count > 2 ? $" (+{p.Locations.Count - 2})" : "")
                };

                detailedLowStock.Add(new DetailedLowStockItemViewModel
                {
                    ProductId = p.Id,
                    Code = p.MaSanPham,
                    Name = p.TenSanPham,
                    LocationName = locText,
                    CurrentQuantity = p.TotalStock,
                    MinimumQuantity = p.TonKhoToiThieu,
                    SupplierName = p.SupplierName,
                    UnitName = p.UnitName
                });
            }
        }

        // Mức sử dụng vị trí kho
        var occupancy = new WarehouseOccupancyViewModel();
        IReadOnlyList<WarehouseStockCount> stockedByWarehouse = [];
        if (canViewMetrics)
        {
            var warehouses = await db.Khos.AsNoTracking().Where(k => k.DangHoatDong)
                .Select(k => new WarehouseZoneViewModel
                {
                    Name = k.TenKho,
                    Total = k.ViTris.Count(v => v.DangHoatDong),
                    Used = k.ViTris.Count(v => v.DangHoatDong && v.TonKhos.Any(t => t.SoLuong > 0m))
                }).ToListAsync(cancellationToken);
            occupancy = new()
            {
                WarehouseCount = warehouses.Count,
                UsedLocations = warehouses.Sum(zone => zone.Used),
                TotalLocations = warehouses.Sum(zone => zone.Total),
                Zones = warehouses.OrderByDescending(zone => zone.Percentage).ThenBy(zone => zone.Name).Take(3).ToList()
            };

            stockedByWarehouse = (await db.TonKhos.AsNoTracking().Where(t => t.SoLuong > 0m)
                .GroupBy(t => t.ViTriKho.Kho.MaKho)
                .Select(group => new { Code = group.Key, Products = group.Select(t => t.SanPhamId).Distinct().Count() })
                .OrderByDescending(row => row.Products).ThenBy(row => row.Code).Take(3)
                .ToListAsync(cancellationToken)).Select(row => new WarehouseStockCount(row.Code, row.Products)).ToList();
        }

        // Phiếu trong kỳ đang chọn
        int receiptCount = 0, receiptDrafts = 0, issueCount = 0, issueDrafts = 0;
        decimal receiptValue = 0m, issueValue = 0m;
        if (canViewMetrics)
        {
            var receipts = db.PhieuNhaps.AsNoTracking().Where(r => r.TrangThai == TrangThaiChungTu.DaXacNhan && r.NgayXacNhan >= start && r.NgayXacNhan < end);
            var issues = db.PhieuXuats.AsNoTracking().Where(i => i.TrangThai == TrangThaiChungTu.DaXacNhan && i.NgayXacNhan >= start && i.NgayXacNhan < end);
            receiptCount = await receipts.CountAsync(cancellationToken);
            issueCount = await issues.CountAsync(cancellationToken);
            // Giá trị trong kỳ: từ lịch sử kho như biểu đồ và báo cáo (phiếu hủy trừ ở kỳ hủy).
            var moves = db.LichSuKhos.AsNoTracking().Where(row => row.NgayTao >= start && row.NgayTao < end);
            receiptValue = await moves.Where(row => row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho)
                .SumAsync(row => (decimal?)row.GiaTriBienDong, cancellationToken) ?? 0m;
            issueValue = -(await moves.Where(row => row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho)
                .SumAsync(row => (decimal?)row.GiaTriBienDong, cancellationToken) ?? 0m);
            receiptDrafts = await db.PhieuNhaps.CountAsync(r => r.TrangThai == TrangThaiChungTu.Nhap && r.NgayTao >= start && r.NgayTao < end, cancellationToken);
            issueDrafts = await db.PhieuXuats.CountAsync(i => i.TrangThai == TrangThaiChungTu.Nhap && i.NgayTao >= start && i.NgayTao < end, cancellationToken);
        }

        // Nhân viên: vài yêu cầu cấp phát gần nhất của chính mình.
        var userId = access.UserId;
        IReadOnlyList<DashboardRequest> myRequests = !canViewMetrics && access.Has(AppPermissions.RequestSupplies)
            ? await db.YeuCauCapPhats.AsNoTracking().Where(row => row.NguoiYeuCauId == userId).OrderByDescending(row => row.NgayTao).ThenByDescending(row => row.Id).Take(5)
                .Select(row => new DashboardRequest(row.Id, row.MaYeuCau, row.TrangThai, row.NgayTao, row.ChiTiets.Count)).ToListAsync(cancellationToken)
            : [];

        // Nhật ký hoạt động gần đây
        IReadOnlyList<ActivityTimelineViewModel> activities = canViewMetrics
            ? await RecentActivitiesAsync(access, cancellationToken)
            : [];

        return new DashboardViewModel
        {
            FullName = user.FindFirstValue("full_name") ?? user.Identity?.Name ?? string.Empty,
            RoleLabel = access.RoleLabel,
            Access = access,
            CanViewWarehouseMetrics = canViewMetrics,
            ProductCount = productCount,
            TotalProductCount = await db.SanPhams.CountAsync(cancellationToken),
            NewProductCount = await db.SanPhams.CountAsync(product => product.NgayTao >= productMonthStart && product.NgayTao <= nowUtc, cancellationToken),
            StockedProductCount = canViewMetrics ? await db.SanPhams.CountAsync(product => product.TonKhos.Any(stock => stock.SoLuong > 0m), cancellationToken) : 0,
            StockValue = canViewMetrics ? await db.TonKhos.SumAsync(stock => (decimal?)stock.GiaTriTon, cancellationToken) ?? 0m : 0m,
            LowStockCount = canViewMetrics ? await lowStock.CountAsync(cancellationToken) : 0,
            OutOfStockCount = canViewMetrics ? await lowStock.CountAsync(item => item.Quantity <= 0m, cancellationToken) : 0,
            StockedByWarehouse = stockedByWarehouse,
            Period = period,
            From = firstDay,
            To = lastDay,
            ReceiptCount = receiptCount,
            ReceiptDraftCount = receiptDrafts,
            ReceiptValue = receiptValue,
            IssueCount = issueCount,
            IssueDraftCount = issueDrafts,
            IssueValue = issueValue,
            LowStockItems = canViewMetrics ? await lowStock.OrderBy(item => item.Quantity - item.Minimum).ThenBy(item => item.Code).Take(5).ToListAsync(cancellationToken) : [],
            IsDatabaseConnected = true,
            MonthlyTurnovers = monthlyTurnovers,
            Occupancy = occupancy,
            DetailedLowStockItems = detailedLowStock,
            RecentActivities = activities,
            MyRequests = myRequests
        };
    }

    private const string AccountType = AuditCatalog.Account;
    private const string RoleType = AuditCatalog.Role;

    // Nhật ký tài khoản (đăng nhập, đặt lại mật khẩu...) và phân quyền chỉ dành cho Admin.
    private async Task<IReadOnlyList<ActivityTimelineViewModel>> RecentActivitiesAsync(UserAccess access, CancellationToken cancellationToken)
    {
        var includeAccounts = access.IsAdmin;
        var audits = await db.NhatKyHoatDongs.AsNoTracking()
            .Where(audit => includeAccounts || (audit.LoaiDoiTuong != AccountType && audit.LoaiDoiTuong != RoleType))
            .OrderByDescending(audit => audit.ThoiGian).ThenByDescending(audit => audit.Id)
            .Take(10)
            .ToListAsync(cancellationToken);

        var codes = new Dictionary<(string Type, string Key), string>();
        foreach (var group in audits.Where(audit => audit.KhoaDoiTuong is not null).GroupBy(audit => audit.LoaiDoiTuong))
        {
            var keys = group.Select(audit => audit.KhoaDoiTuong!).Distinct().ToArray();
            foreach (var (key, code) in await AuditCatalog.CodesAsync(db, group.Key, keys, cancellationToken))
                codes[(group.Key, key)] = code;
        }

        // Chỉ gắn liên kết khi đối tượng còn tồn tại (đã đổi được khóa thành mã).
        var entries = audits.Select(audit => new ActivityEntry(audit.Id, audit.LoaiDoiTuong,
            audit.KhoaDoiTuong is null ? $"LOG-{audit.Id}" : codes.GetValueOrDefault((audit.LoaiDoiTuong, audit.KhoaDoiTuong), $"#{audit.KhoaDoiTuong}"),
            audit.ThongDiep ?? AuditCatalog.ActionLabel(audit.LoaiThaoTac), audit.ThoiGian, audit.NguoiThucHienId,
            audit.ThanhCong ? "Thành công" : "Thất bại", audit.ThanhCong,
            audit.KhoaDoiTuong is { } key && codes.ContainsKey((audit.LoaiDoiTuong, key)) ? key : null)).ToList();

        if (entries.Count < 5)
        {
            var receipts = await db.PhieuNhaps.AsNoTracking().OrderByDescending(row => row.NgayTao).Take(5).ToListAsync(cancellationToken);
            var issues = await db.PhieuXuats.AsNoTracking().OrderByDescending(row => row.NgayTao).Take(5).ToListAsync(cancellationToken);
            var documents = receipts
                .Select(row => new { row.Id, Type = "PhieuNhap", Name = "Phiếu nhập", Code = row.MaPhieuNhap, row.TrangThai, row.NgayTao, row.NgayXacNhan, row.NguoiTaoId, row.NguoiXacNhanId })
                .Concat(issues.Select(row => new { row.Id, Type = "PhieuXuat", Name = "Phiếu xuất", Code = row.MaPhieuXuat, row.TrangThai, row.NgayTao, row.NgayXacNhan, row.NguoiTaoId, row.NguoiXacNhanId }));
            foreach (var row in documents)
            {
                if (entries.Any(entry => entry.Type == row.Type && entry.Code == row.Code)) continue;
                var status = WarehouseLabels.Status(row.TrangThai);
                entries.Add(new(row.Id, row.Type, row.Code, $"{row.Name} · {status}", row.NgayXacNhan ?? row.NgayTao,
                    row.NguoiXacNhanId ?? row.NguoiTaoId, status, true, row.Id.ToString(CultureInfo.InvariantCulture)));
            }
        }

        entries = entries.OrderByDescending(entry => entry.At).Take(8).ToList();
        var actorIds = entries.Where(entry => entry.ActorId is not null).Select(entry => entry.ActorId!).Distinct().ToArray();
        var actors = await db.Users.AsNoTracking().Where(row => actorIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.HoTen, cancellationToken);

        return entries.Select(entry =>
        {
            var (label, key, icon, badge) = AuditCatalog.Kind(entry.Type);
            return new ActivityTimelineViewModel
            {
                Id = entry.Id, ActivityType = label, ActivityTypeKey = key, Icon = icon, BadgeColor = badge,
                DocumentCode = entry.Code, Description = entry.Description, Timestamp = entry.At,
                ActorName = entry.ActorId is null ? "Không xác định" : actors.GetValueOrDefault(entry.ActorId, "Không xác định"),
                Status = entry.Status, Succeeded = entry.Succeeded,
                Link = entry.Key is { } target && (includeAccounts || entry.Type is "PhieuNhap" or "PhieuXuat" or "PhieuChuyenKho" or ReturnService.AuditType or "KiemKe" or "YeuCauCapPhat" or "SanPham")
                    && AuditCatalog.LinkFor(entry.Type, access) is { } link ? (link.Controller, link.Action, link.Kind, target) : null
            };
        }).ToList();
    }

    private sealed record ActivityEntry(long Id, string Type, string Code, string Description,
        DateTimeOffset At, string? ActorId, string Status, bool Succeeded, string? Key);
}
