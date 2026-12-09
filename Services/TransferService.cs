using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Phiếu chuyển kho: chuyển hàng giữa hai vị trí, cùng kho hoặc khác kho. Lưu nháp không đổi tồn; xác nhận một lần thì
/// mỗi dòng trừ ở vị trí đi và cộng ở vị trí đến theo giá vốn bình quân của vị trí đi, ghi hai dòng lịch sử ChuyenDi/ChuyenDen.
/// Tổng tồn và tổng giá trị của sản phẩm không đổi (trừ sai số làm tròn), nên báo cáo không tính chuyển kho là nhập hay xuất.
/// </summary>
public sealed class TransferService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    private const string Policy = AppPolicies.ManageWarehouse;
    public const string AuditType = "PhieuChuyenKho";

    public async Task<TransferList> ListAsync(string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        search = CatalogOperations.Clean(search);
        var rows = Filter(Rows(), search, warehouseId, status, from, to);
        return new() { Search = search, WarehouseId = warehouseId, Status = status, From = from, To = to,
            Warehouses = await WarehouseChoicesAsync(ct), Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), page, ct) };
    }

    /// <summary>Mọi dòng hàng của các phiếu chuyển khớp bộ lọc danh sách (phiếu mới nhất trước); null nếu quá nhiều dòng.</summary>
    public async Task<IReadOnlyList<TransferExportLine>?> ExportAsync(string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var ids = Filter(Rows(), CatalogOperations.Clean(search), warehouseId, status, from, to).Select(row => row.Id);
        return await CatalogOperations.ExportRowsAsync(db.ChiTietPhieuChuyens.AsNoTracking().Where(line => ids.Contains(line.PhieuChuyenKhoId))
            .OrderByDescending(line => line.PhieuChuyenKhoId).ThenBy(line => line.Id)
            .Select(line => new TransferExportLine(line.PhieuChuyenKho.MaPhieuChuyen, line.PhieuChuyenKho.NgayTao, line.PhieuChuyenKho.NgayXacNhan,
                line.PhieuChuyenKho.KhoDi.TenKho, line.PhieuChuyenKho.KhoDen.TenKho, line.PhieuChuyenKho.TrangThai, line.SanPham.MaSanPham, line.SanPham.TenSanPham,
                line.SanPham.DonViTinh.TenDonViTinh, line.ViTriDi.TenViTri, line.ViTriDen.TenViTri, line.SoLuong, line.DonGia, line.ThanhTien)), ct);
    }

    private static IQueryable<TransferRow> Filter(IQueryable<TransferRow> rows, string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to)
    {
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search));
        if (warehouseId.HasValue) rows = rows.Where(row => row.FromWarehouseId == warehouseId || row.ToWarehouseId == warehouseId);
        if (status.HasValue) rows = rows.Where(row => row.Status == status);
        if (from.HasValue) { var start = CatalogOperations.VietnamStart(from.Value); rows = rows.Where(row => row.CreatedAt >= start); }
        if (to.HasValue && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.Value.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return rows;
    }

    /// <summary>Form phiếu mới (id = 0) hoặc phiếu nháp cần sửa; null nếu không có hoặc không còn là nháp.</summary>
    public async Task<TransferEdit?> EditorAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var model = new TransferEdit { Lines = [new()] };
        if (id > 0)
        {
            var doc = await db.PhieuChuyenKhos.AsNoTracking().Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct);
            if (doc is null || doc.TrangThai != TrangThaiChungTu.Nhap) return null;
            (model.Id, model.Code, model.RowVersion) = (id, doc.MaPhieuChuyen, Convert.ToBase64String(doc.RowVersion));
            (model.FromWarehouseId, model.ToWarehouseId, model.Notes) = (doc.KhoDiId, doc.KhoDenId, doc.GhiChu);
            model.Lines = doc.ChiTiets.OrderBy(line => line.Id).Select(line => new TransferLineInput
                { ProductId = line.SanPhamId, FromLocationId = line.ViTriDiId, ToLocationId = line.ViTriDenId, Quantity = line.SoLuong }).ToList();
        }
        await PopulateAsync(model, ct);
        return model;
    }

    public async Task PopulateAsync(TransferEdit model, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        model.Lines ??= [];
        var productIds = model.Lines.Select(line => line.ProductId).ToArray();
        var locationIds = model.Lines.SelectMany(line => new[] { line.FromLocationId, line.ToLocationId }).ToArray();
        model.Warehouses = await WarehouseChoicesAsync(ct);
        model.Products = await db.SanPhams.AsNoTracking().Where(row => row.DangHoatDong || productIds.Contains(row.Id)).OrderBy(row => row.MaSanPham)
            .Select(row => new ChoiceItem(row.Id, row.MaSanPham + " — " + EF.Functions.Collate(row.TenSanPham, "Vietnamese_100_CI_AS") + " (" + EF.Functions.Collate(row.DonViTinh.TenDonViTinh, "Vietnamese_100_CI_AS") + ")" + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
        model.Locations = await db.ViTriKhos.AsNoTracking().Where(row => (row.DangHoatDong && row.Kho.DangHoatDong) || locationIds.Contains(row.Id))
            .OrderBy(row => row.KhoId).ThenBy(row => row.MaViTri).Select(row => new WarehouseLocationChoice(row.Id, row.KhoId,
                row.MaViTri + " — " + EF.Functions.Collate(row.TenViTri, "Vietnamese_100_CI_AS") + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
    }

    public Task<CatalogResult> SaveAsync(TransferEdit model, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (model.Id < 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            PhieuChuyenKho? doc = null;
            if (model.Id > 0)
            {
                doc = await LockAsync(model.Id, ct);
                Draft(doc);
                CatalogOperations.Version(doc, model.RowVersion);
                if (doc.KhoDiId != model.FromWarehouseId || doc.KhoDenId != model.ToWarehouseId)
                    throw new CatalogInputException("Không đổi kho đi, kho đến của phiếu đã lưu. Hãy hủy phiếu nháp và tạo phiếu mới.");
            }
            model.Notes = CatalogOperations.Clean(model.Notes);
            await ValidateAsync(model, ct);
            var created = doc is null;
            if (doc is null)
            {
                doc = new PhieuChuyenKho { MaPhieuChuyen = $"PC-{clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}",
                    KhoDiId = model.FromWarehouseId, KhoDenId = model.ToWarehouseId, NguoiTaoId = actor, NgayTao = clock.GetUtcNow() };
                db.PhieuChuyenKhos.Add(doc);
            }
            else
            {
                db.ChiTietPhieuChuyens.RemoveRange(doc.ChiTiets);
                db.Entry(doc).Property(row => row.GhiChu).IsModified = true; // Đổi rowversion kể cả khi chỉ sửa dòng hàng.
                await db.SaveChangesAsync(ct); doc.ChiTiets.Clear();
            }
            doc.GhiChu = model.Notes;
            foreach (var line in model.Lines)
                doc.ChiTiets.Add(new() { KhoDiId = model.FromWarehouseId, KhoDenId = model.ToWarehouseId, SanPhamId = line.ProductId,
                    ViTriDiId = line.FromLocationId, ViTriDenId = line.ToLocationId, SoLuong = line.Quantity });
            await db.SaveChangesAsync(ct);
            Audit(actor, doc, created ? "Tạo phiếu nháp" : "Sửa phiếu nháp");
            return doc.Id;
        }, ct);

    public Task<CatalogResult> ConfirmAsync(int id, string? version, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            var doc = await LockAsync(id, ct);
            if (doc.TrangThai == TrangThaiChungTu.DaXacNhan) return id; // Bấm lặp không chuyển hàng lần nữa.
            Draft(doc);
            CatalogOperations.Version(doc, version);
            await ValidateAsync(new TransferEdit { Id = id, FromWarehouseId = doc.KhoDiId, ToWarehouseId = doc.KhoDenId,
                Lines = doc.ChiTiets.Select(line => new TransferLineInput { ProductId = line.SanPhamId, FromLocationId = line.ViTriDiId, ToLocationId = line.ViTriDenId, Quantity = line.SoLuong }).ToList() }, ct);
            // Khóa mọi dòng tồn liên quan theo cùng thứ tự với phiếu nhập/xuất/kiểm kê để không deadlock.
            var keys = doc.ChiTiets.SelectMany(line => new[] { (line.SanPhamId, line.ViTriDiId), (line.SanPhamId, line.ViTriDenId) })
                .Distinct().OrderBy(key => key.SanPhamId).ThenBy(key => key.Item2).ToList();
            foreach (var (product, location) in keys) await operations.LockAsync($"Stock:{product}:{location}", ct);
            // Một vị trí có thể vừa là nơi đến của dòng này vừa là nơi đi của dòng khác: luôn dùng cùng một bản ghi tồn trong bộ nhớ.
            var stocks = new Dictionary<(int, int), TonKho>();
            async Task<TonKho?> StockAsync(int product, int location, bool create)
            {
                if (stocks.TryGetValue((product, location), out var known)) return known;
                var stock = await db.TonKhos.FromSqlInterpolated($"SELECT * FROM dbo.TonKho WITH (UPDLOCK, HOLDLOCK) WHERE SanPhamId = {product} AND ViTriKhoId = {location}").SingleOrDefaultAsync(ct);
                if (stock is null && create) db.TonKhos.Add(stock = new() { SanPhamId = product, ViTriKhoId = location });
                if (stock is not null) stocks[(product, location)] = stock;
                return stock;
            }
            var now = clock.GetUtcNow();
            foreach (var line in doc.ChiTiets.OrderBy(line => line.Id))
            {
                var source = await StockAsync(line.SanPhamId, line.ViTriDiId, create: false);
                if (source is null || source.SoLuong < line.SoLuong)
                    throw new CatalogInputException($"Không đủ tồn để chuyển: {await PlaceAsync(line.SanPhamId, line.ViTriDiId, ct)} hiện có {source?.SoLuong ?? 0:#,##0.###}, phiếu cần {line.SoLuong:#,##0.###}.");
                var (sourceQuantity, sourceValue) = (source.SoLuong, Value(source));
                line.DonGia = source.DonGiaBinhQuan;
                var moved = InventoryValuation.Money(line.SoLuong, line.DonGia);
                source.SoLuong -= line.SoLuong;
                History(line, LoaiBienDongKho.ChuyenDi, line.ViTriDiId, sourceQuantity, -line.SoLuong, source, sourceValue);

                var target = (await StockAsync(line.SanPhamId, line.ViTriDenId, create: true))!;
                var (targetQuantity, targetValue) = (target.SoLuong, Value(target));
                var after = target.SoLuong + line.SoLuong;
                if (after >= InventoryValuation.QuantityLimit) throw new CatalogInputException("Tổng số lượng tồn vượt giới hạn lưu trữ.");
                target.DonGiaBinhQuan = InventoryValuation.Average(targetValue, moved, after);
                target.SoLuong = after;
                History(line, LoaiBienDongKho.ChuyenDen, line.ViTriDenId, targetQuantity, line.SoLuong, target, targetValue);
            }
            (doc.TrangThai, doc.NguoiXacNhanId, doc.NgayXacNhan) = (TrangThaiChungTu.DaXacNhan, actor, now);
            await db.SaveChangesAsync(ct);
            Audit(actor, doc, "Xác nhận phiếu");
            return id;

            void History(ChiTietPhieuChuyen line, LoaiBienDongKho type, int location, decimal before, decimal change, TonKho stock, decimal beforeValue)
                => db.LichSuKhos.Add(new() { SanPhamId = line.SanPhamId, ViTriKhoId = location, LoaiBienDong = type, ChiTietPhieuChuyenId = line.Id,
                    SoLuongTruoc = before, SoLuongBienDong = change, SoLuongSau = stock.SoLuong, GiaTriTonTruoc = beforeValue, GiaTriTonSau = Value(stock),
                    NguoiThucHienId = actor, NgayTao = now, LyDo = "Xác nhận " + doc.MaPhieuChuyen });
        }, ct);

    public Task<CatalogResult> CancelAsync(int id, string? version, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            var doc = await LockAsync(id, ct);
            if (doc.TrangThai == TrangThaiChungTu.DaHuy) return id;
            Draft(doc); CatalogOperations.Version(doc, version);
            doc.TrangThai = TrangThaiChungTu.DaHuy;
            Audit(actor, doc, "Hủy phiếu nháp");
            return id;
        }, ct);

    public async Task<TransferDetails?> DetailsAsync(int id, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        // Giữ header, dòng hàng và rowversion của trang xác nhận cùng một phiên bản.
        await using var readTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var header = await Rows().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (header is null) return null;
        var doc = await db.PhieuChuyenKhos.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.RowVersion, row.GhiChu, row.NguoiTaoId, row.NguoiXacNhanId }).SingleAsync(ct);
        var lines = await db.ChiTietPhieuChuyens.AsNoTracking().Where(row => row.PhieuChuyenKhoId == id).OrderBy(row => row.Id)
            .Select(row => new TransferDetailLine(row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh,
                row.ViTriDi.MaViTri + " — " + EF.Functions.Collate(row.ViTriDi.TenViTri, "Vietnamese_100_CI_AS"),
                row.ViTriDen.MaViTri + " — " + EF.Functions.Collate(row.ViTriDen.TenViTri, "Vietnamese_100_CI_AS"), row.SoLuong, row.DonGia, row.ThanhTien)).ToListAsync(ct);
        var key = id.ToString(CultureInfo.InvariantCulture);
        var events = await (from audit in db.NhatKyHoatDongs.AsNoTracking() join user in db.Users.AsNoTracking() on audit.NguoiThucHienId equals user.Id
            where audit.LoaiDoiTuong == AuditType && audit.KhoaDoiTuong == key orderby audit.Id
            select new WarehouseDocumentEvent(audit.ThoiGian, user.HoTen, audit.LoaiThaoTac)).ToListAsync(ct);
        var details = new TransferDetails { Header = header, RowVersion = Convert.ToBase64String(doc.RowVersion), Notes = doc.GhiChu, Lines = lines, Events = events,
            Creator = await db.Users.Where(row => row.Id == doc.NguoiTaoId).Select(row => row.HoTen).SingleAsync(ct),
            Confirmer = await db.Users.Where(row => row.Id == doc.NguoiXacNhanId).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            CanEdit = header.Status == TrangThaiChungTu.Nhap };
        await readTransaction.CommitAsync(ct);
        return details;
    }

    private async Task ValidateAsync(TransferEdit model, CancellationToken ct)
    {
        CatalogOperations.Validate(model);
        if (model.Lines is null || model.Lines.Count is < 1 or > 100) throw new CatalogInputException("Phiếu cần từ 1 đến 100 dòng hàng.");
        if (!await db.Khos.AnyAsync(row => row.Id == model.FromWarehouseId && row.DangHoatDong, ct)) throw new CatalogInputException("Kho đi không tồn tại hoặc đã ngừng sử dụng.");
        if (!await db.Khos.AnyAsync(row => row.Id == model.ToWarehouseId && row.DangHoatDong, ct)) throw new CatalogInputException("Kho đến không tồn tại hoặc đã ngừng sử dụng.");
        var lines = new HashSet<(int, int, int)>();
        foreach (var line in model.Lines)
        {
            CatalogOperations.Validate(line);
            if (line.Quantity <= 0) throw new CatalogInputException("Số lượng mỗi dòng phải lớn hơn 0.");
            if (line.FromLocationId == line.ToLocationId) throw new CatalogInputException("Vị trí đi và vị trí đến của một dòng phải khác nhau.");
            if (!lines.Add((line.ProductId, line.FromLocationId, line.ToLocationId))) throw new CatalogInputException("Sản phẩm, vị trí đi và vị trí đến bị lặp. Hãy gộp số lượng vào một dòng.");
            if (!await db.SanPhams.AnyAsync(row => row.Id == line.ProductId && row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong, ct))
                throw new CatalogInputException("Sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng hoặc không tồn tại.");
            if (!await db.ViTriKhos.AnyAsync(row => row.Id == line.FromLocationId && row.KhoId == model.FromWarehouseId && row.DangHoatDong, ct))
                throw new CatalogInputException("Vị trí đi phải đang sử dụng và thuộc kho đi.");
            if (!await db.ViTriKhos.AnyAsync(row => row.Id == line.ToLocationId && row.KhoId == model.ToWarehouseId && row.DangHoatDong, ct))
                throw new CatalogInputException("Vị trí đến phải đang sử dụng và thuộc kho đến.");
        }
    }

    private async Task<CatalogResult> WriteAsync(Func<string, Task<int>> mutation, CancellationToken ct)
    {
        try { return await operations.WriteAsync(Policy, mutation, ct); }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }

    private async Task<PhieuChuyenKho> LockAsync(int id, CancellationToken ct)
    {
        await operations.LockAsync($"Transfer:{id}", ct);
        return await db.PhieuChuyenKhos.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
            ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
    }

    private static void Draft(PhieuChuyenKho doc)
    {
        if (doc.TrangThai != TrangThaiChungTu.Nhap) throw new CatalogInputException("Chỉ phiếu nháp mới được sửa, hủy hoặc xác nhận.");
    }

    // Giá trị tồn tính lại từ số lượng và giá, không dùng cột tính toán vì cột đó chỉ cập nhật sau khi lưu.
    private static decimal Value(TonKho stock) => InventoryValuation.Money(stock.SoLuong, stock.DonGiaBinhQuan);

    private async Task<string> PlaceAsync(int productId, int locationId, CancellationToken ct)
    {
        var product = await db.SanPhams.Where(row => row.Id == productId).Select(row => row.MaSanPham).SingleAsync(ct);
        var location = await db.ViTriKhos.Where(row => row.Id == locationId).Select(row => row.MaViTri).SingleAsync(ct);
        return $"sản phẩm {product} tại vị trí {location}";
    }

    private void Audit(string actor, PhieuChuyenKho doc, string action)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action,
            LoaiDoiTuong = AuditType, KhoaDoiTuong = doc.Id.ToString(CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { doc.MaPhieuChuyen, doc.KhoDiId, doc.KhoDenId, doc.TrangThai, Lines = doc.ChiTiets.Count,
                Quantity = doc.ChiTiets.Sum(line => line.SoLuong), Total = doc.ChiTiets.Sum(line => InventoryValuation.Money(line.SoLuong, line.DonGia)) }) });

    private IQueryable<TransferRow> Rows() => db.PhieuChuyenKhos.AsNoTracking().Select(row => new TransferRow
    {
        Id = row.Id, Code = row.MaPhieuChuyen, FromWarehouseId = row.KhoDiId, ToWarehouseId = row.KhoDenId,
        FromWarehouse = row.KhoDi.TenKho, ToWarehouse = row.KhoDen.TenKho, Status = row.TrangThai, CreatedAt = row.NgayTao, ConfirmedAt = row.NgayXacNhan,
        LineCount = row.ChiTiets.Count, Total = row.ChiTiets.Sum(line => line.ThanhTien)
    });

    private Task<List<ChoiceItem>> WarehouseChoicesAsync(CancellationToken ct) => db.Khos.AsNoTracking().OrderBy(row => row.MaKho)
        .Select(row => new ChoiceItem(row.Id, row.TenKho + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
}
