using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class MasterCatalogService(ApplicationDbContext db, CatalogOperations operations)
{
    public async Task<CatalogListViewModel> ListAsync(CatalogKind kind, string? search, bool? active, int? warehouseId, int page, CancellationToken ct)
    {
        var actor = await operations.DemandAsync(AppPolicies.ManageWarehouse, ct);
        var canManage = await db.UserRoles.Join(db.Roles, link => link.RoleId, role => role.Id, (link, role) => new { link.UserId, role.Name })
            .AnyAsync(role => role.UserId == actor && role.Name == AppRoles.Admin, ct);
        search = CatalogOperations.Clean(search);
        if (search?.Length > 200) search = search[..200];
        var query = Rows(kind);
        if (search is not null) query = query.Where(row => row.Code.Contains(search) || row.Name.Contains(search));
        if (active.HasValue) query = query.Where(row => row.Active == active.Value);
        if (kind == CatalogKind.Locations && warehouseId.HasValue) query = query.Where(row => row.WarehouseId == warehouseId);
        return new()
        {
            Kind = kind, Search = search, Active = active, WarehouseId = warehouseId, CanManage = canManage,
            Results = await CatalogOperations.PageAsync(query.OrderBy(row => row.Code).ThenBy(row => row.Id), page, ct),
            Warehouses = kind == CatalogKind.Locations ? await WarehouseChoicesAsync(null, ct) : []
        };
    }

    public async Task<CatalogEditViewModel?> EditorAsync(CatalogKind kind, int id, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageCatalogs, ct);
        var entity = id == 0 ? NewEntity(kind) : await FindAsync(kind, id, ct);
        if (entity is null) return null;
        var row = Snapshot(entity);
        var model = new CatalogEditViewModel
        {
            Kind = kind, Id = id, Code = row.Code, Name = row.Name, Active = id == 0 || row.Active,
            RowVersion = id == 0 ? null : Convert.ToBase64String(entity.RowVersion),
            Description = (entity as DanhMuc)?.MoTa, Address = (entity as Kho)?.DiaChi,
            WarehouseId = (entity as ViTriKho)?.KhoId
        };
        await PopulateAsync(model, ct);
        return model;
    }

    public async Task PopulateAsync(CatalogEditViewModel model, CancellationToken ct)
    {
        await operations.DemandAsync(AppPolicies.ManageCatalogs, ct);
        model.Warehouses = await WarehouseChoicesAsync(model.WarehouseId, ct);
    }

    public Task<CatalogResult> SaveAsync(CatalogKind kind, CatalogEditViewModel model, CancellationToken ct)
        => operations.WriteAsync(AppPolicies.ManageCatalogs, async actor =>
        {
            if (!Enum.IsDefined(kind) || model.Kind != kind || model.Id < 0) throw new CatalogInputException("Loại danh mục không hợp lệ.");
            model.Code = (model.Code ?? "").Trim(); model.Name = (model.Name ?? "").Trim();
            model.Description = CatalogOperations.Clean(model.Description); model.Address = CatalogOperations.Clean(model.Address);
            CatalogOperations.Validate(model);
            var entity = model.Id == 0 ? NewEntity(kind) : await FindAsync(kind, model.Id, ct)
                ?? throw new CatalogInputException("Không tìm thấy dữ liệu.", notFound: true);
            var before = model.Id == 0 ? null : Snapshot(entity);
            if (before is not null) CatalogOperations.Version(entity, model.RowVersion);
            if (kind == CatalogKind.Locations)
            {
                if (!model.WarehouseId.HasValue || !await db.Khos.AnyAsync(kho => kho.Id == model.WarehouseId
                    && (kho.DangHoatDong || (model.Id > 0 && !model.Active && kho.Id == ((ViTriKho)entity).KhoId)), ct))
                    throw new CatalogInputException("Hãy chọn kho đang hoạt động.");
                if (model.Id > 0 && ((ViTriKho)entity).KhoId != model.WarehouseId)
                    throw new CatalogInputException("Không thể chuyển vị trí sang kho khác. Hãy tạo vị trí mới trong kho cần sử dụng.");
            }
            if (await Rows(kind).AnyAsync(row => row.Id != model.Id && row.Code == model.Code
                    && (kind != CatalogKind.Locations || row.WarehouseId == model.WarehouseId), ct))
                throw new CatalogInputException(kind == CatalogKind.Locations ? "Mã vị trí đã được sử dụng trong kho này." : "Mã đã được sử dụng.");
            if (before?.Active == true && !model.Active) await CanDeactivateAsync(kind, entity.Id, ct);
            switch (entity)
            {
                case DanhMuc row: row.MaDanhMuc = model.Code; row.TenDanhMuc = model.Name; row.MoTa = model.Description; row.DangHoatDong = model.Active; break;
                case DonViTinh row: row.MaDonViTinh = model.Code; row.TenDonViTinh = model.Name; row.DangHoatDong = model.Active; break;
                case Kho row: row.MaKho = model.Code; row.TenKho = model.Name; row.DiaChi = model.Address; row.DangHoatDong = model.Active; break;
                case ViTriKho row: row.MaViTri = model.Code; row.TenViTri = model.Name; row.KhoId = model.WarehouseId!.Value; row.DangHoatDong = model.Active; break;
                case BoPhan row: row.MaBoPhan = model.Code; row.TenBoPhan = model.Name; row.DangHoatDong = model.Active; break;
            }
            if (model.Id == 0) db.Add(entity);
            await db.SaveChangesAsync(ct);
            operations.Audit(actor, kind.ToString(), entity.Id, before, Snapshot(entity));
            return entity.Id;
        }, ct);

    private async Task CanDeactivateAsync(CatalogKind kind, int id, CancellationToken ct)
    {
        var blocked = kind switch
        {
            CatalogKind.Categories => await db.SanPhams.AnyAsync(row => row.DanhMucId == id && row.DangHoatDong, ct),
            CatalogKind.Units => await db.SanPhams.AnyAsync(row => row.DonViTinhId == id && row.DangHoatDong, ct),
            CatalogKind.Warehouses => await db.ViTriKhos.AnyAsync(row => row.KhoId == id && row.DangHoatDong, ct)
                || await db.PhieuNhaps.AnyAsync(row => row.KhoId == id && row.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.PhieuXuats.AnyAsync(row => row.KhoId == id && row.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.PhieuChuyenKhos.AnyAsync(row => (row.KhoDiId == id || row.KhoDenId == id) && row.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.KiemKes.AnyAsync(row => row.KhoId == id && row.TrangThai != TrangThaiKiemKe.DaDuyet && row.TrangThai != TrangThaiKiemKe.DaHuy, ct)
                || await db.YeuCauCapPhats.AnyAsync(row => row.KhoId == id && (row.TrangThai == TrangThaiYeuCau.ChoDuyet || row.TrangThai == TrangThaiYeuCau.DaDuyet || row.TrangThai == TrangThaiYeuCau.DangCapPhat), ct),
            CatalogKind.Locations => await db.TonKhos.AnyAsync(row => row.ViTriKhoId == id && row.SoLuong != 0, ct)
                || await db.ChiTietPhieuNhaps.AnyAsync(row => row.ViTriKhoId == id && row.PhieuNhap.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.ChiTietPhieuXuats.AnyAsync(row => row.ViTriKhoId == id && row.PhieuXuat.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.ChiTietPhieuChuyens.AnyAsync(row => (row.ViTriDiId == id || row.ViTriDenId == id) && row.PhieuChuyenKho.TrangThai == TrangThaiChungTu.Nhap, ct)
                || await db.ChiTietKiemKes.AnyAsync(row => row.ViTriKhoId == id && row.KiemKe.TrangThai != TrangThaiKiemKe.DaDuyet && row.KiemKe.TrangThai != TrangThaiKiemKe.DaHuy, ct),
            CatalogKind.Departments => await db.Users.AnyAsync(row => row.BoPhanId == id && row.DangHoatDong, ct)
                || await db.YeuCauCapPhats.AnyAsync(row => row.BoPhanId == id && (row.TrangThai == TrangThaiYeuCau.ChoDuyet || row.TrangThai == TrangThaiYeuCau.DaDuyet || row.TrangThai == TrangThaiYeuCau.DangCapPhat), ct)
                || await db.PhieuXuats.AnyAsync(row => row.BoPhanId == id && row.TrangThai == TrangThaiChungTu.Nhap, ct),
            _ => true
        };
        if (blocked) throw new CatalogInputException("Dữ liệu còn được sử dụng hoặc có tồn/chứng từ đang xử lý. Hãy xử lý các liên kết trước khi ngừng sử dụng.");
    }

    private Task<List<ChoiceItem>> WarehouseChoicesAsync(int? current, CancellationToken ct)
        => db.Khos.AsNoTracking().Where(row => row.DangHoatDong || row.Id == current).OrderBy(row => row.MaKho)
            .Select(row => new ChoiceItem(row.Id, row.MaKho + " — " + EF.Functions.Collate(row.TenKho, "Vietnamese_100_CI_AS") + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);

    private async Task<Entity?> FindAsync(CatalogKind kind, int id, CancellationToken ct)
        => (Entity?)await db.FindAsync(kind switch
        {
            CatalogKind.Categories => typeof(DanhMuc), CatalogKind.Units => typeof(DonViTinh), CatalogKind.Warehouses => typeof(Kho),
            CatalogKind.Locations => typeof(ViTriKho), CatalogKind.Departments => typeof(BoPhan), _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }, [id], ct);

    private static Entity NewEntity(CatalogKind kind) => kind switch
    {
        CatalogKind.Categories => new DanhMuc(), CatalogKind.Units => new DonViTinh(), CatalogKind.Warehouses => new Kho(),
        CatalogKind.Locations => new ViTriKho(), CatalogKind.Departments => new BoPhan(), _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static CatalogRow Snapshot(object entity) => entity switch
    {
        DanhMuc row => new() { Id = row.Id, Code = row.MaDanhMuc, Name = row.TenDanhMuc, Active = row.DangHoatDong },
        DonViTinh row => new() { Id = row.Id, Code = row.MaDonViTinh, Name = row.TenDonViTinh, Active = row.DangHoatDong },
        Kho row => new() { Id = row.Id, Code = row.MaKho, Name = row.TenKho, Active = row.DangHoatDong },
        ViTriKho row => new() { Id = row.Id, Code = row.MaViTri, Name = row.TenViTri, Active = row.DangHoatDong, WarehouseId = row.KhoId },
        BoPhan row => new() { Id = row.Id, Code = row.MaBoPhan, Name = row.TenBoPhan, Active = row.DangHoatDong },
        _ => throw new ArgumentOutOfRangeException(nameof(entity))
    };

    private IQueryable<CatalogRow> Rows(CatalogKind kind) => kind switch
    {
        CatalogKind.Categories => db.DanhMucs.AsNoTracking().Select(row => new CatalogRow { Id = row.Id, Code = row.MaDanhMuc, Name = row.TenDanhMuc, Extra = row.MoTa, Active = row.DangHoatDong }),
        CatalogKind.Units => db.DonViTinhs.AsNoTracking().Select(row => new CatalogRow { Id = row.Id, Code = row.MaDonViTinh, Name = row.TenDonViTinh, Active = row.DangHoatDong }),
        CatalogKind.Warehouses => db.Khos.AsNoTracking().Select(row => new CatalogRow { Id = row.Id, Code = row.MaKho, Name = row.TenKho, Extra = row.DiaChi, Active = row.DangHoatDong }),
        CatalogKind.Locations => db.ViTriKhos.AsNoTracking().Select(row => new CatalogRow { Id = row.Id, Code = row.MaViTri, Name = row.TenViTri, Extra = row.Kho.MaKho + " — " + EF.Functions.Collate(row.Kho.TenKho, "Vietnamese_100_CI_AS"), WarehouseId = row.KhoId, Active = row.DangHoatDong }),
        CatalogKind.Departments => db.BoPhans.AsNoTracking().Select(row => new CatalogRow { Id = row.Id, Code = row.MaBoPhan, Name = row.TenBoPhan, Active = row.DangHoatDong }),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
