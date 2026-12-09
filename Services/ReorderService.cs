using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Danh sách hàng cần đặt thêm, tính từ tồn hiện tại, yêu cầu đã duyệt chờ xuất và phiếu nhập nháp. Chỉ đọc.</summary>
public sealed class ReorderService(ApplicationDbContext db, CatalogOperations operations)
{
    public const int PageSize = 50;

    public async Task<ReorderList> ListAsync(ReorderFilter filter, CancellationToken ct)
    {
        var rows = await RowsAsync(filter, ct);
        var page = Math.Clamp(filter.Page, 1, Math.Max(1, (int)Math.Ceiling(rows.Count / (double)PageSize)));
        filter.Page = page;
        return new()
        {
            Filter = filter,
            Categories = await db.DanhMucs.AsNoTracking().OrderBy(row => row.TenDanhMuc).Select(row => new ChoiceItem(row.Id, row.TenDanhMuc)).ToListAsync(ct),
            Suppliers = await db.NhaCungCaps.AsNoTracking().OrderBy(row => row.TenNhaCungCap).Select(row => new ChoiceItem(row.Id, row.TenNhaCungCap)).ToListAsync(ct),
            Results = new() { Page = page, PageSize = PageSize, TotalCount = rows.Count, Items = rows.Skip((page - 1) * PageSize).Take(PageSize).ToList() },
            EstimatedTotal = rows.Sum(row => row.EstimatedCost ?? 0),
            MissingPrice = rows.Count(row => row.Suggested > 0 && row.EstimatedCost is null),
            MissingSupplier = rows.Count(row => row.SupplierId is null)
        };
    }

    /// <summary>Mọi dòng theo bộ lọc (không phân trang), để xuất Excel gửi bộ phận mua hàng.</summary>
    public Task<List<ReorderRow>> ExportAsync(ReorderFilter filter, CancellationToken ct) => RowsAsync(filter, ct);

    private async Task<List<ReorderRow>> RowsAsync(ReorderFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var search = filter.Search = CatalogOperations.Clean(filter.Search);
        var products = db.SanPhams.AsNoTracking().Where(row => row.DangHoatDong && (row.TonKhoToiThieu > 0 || row.DiemDatHangLai > 0));
        if (search is not null) products = products.Where(row => row.MaSanPham.Contains(search) || row.TenSanPham.Contains(search) || (row.Barcode != null && row.Barcode.Contains(search)));
        if (filter.CategoryId is { } category) products = products.Where(row => row.DanhMucId == category);
        var candidates = await products.Select(row => new
        {
            row.Id, row.MaSanPham, row.TenSanPham, Category = row.DanhMuc.TenDanhMuc, Unit = row.DonViTinh.TenDonViTinh,
            row.TonKhoToiThieu, row.DiemDatHangLai, row.TonKhoToiDa, row.GiaNhap, row.NhaCungCapId,
            Supplier = row.NhaCungCap != null ? row.NhaCungCap.TenNhaCungCap : null,
            Stock = row.TonKhos.Sum(stock => stock.SoLuong)
        }).ToListAsync(ct);
        if (candidates.Count == 0) return [];
        var ids = candidates.Select(row => row.Id).ToList();

        var reserved = await db.ChiTietYeuCaus.AsNoTracking()
            .Where(line => ids.Contains(line.SanPhamId) && line.SoLuongDuyet > line.SoLuongDaCap
                && (line.YeuCauCapPhat.TrangThai == TrangThaiYeuCau.DaDuyet || line.YeuCauCapPhat.TrangThai == TrangThaiYeuCau.DangCapPhat))
            .GroupBy(line => line.SanPhamId).Select(group => new { group.Key, Quantity = group.Sum(line => line.SoLuongDuyet - line.SoLuongDaCap) })
            .ToDictionaryAsync(row => row.Key, row => row.Quantity, ct);
        var incoming = await db.ChiTietPhieuNhaps.AsNoTracking()
            .Where(line => ids.Contains(line.SanPhamId) && line.PhieuNhap.TrangThai == TrangThaiChungTu.Nhap)
            .GroupBy(line => line.SanPhamId).Select(group => new { group.Key, Quantity = group.Sum(line => line.SoLuong) })
            .ToDictionaryAsync(row => row.Key, row => row.Quantity, ct);
        // Lần nhập gần nhất của mỗi sản phẩm: giá và nhà cung cấp dùng khi sản phẩm chưa có nhà cung cấp ưu tiên.
        var recent = (await db.ChiTietPhieuNhaps.AsNoTracking()
            .Where(line => ids.Contains(line.SanPhamId) && line.PhieuNhap.TrangThai == TrangThaiChungTu.DaXacNhan)
            .Select(line => new { line.Id, line.SanPhamId, line.DonGia, line.PhieuNhap.NhaCungCapId, Supplier = line.PhieuNhap.NhaCungCap.TenNhaCungCap, line.PhieuNhap.NgayXacNhan })
            .ToListAsync(ct))
            .GroupBy(line => line.SanPhamId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(line => line.NgayXacNhan).ThenByDescending(line => line.Id).First());

        var rows = new List<ReorderRow>();
        foreach (var product in candidates)
        {
            var reservedQuantity = reserved.GetValueOrDefault(product.Id);
            var incomingQuantity = incoming.GetValueOrDefault(product.Id);
            var projected = product.Stock - reservedQuantity + incomingQuantity;
            var point = product.DiemDatHangLai is > 0 ? product.DiemDatHangLai.Value : 0m;
            if (!((point > 0 && projected <= point) || projected < product.TonKhoToiThieu)) continue;
            var threshold = Math.Max(point, product.TonKhoToiThieu);
            var noMaximum = product.TonKhoToiDa is not { } max || max <= threshold;
            var target = noMaximum ? threshold : product.TonKhoToiDa!.Value;
            var suggested = Math.Max(0, target - projected);
            var last = recent.GetValueOrDefault(product.Id);
            (int? Id, string? Name, string? Source) supplier = product.NhaCungCapId is { } preferred
                ? (preferred, product.Supplier, "Nhà cung cấp ưu tiên")
                : last is not null ? (last.NhaCungCapId, last.Supplier, "Lần nhập gần nhất") : (null, null, null);
            decimal? price = last?.DonGia ?? (product.GiaNhap > 0 ? product.GiaNhap : null);
            rows.Add(new ReorderRow
            {
                ProductId = product.Id, Code = product.MaSanPham, Name = product.TenSanPham, Category = product.Category, Unit = product.Unit,
                Stock = product.Stock, Reserved = reservedQuantity, Incoming = incomingQuantity, Minimum = product.TonKhoToiThieu,
                ReorderPoint = product.DiemDatHangLai, Maximum = product.TonKhoToiDa, Threshold = threshold, Suggested = suggested, NoMaximum = noMaximum,
                SupplierId = supplier.Id, Supplier = supplier.Name, SupplierSource = supplier.Source,
                Price = price, PriceSource = price is null ? null : last is not null ? "Giá lần nhập gần nhất" : "Giá tham khảo của sản phẩm",
                LastReceiptAt = last?.NgayXacNhan,
                EstimatedCost = price is { } value && suggested > 0 ? InventoryValuation.Money(suggested, value) : null
            });
        }
        if (filter.SupplierId is { } supplierFilter) rows = rows.Where(row => row.SupplierId == supplierFilter).ToList();
        // Thiếu nhiều nhất (so với mức đặt hàng) lên đầu.
        return rows.OrderBy(row => row.Projected / row.Threshold).ThenBy(row => row.Code, StringComparer.Ordinal).ToList();
    }
}
