using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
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

public sealed class DashboardService(ApplicationDbContext db, IAuthorizationService authorization, TimeProvider clock) : IDashboardService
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
        if (!(await authorization.AuthorizeAsync(user, AppPolicies.AccessApplication)).Succeeded)
            throw new UnauthorizedAccessException("Bạn không có quyền xem tổng quan.");

        var productCount = await db.SanPhams.CountAsync(product => product.DangHoatDong, cancellationToken);
        var canViewMetrics = (await authorization.AuthorizeAsync(user, AppPolicies.ManageWarehouse)).Succeeded;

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
            var monthsToQuery = new List<(DateTimeOffset Start, DateTimeOffset End, string Label)>();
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
                monthsToQuery.Add((startMonth, endMonth, label));
            }

            var earliest = monthsToQuery[0].Start;
            var latest = monthsToQuery[^1].End;

            var receiptsInPeriod = await db.PhieuNhaps.AsNoTracking()
                .Where(r => r.TrangThai == TrangThaiChungTu.DaXacNhan && r.NgayXacNhan >= earliest && r.NgayXacNhan < latest)
                .Select(r => new { r.NgayXacNhan, Total = r.ChiTiets.Sum(c => (decimal?)c.ThanhTien) ?? 0m })
                .ToListAsync(cancellationToken);

            var issuesInPeriod = await db.PhieuXuats.AsNoTracking()
                .Where(i => i.TrangThai == TrangThaiChungTu.DaXacNhan && i.NgayXacNhan >= earliest && i.NgayXacNhan < latest)
                .Select(i => new { i.NgayXacNhan, Total = i.ChiTiets.Sum(c => (decimal?)c.ThanhTien) ?? 0m })
                .ToListAsync(cancellationToken);

            foreach (var item in monthsToQuery)
            {
                var mReceipts = receiptsInPeriod.Where(r => r.NgayXacNhan >= item.Start && r.NgayXacNhan < item.End).ToList();
                var mIssues = issuesInPeriod.Where(i => i.NgayXacNhan >= item.Start && i.NgayXacNhan < item.End).ToList();
                monthlyTurnovers.Add(new MonthlyTurnoverViewModel
                {
                    MonthLabel = item.Label,
                    ImportValue = mReceipts.Sum(r => r.Total),
                    ExportValue = mIssues.Sum(i => i.Total),
                    ImportCount = mReceipts.Count,
                    ExportCount = mIssues.Count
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
            receiptValue = await receipts.SelectMany(r => r.ChiTiets).SumAsync(line => (decimal?)line.ThanhTien, cancellationToken) ?? 0m;
            issueValue = await issues.SelectMany(i => i.ChiTiets).SumAsync(line => (decimal?)line.ThanhTien, cancellationToken) ?? 0m;
            receiptDrafts = await db.PhieuNhaps.CountAsync(r => r.TrangThai == TrangThaiChungTu.Nhap && r.NgayTao >= start && r.NgayTao < end, cancellationToken);
            issueDrafts = await db.PhieuXuats.CountAsync(i => i.TrangThai == TrangThaiChungTu.Nhap && i.NgayTao >= start && i.NgayTao < end, cancellationToken);
        }

        // Nhật ký hoạt động gần đây
        IReadOnlyList<ActivityTimelineViewModel> activities = canViewMetrics
            ? await RecentActivitiesAsync((await authorization.AuthorizeAsync(user, AppPolicies.ManageUsers)).Succeeded, cancellationToken)
            : [];

        return new DashboardViewModel
        {
            FullName = user.FindFirstValue("full_name") ?? user.Identity?.Name ?? string.Empty,
            RoleLabel = AppRoles.DisplayName(user.FindFirstValue(ClaimTypes.Role)),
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
            RecentActivities = activities
        };
    }

    private const string AccountType = "TaiKhoan";

    // Nhật ký tài khoản (đăng nhập, đặt lại mật khẩu...) chỉ dành cho Admin.
    private async Task<IReadOnlyList<ActivityTimelineViewModel>> RecentActivitiesAsync(bool includeAccounts, CancellationToken cancellationToken)
    {
        var audits = await db.NhatKyHoatDongs.AsNoTracking()
            .Where(audit => includeAccounts || audit.LoaiDoiTuong != AccountType)
            .OrderByDescending(audit => audit.ThoiGian).ThenByDescending(audit => audit.Id)
            .Take(10)
            .ToListAsync(cancellationToken);

        var codes = new Dictionary<(string Type, string Key), string>();
        foreach (var group in audits.Where(audit => audit.KhoaDoiTuong is not null).GroupBy(audit => audit.LoaiDoiTuong))
        {
            var keys = group.Select(audit => audit.KhoaDoiTuong!).Distinct().ToArray();
            foreach (var (key, code) in await ObjectCodesAsync(group.Key, keys, cancellationToken))
                codes[(group.Key, key)] = code;
        }

        var entries = audits.Select(audit => new ActivityEntry(audit.Id, audit.LoaiDoiTuong,
            audit.KhoaDoiTuong is null ? $"LOG-{audit.Id}" : codes.GetValueOrDefault((audit.LoaiDoiTuong, audit.KhoaDoiTuong), $"#{audit.KhoaDoiTuong}"),
            audit.ThongDiep ?? ActionLabel(audit.LoaiThaoTac), audit.ThoiGian, audit.NguoiThucHienId,
            audit.ThanhCong ? "Thành công" : "Thất bại", audit.ThanhCong)).ToList();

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
                    row.NguoiXacNhanId ?? row.NguoiTaoId, status, true));
            }
        }

        entries = entries.OrderByDescending(entry => entry.At).Take(8).ToList();
        var actorIds = entries.Where(entry => entry.ActorId is not null).Select(entry => entry.ActorId!).Distinct().ToArray();
        var actors = await db.Users.AsNoTracking().Where(row => actorIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.HoTen, cancellationToken);

        return entries.Select(entry =>
        {
            var (label, key, icon, badge) = ActivityKind(entry.Type);
            return new ActivityTimelineViewModel
            {
                Id = entry.Id, ActivityType = label, ActivityTypeKey = key, Icon = icon, BadgeColor = badge,
                DocumentCode = entry.Code, Description = entry.Description, Timestamp = entry.At,
                ActorName = entry.ActorId is null ? "Không xác định" : actors.GetValueOrDefault(entry.ActorId, "Không xác định"),
                Status = entry.Status, Succeeded = entry.Succeeded
            };
        }).ToList();
    }

    // Đổi khóa nội bộ trong nhật ký thành mã người dùng nhận biết được.
    private async Task<Dictionary<string, string>> ObjectCodesAsync(string type, string[] keys, CancellationToken cancellationToken)
    {
        if (type == AccountType)
            return await db.Users.AsNoTracking().Where(row => keys.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.UserName ?? row.HoTen, cancellationToken);

        var ids = keys.Select(key => int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .Where(id => id > 0).ToArray();
        var rows = type switch
        {
            "PhieuNhap" => db.PhieuNhaps.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuNhap }),
            "PhieuXuat" => db.PhieuXuats.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaPhieuXuat }),
            "KiemKe" => db.KiemKes.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaKiemKe }),
            "YeuCauCapPhat" => db.YeuCauCapPhats.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaYeuCau }),
            "SanPham" => db.SanPhams.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaSanPham }),
            "NhaCungCap" => db.NhaCungCaps.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaNhaCungCap }),
            nameof(CatalogKind.Categories) => db.DanhMucs.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaDanhMuc }),
            nameof(CatalogKind.Units) => db.DonViTinhs.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaDonViTinh }),
            nameof(CatalogKind.Warehouses) => db.Khos.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaKho }),
            nameof(CatalogKind.Locations) => db.ViTriKhos.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaViTri }),
            nameof(CatalogKind.Departments) => db.BoPhans.Where(row => ids.Contains(row.Id)).Select(row => new { row.Id, Code = row.MaBoPhan }),
            _ => null
        };
        return rows is null
            ? new Dictionary<string, string>()
            : await rows.ToDictionaryAsync(row => row.Id.ToString(CultureInfo.InvariantCulture), row => row.Code, cancellationToken);
    }

    private static (string Label, string Key, string Icon, string Badge) ActivityKind(string type) => type switch
    {
        "PhieuNhap" => ("Nhập kho", "receipt", "move_to_inbox", "success"),
        "PhieuXuat" => ("Xuất kho", "issue", "outbox", "warning"),
        "KiemKe" => ("Kiểm kê", "audit", "checklist", "info"),
        "YeuCauCapPhat" => ("Cấp phát vật tư", "allocation", "assignment_turned_in", "primary"),
        "SanPham" => ("Sản phẩm", "product", "inventory_2", "primary"),
        "NhaCungCap" => ("Nhà cung cấp", "supplier", "local_shipping", "info"),
        AccountType => ("Tài khoản", "account", "manage_accounts", "secondary"),
        nameof(CatalogKind.Categories) => ("Danh mục", "catalog", "category", "info"),
        nameof(CatalogKind.Units) => ("Đơn vị tính", "catalog", "category", "info"),
        nameof(CatalogKind.Warehouses) => ("Kho", "catalog", "category", "info"),
        nameof(CatalogKind.Locations) => ("Vị trí kho", "catalog", "category", "info"),
        nameof(CatalogKind.Departments) => ("Bộ phận", "catalog", "category", "info"),
        _ => ("Hoạt động khác", "other", "history", "secondary")
    };

    private static string ActionLabel(string action) => action switch
    {
        "ThemMoi" => "Thêm mới",
        "CapNhat" => "Cập nhật",
        "TaoTaiKhoan" => "Tạo tài khoản",
        "CapNhatTaiKhoan" => "Cập nhật tài khoản",
        "DatLaiMatKhau" => "Đặt lại mật khẩu",
        _ => action
    };

    private sealed record ActivityEntry(long Id, string Type, string Code, string Description,
        DateTimeOffset At, string? ActorId, string Status, bool Succeeded);
}
