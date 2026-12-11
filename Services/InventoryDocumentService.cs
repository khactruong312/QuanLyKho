using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed class InventoryDocumentService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    /// <summary>Phiếu nhập cần quyền Nhập kho, phiếu xuất cần quyền Xuất kho.</summary>
    private static string Policy(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt ? AppPermissions.Receipts : AppPermissions.Issues;
    public async Task<WarehouseDocumentList> ListAsync(WarehouseDocumentKind kind, string? search, int? warehouseId,
        TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        search = CatalogOperations.Clean(search);
        var rows = Filter(Rows(kind), search, warehouseId, status, from, to);
        return new() { Kind = kind, Search = search, WarehouseId = warehouseId, Status = status, From = from, To = to,
            Warehouses = await WarehouseChoicesAsync(ct), Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), page, ct) };
    }

    /// <summary>Mọi dòng hàng của các phiếu khớp bộ lọc danh sách (phiếu mới nhất trước); null nếu quá nhiều dòng.</summary>
    public async Task<IReadOnlyList<WarehouseExportLine>?> ExportAsync(WarehouseDocumentKind kind, string? search, int? warehouseId,
        TrangThaiChungTu? status, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        var ids = Filter(Rows(kind), CatalogOperations.Clean(search), warehouseId, status, from, to).Select(row => row.Id);
        var lines = kind == WarehouseDocumentKind.Receipt
            ? db.ChiTietPhieuNhaps.AsNoTracking().Where(line => ids.Contains(line.PhieuNhapId)).OrderByDescending(line => line.PhieuNhapId).ThenBy(line => line.Id)
                .Select(line => new WarehouseExportLine(line.PhieuNhap.MaPhieuNhap, line.PhieuNhap.NgayTao, line.PhieuNhap.NgayXacNhan, line.PhieuNhap.Kho.TenKho,
                    line.PhieuNhap.NhaCungCap.TenNhaCungCap, null, line.PhieuNhap.TrangThai, line.SanPham.MaSanPham, line.SanPham.TenSanPham,
                    line.SanPham.DonViTinh.TenDonViTinh, line.ViTriKho.TenViTri, line.SoLuong, line.DonGia, line.ThanhTien))
            : db.ChiTietPhieuXuats.AsNoTracking().Where(line => ids.Contains(line.PhieuXuatId)).OrderByDescending(line => line.PhieuXuatId).ThenBy(line => line.Id)
                .Select(line => new WarehouseExportLine(line.PhieuXuat.MaPhieuXuat, line.PhieuXuat.NgayTao, line.PhieuXuat.NgayXacNhan, line.PhieuXuat.Kho.TenKho,
                    line.PhieuXuat.BoPhan.TenBoPhan, line.PhieuXuat.YeuCauCapPhat!.MaYeuCau, line.PhieuXuat.TrangThai, line.SanPham.MaSanPham, line.SanPham.TenSanPham,
                    line.SanPham.DonViTinh.TenDonViTinh, line.ViTriKho.TenViTri, line.SoLuong, line.DonGia, line.ThanhTien));
        return await CatalogOperations.ExportRowsAsync(lines, ct);
    }

    private static IQueryable<WarehouseDocumentRow> Filter(IQueryable<WarehouseDocumentRow> rows, string? search, int? warehouseId,
        TrangThaiChungTu? status, DateOnly? from, DateOnly? to)
    {
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.Partner.Contains(search));
        if (warehouseId.HasValue) rows = rows.Where(row => row.WarehouseId == warehouseId);
        if (status.HasValue) rows = rows.Where(row => row.Status == status);
        if (from.HasValue) { var start = CatalogOperations.VietnamStart(from.Value); rows = rows.Where(row => row.CreatedAt >= start); }
        if (to.HasValue && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.Value.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return rows;
    }

    public async Task<WarehouseDocumentEdit?> EditorAsync(WarehouseDocumentKind kind, int id, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        var model = new WarehouseDocumentEdit { Kind = kind, Lines = [new()] };
        if (id > 0)
        {
            var doc = await LoadAsync(kind, id, ct);
            if (doc is null || doc.Status != TrangThaiChungTu.Nhap) return null;
            if (doc.RequestId is not null) await operations.DemandAsync(AppPermissions.IssueSupplies, ct);
            model.RequestId = doc.RequestId;
            model.Id = id; model.Code = doc.Code; model.RowVersion = Convert.ToBase64String(doc.Entity.RowVersion);
            model.WarehouseId = doc.WarehouseId; model.PartnerId = doc.PartnerId; model.Notes = doc.Notes;
            model.Lines = doc.Lines.Select(line => new WarehouseLineInput { ProductId = line.ProductId, LocationId = line.LocationId, Quantity = line.Quantity, Price = line.Price }).ToList();
        }
        await PopulateAsync(kind, model, ct);
        return model;
    }

    /// <summary>
    /// Phiếu mới có sẵn một dòng cho sản phẩm vừa quét ở trang In &amp; Quét: số lượng 1, vị trí đã chọn
    /// (phiếu nhập không chọn vị trí thì lấy vị trí mặc định của sản phẩm) và kho của vị trí đó.
    /// Sản phẩm hoặc vị trí không còn dùng được thì bỏ qua, như mở phiếu trống. Chỉ điền form, không ghi dữ liệu.
    /// </summary>
    public async Task<WarehouseDocumentEdit?> StarterAsync(WarehouseDocumentKind kind, int? productId, int? locationId, CancellationToken ct)
    {
        var model = await EditorAsync(kind, 0, ct);
        if (model is null || productId is not > 0) return model;
        var product = await db.SanPhams.AsNoTracking()
            .Where(row => row.Id == productId && row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong)
            .Select(row => new { row.Id, row.ViTriMacDinhId }).SingleOrDefaultAsync(ct);
        if (product is null) return model;
        var wanted = locationId ?? (kind == WarehouseDocumentKind.Receipt ? product.ViTriMacDinhId : null);
        var location = wanted is not > 0 ? null : await db.ViTriKhos.AsNoTracking()
            .Where(row => row.Id == wanted && row.DangHoatDong && row.Kho.DangHoatDong)
            .Select(row => new { row.Id, row.KhoId }).SingleOrDefaultAsync(ct);
        model.Lines = [new() { ProductId = product.Id, LocationId = location?.Id ?? 0, Quantity = 1 }];
        if (location is not null) model.WarehouseId = location.KhoId;
        return model;
    }

    /// <summary>
    /// Phiếu nháp mới chép kho, nhà cung cấp/bộ phận, ghi chú và dòng hàng của một phiếu cũ, thường là phiếu vừa hủy vì nhập sai.
    /// Phiếu xuất theo yêu cầu không chép được: Thủ kho xuất lại từ trang yêu cầu. Chỉ điền form, không ghi dữ liệu.
    /// </summary>
    public async Task<WarehouseDocumentEdit?> CopyAsync(WarehouseDocumentKind kind, int sourceId, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        var source = sourceId > 0 ? await LoadAsync(kind, sourceId, ct) : null;
        if (source is null || source.RequestId is not null) return null;
        var model = new WarehouseDocumentEdit
        {
            Kind = kind, WarehouseId = source.WarehouseId, PartnerId = source.PartnerId, Notes = source.Notes, CopiedFrom = source.Code,
            Lines = source.Lines.OrderBy(line => line.Entity.Id)
                .Select(line => new WarehouseLineInput { ProductId = line.ProductId, LocationId = line.LocationId, Quantity = line.Quantity, Price = kind == WarehouseDocumentKind.Receipt ? line.Price : 0 }).ToList()
        };
        await PopulateAsync(kind, model, ct);
        return model;
    }

    /// <summary>Mở phiếu xuất mới cho yêu cầu đã duyệt, gợi ý vị trí theo số tồn hiện có.</summary>
    public async Task<WarehouseDocumentEdit?> RequestEditorAsync(int requestId, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.IssueSupplies, ct);
        var model = new WarehouseDocumentEdit { Kind = WarehouseDocumentKind.Issue, RequestId = requestId };
        await PopulateAsync(WarehouseDocumentKind.Issue, model, ct);
        if (model.RequestCode is null || model.RequestLines.All(line => line.Remaining <= 0)) return null;
        var productIds = model.RequestLines.Where(line => line.Remaining > 0).Select(line => line.ProductId).ToArray();
        var stocks = await db.TonKhos.AsNoTracking()
            .Where(row => productIds.Contains(row.SanPhamId) && row.SoLuong > 0 && row.ViTriKho.KhoId == model.WarehouseId && row.ViTriKho.DangHoatDong)
            .OrderBy(row => row.ViTriKho.MaViTri).Select(row => new { row.SanPhamId, row.ViTriKhoId, row.SoLuong }).ToListAsync(ct);
        foreach (var line in model.RequestLines)
        {
            var remaining = line.Remaining;
            foreach (var stock in stocks.Where(row => row.SanPhamId == line.ProductId))
            {
                if (remaining <= 0 || model.Lines.Count == 100) break;
                var quantity = Math.Min(remaining, stock.SoLuong);
                model.Lines.Add(new() { ProductId = line.ProductId, LocationId = stock.ViTriKhoId, Quantity = quantity });
                remaining -= quantity;
            }
        }
        if (model.Lines.Count == 0) model.Lines.Add(new());
        return model;
    }

    public async Task PopulateAsync(WarehouseDocumentKind kind, WarehouseDocumentEdit model, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        model.Kind = kind;
        model.Lines ??= [];
        if (kind == WarehouseDocumentKind.Issue && model.Id > 0)
            model.RequestId = await db.PhieuXuats.AsNoTracking().Where(row => row.Id == model.Id).Select(row => row.YeuCauCapPhatId).SingleOrDefaultAsync(ct);
        if (model.RequestId is { } requestId) await PopulateRequestAsync(model, requestId, ct);
        var requestProducts = model.RequestLines.Select(line => line.ProductId).ToArray();
        var linked = model.RequestId.HasValue;
        var productIds = model.Lines.Select(line => line.ProductId).ToArray();
        var locationIds = model.Lines.Select(line => line.LocationId).ToArray();
        model.Warehouses = await WarehouseChoicesAsync(ct);
        model.Partners = kind == WarehouseDocumentKind.Receipt
            ? await db.NhaCungCaps.AsNoTracking().Where(row => row.DangHoatDong || row.Id == model.PartnerId).OrderBy(row => row.MaNhaCungCap)
                .Select(row => new ChoiceItem(row.Id, row.TenNhaCungCap + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct)
            : await db.BoPhans.AsNoTracking().Where(row => row.DangHoatDong || row.Id == model.PartnerId).OrderBy(row => row.MaBoPhan)
                .Select(row => new ChoiceItem(row.Id, row.TenBoPhan + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct);
        model.Products = await db.SanPhams.AsNoTracking().Where(row => linked ? requestProducts.Contains(row.Id) : row.DangHoatDong || productIds.Contains(row.Id)).OrderBy(row => row.MaSanPham)
            .Select(row => new ChoiceItem(row.Id, row.MaSanPham + " — " + EF.Functions.Collate(row.TenSanPham, "Vietnamese_100_CI_AS") + " (" + EF.Functions.Collate(row.DonViTinh.TenDonViTinh, "Vietnamese_100_CI_AS") + ")" + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
        model.Locations = await db.ViTriKhos.AsNoTracking().Where(row => (row.DangHoatDong && row.Kho.DangHoatDong) || locationIds.Contains(row.Id))
            .OrderBy(row => row.KhoId).ThenBy(row => row.MaViTri).Select(row => new WarehouseLocationChoice(row.Id, row.KhoId,
                row.MaViTri + " — " + EF.Functions.Collate(row.TenViTri, "Vietnamese_100_CI_AS") + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
    }

    /// <summary>Tìm đúng một sản phẩm theo barcode, mã QR trên tem hoặc mã sản phẩm. Không tìm gần đúng.</summary>
    public async Task<DocumentScanResult> ScanAsync(WarehouseDocumentKind kind, string? code, CancellationToken ct)
    {
        await operations.DemandAsync(Policy(kind), ct);
        static DocumentScanResult Fail(string message) => new(false, 0, "", message);
        code = CatalogOperations.Clean(code);
        if (code is null) return Fail(ProductCodeLookup.Empty);
        if (code.Length > ProductCodeLookup.MaxLength) return Fail(ProductCodeLookup.TooLong);
        var matches = await ProductCodeLookup.FindAsync(db, code, ct);
        if (matches.Count == 0) return Fail(ProductCodeLookup.NotFound(code));
        // Tính cả sản phẩm đã ngừng: một mã trỏ tới hai sản phẩm thì không tự chọn.
        if (matches.Count > 1) return Fail($"Mã “{code}” trùng với {matches.Count} sản phẩm ({string.Join(", ", matches.Select(row => row.Code))}). Hãy chọn sản phẩm bằng tay.");
        var product = matches[0];
        return product.Usable ? new(true, product.Id, $"{product.Code} — {product.Name}", "")
            : Fail($"{product.Code} — {product.Name}: sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng.");
    }

    public Task<CatalogResult> SaveAsync(WarehouseDocumentKind kind, WarehouseDocumentEdit model, CancellationToken ct)
        => WriteAsync(kind, async actor =>
        {
            if (model.Id < 0 || !Enum.IsDefined(kind)) throw new CatalogInputException("Phiếu không hợp lệ.");
            Document? doc = null;
            YeuCauCapPhat? request = null;
            if (model.Id > 0)
            {
                (doc, request) = await LockDocumentAsync(kind, model.Id, ct);
                Editable(doc);
                CatalogOperations.Version(doc.Entity, model.RowVersion);
                if (doc.WarehouseId != model.WarehouseId) throw new CatalogInputException("Không đổi kho của phiếu đã lưu. Hãy hủy phiếu nháp và tạo phiếu mới.");
            }
            else if (model.RequestId is { } requestId)
            {
                if (kind != WarehouseDocumentKind.Issue) throw new CatalogInputException("Chỉ phiếu xuất mới được gắn với yêu cầu cấp phát.");
                request = await LockRequestAsync(requestId, ct);
            }
            model.Notes = CatalogOperations.Clean(model.Notes);
            await ValidateAsync(kind, model, ct);
            if (request is not null) await ValidateRequestAsync(request, model, ct);
            var requestLines = request?.ChiTiets.ToDictionary(line => line.SanPhamId, line => line.Id);
            var created = doc is null;
            if (doc is null)
            {
                var code = $"{(kind == WarehouseDocumentKind.Receipt ? "PN" : "PX")}-{clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}";
                Entity entity = kind == WarehouseDocumentKind.Receipt
                    ? new PhieuNhap { MaPhieuNhap = code, KhoId = model.WarehouseId, NguoiTaoId = actor, NgayTao = clock.GetUtcNow() }
                    : new PhieuXuat { MaPhieuXuat = code, KhoId = model.WarehouseId, NguoiTaoId = actor, NgayTao = clock.GetUtcNow(), YeuCauCapPhatId = request?.Id };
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
                foreach (var line in model.Lines) issue.ChiTiets.Add(new() { KhoId = model.WarehouseId, SanPhamId = line.ProductId, ViTriKhoId = line.LocationId,
                    ChiTietYeuCauId = requestLines?[line.ProductId], SoLuong = line.Quantity, DonGia = 0 });
            }
            await db.SaveChangesAsync(ct);
            Audit(actor, kind, doc, created ? "Tạo phiếu nháp" : "Sửa phiếu nháp");
            return doc.Entity.Id;
        }, ct);

    public Task<CatalogResult> ConfirmAsync(WarehouseDocumentKind kind, int id, string? version, CancellationToken ct)
        => WriteAsync(kind, async actor =>
        {
            if (!Enum.IsDefined(kind) || id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            var (doc, request) = await LockDocumentAsync(kind, id, ct);
            if (doc.Status == TrangThaiChungTu.DaXacNhan) return id; // Lặp request không tác động tồn/audit lần nữa.
            Editable(doc);
            CatalogOperations.Version(doc.Entity, version);
            var content = new WarehouseDocumentEdit { Id = id, WarehouseId = doc.WarehouseId, PartnerId = doc.PartnerId,
                Lines = doc.Lines.Select(line => new WarehouseLineInput { ProductId = line.ProductId, LocationId = line.LocationId, Quantity = line.Quantity, Price = line.Price }).ToList() };
            await ValidateAsync(kind, content, ct);
            if (request is not null) await ValidateRequestAsync(request, content, ct);
            var lines = doc.Lines.OrderBy(line => line.ProductId).ThenBy(line => line.LocationId).ToList();
            // Khóa theo thứ tự nhất quán trước đọc tồn, gồm cả dòng tồn chưa tồn tại.
            foreach (var line in lines) await operations.LockAsync($"Stock:{line.ProductId}:{line.LocationId}", ct);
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
                    if (stock.SoLuong < line.Quantity) throw new CatalogInputException($"Không đủ tồn cho sản phẩm #{line.ProductId} tại vị trí #{line.LocationId}. Tồn hiện tại: {stock.SoLuong:#,##0.###}.");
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
            if (request is not null)
            {
                foreach (var line in lines) request.ChiTiets.Single(row => row.SanPhamId == line.ProductId).SoLuongDaCap += line.Quantity;
                request.TrangThai = request.ChiTiets.All(row => row.SoLuongDaCap == row.SoLuongDuyet) ? TrangThaiYeuCau.HoanThanh : TrangThaiYeuCau.DangCapPhat;
            }
            await db.SaveChangesAsync(ct);
            Audit(actor, kind, doc, "Xác nhận phiếu");
            if (request is not null) AuditRequest(actor, request, doc.Code);
            return id;
        }, ct);

    public Task<CatalogResult> CancelAsync(WarehouseDocumentKind kind, int id, string? version, CancellationToken ct)
        => WriteAsync(kind, async actor =>
        {
            if (!Enum.IsDefined(kind) || id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
            var (doc, _) = await LockDocumentAsync(kind, id, ct);
            if (doc.Status == TrangThaiChungTu.DaHuy) return id;
            Editable(doc); CatalogOperations.Version(doc.Entity, version);
            if (doc.Entity is PhieuNhap receipt) receipt.TrangThai = TrangThaiChungTu.DaHuy;
            else if (doc.Entity is PhieuXuat issue) issue.TrangThai = TrangThaiChungTu.DaHuy;
            Audit(actor, kind, doc, "Hủy phiếu nháp");
            return id;
        }, ct);

    /// <summary>
    /// Quản trị viên hủy phiếu nhập/xuất đã xác nhận vì lập sai. Tồn từng dòng trở về như khi chưa xác nhận phiếu, ghi bằng dòng lịch sử
    /// HuyNhapKho/HuyXuatKho gắn với dòng phiếu cũ; phiếu cũ giữ nguyên nội dung, chuyển sang "Đã hủy sau xác nhận" kèm lý do.
    /// Hủy phiếu nhập cần vị trí còn đủ số đã nhập (hàng đã xuất thì hủy phiếu xuất đó trước). Giá trị bớt đi đúng thành tiền của dòng;
    /// nếu giá vốn đã đổi vì các phiếu sau mà phần còn lại âm thì giá trị còn lại tính là 0.
    /// Phiếu xuất theo yêu cầu cấp phát thì số đã cấp của yêu cầu giảm tương ứng để Thủ kho xuất lại.
    /// </summary>
    public async Task<CatalogResult> CancelConfirmedAsync(WarehouseDocumentKind kind, int id, string? version, string? reason, CancellationToken ct)
    {
        try
        {
            // Cần cả quyền hủy phiếu đã xác nhận lẫn quyền nhập kho (phiếu nhập) hoặc xuất kho (phiếu xuất).
            await operations.DemandAsync(Policy(kind), ct);
            return await operations.WriteAsync(AppPermissions.CancelConfirmed, async actor =>
            {
                if (!Enum.IsDefined(kind) || id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.");
                reason = CatalogOperations.Clean(reason);
                if (reason is null) throw new CatalogInputException("Vui lòng ghi lý do hủy phiếu.");
                if (reason.Length > CancelReasonLength) throw new CatalogInputException($"Lý do hủy tối đa {CancelReasonLength} ký tự.");
                var (doc, request) = await LockDocumentAsync(kind, id, ct, issuer: false);
                if (doc.Status == TrangThaiChungTu.DaHuySauXacNhan) return id; // Bấm lặp không trả tồn lần nữa.
                if (doc.Status != TrangThaiChungTu.DaXacNhan) throw new CatalogInputException("Chỉ hủy theo cách này với phiếu đã xác nhận. Phiếu nháp dùng nút “Hủy phiếu nháp”.");
                if (!doc.RequestLinkValid) throw new CatalogInputException("Liên kết giữa phiếu và yêu cầu cấp phát không hợp lệ. Hãy liên hệ quản trị viên.");
                // Lập phiếu trả cũng khóa "Document:{loại}:{id}", nên danh sách này không đổi cho tới khi hủy xong.
                var activeReturns = await ReturnsOf(kind, id).Where(row => row.TrangThai == TrangThaiChungTu.DaXacNhan).OrderBy(row => row.Id).Select(row => row.MaPhieuTra).ToListAsync(ct);
                if (activeReturns.Count > 0)
                    throw new CatalogInputException($"Phiếu này có phiếu trả hàng {string.Join(", ", activeReturns)}. Hãy hủy phiếu trả hàng trước rồi mới hủy phiếu này.");
                CatalogOperations.Version(doc.Entity, version);
                var lines = doc.Lines.OrderBy(line => line.ProductId).ThenBy(line => line.LocationId).ToList();
                foreach (var line in lines) await operations.LockAsync($"Stock:{line.ProductId}:{line.LocationId}", ct);
                var now = clock.GetUtcNow();
                var receipt = kind == WarehouseDocumentKind.Receipt;
                foreach (var line in lines)
                {
                    var stock = await db.TonKhos.FromSqlInterpolated($"SELECT * FROM dbo.TonKho WITH (UPDLOCK, HOLDLOCK) WHERE SanPhamId = {line.ProductId} AND ViTriKhoId = {line.LocationId}").SingleOrDefaultAsync(ct)
                        ?? throw new CatalogInputException("Không tìm thấy dòng tồn của phiếu. Hãy tải lại trang.");
                    var beforeQuantity = stock.SoLuong; var beforeValue = stock.GiaTriTon;
                    if (receipt)
                    {
                        if (stock.SoLuong < line.Quantity)
                            throw new CatalogInputException($"Không hủy được: {await PlaceAsync(line, ct)} chỉ còn {stock.SoLuong:#,##0.###}, ít hơn {line.Quantity:#,##0.###} đã nhập bằng phiếu này. "
                                + "Phần đã xuất đi thì hủy phiếu xuất đó trước, hoặc kiểm kê để điều chỉnh.");
                        stock.SoLuong -= line.Quantity;
                        if (stock.SoLuong > 0) stock.DonGiaBinhQuan = InventoryValuation.Average(Math.Max(0m, beforeValue - line.Total), 0m, stock.SoLuong);
                    }
                    else
                    {
                        var after = stock.SoLuong + line.Quantity;
                        if (after >= InventoryValuation.QuantityLimit) throw new CatalogInputException("Tổng số lượng tồn vượt giới hạn lưu trữ.");
                        stock.DonGiaBinhQuan = InventoryValuation.Average(beforeValue, line.Total, after);
                        stock.SoLuong = after;
                    }
                    db.LichSuKhos.Add(new() { SanPhamId = line.ProductId, ViTriKhoId = line.LocationId,
                        LoaiBienDong = receipt ? LoaiBienDongKho.HuyNhapKho : LoaiBienDongKho.HuyXuatKho,
                        ChiTietPhieuNhapId = receipt ? line.Entity.Id : null, ChiTietPhieuXuatId = receipt ? null : line.Entity.Id,
                        SoLuongTruoc = beforeQuantity, SoLuongBienDong = receipt ? -line.Quantity : line.Quantity, SoLuongSau = stock.SoLuong,
                        GiaTriTonTruoc = beforeValue, GiaTriTonSau = InventoryValuation.Money(stock.SoLuong, stock.DonGiaBinhQuan),
                        NguoiThucHienId = actor, NgayTao = now, LyDo = $"Hủy {doc.Code}: {reason}" });
                }
                if (doc.Entity is PhieuNhap receiptEntity) (receiptEntity.TrangThai, receiptEntity.NguoiHuyId, receiptEntity.NgayHuy, receiptEntity.LyDoHuy) = (TrangThaiChungTu.DaHuySauXacNhan, actor, now, reason);
                else if (doc.Entity is PhieuXuat issueEntity) (issueEntity.TrangThai, issueEntity.NguoiHuyId, issueEntity.NgayHuy, issueEntity.LyDoHuy) = (TrangThaiChungTu.DaHuySauXacNhan, actor, now, reason);
                if (request is not null)
                {
                    foreach (var line in lines) request.ChiTiets.Single(row => row.SanPhamId == line.ProductId).SoLuongDaCap -= line.Quantity;
                    // Yêu cầu đã đóng vẫn đóng; còn lại thì mở lại để Thủ kho xuất bù.
                    if (request.TrangThai != TrangThaiYeuCau.DaDong)
                        request.TrangThai = request.ChiTiets.All(row => row.SoLuongDaCap == 0) ? TrangThaiYeuCau.DaDuyet : TrangThaiYeuCau.DangCapPhat;
                    db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = now, DiaChiIp = operations.ClientIp, LoaiThaoTac = "Hủy phiếu xuất, trả lại số đã cấp",
                        LoaiDoiTuong = "YeuCauCapPhat", KhoaDoiTuong = request.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), ThanhCong = true,
                        DuLieuThayDoi = JsonSerializer.Serialize(new { request.MaYeuCau, request.TrangThai, PhieuXuat = doc.Code }) });
                }
                await db.SaveChangesAsync(ct);
                Audit(actor, kind, doc, "Hủy phiếu đã xác nhận", reason);
                return id;
            }, ct);
        }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }
    public const int CancelReasonLength = 500;

    private async Task<string> PlaceAsync(Line line, CancellationToken ct)
    {
        var product = await db.SanPhams.Where(row => row.Id == line.ProductId).Select(row => row.MaSanPham).SingleAsync(ct);
        var location = await db.ViTriKhos.Where(row => row.Id == line.LocationId).Select(row => row.MaViTri).SingleAsync(ct);
        return $"sản phẩm {product} tại vị trí {location}";
    }

    public async Task<WarehouseDocumentDetails?> DetailsAsync(WarehouseDocumentKind kind, int id, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(Policy(kind), ct);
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
            Confirmer = await db.Users.Where(row => row.Id == doc.Confirmer).Select(row => row.HoTen).SingleOrDefaultAsync(ct), RequestId = doc.RequestId, RequestCode = await db.YeuCauCapPhats.Where(row => row.Id == doc.RequestId).Select(row => row.MaYeuCau).SingleOrDefaultAsync(ct),
            CanEdit = doc.Status == TrangThaiChungTu.Nhap && (doc.RequestId is null || actor.Has(AppPermissions.IssueSupplies)),
            CanCancelConfirmed = doc.Status == TrangThaiChungTu.DaXacNhan && actor.Has(AppPermissions.CancelConfirmed),
            CanCopy = doc.Status is TrangThaiChungTu.DaHuySauXacNhan or TrangThaiChungTu.DaXacNhan && doc.RequestId is null,
            CancelledBy = await db.Users.Where(row => row.Id == doc.CancelledBy).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            CancelledAt = doc.CancelledAt, CancelReason = doc.CancelReason,
            Returns = await ReturnsOf(kind, id).OrderBy(row => row.Id)
                .Select(row => new ReturnSummary(row.Id, row.MaPhieuTra, row.TrangThai, row.NgayTao, row.ChiTiets.Sum(line => line.ThanhTien))).ToListAsync(ct),
            CanReturn = doc.Status == TrangThaiChungTu.DaXacNhan && actor.Has(AppPermissions.Returns) && (kind == WarehouseDocumentKind.Receipt
                ? await db.ChiTietPhieuNhaps.AnyAsync(row => row.PhieuNhapId == id
                    && row.SoLuong > (db.ChiTietPhieuTras.Where(back => back.ChiTietPhieuNhapId == row.Id && back.PhieuTraHang.TrangThai == TrangThaiChungTu.DaXacNhan).Sum(back => (decimal?)back.SoLuong) ?? 0m), ct)
                : await db.ChiTietPhieuXuats.AnyAsync(row => row.PhieuXuatId == id
                    && row.SoLuong > (db.ChiTietPhieuTras.Where(back => back.ChiTietPhieuXuatId == row.Id && back.PhieuTraHang.TrangThai == TrangThaiChungTu.DaXacNhan).Sum(back => (decimal?)back.SoLuong) ?? 0m), ct)) };
        await readTransaction.CommitAsync(ct);
        return details;
    }

    private IQueryable<PhieuTraHang> ReturnsOf(WarehouseDocumentKind kind, int id) => kind == WarehouseDocumentKind.Receipt
        ? db.PhieuTraHangs.AsNoTracking().Where(row => row.PhieuNhapId == id)
        : db.PhieuTraHangs.AsNoTracking().Where(row => row.PhieuXuatId == id);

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
    private async Task<CatalogResult> WriteAsync(WarehouseDocumentKind kind, Func<string, Task<int>> mutation, CancellationToken ct)
    {
        try { return await operations.WriteAsync(Policy(kind), mutation, ct); }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }
    /// <param name="issuer">false khi hủy phiếu đã xác nhận: không đòi quyền xuất hàng theo yêu cầu.</param>
    private async Task<(Document Doc, YeuCauCapPhat? Request)> LockDocumentAsync(WarehouseDocumentKind kind, int id, CancellationToken ct, bool issuer = true)
    {
        await operations.LockAsync($"Document:{kind}:{id}", ct);
        YeuCauCapPhat? request = null;
        if (kind == WarehouseDocumentKind.Issue)
        {
            // Liên kết không đổi sau khi tạo. READCOMMITTED không giữ khóa dòng trong lúc chờ khóa yêu cầu,
            // nhờ đó không gây deadlock với phiếu khác của cùng yêu cầu.
            var requestId = (await db.Database.SqlQuery<int?>($"SELECT YeuCauCapPhatId AS [Value] FROM dbo.PhieuXuat WITH (READCOMMITTED) WHERE Id = {id}").ToListAsync(ct)).SingleOrDefault();
            if (requestId.HasValue) request = await LockRequestAsync(requestId.Value, ct, issuer);
        }
        var doc = await LoadAsync(kind, id, ct) ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
        return (doc, request);
    }

    private async Task<YeuCauCapPhat> LockRequestAsync(int requestId, CancellationToken ct, bool issuer = true)
    {
        // Người duyệt yêu cầu không xuất hàng: phiếu gắn với yêu cầu cần quyền Xuất hàng theo yêu cầu (không đi cùng quyền Duyệt yêu cầu).
        if (issuer) await operations.DemandAsync(AppPermissions.IssueSupplies, ct);
        await operations.LockAsync(CatalogOperations.RequestLock(requestId), ct);
        return await db.YeuCauCapPhats.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == requestId, ct)
            ?? throw new CatalogInputException("Không tìm thấy yêu cầu cấp phát.", notFound: true);
    }

    /// <summary>Đã cấp + các phiếu nháp khác + phiếu này không được vượt số đã duyệt. Cần giữ khóa yêu cầu khi gọi.</summary>
    private async Task ValidateRequestAsync(YeuCauCapPhat request, WarehouseDocumentEdit model, CancellationToken ct)
    {
        if (request.TrangThai is not (TrangThaiYeuCau.DaDuyet or TrangThaiYeuCau.DangCapPhat))
            throw new CatalogInputException($"Yêu cầu đang ở trạng thái “{SupplyLabels.Status(request.TrangThai)}” nên không thể xuất kho.");
        if (model.WarehouseId != request.KhoId || model.PartnerId != request.BoPhanId)
            throw new CatalogInputException("Kho và bộ phận nhận phải đúng với yêu cầu cấp phát.");
        var drafts = await operations.DraftQuantitiesAsync(request.Id, model.Id, ct);
        foreach (var group in model.Lines.GroupBy(line => line.ProductId))
        {
            var line = request.ChiTiets.SingleOrDefault(row => row.SanPhamId == group.Key)
                ?? throw new CatalogInputException("Phiếu có sản phẩm không nằm trong yêu cầu cấp phát.");
            var remaining = line.SoLuongDuyet - line.SoLuongDaCap - drafts.GetValueOrDefault(group.Key);
            if (group.Sum(row => row.Quantity) <= remaining) continue;
            var code = await db.SanPhams.Where(row => row.Id == group.Key).Select(row => row.MaSanPham).SingleAsync(ct);
            throw new CatalogInputException($"Sản phẩm {code} chỉ còn được cấp {Math.Max(0, remaining):0.###} (đã trừ số đã cấp và các phiếu nháp khác).");
        }
    }

    private async Task PopulateRequestAsync(WarehouseDocumentEdit model, int requestId, CancellationToken ct)
    {
        var request = await db.YeuCauCapPhats.AsNoTracking()
            .Where(row => row.Id == requestId && (row.TrangThai == TrangThaiYeuCau.DaDuyet || row.TrangThai == TrangThaiYeuCau.DangCapPhat))
            .Select(row => new { row.MaYeuCau, row.KhoId, row.BoPhanId }).SingleOrDefaultAsync(ct);
        if (request is null) return;
        (model.RequestCode, model.WarehouseId, model.PartnerId) = (request.MaYeuCau, request.KhoId, request.BoPhanId);
        var lines = await db.ChiTietYeuCaus.AsNoTracking().Where(row => row.YeuCauCapPhatId == requestId && row.SoLuongDuyet > 0).OrderBy(row => row.Id)
            .Select(row => new SupplyRequestLine
            {
                Id = row.Id, ProductId = row.SanPhamId, Code = row.SanPham.MaSanPham, Name = row.SanPham.TenSanPham, Unit = row.SanPham.DonViTinh.TenDonViTinh,
                Requested = row.SoLuongDeNghi, Approved = row.SoLuongDuyet, Issued = row.SoLuongDaCap
            }).ToListAsync(ct);
        var drafts = await operations.DraftQuantitiesAsync(requestId, model.Id, ct);
        var productIds = lines.Select(line => line.ProductId).ToArray();
        var stocks = await db.TonKhos.AsNoTracking().Where(row => productIds.Contains(row.SanPhamId) && row.ViTriKho.KhoId == request.KhoId)
            .GroupBy(row => row.SanPhamId).Select(group => new { group.Key, Quantity = group.Sum(row => row.SoLuong) })
            .ToDictionaryAsync(row => row.Key, row => row.Quantity, ct);
        foreach (var line in lines)
        {
            line.Draft = drafts.GetValueOrDefault(line.ProductId);
            line.Stock = stocks.GetValueOrDefault(line.ProductId);
        }
        model.RequestLines = lines;
    }

    private void AuditRequest(string actor, YeuCauCapPhat request, string issueCode)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp,
            LoaiThaoTac = request.TrangThai == TrangThaiYeuCau.HoanThanh ? "Xuất đủ, hoàn thành yêu cầu" : "Xuất kho một phần",
            LoaiDoiTuong = "YeuCauCapPhat", KhoaDoiTuong = request.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { request.MaYeuCau, request.TrangThai, PhieuXuat = issueCode }) });
    private void Audit(string actor, WarehouseDocumentKind kind, Document doc, string action, string? reason = null)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action,
            LoaiDoiTuong = Type(kind), KhoaDoiTuong = doc.Entity.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { doc.Code, doc.WarehouseId, doc.PartnerId, doc.Status, Lines = doc.Lines.Count, Total = doc.Lines.Sum(line => line.Total), LyDoHuy = reason }) });
    private static string Type(WarehouseDocumentKind kind) => kind == WarehouseDocumentKind.Receipt ? "PhieuNhap" : "PhieuXuat";
    private static void Editable(Document doc)
    {
        if (!doc.RequestLinkValid) throw new CatalogInputException("Liên kết giữa phiếu và yêu cầu cấp phát không hợp lệ. Hãy liên hệ quản trị viên.");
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
        public string? CancelledBy => Receipt is not null ? Receipt.NguoiHuyId : Issue!.NguoiHuyId;
        public DateTimeOffset? CancelledAt => Receipt is not null ? Receipt.NgayHuy : Issue!.NgayHuy;
        public string? CancelReason => Receipt is not null ? Receipt.LyDoHuy : Issue!.LyDoHuy;
        public int? RequestId => Issue?.YeuCauCapPhatId;
        // Phiếu và mọi dòng hàng phải cùng có hoặc cùng không có yêu cầu nguồn.
        public bool RequestLinkValid => Issue is null || Issue.ChiTiets.All(line => line.ChiTietYeuCauId.HasValue == Issue.YeuCauCapPhatId.HasValue);
        public IReadOnlyList<Line> Lines => Receipt is not null
            ? Receipt.ChiTiets.Select(line => new Line(line, line.SanPhamId, line.ViTriKhoId, line.SoLuong, line.DonGia, line.ThanhTien)).ToList()
            : Issue!.ChiTiets.Select(line => new Line(line, line.SanPhamId, line.ViTriKhoId, line.SoLuong, line.DonGia, line.ThanhTien)).ToList();
    }
    private sealed record Line(Entity Entity, int ProductId, int LocationId, decimal Quantity, decimal Price, decimal Total);
}
