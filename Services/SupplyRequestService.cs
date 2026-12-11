using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Tạo, xem, hủy, duyệt và từ chối yêu cầu. Việc xuất hàng nằm ở <see cref="InventoryDocumentService"/>.</summary>
public sealed class SupplyRequestService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    private const string AuditType = "YeuCauCapPhat";

    public async Task<SupplyRequestList> ListAsync(SupplyRequestFilter filter, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.UseSupplyRequests, ct);
        var showAll = SeesAll(actor);
        var visible = Visible(actor);
        var counts = await visible.GroupBy(row => row.Status).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, ct);

        var rows = Filter(visible, filter, showAll);
        var results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), filter.Page, ct, 10);
        // Chỉ mở yêu cầu đang có trong trang kết quả, tránh khung chi tiết lệch với danh sách.
        var selected = results.Items.FirstOrDefault(row => row.Id == filter.Selected) ?? results.Items.FirstOrDefault();
        return new()
        {
            Filter = filter, ShowAll = showAll, Counts = counts, Results = results,
            Departments = showAll ? await DepartmentChoicesAsync(false, ct) : [],
            Selected = selected is null ? null : await DetailsAsync(selected.Id, ct)
        };
    }

    /// <summary>Mọi dòng vật tư của các yêu cầu khớp bộ lọc và người dùng được xem (yêu cầu mới nhất trước); null nếu quá nhiều dòng.</summary>
    public async Task<IReadOnlyList<SupplyExportLine>?> ExportAsync(SupplyRequestFilter filter, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.UseSupplyRequests, ct);
        var requests = Filter(Visible(actor), filter, SeesAll(actor));
        var lines = from line in db.ChiTietYeuCaus.AsNoTracking()
            join request in requests on line.YeuCauCapPhatId equals request.Id
            orderby request.Id descending, line.Id
            select new SupplyExportLine(request.Code, request.CreatedAt, request.Department, request.Requester, request.Warehouse, request.Reason, request.Status,
                line.SanPham.MaSanPham, line.SanPham.TenSanPham, line.SanPham.DonViTinh.TenDonViTinh, line.SoLuongDeNghi, line.SoLuongDuyet, line.SoLuongDaCap);
        return await CatalogOperations.ExportRowsAsync(lines, ct);
    }

    /// <summary>Bộ lọc chung của danh sách và tệp Excel. Người chỉ xem yêu cầu của mình thì không lọc theo bộ phận.</summary>
    private static IQueryable<SupplyRequestRow> Filter(IQueryable<SupplyRequestRow> rows, SupplyRequestFilter filter, bool showAll)
    {
        var search = filter.Search = CatalogOperations.Clean(filter.Search);
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.Reason.Contains(search) || row.Requester.Contains(search));
        if (!showAll) filter.DepartmentId = null;
        if (filter.DepartmentId is { } department) rows = rows.Where(row => row.DepartmentId == department);
        if (filter.Status is { } status) rows = rows.Where(row => row.Status == status);
        if (filter.From is { } from) { var start = CatalogOperations.VietnamStart(from); rows = rows.Where(row => row.CreatedAt >= start); }
        if (filter.To is { } to && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return rows;
    }

    public async Task PopulateAsync(SupplyRequestCreate model, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPermissions.RequestSupplies, ct);
        model.Lines ??= [];
        model.CanChooseDepartment = SeesAll(actor);
        var own = await OwnDepartmentAsync(actor.Id, ct);
        model.OwnDepartment = own?.Name;
        if (!model.CanChooseDepartment) model.DepartmentId = own?.Id;
        else model.DepartmentId ??= own?.Id;
        model.Departments = model.CanChooseDepartment ? await DepartmentChoicesAsync(true, ct) : [];
        model.Warehouses = await db.Khos.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.MaKho)
            .Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct);
        var products = await db.SanPhams.AsNoTracking()
            .Where(row => row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong).OrderBy(row => row.MaSanPham)
            .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, Unit = row.DonViTinh.TenDonViTinh }).ToListAsync(ct);
        model.Products = products.Select(row => new ChoiceItem(row.Id, $"{row.MaSanPham} — {row.TenSanPham} ({row.Unit})")).ToList();
    }

    public Task<CatalogResult> CreateAsync(SupplyRequestCreate model, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.RequestSupplies, async _ =>
        {
            var actor = await operations.DemandActorAsync(AppPermissions.RequestSupplies, ct);
            model.Reason = CatalogOperations.Clean(model.Reason);
            CatalogOperations.Validate(model);
            if (model.Lines is null || model.Lines.Count is < 1 or > 100) throw new CatalogInputException("Yêu cầu cần từ 1 đến 100 dòng vật tư.");

            // Không tin bộ phận do trình duyệt gửi khi người tạo là Nhân viên.
            var department = SeesAll(actor) ? model.DepartmentId : (await OwnDepartmentAsync(actor.Id, ct))?.Id;
            if (department is null) throw new CatalogInputException(SeesAll(actor) ? "Vui lòng chọn bộ phận."
                : "Tài khoản chưa có bộ phận đang hoạt động. Hãy nhờ quản trị viên gán bộ phận trước khi tạo yêu cầu.");
            if (!await db.BoPhans.AnyAsync(row => row.Id == department && row.DangHoatDong, ct)) throw new CatalogInputException("Bộ phận không tồn tại hoặc đã ngừng sử dụng.");
            if (!await db.Khos.AnyAsync(row => row.Id == model.WarehouseId && row.DangHoatDong, ct)) throw new CatalogInputException("Kho không tồn tại hoặc đã ngừng sử dụng.");

            var products = new HashSet<int>();
            foreach (var line in model.Lines)
            {
                CatalogOperations.Validate(line);
                if (line.Quantity <= 0) throw new CatalogInputException("Số lượng mỗi dòng phải lớn hơn 0.");
                if (!products.Add(line.ProductId)) throw new CatalogInputException("Sản phẩm bị lặp. Hãy gộp số lượng vào một dòng.");
            }
            var ids = products.ToArray();
            if (await db.SanPhams.CountAsync(row => ids.Contains(row.Id) && row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong, ct) != ids.Length)
                throw new CatalogInputException("Sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng hoặc không tồn tại.");

            var now = clock.GetUtcNow();
            var request = new YeuCauCapPhat
            {
                MaYeuCau = $"YC-{now.ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}",
                KhoId = model.WarehouseId, BoPhanId = department.Value, NguoiYeuCauId = actor.Id, LyDoSuDung = model.Reason!, NgayTao = now
            };
            foreach (var line in model.Lines) request.ChiTiets.Add(new() { SanPhamId = line.ProductId, SoLuongDeNghi = line.Quantity });
            db.YeuCauCapPhats.Add(request);
            await db.SaveChangesAsync(ct);
            Audit(actor.Id, request, "Tạo yêu cầu");
            return request.Id;
        }, ct);

    public Task<CatalogResult> ApproveAsync(int id, SupplyApproval model, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.ApproveSupplies, async actor =>
        {
            var request = await LoadPendingAsync(id, model.RowVersion, ct);
            if (request.NguoiYeuCauId == actor) throw new CatalogInputException("Bạn không được duyệt yêu cầu do chính mình tạo.");
            var quantities = new Dictionary<int, decimal>();
            foreach (var line in model.Lines ?? [])
            {
                CatalogOperations.Validate(line);
                if (!quantities.TryAdd(line.LineId, line.Quantity)) throw new CatalogInputException("Dòng duyệt bị lặp. Hãy tải lại trang.");
            }
            if (quantities.Count != request.ChiTiets.Count || request.ChiTiets.Any(line => !quantities.ContainsKey(line.Id)))
                throw new CatalogInputException("Danh sách duyệt không khớp với yêu cầu. Hãy tải lại trang.");
            foreach (var line in request.ChiTiets)
            {
                var quantity = quantities[line.Id];
                if (quantity < 0 || quantity > line.SoLuongDeNghi) throw new CatalogInputException("Số lượng duyệt phải từ 0 đến số lượng đề nghị.");
                line.SoLuongDuyet = quantity;
            }
            if (request.ChiTiets.All(line => line.SoLuongDuyet == 0)) throw new CatalogInputException("Cần duyệt ít nhất một dòng lớn hơn 0. Nếu không cấp vật tư, hãy chọn Từ chối.");
            Decide(request, actor, TrangThaiYeuCau.DaDuyet);
            Audit(actor, request, "Duyệt yêu cầu");
            return id;
        }, ct);

    public Task<CatalogResult> RejectAsync(int id, string? version, string? reason, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.ApproveSupplies, async actor =>
        {
            var request = await LoadPendingAsync(id, version, ct);
            if (request.NguoiYeuCauId == actor) throw new CatalogInputException("Bạn không được xử lý duyệt yêu cầu do chính mình tạo. Bạn có thể hủy yêu cầu.");
            reason = CatalogOperations.Clean(reason) ?? throw new CatalogInputException("Vui lòng nhập lý do từ chối.");
            if (reason.Length > 1000) throw new CatalogInputException("Lý do từ chối tối đa 1.000 ký tự.");
            request.LyDoTuChoi = reason;
            Decide(request, actor, TrangThaiYeuCau.TuChoi);
            Audit(actor, request, "Từ chối yêu cầu");
            return id;
        }, ct);

    public Task<CatalogResult> CancelAsync(int id, string? version, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.RequestSupplies, async actor =>
        {
            await operations.LockAsync(CatalogOperations.RequestLock(id), ct);
            // Không để lộ yêu cầu của người khác có tồn tại hay không.
            if (!await db.YeuCauCapPhats.AnyAsync(row => row.Id == id && row.NguoiYeuCauId == actor, ct))
                throw new CatalogInputException("Không tìm thấy yêu cầu.", notFound: true);
            var request = await LoadPendingAsync(id, version, ct);
            request.TrangThai = TrangThaiYeuCau.DaHuy;
            Audit(actor, request, "Hủy yêu cầu");
            return id;
        }, ct);

    /// <summary>
    /// Admin đóng yêu cầu đã duyệt nhưng không xuất tiếp (hết hàng, không còn cần...). Số đã cấp giữ nguyên,
    /// phần còn lại không được xuất nữa. Không đóng khi còn phiếu xuất nháp: khóa yêu cầu chặn việc tạo hoặc
    /// xác nhận phiếu của yêu cầu trong lúc đóng.
    /// </summary>
    public Task<CatalogResult> CloseAsync(int id, string? version, string? reason, CancellationToken ct)
        => operations.WriteAsync(AppPermissions.ApproveSupplies, async actor =>
        {
            await operations.LockAsync(CatalogOperations.RequestLock(id), ct);
            var request = await db.YeuCauCapPhats.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
                ?? throw new CatalogInputException("Không tìm thấy yêu cầu.", notFound: true);
            if (request.TrangThai is not (TrangThaiYeuCau.DaDuyet or TrangThaiYeuCau.DangCapPhat))
                throw new CatalogInputException($"Yêu cầu đang ở trạng thái “{SupplyLabels.Status(request.TrangThai)}” nên không thể đóng. Chỉ đóng được yêu cầu đã duyệt mà chưa xuất đủ.", conflict: true);
            CatalogOperations.Version(request, version);
            reason = CatalogOperations.Clean(reason) ?? throw new CatalogInputException("Vui lòng nhập lý do đóng yêu cầu.");
            if (reason.Length > 1000) throw new CatalogInputException("Lý do đóng tối đa 1.000 ký tự.");
            var drafts = await db.PhieuXuats.Where(row => row.YeuCauCapPhatId == id && row.TrangThai == TrangThaiChungTu.Nhap)
                .OrderBy(row => row.Id).Select(row => row.MaPhieuXuat).ToListAsync(ct);
            if (drafts.Count > 0)
                throw new CatalogInputException($"Yêu cầu còn {drafts.Count} phiếu xuất nháp ({string.Join(", ", drafts.Select(SupplyLabels.ShortCode))}). Thủ kho cần xác nhận hoặc hủy phiếu nháp trước khi đóng yêu cầu.");
            var now = clock.GetUtcNow();
            request.TrangThai = TrangThaiYeuCau.DaDong;
            request.NguoiDongId = actor;
            request.LyDoDong = reason;
            // Cột lưu đến mili giây; không để thời điểm đóng nhỏ hơn thời điểm duyệt sau khi làm tròn.
            request.NgayDong = request.NgayDuyet is { } approved && now < approved ? approved : now;
            Audit(actor, request, "Đóng yêu cầu");
            return id;
        }, ct);

    public async Task<SupplyRequestDetails?> DetailsAsync(int id, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.UseSupplyRequests, ct);
        var header = await Visible(actor).SingleOrDefaultAsync(row => row.Id == id, ct);
        if (header is null) return null;
        // Dòng yêu cầu không sửa được khi chờ duyệt; rowversion chỉ cần khớp với trạng thái đang hiển thị.
        var state = await db.YeuCauCapPhats.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.TrangThai, row.RowVersion, row.LyDoTuChoi, row.NguoiDuyetId, row.NgayDuyet, row.NguoiDongId, row.NgayDong, row.LyDoDong }).SingleAsync(ct);
        var lines = await db.ChiTietYeuCaus.AsNoTracking().Where(row => row.YeuCauCapPhatId == id).OrderBy(row => row.Id)
            .Select(row => new SupplyRequestLine
            {
                Id = row.Id, ProductId = row.SanPhamId, Code = row.SanPham.MaSanPham, Name = row.SanPham.TenSanPham, Unit = row.SanPham.DonViTinh.TenDonViTinh,
                Requested = row.SoLuongDeNghi, Approved = row.SoLuongDuyet, Issued = row.SoLuongDaCap
            }).ToListAsync(ct);
        var drafts = await operations.DraftQuantitiesAsync(id, 0, ct);
        var manager = SeesAll(actor);
        var productIds = lines.Select(line => line.ProductId).ToArray();
        var stocks = manager
            ? await db.TonKhos.AsNoTracking().Where(row => productIds.Contains(row.SanPhamId) && row.ViTriKho.KhoId == header.WarehouseId)
                .GroupBy(row => row.SanPhamId).Select(group => new { group.Key, Quantity = group.Sum(row => row.SoLuong) })
                .ToDictionaryAsync(row => row.Key, row => row.Quantity, ct)
            : [];
        foreach (var line in lines)
        {
            line.Draft = drafts.GetValueOrDefault(line.ProductId);
            if (manager) line.Stock = stocks.GetValueOrDefault(line.ProductId);
        }
        var key = id.ToString(CultureInfo.InvariantCulture);
        var events = await (from audit in db.NhatKyHoatDongs.AsNoTracking()
            join user in db.Users.AsNoTracking() on audit.NguoiThucHienId equals user.Id
            where audit.LoaiDoiTuong == AuditType && audit.KhoaDoiTuong == key
            orderby audit.Id
            select new WarehouseDocumentEvent(audit.ThoiGian, user.HoTen, audit.LoaiThaoTac)).ToListAsync(ct);
        var pending = state.TrangThai == TrangThaiYeuCau.ChoDuyet && header.Status == TrangThaiYeuCau.ChoDuyet;
        var issuing = state.TrangThai == header.Status && header.Status is (TrangThaiYeuCau.DaDuyet or TrangThaiYeuCau.DangCapPhat);
        var own = header.RequesterId == actor.Id;
        var approver = actor.Has(AppPermissions.ApproveSupplies);
        var issues = await db.PhieuXuats.AsNoTracking().Where(row => row.YeuCauCapPhatId == id).OrderBy(row => row.Id)
            .Select(row => new SupplyIssueRow(row.Id, row.MaPhieuXuat, row.TrangThai, row.NgayTao, row.NgayXacNhan)).ToListAsync(ct);
        var hasDrafts = issues.Any(issue => issue.Status == TrangThaiChungTu.Nhap);
        return new()
        {
            Header = header, RowVersion = Convert.ToBase64String(state.RowVersion), RejectReason = state.LyDoTuChoi, ApprovedAt = state.NgayDuyet,
            Approver = await db.Users.Where(row => row.Id == state.NguoiDuyetId).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            CloseReason = state.LyDoDong, ClosedAt = state.NgayDong,
            Closer = await db.Users.Where(row => row.Id == state.NguoiDongId).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            Lines = lines, Events = events, Issues = issues,
            CanApprove = pending && approver && !own, OwnPendingForAdmin = pending && approver && own,
            CanCancel = pending && own && actor.Has(AppPermissions.RequestSupplies),
            CanIssue = actor.Has(AppPermissions.IssueSupplies) && issuing && lines.Any(line => line.Remaining > 0),
            CanClose = approver && issuing && !hasDrafts, CloseBlockedByDrafts = approver && issuing && hasDrafts,
            CanOpenIssues = actor.Has(AppPermissions.Issues)
        };
    }

    private async Task<YeuCauCapPhat> LoadPendingAsync(int id, string? version, CancellationToken ct)
    {
        await operations.LockAsync(CatalogOperations.RequestLock(id), ct);
        var request = await db.YeuCauCapPhats.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
            ?? throw new CatalogInputException("Không tìm thấy yêu cầu.", notFound: true);
        if (request.TrangThai != TrangThaiYeuCau.ChoDuyet)
            throw new CatalogInputException($"Yêu cầu đang ở trạng thái “{SupplyLabels.Status(request.TrangThai)}” nên không thể duyệt, từ chối hoặc hủy.", conflict: true);
        CatalogOperations.Version(request, version);
        return request;
    }

    private void Decide(YeuCauCapPhat request, string actor, TrangThaiYeuCau status)
    {
        var now = clock.GetUtcNow();
        request.TrangThai = status;
        request.NguoiDuyetId = actor;
        // Cột lưu đến mili giây; không để thời điểm duyệt nhỏ hơn thời điểm tạo sau khi làm tròn.
        request.NgayDuyet = now < request.NgayTao ? request.NgayTao : now;
    }

    /// <summary>Người duyệt và người xuất hàng xem mọi yêu cầu; người chỉ gửi yêu cầu xem yêu cầu của mình.</summary>
    private static bool SeesAll(CatalogActor actor) => actor.HasAny(AppPermissions.ApproveSupplies, AppPermissions.IssueSupplies);

    private IQueryable<SupplyRequestRow> Visible(CatalogActor actor)
    {
        var requests = db.YeuCauCapPhats.AsNoTracking();
        if (!SeesAll(actor)) requests = requests.Where(row => row.NguoiYeuCauId == actor.Id);
        return from request in requests
            join user in db.Users.AsNoTracking() on request.NguoiYeuCauId equals user.Id
            select new SupplyRequestRow
            {
                Id = request.Id, Code = request.MaYeuCau, RequesterId = request.NguoiYeuCauId, Requester = user.HoTen,
                DepartmentId = request.BoPhanId, Department = request.BoPhan.TenBoPhan, WarehouseId = request.KhoId, Warehouse = request.Kho.TenKho,
                Reason = request.LyDoSuDung, Status = request.TrangThai, CreatedAt = request.NgayTao, LineCount = request.ChiTiets.Count
            };
    }

    private Task<ChoiceItem?> OwnDepartmentAsync(string userId, CancellationToken ct)
        => db.Users.AsNoTracking().Where(row => row.Id == userId && row.BoPhan != null && row.BoPhan.DangHoatDong)
            .Select(row => new ChoiceItem(row.BoPhan!.Id, row.BoPhan.TenBoPhan)).SingleOrDefaultAsync(ct);

    private Task<List<ChoiceItem>> DepartmentChoicesAsync(bool activeOnly, CancellationToken ct)
        => db.BoPhans.AsNoTracking().Where(row => !activeOnly || row.DangHoatDong).OrderBy(row => row.MaBoPhan)
            .Select(row => new ChoiceItem(row.Id, row.TenBoPhan)).ToListAsync(ct);

    // Số lượng và lý do đã lưu trong chính yêu cầu; nhật ký chỉ ghi thông tin ngắn để không vượt 4.000 ký tự.
    private void Audit(string actor, YeuCauCapPhat request, string action)
        => db.NhatKyHoatDongs.Add(new()
        {
            NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action, LoaiDoiTuong = AuditType,
            KhoaDoiTuong = request.Id.ToString(CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new { request.MaYeuCau, request.KhoId, request.BoPhanId, request.TrangThai, Lines = request.ChiTiets.Count })
        });
}
