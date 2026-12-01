using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class InventoryDocumentService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    private const string Policy = AppPolicies.ManageWarehouse;
    public async Task<WarehouseDocumentList> ListAsync(WarehouseDocumentKind kind, string? search, int? warehouseId,
        TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var rows = Rows(kind);
        search = CatalogOperations.Clean(search);
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.Partner.Contains(search));
        if (warehouseId.HasValue) rows = rows.Where(row => row.WarehouseId == warehouseId);
        if (status.HasValue) rows = rows.Where(row => row.Status == status);
        if (from.HasValue) { var start = VietnamStart(from.Value); rows = rows.Where(row => row.CreatedAt >= start); }
        if (to.HasValue && to != DateOnly.MaxValue) { var end = VietnamStart(to.Value.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return new() { Kind = kind, Search = search, WarehouseId = warehouseId, Status = status, From = from, To = to,
            Warehouses = await WarehouseChoicesAsync(ct), Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), page, ct) };
    }

    public async Task<WarehouseDocumentEdit?> EditorAsync(WarehouseDocumentKind kind, int id, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var model = new WarehouseDocumentEdit { Kind = kind, Lines = [new()] };
        if (id > 0)
        {
            var doc = await LoadAsync(kind, id, ct);
            if (doc is null || doc.Status != TrangThaiChungTu.Nhap || doc.HasRequest) return null;
            model.Id = id; model.Code = doc.Code; model.RowVersion = Convert.ToBase64String(doc.Entity.RowVersion);
            model.WarehouseId = doc.WarehouseId; model.PartnerId = doc.PartnerId; model.Notes = doc.Notes;
            model.Lines = doc.Lines.Select(line => new WarehouseLineInput { ProductId = line.ProductId, LocationId = line.LocationId, Quantity = line.Quantity, Price = line.Price }).ToList();
        }
        await PopulateAsync(kind, model, ct);
        return model;
    }

    public async Task PopulateAsync(WarehouseDocumentKind kind, WarehouseDocumentEdit model, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        model.Kind = kind;
        model.Lines ??= [];
        var productIds = model.Lines.Select(line => line.ProductId).ToArray();
        var locationIds = model.Lines.Select(line => line.LocationId).ToArray();
        model.Warehouses = await WarehouseChoicesAsync(ct);
        model.Partners = kind == WarehouseDocumentKind.Receipt
            ? await db.NhaCungCaps.AsNoTracking().Where(row => row.DangHoatDong || row.Id == model.PartnerId).OrderBy(row => row.MaNhaCungCap)
                .Select(row => new ChoiceItem(row.Id, row.TenNhaCungCap + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct)
            : await db.BoPhans.AsNoTracking().Where(row => row.DangHoatDong || row.Id == model.PartnerId).OrderBy(row => row.MaBoPhan)
                .Select(row => new ChoiceItem(row.Id, row.TenBoPhan + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
        model.Products = await db.SanPhams.AsNoTracking().Where(row => row.DangHoatDong || productIds.Contains(row.Id)).OrderBy(row => row.MaSanPham)
            .Select(row => new ChoiceItem(row.Id, row.MaSanPham + " — " + EF.Functions.Collate(row.TenSanPham, "Vietnamese_100_CI_AS") + " (" + EF.Functions.Collate(row.DonViTinh.TenDonViTinh, "Vietnamese_100_CI_AS") + ")" + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
        model.Locations = await db.ViTriKhos.AsNoTracking().Where(row => (row.DangHoatDong && row.Kho.DangHoatDong) || locationIds.Contains(row.Id))
            .OrderBy(row => row.KhoId).ThenBy(row => row.MaViTri).Select(row => new WarehouseLocationChoice(row.Id, row.KhoId,
                row.MaViTri + " — " + EF.Functions.Collate(row.TenViTri, "Vietnamese_100_CI_AS") + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
    }

    public Task<CatalogResult> SaveAsync(WarehouseDocumentKind kind, WarehouseDocumentEdit model, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (model.Id < 0 || !Enum.IsDefined(kind)) throw new CatalogInputException("Phiếu không hợp lệ.");
            Document? doc = null;
            if (model.Id > 0)
            {
                await LockAsync($"Document:{kind}:{model.Id}", ct);
                doc = await LoadAsync(kind, model.Id, ct) ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
                Editable(doc);
                CatalogOperations.Version(doc.Entity, model.RowVersion);
                if (doc.WarehouseId != model.WarehouseId) throw new CatalogInputException("Không đổi kho của phiếu đã lưu. Hãy hủy phiếu nháp và tạo phiếu mới.");
            }
            model.Notes = CatalogOperations.Clean(model.Notes);
            await ValidateAsync(kind, model, ct);
            var created = doc is null;
            if (doc is null)
            {
                var code = $"{(kind == WarehouseDocumentKind.Receipt ? "PN" : "PX")}-{clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}";
                Entity entity = kind == WarehouseDocumentKind.Receipt
                    ? new PhieuNhap { MaPhieuNhap = code, KhoId = model.WarehouseId, NguoiTaoId = actor, NgayTao = clock.GetUtcNow() }
                    : new PhieuXuat { MaPhieuXuat = code, KhoId = model.WarehouseId, NguoiTaoId = actor, NgayTao = clock.GetUtcNow() };
                db.Add(entity); doc = new(entity);
            }
            if (doc.Entity is PhieuNhap receipt)
            {
                receipt.NhaCungCapId = model.PartnerId; receipt.GhiChu = model.Notes;
                if (!created)
                {
                    db.ChiTietPhieuNhaps.RemoveRange(receipt.ChiTiets);
                    db.Entry(receipt).Property(row => row.GhiChu).IsModified = true;
                    await db.SaveChangesAsync(ct); receipt.ChiTiets.Clear();
                }
                foreach (var line in model.Lines) receipt.ChiTiets.Add(new() { KhoId = model.WarehouseId, SanPhamId = line.ProductId, ViTriKhoId = line.LocationId, SoLuong = line.Quantity, DonGia = line.Price });
            }
            else if (doc.Entity is PhieuXuat issue)
            {
                issue.BoPhanId = model.PartnerId; issue.GhiChu = model.Notes;
                if (!created)
                {
                    db.ChiTietPhieuXuats.RemoveRange(issue.ChiTiets);
                    db.Entry(issue).Property(row => row.GhiChu).IsModified = true;
                    await db.SaveChangesAsync(ct); issue.ChiTiets.Clear();
                }
                foreach (var line in model.Lines) issue.ChiTiets.Add(new() { KhoId = model.WarehouseId, SanPhamId = line.ProductId, ViTriKhoId = line.LocationId, SoLuong = line.Quantity, DonGia = 0 });
            }
            await db.SaveChangesAsync(ct);
            Audit(actor, kind, doc, created ? "Tạo phiếu nháp" : "Sửa phiếu nháp");
            return doc.Entity.Id;
        }, ct);

    public Task<CatalogResult> ConfirmAsync(WarehouseDocumentKind kind, int id, string? version, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (!Enum.IsDefined(kind) || id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            await LockAsync($"Document:{kind}:{id}", ct);
            var doc = await LoadAsync(kind, id, ct) ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
            if (doc.Status == TrangThaiChungTu.DaXacNhan) return id; // Lặp request không tác động tồn/audit lần nữa.
            Editable(doc);
            CatalogOperations.Version(doc.Entity, version);
            await ValidateAsync(kind, new() { WarehouseId = doc.WarehouseId, PartnerId = doc.PartnerId,
                Lines = doc.Lines.Select(line => new WarehouseLineInput { ProductId = line.ProductId, LocationId = line.LocationId, Quantity = line.Quantity, Price = line.Price }).ToList() }, ct);
            var lines = doc.Lines.OrderBy(line => line.ProductId).ThenBy(line => line.LocationId).ToList();
            // Khóa theo thứ tự nhất quán trước đọc tồn, gồm cả dòng tồn chưa tồn tại.
            foreach (var line in lines) await LockAsync($"Stock:{line.ProductId}:{line.LocationId}", ct);
            decimal total = 0;
            foreach (var line in lines)
            {
                var stock = await db.TonKhos.FromSqlInterpolated($"SELECT * FROM dbo.TonKho WITH (UPDLOCK, HOLDLOCK) WHERE SanPhamId = {line.ProductId} AND ViTriKhoId = {line.LocationId}").SingleOrDefaultAsync(ct);
                if (stock is null)
                {
                    if (kind == WarehouseDocumentKind.Issue) throw new CatalogInputException("Sản phẩm chưa có tồn tại vị trí đã chọn.");
                    stock = new() { SanPhamId = line.ProductId, ViTriKhoId = line.LocationId };
                    db.TonKhos.Add(stock);
                }
                var beforeQuantity = stock.SoLuong; var beforeValue = stock.GiaTriTon;
                if (kind == WarehouseDocumentKind.Receipt)
                {
                    var after = stock.SoLuong + line.Quantity;
                    if (after >= InventoryValuation.QuantityLimit) throw new CatalogInputException("Tổng số lượng tồn vượt giới hạn lưu trữ.");
                    stock.DonGiaBinhQuan = InventoryValuation.Average(beforeValue, line.Total, after);
                    stock.SoLuong = after;
                }
                else
                {
                    if (stock.SoLuong < line.Quantity) throw new CatalogInputException($"Không đủ tồn cho sản phẩm #{line.ProductId} tại vị trí #{line.LocationId}. Tồn hiện tại: {stock.SoLuong:N3}.");
                    ((ChiTietPhieuXuat)line.Entity).DonGia = stock.DonGiaBinhQuan;
                    stock.SoLuong -= line.Quantity;
                }
                var afterValue = InventoryValuation.Money(stock.SoLuong, stock.DonGiaBinhQuan);
                total += kind == WarehouseDocumentKind.Receipt ? line.Total : InventoryValuation.Money(line.Quantity, stock.DonGiaBinhQuan);
                if (total >= InventoryValuation.MoneyLimit) throw new CatalogInputException("Tổng giá trị phiếu vượt giới hạn lưu trữ.");
                db.LichSuKhos.Add(new() { SanPhamId = line.ProductId, ViTriKhoId = line.LocationId,
                    LoaiBienDong = kind == WarehouseDocumentKind.Receipt ? LoaiBienDongKho.NhapKho : LoaiBienDongKho.XuatKho,
                    ChiTietPhieuNhapId = kind == WarehouseDocumentKind.Receipt ? line.Entity.Id : null,
                    ChiTietPhieuXuatId = kind == WarehouseDocumentKind.Issue ? line.Entity.Id : null,
                    SoLuongTruoc = beforeQuantity, SoLuongBienDong = kind == WarehouseDocumentKind.Receipt ? line.Quantity : -line.Quantity,
                    SoLuongSau = stock.SoLuong, GiaTriTonTruoc = beforeValue, GiaTriTonSau = afterValue,
                    NguoiThucHienId = actor, NgayTao = clock.GetUtcNow(), LyDo = "Xác nhận " + doc.Code });
            }
            var confirmedAt = clock.GetUtcNow();
            if (doc.Entity is PhieuNhap receipt) { receipt.TrangThai = TrangThaiChungTu.DaXacNhan; receipt.NguoiXacNhanId = actor; receipt.NgayXacNhan = confirmedAt; }
            else if (doc.Entity is PhieuXuat issue) { issue.TrangThai = TrangThaiChungTu.DaXacNhan; issue.NguoiXacNhanId = actor; issue.NgayXacNhan = confirmedAt; }
            await db.SaveChangesAsync(ct);
            Audit(actor, kind, doc, "Xác nhận phiếu");
            return id;
        }, ct);

    public Task<CatalogResult> CancelAsync(WarehouseDocumentKind kind, int id, string? version, CancellationToken ct)
        => WriteAsync(async actor =>
        {
            if (!Enum.IsDefined(kind) || id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            await LockAsync($"Document:{kind}:{id}", ct);
            var doc = await LoadAsync(kind, id, ct) ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
            if (doc.Status == TrangThaiChungTu.DaHuy) return id;
            Editable(doc); CatalogOperations.Version(doc.Entity, version);
            if (doc.Entity is PhieuNhap receipt) receipt.TrangThai = TrangThaiChungTu.DaHuy;
            else if (doc.Entity is PhieuXuat issue) issue.TrangThai = TrangThaiChungTu.DaHuy;
            Audit(actor, kind, doc, "Hủy phiếu nháp");
            return id;
        }, ct);

    public async Task<WarehouseDocumentDetails?> DetailsAsync(WarehouseDocumentKind kind, int id, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        // Giữ header, dòng hàng và rowversion của trang xác nhận cùng một phiên bản.
        await using var readTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var header = await Rows(kind).SingleOrDefaultAsync(row => row.Id == id, ct);
        if (header is null) return null;
        var doc = (await LoadAsync(kind, id, ct))!;
        var lines = kind == WarehouseDocumentKind.Receipt
            ? await db.ChiTietPhieuNhaps.AsNoTracking().Where(row => row.PhieuNhapId == id).OrderBy(row => row.Id)
                .Select(row => new WarehouseDocumentLine(row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh, row.ViTriKho.TenViTri, row.SoLuong, row.DonGia, row.ThanhTien)).ToListAsync(ct)
            : await db.ChiTietPhieuXuats.AsNoTracking().Where(row => row.PhieuXuatId == id).OrderBy(row => row.Id)
                .Select(row => new WarehouseDocumentLine(row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh, row.ViTriKho.TenViTri, row.SoLuong, row.DonGia, row.ThanhTien)).ToListAsync(ct);
        var type = Type(kind); var key = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var events = await (from audit in db.NhatKyHoatDongs.AsNoTracking() join user in db.Users.AsNoTracking() on audit.NguoiThucHienId equals user.Id
            where audit.LoaiDoiTuong == type && audit.KhoaDoiTuong == key orderby audit.Id
            select new WarehouseDocumentEvent(audit.ThoiGian, user.HoTen, audit.LoaiThaoTac)).ToListAsync(ct);
        var details = new WarehouseDocumentDetails { Kind = kind, Header = header, RowVersion = Convert.ToBase64String(doc.Entity.RowVersion), Notes = doc.Notes, Lines = lines, Events = events,
            Creator = await db.Users.Where(row => row.Id == doc.Creator).Select(row => row.HoTen).SingleAsync(ct),
            Confirmer = await db.Users.Where(row => row.Id == doc.Confirmer).Select(row => row.HoTen).SingleOrDefaultAsync(ct), CanEdit = doc.Status == TrangThaiChungTu.Nhap && !doc.HasRequest };
        await readTransaction.CommitAsync(ct);
        return details;
    }

    private async Task ValidateAsync(WarehouseDocumentKind kind, WarehouseDocumentEdit model, CancellationToken ct)
    {
        CatalogOperations.Validate(model);
        if (model.Lines is null || model.Lines.Count is < 1 or > 100) throw new CatalogInputException("Phiếu cần từ 1 đến 100 dòng hàng.");
        if (!await db.Khos.AnyAsync(row => row.Id == model.WarehouseId && row.DangHoatDong, ct)) throw new CatalogInputException("Kho không tồn tại hoặc đã ngừng sử dụng.");
        var partnerValid = kind == WarehouseDocumentKind.Receipt
            ? await db.NhaCungCaps.AnyAsync(row => row.Id == model.PartnerId && row.DangHoatDong, ct)
            : await db.BoPhans.AnyAsync(row => row.Id == model.PartnerId && row.DangHoatDong, ct);
        if (!partnerValid) throw new CatalogInputException("Nhà cung cấp/bộ phận không tồn tại hoặc đã ngừng sử dụng.");
        var pairs = new HashSet<(int, int)>(); decimal total = 0;
        foreach (var line in model.Lines)
        {
            CatalogOperations.Validate(line);
            if (line.Quantity <= 0) throw new CatalogInputException("Số lượng mỗi dòng phải lớn hơn 0.");
            if (!pairs.Add((line.ProductId, line.LocationId))) throw new CatalogInputException("Sản phẩm và vị trí bị lặp. Hãy gộp số lượng vào một dòng.");
            if (!await db.SanPhams.AnyAsync(row => row.Id == line.ProductId && row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong, ct))
                throw new CatalogInputException("Sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng hoặc không tồn tại.");
            if (!await db.ViTriKhos.AnyAsync(row => row.Id == line.LocationId && row.KhoId == model.WarehouseId && row.DangHoatDong, ct))
                throw new CatalogInputException("Vị trí phải đang sử dụng và thuộc đúng kho của phiếu.");
            if (kind == WarehouseDocumentKind.Receipt) total += InventoryValuation.Money(line.Quantity, line.Price);
            if (total >= InventoryValuation.MoneyLimit) throw new CatalogInputException("Tổng giá trị phiếu vượt giới hạn lưu trữ.");
        }
    }
    private async Task<CatalogResult> WriteAsync(Func<string, Task<int>> mutation, CancellationToken ct)
    {
        try { return await operations.WriteAsync(Policy, mutation, ct); }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }
    private async Task LockAsync(string resource, CancellationToken ct)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource=@resource, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000; SELECT @result;";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@resource"; parameter.DbType = DbType.String; parameter.Size = 255; parameter.Value = "QuanLyKhoKCN:" + resource; command.Parameters.Add(parameter);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) < 0) throw new CatalogInputException("Phiếu hoặc tồn kho đang được xử lý. Hãy tải lại và thử lại.", conflict: true);
    }
    private void Audit(string actor, WarehouseDocumentKind kind, Document doc, string action)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), LoaiThaoTac = action,
            LoaiDoiTuong = Type(kind), KhoaDoiTuong = doc.Entity.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { doc.Code, doc.WarehouseId, doc.PartnerId, doc.Status, Lines = doc.Lines.Count, Total = doc.Lines.Sum(line => line.Total) }) });
    private static string Type(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt ? "PhieuNhap" : "PhieuXuat";
    private static DateTimeOffset VietnamStart(DateOnly day) => day == DateOnly.MinValue ? DateTimeOffset.MinValue : new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));
    private static void Editable(Document doc)
    {
        if (doc.HasRequest) throw new CatalogInputException("Phiếu liên kết yêu cầu cấp phát cần xử lý trong luồng cấp phát.");
        if (doc.Status != TrangThaiChungTu.Nhap) throw new CatalogInputException("Chỉ phiếu nháp mới được sửa, hủy hoặc xác nhận.");
    }
    private async Task<Document?> LoadAsync(WarehouseDocumentKind kind, int id, CancellationToken ct)
    {
        Entity? entity = kind == WarehouseDocumentKind.Receipt
            ? await db.PhieuNhaps.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
            : await db.PhieuXuats.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct);
        return entity is null ? null : new(entity);
    }
    private IQueryable<WarehouseDocumentRow> Rows(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt
        ? db.PhieuNhaps.AsNoTracking().Select(row => new WarehouseDocumentRow { Id = row.Id, Code = row.MaPhieuNhap, WarehouseId = row.KhoId,
            Warehouse = row.Kho.TenKho, Partner = row.NhaCungCap.TenNhaCungCap, Status = row.TrangThai, CreatedAt = row.NgayTao, ConfirmedAt = row.NgayXacNhan, Total = row.ChiTiets.Sum(line => line.ThanhTien) })
        : db.PhieuXuats.AsNoTracking().Select(row => new WarehouseDocumentRow { Id = row.Id, Code = row.MaPhieuXuat, WarehouseId = row.KhoId,
            Warehouse = row.Kho.TenKho, Partner = row.BoPhan.TenBoPhan, Status = row.TrangThai, CreatedAt = row.NgayTao, ConfirmedAt = row.NgayXacNhan, Total = row.ChiTiets.Sum(line => line.ThanhTien) });
    private Task<List<ChoiceItem>> WarehouseChoicesAsync(CancellationToken ct) => db.Khos.AsNoTracking().OrderBy(row => row.MaKho)
        .Select(row => new ChoiceItem(row.Id, row.TenKho + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);

    private sealed class Document(Entity entity)
    {
        public Entity Entity { get; } = entity;
        private PhieuNhap? Receipt => Entity as PhieuNhap;
        private PhieuXuat? Issue => Entity as PhieuXuat;
        public string Code => Receipt?.MaPhieuNhap ?? Issue!.MaPhieuXuat;
        public int WarehouseId => Receipt?.KhoId ?? Issue!.KhoId;
        public int PartnerId => Receipt?.NhaCungCapId ?? Issue!.BoPhanId;
        public string? Notes => Receipt?.GhiChu ?? Issue?.GhiChu;
        public string Creator => Receipt?.NguoiTaoId ?? Issue!.NguoiTaoId;
        public string? Confirmer => Receipt?.NguoiXacNhanId ?? Issue?.NguoiXacNhanId;
        public TrangThaiChungTu Status => Receipt?.TrangThai ?? Issue!.TrangThai;
        public bool HasRequest => Issue?.YeuCauCapPhatId is not null || (Issue?.ChiTiets.Any(line => line.ChiTietYeuCauId.HasValue) ?? false);
        public IReadOnlyList<Line> Lines => Receipt is not null
            ? Receipt.ChiTiets.Select(line => new Line(line, line.SanPhamId, line.ViTriKhoId, line.SoLuong, line.DonGia, line.ThanhTien)).ToList()
            : Issue!.ChiTiets.Select(line => new Line(line, line.SanPhamId, line.ViTriKhoId, line.SoLuong, line.DonGia, line.ThanhTien)).ToList();
    }
    private sealed record Line(Entity Entity, int ProductId, int LocationId, decimal Quantity, decimal Price, decimal Total);
}
