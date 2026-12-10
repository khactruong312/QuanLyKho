using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Thẻ kho: chỉ đọc lịch sử biến động của một sản phẩm.</summary>
/// <remarks>
/// LichSuKho.SoLuongSau là tồn của riêng một vị trí, không dùng được khi xem nhiều vị trí.
/// Vì vậy tồn sau mỗi dòng được cộng dồn từ biến động trong phạm vi đang xem.
/// </remarks>
public sealed class StockCardService(ApplicationDbContext db, CatalogOperations operations)
{
    public const int MaxExportRows = 20_000;

    public async Task<StockCardPage?> PageAsync(StockCardFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        await NormalizeAsync(filter, ct);
        var products = await db.SanPhams.AsNoTracking().OrderBy(row => row.MaSanPham)
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, row.DangHoatDong }).ToListAsync(ct);
        var locations = await db.ViTriKhos.AsNoTracking().OrderBy(row => row.Kho.MaKho).ThenBy(row => row.MaViTri)
            .Select(row => new { row.Id, row.KhoId, row.MaViTri, row.Kho.TenKho }).ToListAsync(ct);
        var page = new StockCardPage
        {
            Filter = filter,
            Products = products.Select(row => new ChoiceItem(row.Id, $"{row.MaSanPham} — {row.TenSanPham}{(row.DangHoatDong ? "" : " (ngừng sử dụng)")}")).ToList(),
            Warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct),
            Locations = locations.Select(row => new WarehouseLocationChoice(row.Id, row.KhoId, $"{row.MaViTri} ({row.TenKho})")).ToList()
        };
        if (filter.ProductId is not { } productId) return page;
        var product = await ProductAsync(productId, ct);
        if (product is null) return null;

        var scope = Scope(filter);
        var rows = Period(scope, filter);
        if (filter.Type is { } type) rows = rows.Where(row => row.LoaiBienDong == type);
        var results = await CatalogOperations.PageAsync(rows.OrderBy(row => row.NgayTao).ThenBy(row => row.Id).Select(row => row.Id), filter.Page, ct);
        var ids = results.Items.ToArray();
        // Cộng cả các dòng trước kỳ và các dòng bị ẩn do lọc loại, nên tồn sau luôn đúng ở mọi trang.
        var balances = await scope.Where(row => ids.Contains(row.Id)).Select(row => new
        {
            row.Id,
            Quantity = scope.Where(other => other.NgayTao < row.NgayTao || (other.NgayTao == row.NgayTao && other.Id <= row.Id)).Sum(other => other.SoLuongBienDong),
            Value = scope.Where(other => other.NgayTao < row.NgayTao || (other.NgayTao == row.NgayTao && other.Id <= row.Id)).Sum(other => other.GiaTriBienDong)
        }).ToDictionaryAsync(row => row.Id, ct);
        var items = await Rows(scope.Where(row => ids.Contains(row.Id))).ToListAsync(ct);
        foreach (var item in items) (item.Balance, item.ValueBalance) = (balances[item.Id].Quantity, balances[item.Id].Value);

        // Đọc hai tổng trong một câu lệnh để giảm khả năng có phiếu xác nhận xen giữa.
        var totals = await db.SanPhams.Where(row => row.Id == productId).Select(row => new
        {
            Stock = row.TonKhos.Where(stock => (filter.WarehouseId == null || stock.ViTriKho.KhoId == filter.WarehouseId)
                && (filter.LocationId == null || stock.ViTriKhoId == filter.LocationId)).Sum(stock => stock.SoLuong),
            History = scope.Sum(history => history.SoLuongBienDong)
        }).SingleAsync(ct);
        return new()
        {
            Filter = filter, Products = page.Products, Warehouses = page.Warehouses, Locations = page.Locations,
            Product = product, Summary = await SummaryAsync(scope, filter, ct), CurrentStock = totals.Stock, HistoryStock = totals.History,
            Results = new() { Page = results.Page, PageSize = results.PageSize, TotalCount = results.TotalCount, Items = items }
        };
    }

    public async Task<StockCardExport?> ExportAsync(StockCardFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        await NormalizeAsync(filter, ct);
        var product = filter.ProductId is { } productId ? await ProductAsync(productId, ct) : null;
        if (product is null) return null;
        var scope = Scope(filter);
        var opening = await OpeningAsync(scope, filter, ct);
        // Lấy đủ mọi loại để cộng dồn đúng, sau đó mới lọc loại.
        var rows = await Rows(Period(scope, filter)).Take(MaxExportRows + 1).ToListAsync(ct);
        if (rows.Count > MaxExportRows) return new(filter, product, new(), [], true);
        var balance = opening;
        foreach (var row in rows)
        {
            balance += new StockCardAmount(row.Change, row.ValueChange);
            (row.Balance, row.ValueBalance) = (balance.Quantity, balance.Value);
        }
        // Tổng hợp từ chính các dòng đã đọc để tệp luôn khớp với các dòng bên trong.
        var summary = Summarize(opening, rows.GroupBy(row => (row.Type, row.Change > 0))
            .Select(group => (group.Key.Type, group.Key.Item2, new StockCardAmount(group.Sum(row => row.Change), group.Sum(row => row.ValueChange)))));
        return new(filter, product, summary, filter.Type is { } type ? rows.Where(row => row.Type == type).ToList() : rows, false);
    }

    private async Task<StockCardSummary> SummaryAsync(IQueryable<LichSuKho> scope, StockCardFilter filter, CancellationToken ct)
    {
        var groups = await Period(scope, filter).GroupBy(row => new { row.LoaiBienDong, Up = row.SoLuongBienDong > 0 })
            .Select(group => new { group.Key.LoaiBienDong, group.Key.Up, Quantity = group.Sum(row => row.SoLuongBienDong), Value = group.Sum(row => row.GiaTriBienDong) })
            .ToListAsync(ct);
        return Summarize(await OpeningAsync(scope, filter, ct), groups.Select(row => (row.LoaiBienDong, row.Up, new StockCardAmount(row.Quantity, row.Value))));
    }

    private static StockCardSummary Summarize(StockCardAmount opening, IEnumerable<(LoaiBienDongKho Type, bool Up, StockCardAmount Amount)> groups)
    {
        var amounts = groups.ToDictionary(row => (row.Type, row.Up), row => row.Amount);
        StockCardAmount Get(LoaiBienDongKho type, bool up) => amounts.GetValueOrDefault((type, up), StockCardAmount.Zero);
        return new()
        {
            Opening = opening, Received = Get(LoaiBienDongKho.NhapKho, true), Issued = Get(LoaiBienDongKho.XuatKho, false),
            CountUp = Get(LoaiBienDongKho.KiemKe, true), CountDown = Get(LoaiBienDongKho.KiemKe, false),
            TransferIn = Get(LoaiBienDongKho.ChuyenDen, true), TransferOut = Get(LoaiBienDongKho.ChuyenDi, false),
            CancelledIssues = Get(LoaiBienDongKho.HuyXuatKho, true), CancelledReceipts = Get(LoaiBienDongKho.HuyNhapKho, false),
            DepartmentReturns = Get(LoaiBienDongKho.TraLaiTuBoPhan, true), CancelledDepartmentReturns = Get(LoaiBienDongKho.HuyTraLaiTuBoPhan, false),
            SupplierReturns = Get(LoaiBienDongKho.TraNhaCungCap, false), CancelledSupplierReturns = Get(LoaiBienDongKho.HuyTraNhaCungCap, true)
        };
    }

    private static async Task<StockCardAmount> OpeningAsync(IQueryable<LichSuKho> scope, StockCardFilter filter, CancellationToken ct)
    {
        if (filter.From is not { } from) return StockCardAmount.Zero;
        var start = CatalogOperations.VietnamStart(from);
        var total = await scope.Where(row => row.NgayTao < start).GroupBy(_ => 1)
            .Select(group => new { Quantity = group.Sum(row => row.SoLuongBienDong), Value = group.Sum(row => row.GiaTriBienDong) }).SingleOrDefaultAsync(ct);
        return total is null ? StockCardAmount.Zero : new(total.Quantity, total.Value);
    }

    private IQueryable<LichSuKho> Scope(StockCardFilter filter)
    {
        var (product, warehouse, location) = (filter.ProductId, filter.WarehouseId, filter.LocationId);
        var rows = db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == product);
        if (warehouse.HasValue) rows = rows.Where(row => row.ViTriKho.KhoId == warehouse);
        if (location.HasValue) rows = rows.Where(row => row.ViTriKhoId == location);
        return rows;
    }

    private static IQueryable<LichSuKho> Period(IQueryable<LichSuKho> rows, StockCardFilter filter)
    {
        if (filter.From is { } from) { var start = CatalogOperations.VietnamStart(from); rows = rows.Where(row => row.NgayTao >= start); }
        if (filter.To is { } to && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.AddDays(1)); rows = rows.Where(row => row.NgayTao < end); }
        return rows;
    }

    private IQueryable<StockCardRow> Rows(IQueryable<LichSuKho> source)
        => from row in source
            join user in db.Users.AsNoTracking() on row.NguoiThucHienId equals user.Id
            orderby row.NgayTao, row.Id
            select new StockCardRow
            {
                Id = row.Id, At = row.NgayTao, Type = row.LoaiBienDong, Actor = user.HoTen, Reason = row.LyDo,
                Warehouse = row.ViTriKho.Kho.TenKho, Location = row.ViTriKho.MaViTri,
                Change = row.SoLuongBienDong, ValueChange = row.GiaTriBienDong,
                FromRequest = row.ChiTietPhieuXuat != null && row.ChiTietPhieuXuat.PhieuXuat.YeuCauCapPhatId != null,
                // Ràng buộc database bảo đảm mỗi dòng có đúng một chứng từ nguồn.
                DocumentId = row.ChiTietPhieuNhap != null ? row.ChiTietPhieuNhap.PhieuNhapId
                    : row.ChiTietPhieuXuat != null ? row.ChiTietPhieuXuat.PhieuXuatId
                    : row.ChiTietPhieuChuyen != null ? row.ChiTietPhieuChuyen.PhieuChuyenKhoId
                    : row.ChiTietPhieuTra != null ? row.ChiTietPhieuTra.PhieuTraHangId : row.ChiTietKiemKe!.KiemKeId,
                Code = row.ChiTietPhieuNhap != null ? row.ChiTietPhieuNhap.PhieuNhap.MaPhieuNhap
                    : row.ChiTietPhieuXuat != null ? row.ChiTietPhieuXuat.PhieuXuat.MaPhieuXuat
                    : row.ChiTietPhieuChuyen != null ? row.ChiTietPhieuChuyen.PhieuChuyenKho.MaPhieuChuyen
                    : row.ChiTietPhieuTra != null ? row.ChiTietPhieuTra.PhieuTraHang.MaPhieuTra : row.ChiTietKiemKe!.KiemKe.MaKiemKe
            };

    private async Task<StockCardProduct?> ProductAsync(int id, CancellationToken ct)
        => await db.SanPhams.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new StockCardProduct(row.Id, row.MaSanPham, row.TenSanPham, row.DonViTinh.TenDonViTinh)).SingleOrDefaultAsync(ct);

    // Đổi kho mà còn giữ vị trí của kho cũ thì bỏ vị trí, tránh hiện thẻ kho trống gây hiểu nhầm là hết hàng.
    private async Task NormalizeAsync(StockCardFilter filter, CancellationToken ct)
    {
        if (filter.WarehouseId is { } warehouse && filter.LocationId is { } location
            && !await db.ViTriKhos.AnyAsync(row => row.Id == location && row.KhoId == warehouse, ct)) filter.LocationId = null;
    }
}
