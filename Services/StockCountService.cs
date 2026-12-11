using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Kiểm kê: Thủ kho chốt số và đếm, Admin duyệt. Tồn kho chỉ thay đổi trong <see cref="ApproveAsync"/>.</summary>
public sealed class StockCountService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    // Form gửi 2–3 giá trị mỗi dòng, ASP.NET Core mặc định nhận tối đa 1.024 giá trị.
    public const int MaxLines = 300;
    private const string AuditType = "KiemKe";

    // READCOMMITTED: chỉ chụp số tồn, không giữ khóa làm chậm phiếu nhập/xuất.
    // Mỗi dòng có rowversion riêng và được kiểm tra lại dưới khóa khi duyệt.
    private IQueryable<TonKho> CurrentStocks => db.TonKhos.FromSqlRaw("SELECT * FROM dbo.TonKho WITH (READCOMMITTED)").AsNoTracking();

    public async Task<StockCountList> ListAsync(StockCountFilter filter, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.UseStockCounts, ct);
        var rows = Rows();
        var counts = await db.KiemKes.AsNoTracking().GroupBy(row => row.TrangThai).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, ct);
        var search = filter.Search = CatalogOperations.Clean(filter.Search);
        if (search is not null) rows = rows.Where(row => row.Code.Contains(search) || row.Reason.Contains(search) || row.Creator.Contains(search));
        if (filter.WarehouseId is { } warehouse) rows = rows.Where(row => row.WarehouseId == warehouse);
        if (filter.Status is { } status) rows = rows.Where(row => row.Status == status);
        if (filter.From is { } from) { var start = CatalogOperations.VietnamStart(from); rows = rows.Where(row => row.CreatedAt >= start); }
        if (filter.To is { } to && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.AddDays(1)); rows = rows.Where(row => row.CreatedAt < end); }
        return new()
        {
            Filter = filter, Counts = counts, CanCreate = actor.Has(AppPermissions.CountStock),
            Warehouses = await db.Khos.AsNoTracking().OrderBy(row => row.MaKho).Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct),
            Results = await CatalogOperations.PageAsync(rows.OrderByDescending(row => row.Id), filter.Page, ct)
        };
    }

    public async Task PopulateAsync(StockCountCreate model, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.CountStock, ct);
        model.LocationIds ??= [];
        model.Warehouses = await db.Khos.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.MaKho)
            .Select(row => new ChoiceItem(row.Id, row.TenKho)).ToListAsync(ct);
        var locations = await db.ViTriKhos.AsNoTracking().Where(row => row.DangHoatDong && row.Kho.DangHoatDong)
            .OrderBy(row => row.Kho.MaKho).ThenBy(row => row.MaViTri)
            .Select(row => new { row.Id, row.KhoId, row.MaViTri, row.TenViTri, row.Kho.TenKho }).ToListAsync(ct);
        model.Locations = locations.Select(row => new WarehouseLocationChoice(row.Id, row.KhoId, $"{row.MaViTri} — {row.TenViTri} ({row.TenKho})")).ToList();
    }

    public Task<CatalogResult> CreateAsync(StockCountCreate model, CancellationToken ct)
        => WriteAsync(AppPermissions.CountStock, async actor =>
        {
            model.Reason = CatalogOperations.Clean(model.Reason);
            CatalogOperations.Validate(model);
            if (!await db.Khos.AnyAsync(row => row.Id == model.WarehouseId && row.DangHoatDong, ct)) throw new CatalogInputException("Kho không tồn tại hoặc đã ngừng sử dụng.");
            var chosen = (model.LocationIds ?? []).Distinct().ToArray();
            var locations = await db.ViTriKhos.AsNoTracking().Where(row => row.KhoId == model.WarehouseId && row.DangHoatDong)
                .Where(row => chosen.Length == 0 || chosen.Contains(row.Id)).OrderBy(row => row.MaViTri).Select(row => new { row.Id, row.MaViTri }).ToListAsync(ct);
            if (chosen.Length > 0 && locations.Count != chosen.Length) throw new CatalogInputException("Vị trí phải đang sử dụng và thuộc đúng kho kiểm kê.");
            if (locations.Count == 0) throw new CatalogInputException("Kho chưa có vị trí đang sử dụng.");

            var locationIds = locations.Select(row => row.Id).ToArray();
            var stocks = await CurrentStocks.Where(row => row.SoLuong > 0 && locationIds.Contains(row.ViTriKhoId))
                .OrderBy(row => row.ViTriKhoId).ThenBy(row => row.SanPhamId).Take(MaxLines + 1).ToListAsync(ct);
            if (stocks.Count > MaxLines) throw new CatalogInputException($"Phạm vi này có hơn {MaxLines} dòng tồn. Hãy chọn ít vị trí hơn và tạo nhiều phiếu.");

            var now = clock.GetUtcNow();
            var count = new KiemKe
            {
                MaKiemKe = $"KK-{now.ToOffset(TimeSpan.FromHours(7)):yyyyMMdd}-{Guid.NewGuid():N}", KhoId = model.WarehouseId, NguoiTaoId = actor,
                LyDo = model.Reason!, TrangThai = TrangThaiKiemKe.DangKiemKe, NgayTao = now, NgayChotSoLieu = now
            };
            foreach (var stock in stocks)
            {
                var line = new ChiTietKiemKe { KhoId = model.WarehouseId, SanPhamId = stock.SanPhamId, ViTriKhoId = stock.ViTriKhoId };
                Snapshot(line, stock);
                count.ChiTiets.Add(line);
            }
            db.KiemKes.Add(count);
            await db.SaveChangesAsync(ct);
            var scope = chosen.Length == 0 ? "toàn bộ kho" : string.Join(", ", locations.Select(row => row.MaViTri));
            Audit(actor, count, "Tạo phiếu kiểm kê", "Tạo phiếu kiểm kê. Phạm vi: " + (scope.Length > 1000 ? scope[..1000] + "…" : scope));
            return count.Id;
        }, ct);

    /// <summary>Lưu số đếm, sau đó thực hiện thao tác của nút được bấm trong cùng một giao dịch.</summary>
    public Task<CatalogResult> UpdateAsync(int id, StockCountInput model, StockCountCommand command, CancellationToken ct)
        => WriteAsync(AppPermissions.CountStock, async actor =>
        {
            CatalogOperations.Validate(model);
            if (!Enum.IsDefined(command)) throw new CatalogInputException("Thao tác không hợp lệ.");
            var count = await LoadAsync(id, ct);
            Require(count, TrangThaiKiemKe.DangKiemKe);
            CatalogOperations.Version(count, model.RowVersion);
            ApplyCounts(count, model.Lines ?? []);
            // Chỉ sửa dòng chi tiết thì SQL không đổi rowversion của phiếu; buộc cập nhật để phát hiện hai người cùng sửa.
            db.Entry(count).Property(row => row.LyDo).IsModified = true;

            switch (command)
            {
                case StockCountCommand.AddLine:
                    await AddLineAsync(count, model.ProductId, model.LocationId, ct);
                    await db.SaveChangesAsync(ct);
                    Audit(actor, count, "Thêm dòng kiểm kê");
                    break;
                case StockCountCommand.Refresh:
                    var stocks = await StocksAsync(count, ct);
                    var stale = count.ChiTiets.Where(line => IsStale(line.PhienBanTonKho, stocks.GetValueOrDefault((line.SanPhamId, line.ViTriKhoId)))).ToList();
                    if (stale.Count == 0) throw new CatalogInputException("Không có dòng nào thay đổi tồn nên không cần chốt lại.");
                    foreach (var line in stale)
                    {
                        Snapshot(line, stocks.GetValueOrDefault((line.SanPhamId, line.ViTriKhoId)));
                        line.SoLuongThucTe = null; // Số đếm cũ không còn đúng, bắt buộc đếm lại.
                    }
                    count.NgayChotSoLieu = NotBefore(count.NgayTao);
                    Audit(actor, count, "Chốt lại số tồn", $"Chốt lại số tồn của {stale.Count} dòng đã thay đổi; cần đếm lại các dòng này");
                    break;
                case StockCountCommand.Submit:
                    await SubmitAsync(actor, count, CatalogOperations.Clean(model.Explanation), ct);
                    break;
                default:
                    Audit(actor, count, "Lưu số đếm");
                    break;
            }
            return id;
        }, ct);

    public Task<CatalogResult> ReturnAsync(int id, string? version, string? reason, CancellationToken ct)
        => WriteAsync(AppPermissions.ApproveCounts, async actor =>
        {
            var count = await LoadAsync(id, ct);
            Require(count, TrangThaiKiemKe.ChoDuyet);
            CatalogOperations.Version(count, version);
            reason = CatalogOperations.Clean(reason) ?? throw new CatalogInputException("Vui lòng nhập lý do trả lại.");
            if (reason.Length > 1000) throw new CatalogInputException("Lý do trả lại tối đa 1.000 ký tự.");
            count.TrangThai = TrangThaiKiemKe.DangKiemKe;
            Audit(actor, count, "Trả lại để đếm lại", "Trả lại để đếm lại: " + reason);
            return id;
        }, ct);

    public Task<CatalogResult> CancelAsync(int id, string? version, CancellationToken ct)
        => WriteAsync(AppPolicies.UseStockCounts, async actor =>
        {
            var count = await LoadAsync(id, ct);
            if (count.TrangThai == TrangThaiKiemKe.DaHuy) return id;
            Require(count, TrangThaiKiemKe.Nhap, TrangThaiKiemKe.DangKiemKe, TrangThaiKiemKe.ChoDuyet);
            CatalogOperations.Version(count, version);
            count.TrangThai = TrangThaiKiemKe.DaHuy;
            Audit(actor, count, "Hủy phiếu kiểm kê");
            return id;
        }, ct);

    public Task<CatalogResult> ApproveAsync(int id, StockCountApproval model, CancellationToken ct)
        => WriteAsync(AppPermissions.ApproveCounts, async actor =>
        {
            CatalogOperations.Validate(model);
            var count = await LoadAsync(id, ct);
            if (count.NguoiTaoId == actor) throw new CatalogInputException("Bạn không được duyệt phiếu kiểm kê do chính mình tạo.");
            if (count.TrangThai == TrangThaiKiemKe.DaDuyet) return id; // Bấm duyệt lặp không điều chỉnh tồn lần nữa.
            Require(count, TrangThaiKiemKe.ChoDuyet);
            CatalogOperations.Version(count, model.RowVersion);
            RequireCounted(count);

            var prices = new Dictionary<int, StockCountPrice>();
            foreach (var price in model.Prices ?? [])
            {
                CatalogOperations.Validate(price);
                if (!prices.TryAdd(price.LineId, price)) throw new CatalogInputException("Dòng nhập giá bị lặp. Hãy tải lại trang.");
            }

            var lines = count.ChiTiets.OrderBy(line => line.SanPhamId).ThenBy(line => line.ViTriKhoId).ToList();
            // Cùng khóa và cùng thứ tự với phiếu nhập/xuất. Khóa cả dòng khớp để kiểm tra tồn có thay đổi không.
            foreach (var line in lines) await operations.LockAsync($"Stock:{line.SanPhamId}:{line.ViTriKhoId}", ct);
            foreach (var line in lines)
            {
                var stock = await db.TonKhos.FromSqlInterpolated($"SELECT * FROM dbo.TonKho WITH (UPDLOCK, HOLDLOCK) WHERE SanPhamId = {line.SanPhamId} AND ViTriKhoId = {line.ViTriKhoId}").SingleOrDefaultAsync(ct);
                if (IsStale(line.PhienBanTonKho, stock) || (stock?.SoLuong ?? 0) != line.SoLuongSoSach)
                    throw new CatalogInputException($"Tồn của {await NameAsync(line, ct)} đã thay đổi sau khi chốt số. Chưa điều chỉnh dòng nào. Hãy trả lại phiếu để Thủ kho chốt số và đếm lại.", conflict: true);
                var difference = line.SoLuongThucTe!.Value - line.SoLuongSoSach;
                var needsPrice = difference > 0 && (stock is null || stock.SoLuong == 0 || stock.DonGiaBinhQuan == 0);
                if (!needsPrice && prices.ContainsKey(line.Id)) throw new CatalogInputException($"{await NameAsync(line, ct)} dùng giá vốn hiện tại, không nhận giá nhập tay. Hãy tải lại trang.");
                if (difference == 0) continue;

                var reason = $"Kiểm kê {count.MaKiemKe}: {count.LyDo}";
                var beforeQuantity = stock?.SoLuong ?? 0;
                var beforeValue = stock?.GiaTriTon ?? 0;
                if (stock is null)
                {
                    stock = new() { SanPhamId = line.SanPhamId, ViTriKhoId = line.ViTriKhoId };
                    db.TonKhos.Add(stock);
                }
                if (needsPrice)
                {
                    var input = prices.GetValueOrDefault(line.Id);
                    var priceReason = CatalogOperations.Clean(input?.Reason);
                    if (input?.Price is not > 0 || priceReason is null)
                        throw new CatalogInputException($"{await NameAsync(line, ct)} thừa nhưng chưa có giá vốn. Hãy nhập đơn giá lớn hơn 0 và lý do.");
                    var price = input.Price.Value;
                    // Tồn 0: dùng đúng giá Admin nhập. Còn tồn nhưng giá vốn 0: chỉ phần thừa nhận giá mới, rồi tính bình quân.
                    stock.DonGiaBinhQuan = beforeQuantity == 0 ? price
                        : InventoryValuation.Average(beforeValue, InventoryValuation.Money(difference, price), line.SoLuongThucTe.Value);
                    reason += $" | Đơn giá hàng thừa do người duyệt nhập: {price.ToString("0.####", CultureInfo.InvariantCulture)} đ. Lý do: {priceReason}";
                }
                stock.SoLuong = line.SoLuongThucTe.Value;
                var afterValue = InventoryValuation.Money(stock.SoLuong, stock.DonGiaBinhQuan);
                if (afterValue >= InventoryValuation.MoneyLimit) throw new CatalogInputException("Giá trị tồn vượt giới hạn lưu trữ.");
                db.LichSuKhos.Add(new()
                {
                    SanPhamId = line.SanPhamId, ViTriKhoId = line.ViTriKhoId, LoaiBienDong = LoaiBienDongKho.KiemKe, ChiTietKiemKeId = line.Id,
                    SoLuongTruoc = beforeQuantity, SoLuongBienDong = difference, SoLuongSau = stock.SoLuong,
                    GiaTriTonTruoc = beforeValue, GiaTriTonSau = afterValue,
                    NguoiThucHienId = actor, NgayTao = clock.GetUtcNow(), LyDo = reason
                });
            }
            if (prices.Keys.Except(lines.Select(line => line.Id)).Any()) throw new CatalogInputException("Danh sách giá không khớp với phiếu. Hãy tải lại trang.");
            count.TrangThai = TrangThaiKiemKe.DaDuyet;
            count.NguoiDuyetId = actor;
            count.NgayDuyet = NotBefore(count.NgayChotSoLieu!.Value);
            await db.SaveChangesAsync(ct);
            Audit(actor, count, "Duyệt kiểm kê");
            return id;
        }, ct);

    public async Task<StockCountDetails?> DetailsAsync(int id, CancellationToken ct)
    {
        var actor = await operations.DemandActorAsync(AppPolicies.UseStockCounts, ct);
        // Đọc rowversion TRƯỚC các dòng: nếu phiếu đổi giữa hai lần đọc, người duyệt sẽ bị báo xung đột
        // thay vì duyệt nhầm nội dung chưa xem.
        var state = await db.KiemKes.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.RowVersion, row.NgayChotSoLieu, row.NguoiDuyetId, row.NgayDuyet }).SingleOrDefaultAsync(ct);
        if (state is null) return null;
        var header = await Rows().SingleAsync(row => row.Id == id, ct);
        var lines = await db.ChiTietKiemKes.AsNoTracking().Where(row => row.KiemKeId == id)
            .OrderBy(row => row.ViTriKho.MaViTri).ThenBy(row => row.SanPham.MaSanPham)
            .Select(row => new StockCountLine
            {
                Id = row.Id, ProductId = row.SanPhamId, LocationId = row.ViTriKhoId, Code = row.SanPham.MaSanPham, Name = row.SanPham.TenSanPham,
                Unit = row.SanPham.DonViTinh.TenDonViTinh, Location = row.ViTriKho.MaViTri,
                Book = row.SoLuongSoSach, Actual = row.SoLuongThucTe, BookPrice = row.DonGiaSoSach, Version = row.PhienBanTonKho
            }).ToListAsync(ct);
        var open = header.Status is TrangThaiKiemKe.DangKiemKe or TrangThaiKiemKe.ChoDuyet;
        if (open)
        {
            var stocks = await StocksAsync(header.WarehouseId, lines.Select(line => line.ProductId), ct);
            foreach (var line in lines) line.Stale = IsStale(line.Version, stocks.GetValueOrDefault((line.ProductId, line.LocationId)));
        }
        else if (header.Status == TrangThaiKiemKe.DaDuyet)
        {
            var adjustments = await db.LichSuKhos.AsNoTracking().Where(row => row.ChiTietKiemKe!.KiemKeId == id)
                .ToDictionaryAsync(row => row.ChiTietKiemKeId!.Value, row => new { row.GiaTriBienDong, row.LyDo }, ct);
            foreach (var line in lines)
            {
                if (!adjustments.TryGetValue(line.Id, out var adjustment)) continue;
                line.AdjustedValue = adjustment.GiaTriBienDong;
                line.AdjustedReason = adjustment.LyDo;
            }
        }
        var key = id.ToString(CultureInfo.InvariantCulture);
        var events = await (from audit in db.NhatKyHoatDongs.AsNoTracking()
            join user in db.Users.AsNoTracking() on audit.NguoiThucHienId equals user.Id
            where audit.LoaiDoiTuong == AuditType && audit.KhoaDoiTuong == key
            orderby audit.Id
            select new WarehouseDocumentEvent(audit.ThoiGian, user.HoTen, audit.ThongDiep ?? audit.LoaiThaoTac)).ToListAsync(ct);
        var canCount = header.Status == TrangThaiKiemKe.DangKiemKe && actor.Has(AppPermissions.CountStock);
        var pendingAdmin = header.Status == TrangThaiKiemKe.ChoDuyet && actor.Has(AppPermissions.ApproveCounts);
        var own = header.CreatorId == actor.Id;
        IReadOnlyList<ChoiceItem> products = [], locations = [];
        if (canCount)
        {
            products = (await ActiveProducts().OrderBy(row => row.MaSanPham)
                .Select(row => new { row.Id, row.MaSanPham, row.TenSanPham, Unit = row.DonViTinh.TenDonViTinh }).ToListAsync(ct))
                .Select(row => new ChoiceItem(row.Id, $"{row.MaSanPham} — {row.TenSanPham} ({row.Unit})")).ToList();
            locations = (await db.ViTriKhos.AsNoTracking().Where(row => row.KhoId == header.WarehouseId && row.DangHoatDong).OrderBy(row => row.MaViTri)
                .Select(row => new { row.Id, row.MaViTri, row.TenViTri }).ToListAsync(ct))
                .Select(row => new ChoiceItem(row.Id, $"{row.MaViTri} — {row.TenViTri}")).ToList();
        }
        return new()
        {
            Header = header, RowVersion = Convert.ToBase64String(state.RowVersion), SnapshotAt = state.NgayChotSoLieu, ApprovedAt = state.NgayDuyet,
            Approver = await db.Users.Where(row => row.Id == state.NguoiDuyetId).Select(row => row.HoTen).SingleOrDefaultAsync(ct),
            Lines = lines, Events = events, Products = products, Locations = locations, CanCount = canCount,
            CanApprove = pendingAdmin && !own && !lines.Any(line => line.Stale), CanReturn = pendingAdmin, OwnPendingForAdmin = pendingAdmin && own,
            CanCancel = header.Status is TrangThaiKiemKe.Nhap or TrangThaiKiemKe.DangKiemKe or TrangThaiKiemKe.ChoDuyet
        };
    }

    private static void ApplyCounts(KiemKe count, IEnumerable<StockCountLineInput> inputs)
    {
        var lines = count.ChiTiets.ToDictionary(line => line.Id);
        var seen = new HashSet<int>();
        foreach (var input in inputs)
        {
            CatalogOperations.Validate(input);
            if (!seen.Add(input.LineId) || !lines.TryGetValue(input.LineId, out var line)) throw new CatalogInputException("Danh sách số đếm không khớp với phiếu. Hãy tải lại trang.");
            if (input.Quantity < 0) throw new CatalogInputException("Số đếm không được âm.");
            line.SoLuongThucTe = input.Quantity;
        }
    }

    private async Task AddLineAsync(KiemKe count, int? productId, int? locationId, CancellationToken ct)
    {
        if (productId is not { } product || locationId is not { } location) throw new CatalogInputException("Hãy chọn sản phẩm và vị trí cần thêm.");
        if (count.ChiTiets.Count >= MaxLines) throw new CatalogInputException($"Mỗi phiếu tối đa {MaxLines} dòng. Hãy tạo thêm phiếu kiểm kê.");
        if (count.ChiTiets.Any(line => line.SanPhamId == product && line.ViTriKhoId == location)) throw new CatalogInputException("Sản phẩm tại vị trí này đã có trong phiếu.");
        if (!await ActiveProducts().AnyAsync(row => row.Id == product, ct)) throw new CatalogInputException("Sản phẩm, danh mục hoặc đơn vị tính đã ngừng sử dụng hoặc không tồn tại.");
        if (!await db.ViTriKhos.AnyAsync(row => row.Id == location && row.KhoId == count.KhoId && row.DangHoatDong, ct))
            throw new CatalogInputException("Vị trí phải đang sử dụng và thuộc đúng kho kiểm kê.");
        var added = new ChiTietKiemKe { KhoId = count.KhoId, SanPhamId = product, ViTriKhoId = location };
        Snapshot(added, await CurrentStocks.SingleOrDefaultAsync(row => row.SanPhamId == product && row.ViTriKhoId == location, ct));
        count.ChiTiets.Add(added);
    }

    private async Task SubmitAsync(string actor, KiemKe count, string? explanation, CancellationToken ct)
    {
        RequireCounted(count);
        var stocks = await StocksAsync(count, ct);
        var stale = count.ChiTiets.Count(line => IsStale(line.PhienBanTonKho, stocks.GetValueOrDefault((line.SanPhamId, line.ViTriKhoId))));
        if (stale > 0) throw new CatalogInputException($"Có {stale} dòng đã thay đổi tồn sau khi chốt số. Hãy bấm “Chốt lại số tồn” rồi đếm lại các dòng đó.");
        if (explanation is null && count.ChiTiets.Any(line => line.SoLuongThucTe != line.SoLuongSoSach))
            throw new CatalogInputException("Phiếu có chênh lệch. Hãy nhập giải thích trước khi gửi duyệt.");
        count.TrangThai = TrangThaiKiemKe.ChoDuyet;
        Audit(actor, count, "Gửi duyệt", explanation is null ? null : "Gửi duyệt: " + explanation);
    }

    private static void RequireCounted(KiemKe count)
    {
        if (count.ChiTiets.Count == 0) throw new CatalogInputException("Phiếu chưa có dòng nào. Hãy thêm dòng hoặc hủy phiếu.");
        var missing = count.ChiTiets.Count(line => line.SoLuongThucTe is null);
        if (missing > 0) throw new CatalogInputException($"Còn {missing} dòng chưa nhập số đếm. Nếu không còn hàng, hãy nhập 0.");
    }

    private async Task<KiemKe> LoadAsync(int id, CancellationToken ct)
    {
        await operations.LockAsync($"Document:Count:{id}", ct);
        return await db.KiemKes.Include(row => row.ChiTiets).SingleOrDefaultAsync(row => row.Id == id, ct)
            ?? throw new CatalogInputException("Không tìm thấy phiếu kiểm kê.", notFound: true);
    }

    private static void Require(KiemKe count, params TrangThaiKiemKe[] allowed)
    {
        if (!allowed.Contains(count.TrangThai))
            throw new CatalogInputException($"Phiếu đang ở trạng thái “{StockCountLabels.Status(count.TrangThai)}” nên không thực hiện được thao tác này.", conflict: true);
    }

    private static void Snapshot(ChiTietKiemKe line, TonKho? stock)
    {
        line.SoLuongSoSach = stock?.SoLuong ?? 0;
        line.DonGiaSoSach = stock?.DonGiaBinhQuan ?? 0;
        line.PhienBanTonKho = stock?.RowVersion; // null: lúc chốt số chưa có dòng tồn.
    }

    private static bool IsStale(byte[]? snapshot, TonKho? stock)
        => snapshot is null || stock is null ? !(snapshot is null && stock is null) : !snapshot.AsSpan().SequenceEqual(stock.RowVersion);

    private Task<Dictionary<(int, int), TonKho>> StocksAsync(KiemKe count, CancellationToken ct)
        => StocksAsync(count.KhoId, count.ChiTiets.Select(line => line.SanPhamId), ct);

    private async Task<Dictionary<(int, int), TonKho>> StocksAsync(int warehouseId, IEnumerable<int> products, CancellationToken ct)
    {
        var ids = products.Distinct().ToArray();
        return (await CurrentStocks.Where(row => row.ViTriKho.KhoId == warehouseId && ids.Contains(row.SanPhamId)).ToListAsync(ct))
            .ToDictionary(row => (row.SanPhamId, row.ViTriKhoId));
    }

    private IQueryable<SanPham> ActiveProducts()
        => db.SanPhams.AsNoTracking().Where(row => row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong);

    private async Task<string> NameAsync(ChiTietKiemKe line, CancellationToken ct)
    {
        var product = await db.SanPhams.Where(row => row.Id == line.SanPhamId).Select(row => row.MaSanPham).SingleAsync(ct);
        var location = await db.ViTriKhos.Where(row => row.Id == line.ViTriKhoId).Select(row => row.MaViTri).SingleAsync(ct);
        return $"Sản phẩm {product} tại vị trí {location}";
    }

    // Cột lưu đến mili giây; không để mốc sau nhỏ hơn mốc trước vì làm tròn.
    private DateTimeOffset NotBefore(DateTimeOffset earliest)
    {
        var now = clock.GetUtcNow();
        return now < earliest ? earliest : now;
    }

    private IQueryable<StockCountRow> Rows()
        => from count in db.KiemKes.AsNoTracking()
            join user in db.Users.AsNoTracking() on count.NguoiTaoId equals user.Id
            select new StockCountRow
            {
                Id = count.Id, Code = count.MaKiemKe, WarehouseId = count.KhoId, Warehouse = count.Kho.TenKho, Reason = count.LyDo,
                CreatorId = count.NguoiTaoId, Creator = user.HoTen, Status = count.TrangThai, CreatedAt = count.NgayTao,
                LineCount = count.ChiTiets.Count, CountedLines = count.ChiTiets.Count(line => line.SoLuongThucTe != null),
                DifferentLines = count.ChiTiets.Count(line => line.SoLuongThucTe != null && line.SoLuongThucTe != line.SoLuongSoSach)
            };

    private async Task<CatalogResult> WriteAsync(string policy, Func<string, Task<int>> mutation, CancellationToken ct)
    {
        try { return await operations.WriteAsync(policy, mutation, ct); }
        catch (OverflowException)
        {
            db.ChangeTracker.Clear();
            return new(false, 0, ["Số lượng hoặc giá trị tính toán vượt giới hạn. Vui lòng kiểm tra lại phiếu."]);
        }
    }

    // Ghi [Id dòng, số đếm] của tối đa 100 dòng chênh lệch để đối chiếu các lần gửi duyệt; vẫn dưới 4.000 ký tự.
    private void Audit(string actor, KiemKe count, string action, string? message = null)
        => db.NhatKyHoatDongs.Add(new()
        {
            NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), DiaChiIp = operations.ClientIp, LoaiThaoTac = action, ThongDiep = message, LoaiDoiTuong = AuditType,
            KhoaDoiTuong = count.Id.ToString(CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = JsonSerializer.Serialize(new
            {
                count.MaKiemKe, count.KhoId, count.TrangThai, Lines = count.ChiTiets.Count,
                Different = count.ChiTiets.Where(line => line.SoLuongThucTe is not null && line.SoLuongThucTe != line.SoLuongSoSach)
                    .OrderBy(line => line.Id).Take(100).Select(line => new[] { line.Id, line.SoLuongThucTe!.Value })
            })
        });
}
