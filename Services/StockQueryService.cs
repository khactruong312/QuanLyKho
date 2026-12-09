using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class StockQueryService(ApplicationDbContext db, CatalogOperations operations)
{
    public async Task<StockList> ListAsync(string? search, int? warehouseId, int? locationId, bool lowOnly, int page, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        search = CatalogOperations.Clean(search);
        var rows = Filter(Rows(warehouseId, locationId), search, lowOnly);
        return new() { Search = search, WarehouseId = warehouseId, LocationId = locationId, LowOnly = lowOnly,
            Warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct),
            Locations = await db.ViTriKhos.AsNoTracking().OrderBy(row => row.KhoId).ThenBy(row => row.MaViTri)
                .Select(row => new WarehouseLocationChoice(row.Id, row.KhoId, row.Kho.MaKho + " / " + row.MaViTri)).ToListAsync(ct),
            Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Barcode != null && row.Barcode == search).ThenBy(row => row.Code), page, ct) };
    }
    /// <summary>Mọi sản phẩm theo đúng bộ lọc của trang Tồn kho (không phân trang), để xuất Excel.</summary>
    public async Task<StockExport> ExportAsync(string? search, int? warehouseId, int? locationId, bool lowOnly, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        search = CatalogOperations.Clean(search);
        var rows = await CatalogOperations.ExportRowsAsync(Filter(Rows(warehouseId, locationId), search, lowOnly).OrderBy(row => row.Code), ct);
        var warehouse = warehouseId is { } kho ? await db.Khos.AsNoTracking().Where(row => row.Id == kho).Select(row => row.TenKho).SingleOrDefaultAsync(ct) : null;
        var location = locationId is { } shelf ? await db.ViTriKhos.AsNoTracking().Where(row => row.Id == shelf).Select(row => row.Kho.MaKho + " / " + row.MaViTri).SingleOrDefaultAsync(ct) : null;
        return new(rows, warehouse, location);
    }
    private static IQueryable<StockRow> Filter(IQueryable<StockRow> rows, string? search, bool lowOnly)
    {
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.Name.Contains(search)
            || (row.Barcode != null && row.Barcode.Contains(search)));
        return lowOnly ? rows.Where(row => row.Active && row.Quantity < row.Minimum) : rows;
    }
    public async Task<StockDetails?> DetailsAsync(int productId, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var product = await Rows(null, null).SingleOrDefaultAsync(row => row.ProductId == productId, ct);
        if (product is null) return null;
        return new() { Product = product, Positions = await db.TonKhos.AsNoTracking().Where(row => row.SanPhamId == productId)
            .OrderBy(row => row.ViTriKho.KhoId).ThenBy(row => row.ViTriKho.MaViTri)
            .Select(row => new StockPositionRow(row.ViTriKho.Kho.TenKho, row.ViTriKho.TenViTri, row.SoLuong, row.DonGiaBinhQuan, row.GiaTriTon)).ToListAsync(ct) };
    }
    private IQueryable<StockRow> Rows(int? warehouseId, int? locationId) => db.SanPhams.AsNoTracking().Select(row => new StockRow
    {
        ProductId = row.Id, Code = row.MaSanPham, Name = row.TenSanPham, Barcode = row.Barcode, Unit = row.DonViTinh.TenDonViTinh, Category = row.DanhMuc.TenDanhMuc,
        Minimum = row.TonKhoToiThieu, Active = row.DangHoatDong,
        Quantity = row.TonKhos.Where(stock => (!warehouseId.HasValue || stock.ViTriKho.KhoId == warehouseId) && (!locationId.HasValue || stock.ViTriKhoId == locationId)).Sum(stock => stock.SoLuong),
        Value = row.TonKhos.Where(stock => (!warehouseId.HasValue || stock.ViTriKho.KhoId == warehouseId) && (!locationId.HasValue || stock.ViTriKhoId == locationId)).Sum(stock => stock.GiaTriTon)
    });
}
