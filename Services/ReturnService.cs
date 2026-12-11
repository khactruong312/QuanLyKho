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
/// Phiếu trả hàng, lập và xác nhận một lần:
/// - Bộ phận trả lại vật tư dùng thừa: gắn với phiếu xuất đã xác nhận, tồn tăng theo đúng giá đã xuất cho bộ phận (TraLaiTuBoPhan).
/// - Trả nhà cung cấp hàng lỗi: gắn với phiếu nhập đã xác nhận, tồn giảm theo đúng giá mua của dòng nhập (TraNhaCungCap).
/// Mỗi dòng gốc không trả quá số trên phiếu gốc trừ các phiếu trả chưa hủy. Khóa "Document:{loại}:{id}" giống hủy phiếu gốc,
/// nên không lập phiếu trả và hủy phiếu gốc cùng lúc được. Quản trị viên hủy phiếu trả: tồn trở về như trước (HuyTraLaiTuBoPhan/HuyTraNhaCungCap).
/// Số đã cấp của yêu cầu cấp phát không đổi: hàng đã được cấp, bộ phận chỉ dùng không hết.
/// </summary>
public sealed class ReturnService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    private const string Policy = AppPermissions.Returns;
    public const string AuditType = "PhieuTraHang";
    public const int CancelReasonLength = 500;

    public async Task<ReturnList> ListAsync(string? search, LoaiPhieuTra? kind, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        search = CatalogOperations.Clean(search);
        var rows = Filter(Rows(), search, kind, warehouseId, status, from, to);
        return new() { Search = search, Kind = kind, WarehouseId = warehouseId, Status = status, From = from, To = to,
            Warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.TenKho + (row.DangHoatDong ? "" : " (ngừng sử dụng)"))).ToListAsync(ct),
            Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), page, ct) };
    }

    /// <summary>Mọi dòng hàng của các phiếu trả khớp bộ lọc (phiếu mới nhất trước); null nếu quá nhiều dòng.</summary>
    public async Task<IReadOnlyList<ReturnExportLine>?> ExportAsync(string? search, LoaiPhieuTra? kind, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var ids = Filter(Rows(), CatalogOperations.Clean(search), kind, warehouseId, status, from, to).Select(row => row.Id);
        return await CatalogOperations.ExportRowsAsync(db.ChiTietPhieuTras.AsNoTracking().Where(line => ids.Contains(line.PhieuTraHangId))
            .OrderByDescending(line => line.PhieuTraHangId).ThenBy(line => line.Id)
            .Select(line => new ReturnExportLine(line.PhieuTraHang.MaPhieuTra, line.PhieuTraHang.NgayTao, line.PhieuTraHang.Loai, line.PhieuTraHang.TrangThai, line.PhieuTraHang.Kho.TenKho,
                line.PhieuTraHang.PhieuXuat != null ? line.PhieuTraHang.PhieuXuat.MaPhieuXuat : line.PhieuTraHang.PhieuNhap!.MaPhieuNhap,
                line.PhieuTraHang.PhieuXuat != null ? line.PhieuTraHang.PhieuXuat.BoPhan.TenBoPhan : line.PhieuTraHang.PhieuNhap!.NhaCungCap.TenNhaCungCap,
                line.SanPham.MaSanPham, line.SanPham.TenSanPham, line.SanPham.DonViTinh.TenDonViTinh, line.ViTriKho.TenViTri, line.SoLuong, line.DonGia, line.ThanhTien)), ct);
    }

    private static IQueryable<ReturnRow> Filter(IQueryable<ReturnRow> rows, string? search, LoaiPhieuTra? kind, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to)
    {
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.SourceCode.Contains(search));
        if (kind.HasValue) rows = rows.Where(row => row.Kind == kind);
        if (warehouseId.HasValue) rows = rows.Where(row => row.WarehouseId == warehouseId);
        if (status.HasValue) rows = rows.Where(row => row.Status == status);
        if (from.HasValue) { var start = CatalogOperations.VietnamStart(from.Value); rows = rows.Where(row => row.CreatedAt >= start); }
        if (to.HasValue && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.Value.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return rows;
    }

    /// <summary>Form trả hàng cho một phiếu gốc; null nếu không có phiếu, phiếu chưa xác nhận/đã hủy, hoặc không còn gì để trả.</summary>
    public async Task<ReturnEdit?> StarterAsync(LoaiPhieuTra kind, int sourceId, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var model = new ReturnEdit();
        if (!await PopulateAsync(kind, sourceId, model, ct) || model.Sources.All(line => line.Returnable <= 0)) return null;
        model.Lines = model.Sources.Select(line => new ReturnLineInput { SourceLineId = line.SourceLineId, LocationId = line.SourceLocationId }).ToList();
        return model;
    }

    /// <summary>Điền phần hiển thị của form (phiếu gốc, dòng, vị trí, tồn); false nếu phiếu gốc không còn trả hàng được.</summary>
    public async Task<bool> PopulateAsync(LoaiPhieuTra kind, int sourceId, ReturnEdit model, CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        if (!Enum.IsDefined(kind) || sourceId <= 0) return false;
        var source = await SourceAsync(kind, sourceId, ct);
        if (source is null || source.Status != TrangThaiChungTu.DaXacNhan) return false;
        (model.Kind, model.SourceId, model.SourceCode, model.Warehouse, model.Partner) = (kind, sourceId, source.Code, source.Warehouse, source.Partner);
        model.Sources = await SourceLinesAsync(kind, sourceId, ct);
        var chosen = model.Lines.Select(line => line.LocationId).ToArray();
        model.Locations = await db.ViTriKhos.AsNoTracking().Where(row => row.KhoId == source.WarehouseId && ((row.DangHoatDong && row.Kho.DangHoatDong) || chosen.Contains(row.Id)))
            .OrderBy(row => row.MaViTri).Select(row => new ChoiceItem(row.Id, row.MaViTri + " — " + EF.Functions.Collate(row.TenViTri, "Vietnamese_100_CI_AS") + (row.DangHoatDong ? "" : " [ngừng]"))).ToListAsync(ct);
        var products = model.Sources.Select(line => line.ProductId).Distinct().ToArray();
        model.Stock = await db.TonKhos.AsNoTracking().Where(row => products.Contains(row.SanPhamId) && row.ViTriKho.KhoId == source.WarehouseId)
            .ToDictionaryAsync(row => (row.SanPhamId, row.ViTriKhoId), row => row.SoLuong, ct);
        return true;
    }

    public async Task<CatalogResult> CreateAsync(LoaiPhieuTra kind, int sourceId, ReturnEdit model, CancellationToken ct)
    {
        try
        {
            return await operations.WriteAsync(Policy, async actor =>
            {
                if (!Enum.IsDefined(kind) || sourceId <= 0) throw new CatalogInputException("Phiếu gốc không hợp lệ.", notFound: true);
                var reason = CatalogOperations.Clean(model.Reason) ?? throw new CatalogInputException("Vui lòng ghi lý do trả hàng.");
                if (reason.Length > ReturnLabels.ReasonLength) throw new CatalogInputException("Lý do tối đa 500 ký tự.");
                if (model.Lines is null || model.Lines.Count > 100) throw new CatalogInputException("Mỗi phiếu tối đa 100 dòng.");
                foreach (var line in model.Lines) CatalogOperations.Validate(line);
                var issue = kind == LoaiPhieuTra.BoPhanTraLai;
                // Cùng khóa với xác nhận/hủy phiếu gốc: số đã trả đọc dưới đây không đổi cho tới khi lưu xong.
                await operations.LockAsync($"Document:{(issue ? WarehouseDocumentKind.Issue : WarehouseDocumentKind.Receipt)}:{sourceId}", ct);
                var source = await SourceAsync(kind, sourceId, ct) ?? throw new CatalogInputException("Không tìm thấy phiếu gốc.", notFound: true);
                if (source.Status != TrangThaiChungTu.DaXacNhan) throw new CatalogInputException("Chỉ trả hàng cho phiếu đã xác nhận và chưa bị hủy.");
                var sources = (await SourceLinesAsync(kind, sourceId, ct)).ToDictionary(line => line.SourceLineId);
                var chosen = model.Lines.Where(line => line.Quantity is > 0).ToList();
                if (chosen.Count == 0) throw new CatalogInputException("Ghi số trả cho ít nhất một dòng hàng.");
                if (chosen.Select(line => line.SourceLineId).Distinct().Count() != chosen.Count) throw new CatalogInputException("Một dòng hàng bị ghi hai lần. Hãy tải lại trang.");
                var now = clock.GetUtcNow();
                var doc = new PhieuTraHang { MaPhieuTra = $"TH-{now.ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}", Loai = kind, KhoId = source.WarehouseId,
                    PhieuXuatId = issue ? sourceId : null, PhieuNhapId = issue ? null : sourceId, TrangThai = TrangThaiChungTu.DaXacNhan,
                    NguoiTaoId = actor, NguoiXacNhanId = actor, NgayTao = now, NgayXacNhan = now, GhiChu = reason };
                foreach (var input in chosen)
                {
                    if (!sources.TryGetValue(input.SourceLineId, out var line)) throw new CatalogInputException("Dòng hàng không thuộc phiếu gốc. Hãy tải lại trang.");
                    if (input.Quantity!.Value > line.Returnable)
                        throw new CatalogInputException($"{line.ProductCode}: chỉ còn trả được {line.Returnable:#,##0.###} (phiếu gốc {line.Original:#,##0.###}, đã trả {line.Returned:#,##0.###}).");
                    if (!await db.ViTriKhos.AnyAsync(row => row.Id == input.LocationId && row.KhoId == source.WarehouseId && row.DangHoatDong, ct))
                        throw new CatalogInputException($"{line.ProductCode}: vị trí phải đang sử dụng và thuộc {source.Warehouse}.");
                    doc.ChiTiets.Add(new() { KhoId = source.WarehouseId, SanPhamId = line.ProductId, ViTriKhoId = input.LocationId,
                        ChiTietPhieuXuatId = issue ? line.SourceLineId : null, ChiTietPhieuNhapId = issue ? null : line.SourceLineId,
                        SoLuong = input.Quantity.Value, DonGia = line.Price, NgayTao = now });
                }
                db.PhieuTraHangs.Add(doc);
                await db.SaveChangesAsync(ct); // Cần Id của dòng trả cho lịch sử kho.
                await ApplyAsync(doc, actor, now, cancel: false, $"Xác nhận {doc.MaPhieuTra}", ct);
                await db.SaveChangesAsync(ct);
                Audit(actor, doc, source.Code, "Lập và xác nhận phiếu trả hàng", reason);
                return doc.Id;
            }, ct);
        }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }

    /// <summary>Hủy phiếu trả đã xác nhận: tồn từng dòng trở về như trước khi trả; phiếu giữ lại để tra cứu.</summary>
    public async Task<CatalogResult> CancelAsync(int id, string? version, string? reason, CancellationToken ct)
    {
        try
        {
            await operations.DemandAsync(Policy, ct);
            return await operations.WriteAsync(AppPermissions.CancelConfirmed, async actor =>
            {
                if (id <= 0) throw new CatalogInputException("Phiếu không hợp lệ.", notFound: true);
                reason = CatalogOperations.Clean(reason) ?? throw new CatalogInputException("Vui lòng ghi lý do hủy phiếu.");
                if (reason.Length > CancelReasonLength) throw new CatalogInputException($"Lý do hủy tối đa {CancelReasonLength} ký tự.");
                await operations.LockAsync($"Return:{id}", ct);
                var doc = await db.PhieuTraHangs.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
                    ?? throw new CatalogInputException("Không tìm thấy phiếu.", notFound: true);
                if (doc.TrangThai == TrangThaiChungTu.DaHuySauXacNhan) return id; // Bấm lặp không đổi tồn lần nữa.
                CatalogOperations.Version(doc, version);
                var now = clock.GetUtcNow();
                await ApplyAsync(doc, actor, now, cancel: true, $"Hủy {doc.MaPhieuTra}: {reason}", ct);
                (doc.TrangThai, doc.NguoiHuyId, doc.NgayHuy, doc.LyDoHuy) = (TrangThaiChungTu.DaHuySauXacNhan, actor, now, reason);
                await db.SaveChangesAsync(ct);
                var sourceCode = doc.PhieuXuatId is { } issueId
                    ? await db.PhieuXuats.Where(row => row.Id == issueId).Select(row => row.MaPhieuXuat).SingleAsync(ct)
                    : await db.PhieuNhaps.Where(row => row.Id == doc.PhieuNhapId).Select(row => row.MaPhieuNhap).SingleAsync(ct);
                Audit(actor, doc, sourceCode, "Hủy phiếu trả hàng", reason);
                return id;
            }, ct);
        }
        catch (OverflowException) { db.ChangeTracker.Clear(); return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]); }
    }

    /// <summary>
    /// Đổi tồn cho mọi dòng của phiếu. Hàng vào kho (bộ phận trả, hoặc hủy trả nhà cung cấp) tính lại giá bình quân với giá của dòng;
    /// hàng ra khỏi kho bớt đúng thành tiền của dòng, phần còn lại âm thì tính là 0 (giống hủy phiếu nhập).
    /// </summary>
    private async Task ApplyAsync(PhieuTraHang doc, string actor, DateTimeOffset now, bool cancel, string why, CancellationToken ct)
    {
        var lines = doc.ChiTiets.OrderBy(line => line.SanPhamId).ThenBy(line => line.ViTriKhoId).ToList();
        foreach (var key in lines.Select(line => (line.SanPhamId, line.ViTriKhoId)).Distinct()) await operations.LockAsync($"Stock:{key.SanPhamId}:{key.ViTriKhoId}", ct);
        var incoming = (doc.Loai == LoaiPhieuTra.BoPhanTraLai) != cancel;
        var type = (doc.Loai, cancel) switch
        {
            (LoaiPhieuTra.BoPhanTraLai, false) => LoaiBienDongKho.TraLaiTuBoPhan,
            (LoaiPhieuTra.BoPhanTraLai, true) => LoaiBienDongKho.HuyTraLaiTuBoPhan,
            (_, false) => LoaiBienDongKho.TraNhaCungCap,
            _ => LoaiBienDongKho.HuyTraNhaCungCap
        };
        foreach (var line in lines)
        {
            var stock = await db.TonKhos.FromSqlInterpolated($"SELECT * FROM dbo.TonKho WITH (UPDLOCK, HOLDLOCK) WHERE SanPhamId = {line.SanPhamId} AND ViTriKhoId = {line.ViTriKhoId}").SingleOrDefaultAsync(ct);
            var total = InventoryValuation.Money(line.SoLuong, line.DonGia);
            if (incoming)
            {
                if (stock is null) db.TonKhos.Add(stock = new() { SanPhamId = line.SanPhamId, ViTriKhoId = line.ViTriKhoId });
            }
            else if (stock is null || stock.SoLuong < line.SoLuong)
            {
                var place = await PlaceAsync(line.SanPhamId, line.ViTriKhoId, ct);
                throw new CatalogInputException(cancel
                    ? $"Không hủy được: {place} chỉ còn {stock?.SoLuong ?? 0:#,##0.###}, ít hơn {line.SoLuong:#,##0.###} đã nhận trả. Phần đã xuất đi thì hủy phiếu xuất đó trước, hoặc kiểm kê để điều chỉnh."
                    : $"Không đủ tồn để trả nhà cung cấp: {place} hiện có {stock?.SoLuong ?? 0:#,##0.###}, cần {line.SoLuong:#,##0.###}. Chọn vị trí đang chứa hàng này.");
            }
            var (beforeQuantity, beforeValue) = (stock.SoLuong, Value(stock));
            if (incoming)
            {
                var after = stock.SoLuong + line.SoLuong;
                if (after >= InventoryValuation.QuantityLimit) throw new CatalogInputException("Tổng số lượng tồn vượt giới hạn lưu trữ.");
                stock.DonGiaBinhQuan = InventoryValuation.Average(beforeValue, total, after);
                stock.SoLuong = after;
            }
            else
            {
                stock.SoLuong -= line.SoLuong;
                if (stock.SoLuong > 0) stock.DonGiaBinhQuan = InventoryValuation.Average(Math.Max(0m, beforeValue - total), 0m, stock.SoLuong);
            }
            db.LichSuKhos.Add(new() { SanPhamId = line.SanPhamId, ViTriKhoId = line.ViTriKhoId, LoaiBienDong = type, ChiTietPhieuTraId = line.Id,
                SoLuongTruoc = beforeQuantity, SoLuongBienDong = incoming ? line.SoLuong : -line.SoLuong, SoLuongSau = stock.SoLuong,
                GiaTriTonTruoc = beforeValue, GiaTriTonSau = Value(stock), NguoiThucHienId = actor, NgayTao = now, LyDo = why });
        }
    }

    public async Task<ReturnDetails?> DetailsAsync(int id, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(Policy, ct);
        await using var readTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var header = await Rows().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (header is null) return null;
        var doc = await db.PhieuTraHangs.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.RowVersion, row.GhiChu, row.NguoiTaoId, row.NguoiHuyId, row.NgayHuy, row.LyDoHuy }).SingleAsync(ct);
        var lines = await db.ChiTietPhieuTras.AsNoTracking().Where(row => row.PhieuTraHangId == id).OrderBy(row => row.Id)
            .Select(row => new ReturnDetailLine(row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh,
                row.ViTriKho.MaViTri + " — " + EF.Functions.Collate(row.ViTriKho.TenViTri, "Vietnamese_100_CI_AS"), row.SoLuong, row.DonGia, row.ThanhTien)).ToListAsync(ct);
        var key = id.ToString(CultureInfo.InvariantCulture);
        var events = await (from audit in db.NhatKyHoatDongs.AsNoTracking() join user in db.Users.AsNoTracking() on audit.NguoiThucHienId equals user.Id
            where audit.LoaiDoiTuong == AuditType && audit.KhoaDoiTuong == key orderby audit.Id
            select new WarehouseDocumentEvent(audit.ThoiGian, user.HoTen, audit.LoaiThaoTac)).ToListAsync(ct);
        var details = new ReturnDetails { Header = header, RowVersion = Convert.ToBase64String(doc.RowVersion), Reason = doc.GhiChu ?? "", Lines = lines, Events = events,
            Creator = await db.Users.Where(row => row.Id == doc.NguoiTaoId).Select(row => row.HoTen).SingleAsync(ct),
            CanCancel = header.Status == TrangThaiChungTu.DaXacNhan && actor.Has(AppPermissions.CancelConfirmed),
            CancelledBy = await db.Users.Where(row => row.Id == doc.NguoiHuyId).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            CancelledAt = doc.NgayHuy, CancelReason = doc.LyDoHuy };
        await readTransaction.CommitAsync(ct);
        return details;
    }

    private sealed record Source(string Code, TrangThaiChungTu Status, int WarehouseId, string Warehouse, string Partner);

    private Task<Source?> SourceAsync(LoaiPhieuTra kind, int id, CancellationToken ct) => kind == LoaiPhieuTra.BoPhanTraLai
        ? db.PhieuXuats.AsNoTracking().Where(row => row.Id == id).Select(row => new Source(row.MaPhieuXuat, row.TrangThai, row.KhoId, row.Kho.TenKho, row.BoPhan.TenBoPhan)).SingleOrDefaultAsync(ct)
        : db.PhieuNhaps.AsNoTracking().Where(row => row.Id == id).Select(row => new Source(row.MaPhieuNhap, row.TrangThai, row.KhoId, row.Kho.TenKho, row.NhaCungCap.TenNhaCungCap)).SingleOrDefaultAsync(ct);

    /// <summary>Dòng của phiếu gốc kèm tổng số đã trả bằng các phiếu trả chưa hủy.</summary>
    private async Task<IReadOnlyList<ReturnSourceLine>> SourceLinesAsync(LoaiPhieuTra kind, int id, CancellationToken ct) => kind == LoaiPhieuTra.BoPhanTraLai
        ? await db.ChiTietPhieuXuats.AsNoTracking().Where(row => row.PhieuXuatId == id).OrderBy(row => row.Id)
            .Select(row => new ReturnSourceLine(row.Id, row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh, row.ViTriKhoId,
                row.ViTriKho.MaViTri + " — " + EF.Functions.Collate(row.ViTriKho.TenViTri, "Vietnamese_100_CI_AS"), row.SoLuong,
                db.ChiTietPhieuTras.Where(back => back.ChiTietPhieuXuatId == row.Id && back.PhieuTraHang.TrangThai == TrangThaiChungTu.DaXacNhan).Sum(back => (decimal?)back.SoLuong) ?? 0m,
                row.DonGia)).ToListAsync(ct)
        : await db.ChiTietPhieuNhaps.AsNoTracking().Where(row => row.PhieuNhapId == id).OrderBy(row => row.Id)
            .Select(row => new ReturnSourceLine(row.Id, row.SanPhamId, row.SanPham.MaSanPham, row.SanPham.TenSanPham, row.SanPham.DonViTinh.TenDonViTinh, row.ViTriKhoId,
                row.ViTriKho.MaViTri + " — " + EF.Functions.Collate(row.ViTriKho.TenViTri, "Vietnamese_100_CI_AS"), row.SoLuong,
                db.ChiTietPhieuTras.Where(back => back.ChiTietPhieuNhapId == row.Id && back.PhieuTraHang.TrangThai == TrangThaiChungTu.DaXacNhan).Sum(back => (decimal?)back.SoLuong) ?? 0m,
                row.DonGia)).ToListAsync(ct);

    // Giá trị tồn tính lại từ số lượng và giá, không dùng cột tính toán vì cột đó chỉ cập nhật sau khi lưu.
    private static decimal Value(TonKho stock) => InventoryValuation.Money(stock.SoLuong, stock.DonGiaBinhQuan);

    private async Task<string> PlaceAsync(int productId, int locationId, CancellationToken ct)
    {
        var product = await db.SanPhams.Where(row => row.Id == productId).Select(row => row.MaSanPham).SingleAsync(ct);
        var location = await db.ViTriKhos.Where(row => row.Id == locationId).Select(row => row.MaViTri).SingleAsync(ct);
        return $"sản phẩm {product} tại vị trí {location}";
    }

    private void Audit(string actor, PhieuTraHang doc, string sourceCode, string action, string reason)
        => db.NhatKyHoatDongs.Add(new() { NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action,
            LoaiDoiTuong = AuditType, KhoaDoiTuong = doc.Id.ToString(CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { doc.MaPhieuTra, Loai = ReturnLabels.Kind(doc.Loai), PhieuGoc = sourceCode, doc.KhoId, doc.TrangThai, Lines = doc.ChiTiets.Count,
                Quantity = doc.ChiTiets.Sum(line => line.SoLuong), Total = doc.ChiTiets.Sum(line => InventoryValuation.Money(line.SoLuong, line.DonGia)), LyDo = reason }) });

    private IQueryable<ReturnRow> Rows() => db.PhieuTraHangs.AsNoTracking().Select(row => new ReturnRow
    {
        Id = row.Id, Code = row.MaPhieuTra, Kind = row.Loai, Status = row.TrangThai, WarehouseId = row.KhoId, Warehouse = row.Kho.TenKho,
        SourceId = row.PhieuXuatId ?? row.PhieuNhapId ?? 0,
        SourceCode = row.PhieuXuat != null ? row.PhieuXuat.MaPhieuXuat : row.PhieuNhap!.MaPhieuNhap,
        Partner = row.PhieuXuat != null ? row.PhieuXuat.BoPhan.TenBoPhan : row.PhieuNhap!.NhaCungCap.TenNhaCungCap,
        CreatedAt = row.NgayTao, LineCount = row.ChiTiets.Count, Total = row.ChiTiets.Sum(line => line.ThanhTien)
    });
}
