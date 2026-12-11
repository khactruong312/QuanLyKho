using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class SupplierCatalogService(ApplicationDbContext db, CatalogOperations operations)
{
    public async Task<SupplierListViewModel> ListAsync(string? search, bool? active, int page, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.ManageProducts, ct);
        search = CatalogOperations.Clean(search);
        if (search?.Length > 200) search = search[..200];
        var query = Rows();
        if (search is not null) query = query.Where(row => row.Code.Contains(search) || row.Name.Contains(search)
            || (row.Phone != null && row.Phone.Contains(search)) || (row.Email != null && row.Email.Contains(search)));
        if (active.HasValue) query = query.Where(row => row.Active == active.Value);
        return new() { Search = search, Active = active, Results = await CatalogOperations.PageAsync(query.OrderBy(row => row.Code).ThenBy(row => row.Id), page, ct) };
    }

    public async Task<SupplierEditViewModel?> EditorAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.ManageProducts, ct);
        if (id == 0) return new();
        var row = await db.NhaCungCaps.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        return row is null ? null : new()
        {
            Id = row.Id, Code = row.MaNhaCungCap, Name = row.TenNhaCungCap, Address = row.DiaChi,
            Phone = row.SoDienThoai, Email = row.Email, Contact = row.NguoiLienHe, Active = row.DangHoatDong,
            RowVersion = Convert.ToBase64String(row.RowVersion)
        };
    }

    public Task<CatalogResult> SaveAsync(SupplierEditViewModel model, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.ManageProducts, async actor =>
        {
            model.Code = (model.Code ?? "").Trim(); model.Name = (model.Name ?? "").Trim();
            model.Address = CatalogOperations.Clean(model.Address); model.Phone = CatalogOperations.Clean(model.Phone);
            model.Email = CatalogOperations.Clean(model.Email); model.Contact = CatalogOperations.Clean(model.Contact);
            CatalogOperations.Validate(model);
            if (model.Id < 0) throw new CatalogInputException("Mã định danh không hợp lệ.");
            var row = model.Id == 0 ? new NhaCungCap() : await db.NhaCungCaps.SingleOrDefaultAsync(row => row.Id == model.Id, ct)
                ?? throw new CatalogInputException("Không tìm thấy nhà cung cấp.", notFound: true);
            var before = model.Id == 0 ? null : Snapshot(row);
            if (before is not null) CatalogOperations.Version(row, model.RowVersion);
            if (await db.NhaCungCaps.AnyAsync(other => other.Id != row.Id && other.MaNhaCungCap == model.Code, ct))
                throw new CatalogInputException("Mã nhà cung cấp đã được sử dụng.");
            if (row.Id > 0 && row.DangHoatDong && !model.Active && await db.PhieuNhaps.AnyAsync(receipt => receipt.NhaCungCapId == row.Id && receipt.TrangThai == TrangThaiChungTu.Nhap, ct))
                throw new CatalogInputException("Nhà cung cấp còn phiếu nhập nháp. Hãy xử lý các phiếu trước khi ngừng sử dụng.");
            row.MaNhaCungCap = model.Code; row.TenNhaCungCap = model.Name; row.DiaChi = model.Address;
            row.SoDienThoai = model.Phone; row.Email = model.Email; row.NguoiLienHe = model.Contact; row.DangHoatDong = model.Active;
            if (model.Id == 0) db.NhaCungCaps.Add(row);
            await db.SaveChangesAsync(ct);
            operations.Audit(actor, "NhaCungCap", row.Id, before, Snapshot(row));
            return row.Id;
        }, ct);

    public async Task<SupplierHistoryViewModel?> HistoryAsync(int id, int page, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.ManageProducts, ct);
        var supplier = await Rows().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (supplier is null) return null;
        var receipts = db.PhieuNhaps.AsNoTracking().Where(receipt => receipt.NhaCungCapId == id && receipt.TrangThai == TrangThaiChungTu.DaXacNhan)
            .OrderByDescending(receipt => receipt.NgayXacNhan).ThenByDescending(receipt => receipt.Id)
            .Select(receipt => new SupplyReceiptRow(receipt.Id, receipt.MaPhieuNhap, receipt.Kho.TenKho,
                receipt.NgayXacNhan, receipt.ChiTiets.Sum(line => (decimal?)line.ThanhTien) ?? 0m));
        return new() { Supplier = supplier, Results = await CatalogOperations.PageAsync(receipts, page, ct) };
    }

    public async Task<SupplyReceiptViewModel?> ReceiptAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.ManageProducts, ct);
        var receipt = await db.PhieuNhaps.AsNoTracking().Where(row => row.Id == id && row.TrangThai == TrangThaiChungTu.DaXacNhan)
            .Select(row => new { row.MaPhieuNhap, row.NhaCungCapId, Warehouse = row.Kho.TenKho, row.NgayXacNhan }).SingleOrDefaultAsync(ct);
        if (receipt is null) return null;
        return new()
        {
            Supplier = await Rows().SingleAsync(row => row.Id == receipt.NhaCungCapId, ct),
            Code = receipt.MaPhieuNhap, Warehouse = receipt.Warehouse, ConfirmedAt = receipt.NgayXacNhan,
            Lines = await db.ChiTietPhieuNhaps.AsNoTracking().Where(line => line.PhieuNhapId == id).OrderBy(line => line.Id)
                .Select(line => new SupplyLine(line.SanPham.MaSanPham, line.SanPham.TenSanPham, line.SanPham.DonViTinh.TenDonViTinh,
                    line.ViTriKho.MaViTri, line.SoLuong, line.DonGia, line.ThanhTien)).ToListAsync(ct)
        };
    }

    private static object Snapshot(NhaCungCap row) => new { row.MaNhaCungCap, row.TenNhaCungCap, row.DangHoatDong };
    private IQueryable<SupplierRow> Rows() => db.NhaCungCaps.AsNoTracking().Select(row => new SupplierRow
    {
        Id = row.Id, Code = row.MaNhaCungCap, Name = row.TenNhaCungCap, Address = row.DiaChi,
        Phone = row.SoDienThoai, Email = row.Email, Contact = row.NguoiLienHe, Active = row.DangHoatDong
    });
}
