using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class ProductCatalogService(ApplicationDbContext db, CatalogOperations operations, ProductImageStore images,
    ILogger<ProductCatalogService> logger)
{
    public async Task<ProductListViewModel> ListAsync(string? search, int? categoryId, int? supplierId, bool? active, bool lowOnly, int page, CancellationToken ct,
        int? warehouseId = null, ProductStockFilter? stock = null, int pageSize = 20)
    {
        var actor = await operations.DemandAsync(AppPolicies.ViewProducts, ct);
        var canManage = await CanManageAsync(actor, ct);
        search = CleanSearch(search);
        stock ??= lowOnly ? ProductStockFilter.Low : null;
        if (!ProductListViewModel.PageSizes.Contains(pageSize)) pageSize = 20;
        var query = Filter(Rows(canManage, warehouseId), search, categoryId, supplierId, active, warehouseId, stock);
        var allProducts = Rows(canManage);
        var results = await CatalogOperations.PageAsync(Sort(query, search), page, ct, pageSize);
        var ids = results.Items.Select(row => row.Id).ToArray();
        var positions = await db.TonKhos.AsNoTracking().Where(row => ids.Contains(row.SanPhamId) && row.SoLuong > 0m)
            .OrderBy(row => row.ViTriKho.Kho.MaKho).ThenBy(row => row.ViTriKho.MaViTri)
            .Select(row => new ProductPosition(row.SanPhamId, row.ViTriKho.Kho.MaKho, row.ViTriKho.MaViTri, row.SoLuong)).ToListAsync(ct);
        return new()
        {
            Search = search, CategoryId = categoryId, SupplierId = supplierId, Active = active, CanManage = canManage,
            LowOnly = stock == ProductStockFilter.Low, Stock = stock, WarehouseId = warehouseId,
            Positions = positions.ToLookup(row => row.ProductId),
            ProductsWithBarcode = await allProducts.CountAsync(row => row.Barcode != null, ct),
            WarehouseCount = await db.Khos.CountAsync(row => row.DangHoatDong, ct),
            Warehouses = await db.Khos.AsNoTracking().Where(row => row.DangHoatDong || row.Id == warehouseId).OrderBy(row => row.MaKho)
                .Select(row => new ChoiceItem(row.Id, row.MaKho + " — " + EF.Functions.Collate(row.TenKho, "Vietnamese_100_CI_AS"))).ToListAsync(ct),
            WarehouseProducts = (await db.TonKhos.AsNoTracking().Where(row => row.SoLuong > 0m)
                .GroupBy(row => new { row.ViTriKho.KhoId, row.ViTriKho.Kho.MaKho })
                .Select(group => new { group.Key.KhoId, group.Key.MaKho, Products = group.Select(row => row.SanPhamId).Distinct().Count() })
                .OrderByDescending(row => row.Products).ThenBy(row => row.MaKho).Take(3).ToListAsync(ct))
                .Select(row => new WarehouseProductCount(row.KhoId, row.MaKho, row.Products)).ToList(),
            TotalProducts = await allProducts.CountAsync(ct),
            ActiveProducts = await allProducts.CountAsync(row => row.Active, ct),
            LowStockProducts = await allProducts.CountAsync(row => row.Active && row.Quantity < row.Minimum, ct),
            ProductsWithScanCode = await allProducts.CountAsync(row => row.ScanCode != Guid.Empty, ct),
            StockValue = canManage ? await db.TonKhos.AsNoTracking().SumAsync(row => (decimal?)row.GiaTriTon, ct) ?? 0m : null,
            Results = results,
            Categories = await db.DanhMucs.AsNoTracking().OrderBy(row => row.MaDanhMuc).Select(row => new ChoiceItem(row.Id, row.TenDanhMuc)).ToListAsync(ct),
            Suppliers = await db.NhaCungCaps.AsNoTracking().OrderBy(row => row.MaNhaCungCap).Select(row => new ChoiceItem(row.Id, row.TenNhaCungCap)).ToListAsync(ct)
        };
    }

    public async Task<(IReadOnlyList<ProductRow> Products, bool IncludePrice)> ExportAsync(string? search, int? categoryId, int? supplierId,
        bool? active, bool lowOnly, int? warehouseId, ProductStockFilter? stock, CancellationToken ct)
    {
        var canManage = await CanManageAsync(await operations.DemandAsync(AppPolicies.ViewProducts, ct), ct);
        search = CleanSearch(search);
        var query = Filter(Rows(canManage, warehouseId), search, categoryId, supplierId, active, warehouseId, stock ?? (lowOnly ? ProductStockFilter.Low : null));
        return (await Sort(query, search).ToListAsync(ct), canManage);
    }

    // Tem dán công khai trên hàng nên không truy vấn giá, kể cả khi người in là quản lý.
    public async Task<IReadOnlyList<ProductRow>> LabelsAsync(int[] ids, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ViewProducts, ct);
        return await Rows(false).Where(row => ids.Contains(row.Id)).OrderBy(row => row.Code).ToListAsync(ct);
    }

    /// <summary>Danh sách chọn sản phẩm để in tem hàng loạt: cùng cách tìm và thứ tự với trang sản phẩm, không có giá.</summary>
    public async Task<PageResult<ProductRow>> LabelPageAsync(string? search, int? categoryId, int? warehouseId, bool includeInactive,
        int page, int pageSize, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ViewProducts, ct);
        search = CleanSearch(search);
        var query = Filter(Rows(false, warehouseId), search, categoryId, null, includeInactive ? null : true, warehouseId, null);
        return await CatalogOperations.PageAsync(Sort(query, search), page, ct, pageSize);
    }

    public Task<CatalogResult> SetActiveAsync(int id, bool active, string? rowVersion, CancellationToken ct)
        => operations.WriteAsync(AppPolicies.ManageWarehouse, async actor =>
        {
            var row = await db.SanPhams.SingleOrDefaultAsync(row => row.Id == id, ct)
                ?? throw new CatalogInputException("Không tìm thấy sản phẩm.", notFound: true);
            if (row.DangHoatDong == active) return id; // Gửi lặp không ghi thêm nhật ký.
            CatalogOperations.Version(row, rowVersion);
            if (!active && await HasOpenActivityAsync(id, ct))
                throw new CatalogInputException("Sản phẩm còn tồn hoặc chứng từ đang xử lý. Hãy xử lý bằng chứng từ trước khi ngừng sử dụng.");
            if (active && !await db.SanPhams.AnyAsync(product => product.Id == id && product.DanhMuc.DangHoatDong && product.DonViTinh.DangHoatDong, ct))
                throw new CatalogInputException("Danh mục hoặc đơn vị tính của sản phẩm đã ngừng sử dụng.");
            var before = Snapshot(row);
            row.DangHoatDong = active;
            await db.SaveChangesAsync(ct);
            operations.Audit(actor, "SanPham", id, before, Snapshot(row));
            return id;
        }, ct);

    private static string? CleanSearch(string? search)
    {
        search = CatalogOperations.Clean(search);
        return search?.Length > 200 ? search[..200] : search;
    }

    private static IQueryable<ProductRow> Sort(IQueryable<ProductRow> query, string? search)
        => query.OrderByDescending(row => row.Barcode != null && row.Barcode == search).ThenBy(row => row.Code).ThenBy(row => row.Id);

    private IQueryable<ProductRow> Filter(IQueryable<ProductRow> query, string? search, int? categoryId, int? supplierId,
        bool? active, int? warehouseId, ProductStockFilter? stock)
    {
        if (search is not null)
        {
            // QR trên tem chứa MaQuet; đầu đọc mã nhập nội dung này vào ô tìm kiếm.
            var scanCode = Guid.TryParse(search, out var parsed) ? parsed : (Guid?)null;
            query = query.Where(row => row.Code.Contains(search) || row.Name.Contains(search)
                || (row.Barcode != null && row.Barcode.Contains(search))
                || (row.Specification != null && row.Specification.Contains(search))
                || (scanCode != null && row.ScanCode == scanCode));
        }
        if (categoryId.HasValue) query = query.Where(row => row.CategoryId == categoryId);
        if (supplierId.HasValue) query = query.Where(row => row.SupplierId == supplierId);
        if (active.HasValue) query = query.Where(row => row.Active == active);
        if (warehouseId.HasValue) query = query.Where(row => db.TonKhos.Any(item => item.SanPhamId == row.Id && item.SoLuong > 0m && item.ViTriKho.KhoId == warehouseId));
        return stock switch
        {
            ProductStockFilter.Safe => query.Where(row => row.Quantity > 0m && row.Quantity >= row.Minimum && (row.Maximum == null || row.Quantity <= row.Maximum)),
            ProductStockFilter.Low => query.Where(row => row.Quantity < row.Minimum && row.Active),
            ProductStockFilter.Out => query.Where(row => row.Quantity <= 0m),
            ProductStockFilter.High => query.Where(row => row.Maximum != null && row.Quantity > row.Maximum),
            _ => query
        };
    }

    public async Task<ProductDetailsViewModel?> DetailsAsync(int id, CancellationToken ct)
    {
        var actor = await operations.DemandAsync(AppPolicies.ViewProducts, ct);
        var canManage = await CanManageAsync(actor, ct);
        var row = await Rows(canManage).SingleOrDefaultAsync(row => row.Id == id, ct);
        if (row is null) return null;
        return new()
        {
            Product = row, CanManage = canManage,
            Positions = await db.TonKhos.AsNoTracking().Where(stock => stock.SanPhamId == id)
                .OrderBy(stock => stock.ViTriKho.Kho.MaKho).ThenBy(stock => stock.ViTriKho.MaViTri)
                .Select(stock => new StockPosition(stock.ViTriKho.Kho.MaKho + " — " + EF.Functions.Collate(stock.ViTriKho.Kho.TenKho, "Vietnamese_100_CI_AS"),
                    stock.ViTriKho.MaViTri + " — " + EF.Functions.Collate(stock.ViTriKho.TenViTri, "Vietnamese_100_CI_AS"), stock.SoLuong)).ToListAsync(ct)
        };
    }

    public async Task<ProductEditViewModel?> EditorAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var row = id == 0 ? null : await db.SanPhams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (id > 0 && row is null) return null;
        var model = row is null ? new ProductEditViewModel() : new ProductEditViewModel
        {
            Id = row.Id, Code = row.MaSanPham, Name = row.TenSanPham, CategoryId = row.DanhMucId,
            UnitId = row.DonViTinhId, SupplierId = row.NhaCungCapId, Price = row.GiaNhap,
            Minimum = row.TonKhoToiThieu, Active = row.DangHoatDong, RowVersion = Convert.ToBase64String(row.RowVersion),
            Manufacturer = row.HangSanXuat, ManufacturerModel = row.ModelNhaSanXuat,
            Specification = row.QuyCach, Description = row.MoTa,
            DefaultWarehouseId = row.KhoMacDinhId, DefaultLocationId = row.ViTriMacDinhId,
            Maximum = row.TonKhoToiDa, ReorderPoint = row.DiemDatHangLai, Barcode = row.Barcode
        };
        await PopulateAsync(model, ct);
        return model;
    }

    public async Task PopulateAsync(ProductEditViewModel model, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        // Chỉ giữ thêm các liên kết thực tế hiện có, không cho đầu vào giả mở lựa chọn đã ngừng dùng.
        var current = model.Id == 0 ? null : await db.SanPhams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == model.Id, ct);
        var category = current?.DanhMucId; var unit = current?.DonViTinhId; var supplier = current?.NhaCungCapId;
        var warehouse = current?.KhoMacDinhId; var location = current?.ViTriMacDinhId;
        model.ExistingImageUrl = current?.TenTepAnh is null ? null : $"/Products/Image/{current.Id}";
        model.Categories = await db.DanhMucs.AsNoTracking().Where(row => row.DangHoatDong || row.Id == category).OrderBy(row => row.TenDanhMuc)
            .Select(row => new ChoiceItem(row.Id, row.TenDanhMuc + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
        model.Units = await db.DonViTinhs.AsNoTracking().Where(row => row.DangHoatDong || row.Id == unit).OrderBy(row => row.TenDonViTinh)
            .Select(row => new ChoiceItem(row.Id, row.TenDonViTinh + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
        model.Suppliers = await db.NhaCungCaps.AsNoTracking().Where(row => row.DangHoatDong || row.Id == supplier).OrderBy(row => row.TenNhaCungCap)
            .Select(row => new ChoiceItem(row.Id, row.TenNhaCungCap + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
        model.Warehouses = await db.Khos.AsNoTracking().Where(row => row.DangHoatDong || row.Id == warehouse)
            .OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.MaKho + " — " + EF.Functions.Collate(row.TenKho, "Vietnamese_100_CI_AS"))).ToListAsync(ct);
        model.Locations = await db.ViTriKhos.AsNoTracking().Where(row => (row.DangHoatDong && row.Kho.DangHoatDong) || row.Id == location)
            .OrderBy(row => row.Kho.MaKho).ThenBy(row => row.MaViTri)
            .Select(row => new LocationChoiceItem(row.Id, row.Kho.MaKho + " / " + row.MaViTri + " — " + EF.Functions.Collate(row.TenViTri, "Vietnamese_100_CI_AS"), row.KhoId)).ToListAsync(ct);
    }

    public async Task<CatalogResult> SaveAsync(ProductEditViewModel model, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var (newImage, imageError) = await images.SaveAsync(model.ImageUpload, ct);
        if (imageError is not null) return new(false, 0, [imageError]);
        string? oldImage = null;
        CatalogResult result;
        try
        {
            result = await operations.WriteAsync(AppPolicies.ManageWarehouse, async actor =>
        {
            model.Code = (model.Code ?? "").Trim(); model.Name = (model.Name ?? "").Trim();
            model.Manufacturer = CatalogOperations.Clean(model.Manufacturer);
            model.ManufacturerModel = CatalogOperations.Clean(model.ManufacturerModel);
            model.Specification = CatalogOperations.Clean(model.Specification);
            model.Description = CatalogOperations.Clean(model.Description);
            model.Barcode = CatalogOperations.Clean(model.Barcode);
            CatalogOperations.Validate(model);
            if (model.Id < 0) throw new CatalogInputException("Mã định danh không hợp lệ.");
            var row = model.Id == 0 ? new SanPham() : await db.SanPhams.SingleOrDefaultAsync(row => row.Id == model.Id, ct)
                ?? throw new CatalogInputException("Không tìm thấy sản phẩm.", notFound: true);
            var before = model.Id == 0 ? null : Snapshot(row);
            if (before is not null) CatalogOperations.Version(row, model.RowVersion);
            if (await db.SanPhams.AnyAsync(other => other.Id != row.Id && other.MaSanPham == model.Code, ct))
                throw new CatalogInputException("Mã sản phẩm đã được sử dụng.");
            if (model.Barcode is not null && await db.SanPhams.AnyAsync(other => other.Id != row.Id && other.Barcode == model.Barcode, ct))
                throw new CatalogInputException("Barcode đã được sử dụng.");
            if (!await db.DanhMucs.AnyAsync(category => category.Id == model.CategoryId && (category.DangHoatDong || (!model.Active && category.Id == row.DanhMucId)), ct))
                throw new CatalogInputException("Danh mục không tồn tại hoặc đã ngừng sử dụng.");
            if (!await db.DonViTinhs.AnyAsync(unit => unit.Id == model.UnitId && (unit.DangHoatDong || (!model.Active && unit.Id == row.DonViTinhId)), ct))
                throw new CatalogInputException("Đơn vị tính không tồn tại hoặc đã ngừng sử dụng.");
            if (model.SupplierId.HasValue && !await db.NhaCungCaps.AnyAsync(supplier => supplier.Id == model.SupplierId && (supplier.DangHoatDong || supplier.Id == row.NhaCungCapId), ct))
                throw new CatalogInputException("Nhà cung cấp không tồn tại hoặc đã ngừng sử dụng.");
            if (model.DefaultWarehouseId.HasValue && !await db.Khos.AnyAsync(warehouse => warehouse.Id == model.DefaultWarehouseId && (warehouse.DangHoatDong || warehouse.Id == row.KhoMacDinhId), ct))
                throw new CatalogInputException("Kho mặc định không tồn tại hoặc đã ngừng sử dụng.");
            if (model.DefaultLocationId.HasValue && !await db.ViTriKhos.AnyAsync(location => location.Id == model.DefaultLocationId && location.KhoId == model.DefaultWarehouseId && (location.DangHoatDong || location.Id == row.ViTriMacDinhId), ct))
                throw new CatalogInputException("Vị trí mặc định không thuộc kho đã chọn hoặc đã ngừng sử dụng.");
            if (row.Id > 0 && row.DonViTinhId != model.UnitId && await HasActivityAsync(row.Id, ct))
                throw new CatalogInputException("Sản phẩm đã có tồn hoặc chứng từ. Không thể đổi đơn vị tính; hãy tạo sản phẩm mới nếu cần.");
            if (row.DangHoatDong && !model.Active && row.Id > 0 && await HasOpenActivityAsync(row.Id, ct))
                throw new CatalogInputException("Sản phẩm còn tồn hoặc chứng từ đang xử lý. Hãy xử lý bằng chứng từ trước khi ngừng sử dụng.");
            row.MaSanPham = model.Code; row.TenSanPham = model.Name; row.DanhMucId = model.CategoryId;
            row.DonViTinhId = model.UnitId; row.NhaCungCapId = model.SupplierId;
            row.GiaNhap = model.Price; row.TonKhoToiThieu = model.Minimum; row.DangHoatDong = model.Active;
            row.HangSanXuat = model.Manufacturer; row.ModelNhaSanXuat = model.ManufacturerModel;
            row.QuyCach = model.Specification; row.MoTa = model.Description;
            row.KhoMacDinhId = model.DefaultWarehouseId; row.ViTriMacDinhId = model.DefaultLocationId;
            row.TonKhoToiDa = model.Maximum; row.DiemDatHangLai = model.ReorderPoint;
            row.Barcode = model.Barcode;
            // Theo dõi lô/hạn dùng/serial chưa có ở phiếu nhập, xuất nên form không còn ô này; giữ nguyên giá trị cũ.
            if (newImage is not null)
            {
                oldImage = row.TenTepAnh;
                row.TenTepAnh = newImage;
            }
            if (model.Id == 0) db.SanPhams.Add(row);
            await db.SaveChangesAsync(ct);
            operations.Audit(actor, "SanPham", row.Id, before, Snapshot(row));
            return row.Id;
        }, ct);
            if (!result.Succeeded && newImage is not null) images.Delete(newImage);
        }
        catch
        {
            if (newImage is not null) images.Delete(newImage);
            throw;
        }
        // Chỉ dọn ảnh cũ sau khi đã commit; lỗi dọn tệp không được làm hỏng kết quả lưu hoặc xóa ảnh mới.
        if (result.Succeeded && oldImage is not null && !await images.TryDeleteAsync(oldImage))
            logger.LogWarning("Không xóa được ảnh cũ {FileName} của sản phẩm {ProductId}.", oldImage, result.Id);
        return result;
    }

    public async Task<(string? FileName, Guid ScanCode)> MediaAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ViewProducts, ct);
        var row = await db.SanPhams.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.TenTepAnh, row.MaQuet }).SingleOrDefaultAsync(ct);
        return row is null ? (null, Guid.Empty) : (row.TenTepAnh, row.MaQuet);
    }

    private async Task<bool> HasActivityAsync(int id, CancellationToken ct)
        => await db.TonKhos.AnyAsync(row => row.SanPhamId == id, ct)
           || await db.ChiTietPhieuNhaps.AnyAsync(row => row.SanPhamId == id, ct)
           || await db.ChiTietPhieuXuats.AnyAsync(row => row.SanPhamId == id, ct)
           || await db.ChiTietPhieuChuyens.AnyAsync(row => row.SanPhamId == id, ct)
           || await db.ChiTietYeuCaus.AnyAsync(row => row.SanPhamId == id, ct)
           || await db.ChiTietKiemKes.AnyAsync(row => row.SanPhamId == id, ct);

    private async Task<bool> HasOpenActivityAsync(int id, CancellationToken ct)
        => await db.TonKhos.AnyAsync(row => row.SanPhamId == id && row.SoLuong != 0, ct)
           || await db.ChiTietPhieuNhaps.AnyAsync(row => row.SanPhamId == id && row.PhieuNhap.TrangThai == TrangThaiChungTu.Nhap, ct)
           || await db.ChiTietPhieuXuats.AnyAsync(row => row.SanPhamId == id && row.PhieuXuat.TrangThai == TrangThaiChungTu.Nhap, ct)
           || await db.ChiTietPhieuChuyens.AnyAsync(row => row.SanPhamId == id && row.PhieuChuyenKho.TrangThai == TrangThaiChungTu.Nhap, ct)
           || await db.ChiTietYeuCaus.AnyAsync(row => row.SanPhamId == id && (row.YeuCauCapPhat.TrangThai == TrangThaiYeuCau.ChoDuyet || row.YeuCauCapPhat.TrangThai == TrangThaiYeuCau.DaDuyet || row.YeuCauCapPhat.TrangThai == TrangThaiYeuCau.DangCapPhat), ct)
           || await db.ChiTietKiemKes.AnyAsync(row => row.SanPhamId == id && row.KiemKe.TrangThai != TrangThaiKiemKe.DaDuyet && row.KiemKe.TrangThai != TrangThaiKiemKe.DaHuy, ct);

    private Task<bool> CanManageAsync(string actor, CancellationToken ct)
        => (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
            where membership.UserId == actor && (role.Name == AppRoles.Admin || role.Name == AppRoles.ThuKho) select membership.UserId).AnyAsync(ct);

    private static object Snapshot(SanPham row) => new
    {
        row.MaSanPham, row.TenSanPham, row.DanhMucId, row.DonViTinhId, row.NhaCungCapId,
        row.GiaNhap, row.TonKhoToiThieu, row.DangHoatDong,
        row.HangSanXuat, row.ModelNhaSanXuat, row.QuyCach, row.MoTa,
        row.KhoMacDinhId, row.ViTriMacDinhId, row.TonKhoToiDa, row.DiemDatHangLai,
        row.Barcode, row.TenTepAnh, row.TheoDoiLo, row.TheoDoiHanSuDung, row.TheoDoiSerial
    };
    // Giá chỉ được truy vấn cho người quản lý kho, không chỉ ẩn trên giao diện.
    private IQueryable<ProductRow> Rows(bool includePrice, int? warehouseId = null) => db.SanPhams.AsNoTracking().Select(row => new ProductRow
    {
        Id = row.Id, Code = row.MaSanPham, Name = row.TenSanPham, ScanCode = row.MaQuet, Category = row.DanhMuc.TenDanhMuc,
        CategoryId = row.DanhMucId, Unit = row.DonViTinh.TenDonViTinh, SupplierId = row.NhaCungCapId,
        Supplier = row.NhaCungCap == null ? null : row.NhaCungCap.TenNhaCungCap,
        Manufacturer = row.HangSanXuat, ManufacturerModel = row.ModelNhaSanXuat,
        Specification = row.QuyCach, Description = row.MoTa, Barcode = row.Barcode,
        ImageFileName = row.TenTepAnh,
        DefaultWarehouse = row.KhoMacDinh == null ? null : row.KhoMacDinh.MaKho + " — " + EF.Functions.Collate(row.KhoMacDinh.TenKho, "Vietnamese_100_CI_AS"),
        DefaultLocation = row.ViTriMacDinh == null ? null : row.ViTriMacDinh.MaViTri + " — " + EF.Functions.Collate(row.ViTriMacDinh.TenViTri, "Vietnamese_100_CI_AS"),
        Maximum = row.TonKhoToiDa, ReorderPoint = row.DiemDatHangLai,
        Price = includePrice ? (decimal?)row.GiaNhap : null, Minimum = row.TonKhoToiThieu, Active = row.DangHoatDong, CreatedAt = row.NgayTao, RowVersion = row.RowVersion,
        Quantity = row.TonKhos.Sum(stock => (decimal?)stock.SoLuong) ?? 0m,
        FirstLocation = row.TonKhos.Where(stock => stock.SoLuong > 0m && (warehouseId == null || stock.ViTriKho.KhoId == warehouseId))
            .OrderBy(stock => stock.ViTriKho.Kho.MaKho).ThenBy(stock => stock.ViTriKho.MaViTri)
            .Select(stock => stock.ViTriKho.MaViTri).FirstOrDefault(),
        LocationCount = row.TonKhos.Count(stock => stock.SoLuong > 0m && (warehouseId == null || stock.ViTriKho.KhoId == warehouseId))
    });
}
