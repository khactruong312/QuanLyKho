using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Báo cáo nhập–xuất–tồn. Trang web, bản in và Excel dùng chung kết quả của <see cref="GetAsync"/>.</summary>
public sealed class StockReportService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    public const int PageSize = 50;

    public async Task<StockReport> GetAsync(StockReportFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var (from, to) = Period(filter, today);
        var start = CatalogOperations.VietnamStart(from);
        var end = CatalogOperations.VietnamStart(to == DateOnly.MaxValue ? to : to.AddDays(1));
        var (warehouse, category) = (filter.WarehouseId, filter.CategoryId);
        var search = filter.Search = CatalogOperations.Clean(filter.Search);

        var products = db.SanPhams.AsNoTracking();
        if (category.HasValue) products = products.Where(row => row.DanhMucId == category);
        if (search is not null) products = products.Where(row => row.MaSanPham.Contains(search) || row.TenSanPham.Contains(search) || (row.Barcode != null && row.Barcode.Contains(search)));
        var history = db.LichSuKhos.AsNoTracking();
        var stocks = db.TonKhos.AsNoTracking();
        if (warehouse.HasValue)
        {
            history = history.Where(row => row.ViTriKho.KhoId == warehouse);
            stocks = stocks.Where(row => row.ViTriKho.KhoId == warehouse);
        }

        // Một câu lệnh tính mọi cột, nên tồn đầu, phát sinh và tồn cuối luôn lấy từ cùng lần đọc.
        var sums = await history.Where(row => products.Any(product => product.Id == row.SanPhamId)).GroupBy(row => row.SanPhamId).Select(group => new
        {
            ProductId = group.Key,
            OpeningQuantity = group.Sum(row => row.NgayTao < start ? row.SoLuongBienDong : 0m),
            OpeningValue = group.Sum(row => row.NgayTao < start ? row.GiaTriBienDong : 0m),
            // Hủy phiếu đã xác nhận tính vào đúng cột của phiếu (số âm), để cột Nhập/Xuất là lượng thực nhập/xuất.
            ReceivedQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho) ? row.SoLuongBienDong : 0m),
            ReceivedValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho) ? row.GiaTriBienDong : 0m),
            IssuedQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho) ? -row.SoLuongBienDong : 0m),
            IssuedValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho) ? -row.GiaTriBienDong : 0m),
            TransferredQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.ChuyenDi || row.LoaiBienDong == LoaiBienDongKho.ChuyenDen) ? row.SoLuongBienDong : 0m),
            TransferredValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.ChuyenDi || row.LoaiBienDong == LoaiBienDongKho.ChuyenDen) ? row.GiaTriBienDong : 0m),
            AdjustedQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && row.LoaiBienDong == LoaiBienDongKho.KiemKe ? row.SoLuongBienDong : 0m),
            AdjustedValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && row.LoaiBienDong == LoaiBienDongKho.KiemKe ? row.GiaTriBienDong : 0m),
            // Trả hàng có cột riêng; hủy phiếu trả tính vào đúng cột đó (số âm), giống hủy phiếu nhập/xuất.
            DepartmentReturnedQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.TraLaiTuBoPhan || row.LoaiBienDong == LoaiBienDongKho.HuyTraLaiTuBoPhan) ? row.SoLuongBienDong : 0m),
            DepartmentReturnedValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.TraLaiTuBoPhan || row.LoaiBienDong == LoaiBienDongKho.HuyTraLaiTuBoPhan) ? row.GiaTriBienDong : 0m),
            SupplierReturnedQuantity = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.TraNhaCungCap || row.LoaiBienDong == LoaiBienDongKho.HuyTraNhaCungCap) ? -row.SoLuongBienDong : 0m),
            SupplierReturnedValue = group.Sum(row => row.NgayTao >= start && row.NgayTao < end && (row.LoaiBienDong == LoaiBienDongKho.TraNhaCungCap || row.LoaiBienDong == LoaiBienDongKho.HuyTraNhaCungCap) ? -row.GiaTriBienDong : 0m),
            // Đếm riêng: thừa 2 rồi thiếu 2 có tổng bằng 0 nhưng vẫn là có thay đổi.
            Movements = group.Sum(row => row.NgayTao >= start && row.NgayTao < end ? 1 : 0),
            HistoryQuantity = group.Sum(row => row.SoLuongBienDong)
        }).ToDictionaryAsync(row => row.ProductId, ct);
        var current = await stocks.Where(row => products.Any(product => product.Id == row.SanPhamId)).GroupBy(row => row.SanPhamId)
            .Select(group => new { group.Key, Quantity = group.Sum(row => row.SoLuong) }).ToDictionaryAsync(row => row.Key, row => row.Quantity, ct);
        var items = await products.OrderBy(row => row.MaSanPham).ThenBy(row => row.Id)
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, Category = row.DanhMuc.TenDanhMuc, Unit = row.DonViTinh.TenDonViTinh }).ToListAsync(ct);

        var rows = new List<StockReportRow>();
        var mismatches = new List<ChoiceItem>();
        foreach (var item in items)
        {
            var sum = sums.GetValueOrDefault(item.Id);
            if ((sum?.HistoryQuantity ?? 0) != current.GetValueOrDefault(item.Id)) mismatches.Add(new(item.Id, item.MaSanPham));
            if (!filter.ShowEmpty && (sum is null || (sum.Movements == 0 && sum.OpeningQuantity == 0))) continue;
            rows.Add(new()
            {
                ProductId = item.Id, Code = item.MaSanPham, Name = item.TenSanPham, Category = item.Category, Unit = item.Unit,
                Opening = new(sum?.OpeningQuantity ?? 0, sum?.OpeningValue ?? 0), Received = new(sum?.ReceivedQuantity ?? 0, sum?.ReceivedValue ?? 0),
                Issued = new(sum?.IssuedQuantity ?? 0, sum?.IssuedValue ?? 0), Adjusted = new(sum?.AdjustedQuantity ?? 0, sum?.AdjustedValue ?? 0),
                Transferred = new(sum?.TransferredQuantity ?? 0, sum?.TransferredValue ?? 0),
                DepartmentReturned = new(sum?.DepartmentReturnedQuantity ?? 0, sum?.DepartmentReturnedValue ?? 0),
                SupplierReturned = new(sum?.SupplierReturnedQuantity ?? 0, sum?.SupplierReturnedValue ?? 0)
            });
        }
        var warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct);
        var categories = await db.DanhMucs.AsNoTracking().OrderBy(row => row.MaDanhMuc).Select(row => new ChoiceItem(row.Id, row.TenDanhMuc)).ToListAsync(ct);
        var page = Math.Clamp(filter.Page, 1, Math.Max(1, (rows.Count + PageSize - 1) / PageSize));
        return new()
        {
            Filter = filter, From = from, To = to, Today = today, Rows = rows, Mismatches = mismatches, Warehouses = warehouses, Categories = categories,
            Warehouse = warehouses.FirstOrDefault(row => row.Id == warehouse)?.Name, Category = categories.FirstOrDefault(row => row.Id == category)?.Name,
            Totals = new(rows.Sum(row => row.Opening.Value), rows.Sum(row => row.Received.Value), rows.Sum(row => row.Issued.Value),
                rows.Sum(row => row.Adjusted.Value), rows.Sum(row => row.Transferred.Value), rows.Sum(row => row.Closing.Value),
                rows.Sum(row => row.DepartmentReturned.Value), rows.Sum(row => row.SupplierReturned.Value)),
            Results = new() { Page = page, PageSize = PageSize, TotalCount = rows.Count, Items = rows.Skip((page - 1) * PageSize).Take(PageSize).ToList() }
        };
    }

    // Chỉ nhập một ngày thì tự điền ngày còn lại, luôn bảo đảm từ ngày ≤ đến ngày.
    private static (DateOnly From, DateOnly To) Period(StockReportFilter filter, DateOnly today)
    {
        var to = filter.To ?? (filter.From > today ? filter.From.Value : today);
        return (filter.From ?? new DateOnly(to.Year, to.Month, 1), to);
    }
}
