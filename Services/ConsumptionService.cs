using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Tiêu hao theo bộ phận: giá trị vật tư mỗi bộ phận nhận qua phiếu xuất, theo tháng (giờ Việt Nam).
/// Tính từ lịch sử kho giống cột Xuất của báo cáo nhập–xuất–tồn: phiếu xuất tính vào tháng xác nhận; phiếu bị hủy sau xác nhận
/// được trừ lại ở tháng hủy, nên số của tháng đã qua không đổi. Giá trị là giá vốn lúc xuất. Hàng bộ phận trả lại được trừ ở tháng trả,
/// theo đúng giá đã xuất. Chỉ đọc.
/// </summary>
public sealed class ConsumptionService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    public const int TrendMonths = 6;

    public async Task<ConsumptionReport> GetAsync(ConsumptionFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var month = filter.Month is { } text && DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var chosen) ? chosen : thisMonth;
        filter.Month = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var months = Enumerable.Range(0, TrendMonths).Select(offset => month.AddMonths(offset - TrendMonths + 1)).ToList();
        var (start, end) = (CatalogOperations.VietnamStart(months[0]), CatalogOperations.VietnamStart(month.AddMonths(1)));

        var history = db.LichSuKhos.AsNoTracking().Where(row => (row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho)
            && row.ChiTietPhieuXuatId != null && row.NgayTao >= start && row.NgayTao < end);
        if (filter.WarehouseId is { } warehouse) history = history.Where(row => row.ViTriKho.KhoId == warehouse);
        if (filter.CategoryId is { } category) history = history.Where(row => row.SanPham.DanhMucId == category);
        if (filter.DepartmentId is { } department) history = history.Where(row => row.ChiTietPhieuXuat!.PhieuXuat.BoPhanId == department);
        var issued = await history.Select(row => new
        {
            DepartmentId = row.ChiTietPhieuXuat!.PhieuXuat.BoPhanId, IssueId = row.ChiTietPhieuXuat.PhieuXuatId, Posted = row.ChiTietPhieuXuat.PhieuXuat.TrangThai == TrangThaiChungTu.DaXacNhan, row.LoaiBienDong, row.SanPhamId, row.NgayTao,
            Quantity = -row.SoLuongBienDong, Value = -row.GiaTriBienDong
        }).ToListAsync(ct);
        // Bộ phận trả lại vật tư thừa: trừ vào tiêu hao của bộ phận trên phiếu xuất gốc, ở tháng trả (hủy phiếu trả thì cộng lại ở tháng hủy).
        var returns = db.LichSuKhos.AsNoTracking().Where(row => (row.LoaiBienDong == LoaiBienDongKho.TraLaiTuBoPhan || row.LoaiBienDong == LoaiBienDongKho.HuyTraLaiTuBoPhan)
            && row.ChiTietPhieuTra!.ChiTietPhieuXuatId != null && row.NgayTao >= start && row.NgayTao < end);
        if (filter.WarehouseId is { } returnWarehouse) returns = returns.Where(row => row.ViTriKho.KhoId == returnWarehouse);
        if (filter.CategoryId is { } returnCategory) returns = returns.Where(row => row.SanPham.DanhMucId == returnCategory);
        if (filter.DepartmentId is { } returnDepartment) returns = returns.Where(row => row.ChiTietPhieuTra!.ChiTietPhieuXuat!.PhieuXuat.BoPhanId == returnDepartment);
        issued.AddRange(await returns.Select(row => new
        {
            DepartmentId = row.ChiTietPhieuTra!.ChiTietPhieuXuat!.PhieuXuat.BoPhanId, IssueId = row.ChiTietPhieuTra.ChiTietPhieuXuat.PhieuXuatId, Posted = false, row.LoaiBienDong, row.SanPhamId, row.NgayTao,
            Quantity = -row.SoLuongBienDong, Value = -row.GiaTriBienDong
        }).ToListAsync(ct));
        var moves = issued.Select(row =>
        {
            var day = row.NgayTao.ToOffset(TimeSpan.FromHours(7));
            return new { row.DepartmentId, row.IssueId, row.Posted, row.LoaiBienDong, row.SanPhamId, row.Quantity, row.Value, Index = months.IndexOf(new DateOnly(day.Year, day.Month, 1)) };
        }).ToList();
        int current = TrendMonths - 1, previous = TrendMonths - 2;

        var departmentIds = moves.Select(row => row.DepartmentId).Distinct().ToList();
        var departments = await db.BoPhans.AsNoTracking().Where(row => departmentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => (row.MaBoPhan, row.TenBoPhan), ct);
        var summary = moves.GroupBy(row => row.DepartmentId).Select(group =>
        {
            var trend = months.Select((_, index) => group.Where(row => row.Index == index).Sum(row => row.Value)).ToList();
            // Số phiếu xuất xác nhận trong tháng và chưa bị hủy.
            var documents = group.Where(row => row.Index == current && row.LoaiBienDong == LoaiBienDongKho.XuatKho && row.Posted).Select(row => row.IssueId).Distinct().Count();
            var (code, name) = departments[group.Key];
            return new ConsumptionDepartment(group.Key, code, name, documents, trend[current], trend[previous], trend);
        }).OrderByDescending(row => row.Value).ThenByDescending(row => row.Previous).ThenBy(row => row.Name, StringComparer.CurrentCulture).ToList();

        var recent = moves.Where(row => row.Index >= previous).ToList();
        var productIds = recent.Select(row => row.SanPhamId).Distinct().ToList();
        var products = await db.SanPhams.AsNoTracking().Where(row => productIds.Contains(row.Id))
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, Category = row.DanhMuc.TenDanhMuc, Unit = row.DonViTinh.TenDonViTinh })
            .ToDictionaryAsync(row => row.Id, ct);
        var order = summary.Select((row, index) => (row.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);
        var lines = recent.GroupBy(row => (row.DepartmentId, row.SanPhamId)).Select(group =>
        {
            var product = products[group.Key.SanPhamId];
            decimal Sum(int index, bool value) => group.Where(row => row.Index == index).Sum(row => value ? row.Value : row.Quantity);
            return new ConsumptionLine(group.Key.DepartmentId, departments[group.Key.DepartmentId].TenBoPhan, product.Id, product.MaSanPham, product.TenSanPham, product.Category, product.Unit,
                Sum(current, false), Sum(current, true), Sum(previous, false), Sum(previous, true));
        }).Where(row => row.Quantity != 0 || row.Value != 0 || row.PreviousQuantity != 0 || row.PreviousValue != 0)
            .OrderBy(row => order[row.DepartmentId]).ThenByDescending(row => row.Value).ThenBy(row => row.Code, StringComparer.Ordinal).ToList();

        var warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.MaKho + " — " + EF.Functions.Collate(row.TenKho, "Vietnamese_100_CI_AS"))).ToListAsync(ct);
        var departmentChoices = await db.BoPhans.AsNoTracking().OrderBy(row => row.TenBoPhan).Select(row => new ChoiceItem(row.Id, row.TenBoPhan)).ToListAsync(ct);
        var categories = await db.DanhMucs.AsNoTracking().OrderBy(row => row.TenDanhMuc).Select(row => new ChoiceItem(row.Id, row.TenDanhMuc)).ToListAsync(ct);
        return new()
        {
            Filter = filter, Month = month, ThisMonth = thisMonth, Months = months, Departments = summary, Lines = lines,
            Warehouses = warehouses, DepartmentChoices = departmentChoices, Categories = categories,
            Warehouse = warehouses.FirstOrDefault(row => row.Id == filter.WarehouseId)?.Name,
            Department = departmentChoices.FirstOrDefault(row => row.Id == filter.DepartmentId)?.Name,
            Category = categories.FirstOrDefault(row => row.Id == filter.CategoryId)?.Name
        };
    }
}
