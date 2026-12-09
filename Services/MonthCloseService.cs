using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Chốt sổ tháng. Mọi thay đổi tồn lấy giờ máy chủ lúc xác nhận, nên số liệu tháng đã qua vốn không đổi qua web; bản chốt lưu lại
/// số liệu nhập–xuất–tồn từng sản phẩm × kho của tháng làm bằng chứng, và đối chiếu lại mỗi khi xem: lệch chỉ khi có người sửa thẳng
/// database. Sau khi chốt, <see cref="ApplicationDbContext"/> từ chối ghi thay đổi tồn có thời điểm trong tháng đã chốt (đồng hồ máy chủ bị chỉnh lùi).
/// </summary>
public sealed class MonthCloseService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    public const string AuditType = "ChotSoThang";
    public const int ListMonths = 12;
    private const int MaxExamples = 5;
    private static readonly DateOnly FirstMonth = new(2000, 1, 1);

    public static string Key(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static string Label(DateOnly month) => month.ToString("MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>Đọc tháng dạng yyyy-MM (từ 01/2000).</summary>
    public static bool TryMonth(string? text, out DateOnly month)
    {
        month = default;
        return text is { Length: 7 } && DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out month) && month >= FirstMonth;
    }

    public async Task<MonthCloseList> ListAsync(CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.CloseMonths, ct);
        var thisMonth = ThisMonth();
        var closes = await Closes().ToListAsync(ct);
        // 12 tháng gần nhất (kể cả tháng đang diễn ra), cộng mọi tháng đã chốt cũ hơn.
        var months = Enumerable.Range(0, ListMonths).Select(back => thisMonth.AddMonths(-back)).Union(closes.Select(row => row.Month)).OrderByDescending(month => month).ToList();
        var items = new List<MonthCloseItem>();
        foreach (var month in months)
        {
            var closed = closes.FirstOrDefault(row => row.Month == month);
            items.Add(closed is null
                ? new() { Month = month, Ended = month < thisMonth }
                : new()
                {
                    Month = month, Ended = true, Closed = true, ClosedBy = closed.ClosedBy, ClosedAt = closed.ClosedAt, Rows = closed.Rows,
                    Received = closed.Received, Issued = closed.Issued, Closing = closed.Closing, Check = Compare(Read(closed.Data), await ComputeAsync(month, ct))
                });
        }
        return new() { Months = items, ThisMonth = thisMonth };
    }

    public async Task<MonthCloseDetails?> DetailsAsync(DateOnly month, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.CloseMonths, ct);
        var closed = await Closes(month).SingleOrDefaultAsync(ct);
        if (closed is null) return null;
        var rows = Read(closed.Data);
        return new() { Month = month, ClosedBy = closed.ClosedBy, ClosedAt = closed.ClosedAt, Rows = rows, Check = Compare(rows, await ComputeAsync(month, ct)) };
    }

    /// <summary>Tháng đã chốt thì trả người chốt, lúc chốt và kết quả đối chiếu; chưa chốt thì null. Cho Admin và Thủ kho (trang báo cáo).</summary>
    public async Task<MonthCloseStatus?> StatusAsync(DateOnly month, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var closed = await Closes(month).SingleOrDefaultAsync(ct);
        return closed is null ? null : new(month, closed.ClosedBy, closed.ClosedAt, Compare(Read(closed.Data), await ComputeAsync(month, ct)));
    }

    public Task<CatalogResult> CloseAsync(string? text, CancellationToken ct) => operations.WriteAsync(AppPolicies.CloseMonths, async actor =>
    {
        if (!TryMonth(text, out var month)) throw new CatalogInputException("Tháng không hợp lệ.");
        if (month >= ThisMonth()) throw new CatalogInputException($"Tháng {Label(month)} chưa kết thúc. Chỉ chốt được tháng đã qua.");
        if (await db.ChotSoThangs.AnyAsync(row => row.Thang == month, ct)) throw new CatalogInputException($"Tháng {Label(month)} đã chốt sổ rồi.");
        var rows = await ComputeAsync(month, ct);
        var close = new ChotSoThang
        {
            Thang = month, NguoiChotId = actor, NgayTao = clock.GetUtcNow(), SoLieu = JsonSerializer.Serialize(rows), SoDong = rows.Count,
            GiaTriNhap = rows.Sum(row => row.ReceivedValue), GiaTriXuat = rows.Sum(row => row.IssuedValue), GiaTriTonCuoi = rows.Sum(row => row.ClosingValue)
        };
        db.ChotSoThangs.Add(close);
        await db.SaveChangesAsync(ct);
        Audit(actor, month, "Chốt sổ tháng", new { Thang = Label(month), close.SoDong, close.GiaTriNhap, close.GiaTriXuat, close.GiaTriTonCuoi });
        return close.Id;
    }, ct);

    /// <summary>Mở lại sổ: xóa bản chốt (nhật ký giữ lại số liệu tổng và lý do). Dùng khi cần chốt lại sau khi đã xử lý chênh lệch.</summary>
    public Task<CatalogResult> ReopenAsync(string? text, string? reason, CancellationToken ct) => operations.WriteAsync(AppPolicies.CloseMonths, async actor =>
    {
        if (!TryMonth(text, out var month)) throw new CatalogInputException("Tháng không hợp lệ.", notFound: true);
        var why = CatalogOperations.Clean(reason) ?? throw new CatalogInputException("Hãy ghi lý do mở lại sổ.");
        if (why.Length > 500) throw new CatalogInputException("Lý do tối đa 500 ký tự.");
        var close = await db.ChotSoThangs.SingleOrDefaultAsync(row => row.Thang == month, ct)
            ?? throw new CatalogInputException($"Tháng {Label(month)} chưa chốt sổ.", notFound: true);
        db.ChotSoThangs.Remove(close);
        Audit(actor, month, "Mở lại sổ tháng", new { Thang = Label(month), LyDo = why, close.SoDong, close.GiaTriNhap, close.GiaTriXuat, close.GiaTriTonCuoi, ChotLuc = close.NgayTao, close.NguoiChotId });
        return close.Id;
    }, ct);

    private DateOnly ThisMonth()
    {
        var now = clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7));
        return new(now.Year, now.Month, 1);
    }

    private sealed record Closed(DateOnly Month, string ClosedBy, DateTimeOffset ClosedAt, int Rows, decimal Received, decimal Issued, decimal Closing, string Data);

    /// <summary>Lọc tháng trước khi dựng <see cref="Closed"/>: EF không dịch được điều kiện đặt trên record đã dựng.</summary>
    private IQueryable<Closed> Closes(DateOnly? month = null)
        => from close in db.ChotSoThangs.AsNoTracking().Where(row => month == null || row.Thang == month)
           join user in db.Users.AsNoTracking() on close.NguoiChotId equals user.Id
           select new Closed(close.Thang, user.HoTen, close.NgayTao, close.SoDong, close.GiaTriNhap, close.GiaTriXuat, close.GiaTriTonCuoi, close.SoLieu);

    private static List<MonthCloseRow> Read(string data) => JsonSerializer.Deserialize<List<MonthCloseRow>>(data) ?? [];

    /// <summary>Số liệu tháng tính lại từ lịch sử kho, cùng cách tính với báo cáo nhập–xuất–tồn, mỗi sản phẩm × kho một dòng.</summary>
    private async Task<List<MonthCloseRow>> ComputeAsync(DateOnly month, CancellationToken ct)
    {
        var (start, end) = (CatalogOperations.VietnamStart(month), CatalogOperations.VietnamStart(month.AddMonths(1)));
        var sums = await db.LichSuKhos.AsNoTracking().Where(row => row.NgayTao < end).GroupBy(row => new { row.SanPhamId, row.ViTriKho.KhoId }).Select(group => new
        {
            group.Key.SanPhamId, group.Key.KhoId,
            ClosingQuantity = group.Sum(row => row.SoLuongBienDong), ClosingValue = group.Sum(row => row.GiaTriBienDong),
            ReceivedQuantity = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho) ? row.SoLuongBienDong : 0m),
            ReceivedValue = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.NhapKho || row.LoaiBienDong == LoaiBienDongKho.HuyNhapKho) ? row.GiaTriBienDong : 0m),
            IssuedQuantity = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho) ? -row.SoLuongBienDong : 0m),
            IssuedValue = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.XuatKho || row.LoaiBienDong == LoaiBienDongKho.HuyXuatKho) ? -row.GiaTriBienDong : 0m),
            AdjustedQuantity = group.Sum(row => row.NgayTao >= start && row.LoaiBienDong == LoaiBienDongKho.KiemKe ? row.SoLuongBienDong : 0m),
            AdjustedValue = group.Sum(row => row.NgayTao >= start && row.LoaiBienDong == LoaiBienDongKho.KiemKe ? row.GiaTriBienDong : 0m),
            TransferredQuantity = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.ChuyenDi || row.LoaiBienDong == LoaiBienDongKho.ChuyenDen) ? row.SoLuongBienDong : 0m),
            TransferredValue = group.Sum(row => row.NgayTao >= start && (row.LoaiBienDong == LoaiBienDongKho.ChuyenDi || row.LoaiBienDong == LoaiBienDongKho.ChuyenDen) ? row.GiaTriBienDong : 0m)
        }).ToListAsync(ct);
        sums = sums.Where(row => row.ClosingQuantity != 0 || row.ClosingValue != 0 || row.ReceivedQuantity != 0 || row.ReceivedValue != 0 || row.IssuedQuantity != 0
            || row.IssuedValue != 0 || row.AdjustedQuantity != 0 || row.AdjustedValue != 0 || row.TransferredQuantity != 0 || row.TransferredValue != 0).ToList();
        var productIds = sums.Select(row => row.SanPhamId).Distinct().ToList();
        var warehouseIds = sums.Select(row => row.KhoId).Distinct().ToList();
        var products = await db.SanPhams.AsNoTracking().Where(row => productIds.Contains(row.Id))
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, Unit = row.DonViTinh.TenDonViTinh }).ToDictionaryAsync(row => row.Id, ct);
        var warehouses = await db.Khos.AsNoTracking().Where(row => warehouseIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.MaKho, ct);
        return sums.Select(row =>
        {
            var product = products[row.SanPhamId];
            return new MonthCloseRow(row.SanPhamId, product.MaSanPham, product.TenSanPham, product.Unit, row.KhoId, warehouses[row.KhoId],
                row.ClosingQuantity - row.ReceivedQuantity + row.IssuedQuantity - row.AdjustedQuantity - row.TransferredQuantity,
                row.ClosingValue - row.ReceivedValue + row.IssuedValue - row.AdjustedValue - row.TransferredValue,
                row.ReceivedQuantity, row.ReceivedValue, row.IssuedQuantity, row.IssuedValue, row.AdjustedQuantity, row.AdjustedValue,
                row.TransferredQuantity, row.TransferredValue, row.ClosingQuantity, row.ClosingValue);
        }).OrderBy(row => row.Code, StringComparer.Ordinal).ThenBy(row => row.Warehouse, StringComparer.Ordinal).ToList();
    }

    /// <summary>So từng sản phẩm × kho: phát sinh trong tháng và tồn cuối (tồn đầu suy ra từ hai số này). Thiếu hoặc thừa dòng cũng là lệch.</summary>
    private static MonthCloseCheck Compare(IReadOnlyList<MonthCloseRow> saved, IReadOnlyList<MonthCloseRow> current)
    {
        static (decimal, decimal, decimal, decimal, decimal, decimal, decimal, decimal, decimal, decimal) Numbers(MonthCloseRow row)
            => (row.ReceivedQuantity, row.ReceivedValue, row.IssuedQuantity, row.IssuedValue, row.AdjustedQuantity, row.AdjustedValue,
                row.TransferredQuantity, row.TransferredValue, row.ClosingQuantity, row.ClosingValue);
        var before = saved.ToDictionary(row => (row.ProductId, row.WarehouseId));
        var now = current.ToDictionary(row => (row.ProductId, row.WarehouseId));
        var different = before.Keys.Union(now.Keys)
            .Where(key => !before.TryGetValue(key, out var old) || !now.TryGetValue(key, out var fresh) || Numbers(old) != Numbers(fresh))
            .Select(key => before.GetValueOrDefault(key) ?? now[key]).Select(row => $"{row.Code} ({row.Warehouse})")
            .Order(StringComparer.Ordinal).ToList();
        return new(different.Count, different.Take(MaxExamples).ToList());
    }

    private void Audit(string actor, DateOnly month, string action, object data)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action,
            LoaiDoiTuong = AuditType, KhoaDoiTuong = Key(month), ThanhCong = true, DuLieuThayDoi = JsonSerializer.Serialize(data) });
}
