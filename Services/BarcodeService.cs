using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Trang In &amp; Quét Barcode/QR: tra nhanh một mã và chọn sản phẩm để in tem hàng loạt. Chỉ đọc dữ liệu.</summary>
public sealed class BarcodeService(ApplicationDbContext db, CatalogOperations operations, ProductCatalogService products)
{
    /// <summary>Số sản phẩm mỗi trang chọn tem, bằng giới hạn một lần in của Products/Labels.</summary>
    public const int LabelBatch = 100;

    public async Task<BarcodeLookupPage> LookupAsync(string? code, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        code = CatalogOperations.Clean(code);
        if (code is null) return new();
        if (code.Length > ProductCodeLookup.MaxLength) return new() { Code = code[..40] + "…", Message = ProductCodeLookup.TooLong };
        var matches = await ProductCodeLookup.FindAsync(db, code, ct);
        if (matches.Count > 1)
            return new() { Code = code, Matches = matches, Message = $"Mã “{code}” trùng với {matches.Count} sản phẩm. Hãy sửa barcode hoặc mã sản phẩm để mỗi mã chỉ thuộc một sản phẩm." };
        // Tem dán công khai nên dùng thông tin không có giá, như khi in tem.
        var product = matches.Count == 0 ? null : (await products.LabelsAsync([matches[0].Id], ct)).SingleOrDefault();
        if (product is null) return new() { Code = code, Message = ProductCodeLookup.NotFound(code) };
        return new()
        {
            Code = code, Product = product, Usable = matches[0].Usable,
            Positions = await db.TonKhos.AsNoTracking().Where(row => row.SanPhamId == product.Id && row.SoLuong > 0m)
                .OrderBy(row => row.ViTriKho.Kho.MaKho).ThenBy(row => row.ViTriKho.MaViTri)
                .Select(row => new BarcodePosition(row.ViTriKhoId,
                    row.ViTriKho.Kho.MaKho + " — " + EF.Functions.Collate(row.ViTriKho.Kho.TenKho, "Vietnamese_100_CI_AS"),
                    row.ViTriKho.MaViTri + " — " + EF.Functions.Collate(row.ViTriKho.TenViTri, "Vietnamese_100_CI_AS"),
                    row.SoLuong, row.ViTriKho.DangHoatDong && row.ViTriKho.Kho.DangHoatDong)).ToListAsync(ct)
        };
    }

    public async Task<BarcodeLabelPage> LabelsAsync(BarcodeLabelFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        return new()
        {
            Filter = filter,
            Results = await products.LabelPageAsync(filter.Search, filter.CategoryId, filter.WarehouseId, filter.Inactive, filter.Page, LabelBatch, ct),
            Categories = await db.DanhMucs.AsNoTracking().OrderBy(row => row.MaDanhMuc)
                .Select(row => new ChoiceItem(row.Id, row.TenDanhMuc + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct),
            Warehouses = await db.Khos.AsNoTracking().Where(row => row.DangHoatDong || row.Id == filter.WarehouseId).OrderBy(row => row.MaKho)
                .Select(row => new ChoiceItem(row.Id, row.MaKho + " — " + EF.Functions.Collate(row.TenKho, "Vietnamese_100_CI_AS"))).ToListAsync(ct)
        };
    }
}
