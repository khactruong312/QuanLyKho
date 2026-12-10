using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>
/// Nhập danh mục sản phẩm và tồn đầu kỳ từ Excel (chỉ Admin). Hai bước: kiểm tra toàn bộ tệp (không ghi gì),
/// rồi xác nhận: kiểm tra lại trong một transaction và ghi tất cả hoặc không ghi gì.
/// - Sản phẩm: mã mới thì tạo; mã đã có thì giữ nguyên, không sửa. Đơn vị tính/danh mục chưa có (theo tên hoặc mã) thì tạo mới.
/// - Tồn đầu kỳ: chỉ cho cặp sản phẩm–vị trí CHƯA từng có tồn hoặc biến động, nên nhập lại cùng tệp không thể cộng tồn hai lần.
///   Mỗi kho một phiếu nhập đã xác nhận, nhà cung cấp hệ thống "TONDAUKY", ghi lịch sử kho như phiếu nhập thường.
/// </summary>
public sealed class DataImportService(ApplicationDbContext db, CatalogOperations operations, ImportUploadStore store, TimeProvider clock)
{
    public const long MaxFileBytes = 5L * 1024 * 1024;
    public const int MaxDataRows = 5000;
    public const string ProductSheet = "SanPham";
    public const string OpeningSheet = "TonDauKy";
    public const string OpeningSupplierCode = "TONDAUKY";
    private const string Policy = AppPolicies.ManageCatalogs;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    // Cột của từng trang: tên hiển thị (dấu * = bắt buộc). Tìm cột theo tiêu đề nên người dùng có thể đổi thứ tự cột.
    private static readonly string[] ProductColumns =
        ["Mã sản phẩm *", "Tên sản phẩm *", "Đơn vị tính *", "Danh mục *", "Mã nhà cung cấp", "Giá nhập tham khảo", "Tồn tối thiểu",
         "Tồn tối đa", "Điểm đặt hàng lại", "Hãng sản xuất", "Model", "Quy cách", "Barcode", "Mô tả"];
    private static readonly string[] OpeningColumns = ["Mã sản phẩm *", "Mã kho *", "Mã vị trí *", "Số lượng *", "Đơn giá *"];
    private enum P { Code, Name, Unit, Category, Supplier, Price, Minimum, Maximum, Reorder, Manufacturer, Model, Specification, Barcode, Description }
    private enum O { Product, Warehouse, Location, Quantity, Price }

    public async Task<byte[]> TemplateAsync(CancellationToken ct)
    {
        await operations.DemandAsync(Policy, ct);
        var guide = new List<IReadOnlyList<object?>>();
        foreach (var line in GuideLines) guide.Add([line]);
        var codes = new List<IReadOnlyList<object?>>();
        foreach (var row in await db.Khos.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.MaKho).ToListAsync(ct))
            codes.Add(["Kho", row.MaKho, row.TenKho, null]);
        foreach (var row in await db.ViTriKhos.AsNoTracking().Where(row => row.DangHoatDong && row.Kho.DangHoatDong).OrderBy(row => row.Kho.MaKho).ThenBy(row => row.MaViTri)
                     .Select(row => new { row.MaViTri, row.TenViTri, row.Kho.MaKho }).ToListAsync(ct))
            codes.Add(["Vị trí", row.MaViTri, row.TenViTri, row.MaKho]);
        foreach (var row in await db.DonViTinhs.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.TenDonViTinh).ToListAsync(ct))
            codes.Add(["Đơn vị tính", row.MaDonViTinh, row.TenDonViTinh, null]);
        foreach (var row in await db.DanhMucs.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.TenDanhMuc).ToListAsync(ct))
            codes.Add(["Danh mục", row.MaDanhMuc, row.TenDanhMuc, null]);
        foreach (var row in await db.NhaCungCaps.AsNoTracking().Where(row => row.DangHoatDong).OrderBy(row => row.MaNhaCungCap).ToListAsync(ct))
            codes.Add(["Nhà cung cấp", row.MaNhaCungCap, row.TenNhaCungCap, null]);
        return SimpleXlsx.CreateWorkbook(
        [
            new("HuongDan", [], guide, new HashSet<int>(), [130]),
            new(ProductSheet, ProductColumns, [], new HashSet<int> { 0, 1, 2, 3, 4, 9, 10, 11, 12, 13 }, [18, 36, 14, 22, 18, 18, 14, 14, 16, 20, 18, 30, 18, 30]),
            new(OpeningSheet, OpeningColumns, [], new HashSet<int> { 0, 1, 2 }, [18, 12, 14, 14, 16]),
            new("MaHienCo", ["Loại", "Mã", "Tên", "Thuộc kho"], codes, new HashSet<int> { 0, 1, 2, 3 }, [16, 20, 40, 14])
        ]);
    }

    private static readonly string[] GuideLines =
    [
        "HƯỚNG DẪN NHẬP DỮ LIỆU TỪ EXCEL",
        "",
        "1. Trang SanPham: mỗi dòng một sản phẩm. Cột có dấu * là bắt buộc.",
        "   - Mã sản phẩm chưa có trong hệ thống: tạo mới. Mã đã có: giữ nguyên, KHÔNG sửa (muốn sửa hãy sửa trên web).",
        "   - Đơn vị tính và Danh mục: ghi tên (ví dụ: Cái, Văn phòng phẩm) hoặc mã. Chưa có thì hệ thống tạo mới; xem kỹ danh sách ở bước kiểm tra để tránh tạo trùng do gõ sai.",
        "   - Mã nhà cung cấp: không bắt buộc; nếu ghi thì phải có sẵn trong hệ thống (xem trang MaHienCo).",
        "   - Giá nhập tham khảo, Tồn tối thiểu/tối đa, Điểm đặt hàng lại: số không âm, để trống = 0 (tối đa/đặt hàng lại để trống = không đặt).",
        "",
        "2. Trang TonDauKy: số lượng đang có trong kho lúc bắt đầu dùng hệ thống. Mỗi dòng một sản phẩm tại một vị trí.",
        "   - Mã sản phẩm: có sẵn trong hệ thống hoặc có ở trang SanPham của cùng tệp.",
        "   - Mã kho và Mã vị trí: phải có sẵn (tạo trên web ở mục Danh mục, đơn vị & kho; xem trang MaHienCo).",
        "   - Số lượng > 0 (tối đa 3 chữ số thập phân); Đơn giá ≥ 0 (giá vốn một đơn vị, tối đa 4 chữ số thập phân).",
        "   - Chỉ nhập được cho sản phẩm CHƯA từng có tồn hoặc phiếu tại vị trí đó. Hàng đã có biến động thì dùng phiếu nhập hoặc kiểm kê.",
        "   - Mỗi kho tạo một phiếu nhập \"tồn đầu kỳ\" đã xác nhận; thẻ kho và báo cáo dùng số này làm số dư ban đầu.",
        "",
        "3. Có thể chỉ điền một trong hai trang. Không đổi tên trang và dòng tiêu đề. Tối đa 5.000 dòng mỗi trang, tệp tối đa 5 MB.",
        "4. Số: nên gõ như số bình thường trong Excel. Nếu gõ dạng chữ thì dùng kiểu Việt Nam: 1.234,5 (dấu chấm ngăn nghìn, dấu phẩy thập phân).",
        "5. Tải tệp lên trang Nhập dữ liệu từ Excel, bấm Kiểm tra. Hệ thống báo lỗi theo từng dòng và CHƯA ghi gì.",
        "   Khi không còn lỗi, bấm Xác nhận nhập: toàn bộ được ghi cùng lúc, hoặc không ghi gì nếu có lỗi.",
        "",
        "Ví dụ trang SanPham:  VPP-001 | Giấy A4 Double A | Ram | Văn phòng phẩm | NCC01 | 65000 | 10",
        "Ví dụ trang TonDauKy: VPP-001 | K1 | A-01 | 25 | 65000"
    ];

    public async Task<DataImportPreview> PreviewAsync(IFormFile? file, CancellationToken ct)
    {
        var actor = await operations.DemandAsync(Policy, ct);
        if (file is null || file.Length == 0) return Failed(file?.FileName, "Hãy chọn tệp Excel (.xlsx).");
        var name = Path.GetFileName(file.FileName);
        if (!name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return Failed(name, "Chỉ nhận tệp Excel .xlsx. Tệp .xls (Excel cũ) hoặc .csv hãy mở bằng Excel rồi lưu lại dạng .xlsx.");
        if (file.Length > MaxFileBytes) return Failed(name, "Tệp lớn hơn 5 MB. Hãy chia thành nhiều tệp.");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var data = buffer.ToArray();
        var analysis = await AnalyzeAsync(data, ct);
        Guid? token = analysis.Issues.Count == 0 && analysis.HasWork ? store.Add(actor, data, name) : null;
        return analysis.ToPreview(name, Hash(data), token);
    }

    /// <summary>Kiểm tra lại tệp đã tải lên (ví dụ khi dữ liệu vừa thay đổi lúc xác nhận) để hiện lỗi mới nhất.</summary>
    public async Task<DataImportPreview?> ReviewAsync(Guid token, CancellationToken ct)
    {
        var actor = await operations.DemandAsync(Policy, ct);
        if (store.Get(token, actor) is not { } upload) return null;
        var analysis = await AnalyzeAsync(upload.Data, ct);
        if (analysis.Issues.Count > 0 || !analysis.HasWork) store.Remove(token);
        return analysis.ToPreview(upload.FileName, Hash(upload.Data), analysis.Issues.Count == 0 && analysis.HasWork ? token : null);
    }

    public async Task<(CatalogResult Result, DataImportResult? Imported)> ImportAsync(Guid token, CancellationToken ct)
    {
        var owner = await operations.DemandAsync(Policy, ct);
        if (store.Get(token, owner) is not { } upload)
            return (new(false, 0, ["Tệp đã kiểm tra không còn (quá 30 phút, web vừa khởi động lại hoặc đã nhập xong). Hãy tải tệp lên lại."]), null);
        DataImportResult? imported = null;
        var result = await operations.WriteAsync(Policy, async actor =>
        {
            // Hai lần nhập không chạy chồng; kiểm tra lại toàn bộ trong transaction vì dữ liệu có thể vừa thay đổi.
            await operations.LockAsync("DataImport", ct);
            var analysis = await AnalyzeAsync(upload.Data, ct);
            if (analysis.Issues.Count > 0)
                throw new CatalogInputException($"Dữ liệu trong hệ thống vừa thay đổi nên tệp có {analysis.IssueCount:N0} lỗi. Chưa ghi gì; hãy xem lỗi bên dưới.");
            if (!analysis.HasWork) throw new CatalogInputException("Tệp không còn gì để nhập (sản phẩm đã có và không có tồn đầu kỳ).");
            imported = await WriteAsync(actor, analysis, upload.FileName, Hash(upload.Data), ct);
            return imported.Receipts.Count > 0 ? imported.Receipts[0].Id : 0;
        }, ct);
        if (result.Succeeded) store.Remove(token);
        return (result, result.Succeeded ? imported : null);
    }

    private async Task<DataImportResult> WriteAsync(string actor, Analysis analysis, string fileName, string hash, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var categories = analysis.NewCategories.ToDictionary(item => item.Key, item => new DanhMuc { MaDanhMuc = item.Value.Code, TenDanhMuc = item.Value.Name, NgayTao = now }, StringComparer.Ordinal);
        var units = analysis.NewUnits.ToDictionary(item => item.Key, item => new DonViTinh { MaDonViTinh = item.Value.Code, TenDonViTinh = item.Value.Name, NgayTao = now }, StringComparer.Ordinal);
        db.DanhMucs.AddRange(categories.Values);
        db.DonViTinhs.AddRange(units.Values);
        await db.SaveChangesAsync(ct);
        foreach (var row in categories.Values) operations.Audit(actor, nameof(CatalogKind.Categories), row.Id, null, new { Code = row.MaDanhMuc, Name = row.TenDanhMuc, Active = true, Nguon = "Nhập Excel" });
        foreach (var row in units.Values) operations.Audit(actor, nameof(CatalogKind.Units), row.Id, null, new { Code = row.MaDonViTinh, Name = row.TenDonViTinh, Active = true, Nguon = "Nhập Excel" });

        var products = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in analysis.Products)
        {
            var product = new SanPham
            {
                MaSanPham = item.Code, TenSanPham = item.Name, NhaCungCapId = item.SupplierId, GiaNhap = item.Price, TonKhoToiThieu = item.Minimum,
                TonKhoToiDa = item.Maximum, DiemDatHangLai = item.Reorder, HangSanXuat = item.Manufacturer, ModelNhaSanXuat = item.Model,
                QuyCach = item.Specification, MoTa = item.Description, Barcode = item.Barcode, DangHoatDong = true, NgayTao = now
            };
            if (item.CategoryId is { } categoryId) product.DanhMucId = categoryId; else product.DanhMuc = categories[item.NewCategoryKey!];
            if (item.UnitId is { } unitId) product.DonViTinhId = unitId; else product.DonViTinh = units[item.NewUnitKey!];
            products[item.Code] = product;
        }
        db.SanPhams.AddRange(products.Values);
        await db.SaveChangesAsync(ct);
        foreach (var row in products.Values)
            operations.Audit(actor, "SanPham", row.Id, null, new
            {
                row.MaSanPham, row.TenSanPham, row.DanhMucId, row.DonViTinhId, row.NhaCungCapId, row.GiaNhap, row.TonKhoToiThieu, row.DangHoatDong,
                row.HangSanXuat, row.ModelNhaSanXuat, row.QuyCach, row.MoTa, row.TonKhoToiDa, row.DiemDatHangLai, row.Barcode, Nguon = "Nhập Excel"
            });

        var receipts = new List<(int, string, string)>();
        if (analysis.Opening.Count > 0)
        {
            var lines = analysis.Opening.Select(line => (line, ProductId: line.ProductId ?? products[line.ProductCode].Id))
                .OrderBy(item => item.ProductId).ThenBy(item => item.line.LocationId).ToList();
            // Khóa tồn theo thứ tự nhất quán như xác nhận phiếu, rồi kiểm tra lại dưới khóa: chưa có tồn hay lịch sử.
            foreach (var (line, productId) in lines) await operations.LockAsync($"Stock:{productId}:{line.LocationId}", ct);
            // Mọi thao tác ghi tồn khác đều lấy khóa Stock trước, nên đọc lại theo nhóm (transaction Serializable) là đủ.
            var taken = new HashSet<(int, int)>();
            foreach (var chunk in lines.Select(item => item.ProductId).Distinct().Chunk(1000))
            {
                taken.UnionWith((await db.TonKhos.AsNoTracking().Where(row => chunk.Contains(row.SanPhamId)).Select(row => new { row.SanPhamId, row.ViTriKhoId }).ToListAsync(ct)).Select(row => (row.SanPhamId, row.ViTriKhoId)));
                taken.UnionWith((await db.LichSuKhos.AsNoTracking().Where(row => chunk.Contains(row.SanPhamId)).Select(row => new { row.SanPhamId, row.ViTriKhoId }).Distinct().ToListAsync(ct)).Select(row => (row.SanPhamId, row.ViTriKhoId)));
            }
            if (lines.FirstOrDefault(item => taken.Contains((item.ProductId, item.line.LocationId))) is { line: not null } clash)
                throw new CatalogInputException($"Sản phẩm {clash.line.ProductCode} tại {clash.line.WarehouseCode}/{clash.line.LocationCode} vừa có tồn hoặc phiếu. Chưa ghi gì; hãy kiểm tra lại tệp.");
            var supplier = await db.NhaCungCaps.SingleOrDefaultAsync(row => row.MaNhaCungCap == OpeningSupplierCode, ct);
            if (supplier is null)
            {
                // Ngừng sử dụng ngay để không hiện trong danh sách chọn nhà cung cấp của phiếu nhập thường.
                supplier = new NhaCungCap { MaNhaCungCap = OpeningSupplierCode, TenNhaCungCap = "Tồn đầu kỳ (nhập từ Excel)", DangHoatDong = false, NgayTao = now };
                db.NhaCungCaps.Add(supplier);
                await db.SaveChangesAsync(ct);
                operations.Audit(actor, "NhaCungCap", supplier.Id, null, new { supplier.MaNhaCungCap, supplier.TenNhaCungCap, supplier.DangHoatDong, Nguon = "Nhập Excel" });
            }
            var vietnamNow = now.ToOffset(TimeSpan.FromHours(7));
            foreach (var group in lines.GroupBy(item => item.line.WarehouseId).OrderBy(group => group.First().line.WarehouseCode, StringComparer.OrdinalIgnoreCase))
            {
                var receipt = new PhieuNhap
                {
                    MaPhieuNhap = $"PN-{vietnamNow:yyyyMMdd}-{Guid.NewGuid():N}", KhoId = group.Key, NhaCungCapId = supplier.Id,
                    TrangThai = TrangThaiChungTu.DaXacNhan, NguoiTaoId = actor, NguoiXacNhanId = actor, NgayXacNhan = now, NgayTao = now,
                    GhiChu = Truncate($"Tồn đầu kỳ nhập từ Excel: {fileName}", 1000)
                };
                decimal total = 0;
                foreach (var (line, productId) in group)
                {
                    var value = InventoryValuation.Money(line.Quantity, line.Price);
                    total += value;
                    if (total >= InventoryValuation.MoneyLimit) throw new CatalogInputException($"Tổng giá trị tồn đầu kỳ của kho {line.WarehouseCode} vượt giới hạn lưu trữ.");
                    var detail = new ChiTietPhieuNhap { KhoId = group.Key, SanPhamId = productId, ViTriKhoId = line.LocationId, SoLuong = line.Quantity, DonGia = line.Price, NgayTao = now };
                    receipt.ChiTiets.Add(detail);
                    var average = InventoryValuation.Average(0m, value, line.Quantity);
                    db.TonKhos.Add(new TonKho { SanPhamId = productId, ViTriKhoId = line.LocationId, SoLuong = line.Quantity, DonGiaBinhQuan = average, NgayTao = now });
                    db.LichSuKhos.Add(new LichSuKho
                    {
                        SanPhamId = productId, ViTriKhoId = line.LocationId, LoaiBienDong = LoaiBienDongKho.NhapKho, ChiTietPhieuNhap = detail,
                        SoLuongTruoc = 0, SoLuongBienDong = line.Quantity, SoLuongSau = line.Quantity, GiaTriTonTruoc = 0,
                        GiaTriTonSau = InventoryValuation.Money(line.Quantity, average), NguoiThucHienId = actor, NgayTao = now,
                        LyDo = "Tồn đầu kỳ " + receipt.MaPhieuNhap
                    });
                }
                db.PhieuNhaps.Add(receipt);
                await db.SaveChangesAsync(ct);
                db.NhatKyHoatDongs.Add(new NhatKyHoatDong
                {
                    NguoiThucHienId = actor, ThoiGian = now, DiaChiIp = operations.ClientIp, LoaiThaoTac = AuditCatalog.OpeningStock, LoaiDoiTuong = "PhieuNhap",
                    KhoaDoiTuong = receipt.Id.ToString(CultureInfo.InvariantCulture), ThanhCong = true,
                    DuLieuThayDoi = JsonSerializer.Serialize(new { Code = receipt.MaPhieuNhap, WarehouseId = receipt.KhoId, PartnerId = receipt.NhaCungCapId, Status = receipt.TrangThai, Lines = receipt.ChiTiets.Count, Total = total }, Json)
                });
                receipts.Add((receipt.Id, receipt.MaPhieuNhap, group.First().line.WarehouseCode));
            }
        }
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = actor, ThoiGian = now, DiaChiIp = operations.ClientIp, LoaiThaoTac = AuditCatalog.ImportExcel, LoaiDoiTuong = AuditCatalog.Import,
            KhoaDoiTuong = hash[..16], ThanhCong = true,
            ThongDiep = Truncate($"Nhập Excel \"{fileName}\": {products.Count} sản phẩm, {analysis.Opening.Count} dòng tồn đầu kỳ.", 1000),
            DuLieuThayDoi = JsonSerializer.Serialize(new
            {
                TenTep = Truncate(fileName, 200), SHA256 = hash, DanhMucMoi = categories.Count, DonViTinhMoi = units.Count, SanPhamMoi = products.Count,
                SanPhamDaCoGiuNguyen = analysis.ExistingProducts.Count, DongTonDauKy = analysis.Opening.Count, PhieuNhap = receipts.Select(item => item.Item2).Take(50)
            }, Json)
        });
        return new(categories.Count, units.Count, products.Count, analysis.Opening.Count, receipts);
    }

    // ---------------- Kiểm tra tệp (không ghi gì) ----------------

    private async Task<Analysis> AnalyzeAsync(byte[] data, CancellationToken ct)
    {
        var analysis = new Analysis();
        Dictionary<string, List<XlsxRow>> sheets;
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            sheets = XlsxReader.Read(stream, [ProductSheet, OpeningSheet], MaxDataRows + 1);
        }
        catch (XlsxFormatException exception) { analysis.Add("Tệp", 0, null, exception.Message); return analysis; }
        catch (InvalidDataException) { analysis.Add("Tệp", 0, null, "Tệp Excel bị hỏng (nén không đúng). Hãy mở bằng Excel và lưu lại dạng .xlsx."); return analysis; }
        var productRows = sheets.GetValueOrDefault(ProductSheet) ?? [];
        var openingRows = sheets.GetValueOrDefault(OpeningSheet) ?? [];
        if (!sheets.ContainsKey(ProductSheet) && !sheets.ContainsKey(OpeningSheet))
        {
            analysis.Add("Tệp", 0, null, $"Không thấy trang \"{ProductSheet}\" hoặc \"{OpeningSheet}\". Hãy dùng tệp mẫu và giữ nguyên tên trang.");
            return analysis;
        }
        if (productRows.Count <= 1 && openingRows.Count <= 1)
        {
            analysis.Add("Tệp", 0, null, "Tệp chưa có dòng dữ liệu nào ở trang SanPham hoặc TonDauKy.");
            return analysis;
        }
        var lookups = await LoadAsync(ct);
        if (productRows.Count > 0 && Columns(analysis, ProductSheet, productRows[0], ProductColumns) is { } productColumns)
            AnalyzeProducts(analysis, lookups, productRows.Skip(1), productColumns);
        if (openingRows.Count > 0 && Columns(analysis, OpeningSheet, openingRows[0], OpeningColumns) is { } openingColumns)
            await AnalyzeOpeningAsync(analysis, lookups, openingRows.Skip(1), openingColumns, ct);
        return analysis;
    }

    private async Task<Lookups> LoadAsync(CancellationToken ct) => new()
    {
        Products = (await db.SanPhams.AsNoTracking().Select(row => new { row.Id, row.MaSanPham, row.DangHoatDong, Usable = row.DangHoatDong && row.DanhMuc.DangHoatDong && row.DonViTinh.DangHoatDong }).ToListAsync(ct))
            .ToDictionary(row => row.MaSanPham, row => (row.Id, row.Usable), StringComparer.OrdinalIgnoreCase),
        Barcodes = (await db.SanPhams.AsNoTracking().Where(row => row.Barcode != null).Select(row => row.Barcode!).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase),
        Categories = (await db.DanhMucs.AsNoTracking().Select(row => new CodeName(row.Id, row.MaDanhMuc, row.TenDanhMuc, row.DangHoatDong)).ToListAsync(ct)),
        Units = (await db.DonViTinhs.AsNoTracking().Select(row => new CodeName(row.Id, row.MaDonViTinh, row.TenDonViTinh, row.DangHoatDong)).ToListAsync(ct)),
        Suppliers = (await db.NhaCungCaps.AsNoTracking().Select(row => new { row.Id, row.MaNhaCungCap, row.DangHoatDong }).ToListAsync(ct))
            .ToDictionary(row => row.MaNhaCungCap, row => (row.Id, row.DangHoatDong), StringComparer.OrdinalIgnoreCase),
        Warehouses = (await db.Khos.AsNoTracking().Select(row => new { row.Id, row.MaKho, row.TenKho, row.DangHoatDong }).ToListAsync(ct))
            .ToDictionary(row => row.MaKho, row => (row.Id, row.MaKho + " — " + row.TenKho, row.DangHoatDong), StringComparer.OrdinalIgnoreCase),
        Locations = (await db.ViTriKhos.AsNoTracking().Select(row => new { row.Id, row.KhoId, row.MaViTri, row.DangHoatDong }).ToListAsync(ct))
            .ToDictionary(row => (row.KhoId, row.MaViTri.ToUpperInvariant()), row => (row.Id, row.DangHoatDong))
    };

    private static void AnalyzeProducts(Analysis analysis, Lookups lookups, IEnumerable<XlsxRow> rows, int[] columns)
    {
        var codesInFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var barcodesInFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var newCodes = new HashSet<string>(lookups.Categories.Select(row => row.Code).Concat(lookups.Units.Select(row => row.Code)), StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            analysis.ProductRows++;
            var issues = analysis.IssueCount;
            void Error(P column, string message) => analysis.Add(ProductSheet, row.RowNumber, Header(ProductColumns[(int)column]), message);
            string? Text(P column) => columns[(int)column] < 0 ? null : row[columns[(int)column]]?.Text;
            decimal? Number(P column, int integerDigits, int scale)
                => columns[(int)column] < 0 ? null : ParseNumber(row[columns[(int)column]], integerDigits, scale, message => Error(column, message));

            var code = Text(P.Code);
            var name = Text(P.Name);
            if (code is null) { Error(P.Code, "Thiếu mã sản phẩm."); continue; }
            if (codesInFile.TryGetValue(code, out var firstRow)) { Error(P.Code, $"Mã {code} bị lặp (đã có ở dòng {firstRow})."); continue; }
            codesInFile[code] = row.RowNumber;
            if (lookups.Products.ContainsKey(code)) { analysis.ExistingProducts.Add(code); continue; }

            var unit = Resolve(analysis, lookups.Units, analysis.NewUnits, newCodes, Text(P.Unit), "DVT", message => Error(P.Unit, message), "Đơn vị tính");
            var category = Resolve(analysis, lookups.Categories, analysis.NewCategories, newCodes, Text(P.Category), "DM", message => Error(P.Category, message), "Danh mục");
            int? supplierId = null;
            if (Text(P.Supplier) is { } supplierCode)
            {
                if (!lookups.Suppliers.TryGetValue(supplierCode, out var supplier)) Error(P.Supplier, $"Không có nhà cung cấp mã {supplierCode}.");
                else if (!supplier.Active) Error(P.Supplier, $"Nhà cung cấp {supplierCode} đã ngừng sử dụng.");
                else supplierId = supplier.Id;
            }
            var model = new ProductEditViewModel
            {
                Code = code, Name = name ?? string.Empty, CategoryId = 1, UnitId = 1, Active = true,
                Price = Number(P.Price, 14, 4) ?? 0, Minimum = Number(P.Minimum, 15, 3) ?? 0,
                Maximum = Number(P.Maximum, 15, 3), ReorderPoint = Number(P.Reorder, 15, 3),
                Manufacturer = Text(P.Manufacturer), ManufacturerModel = Text(P.Model), Specification = Text(P.Specification),
                Description = Text(P.Description), Barcode = Text(P.Barcode)
            };
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
            foreach (var result in results)
                Error(result.MemberNames.FirstOrDefault() switch
                {
                    nameof(ProductEditViewModel.Code) => P.Code, nameof(ProductEditViewModel.Name) => P.Name,
                    nameof(ProductEditViewModel.Price) => P.Price, nameof(ProductEditViewModel.Minimum) => P.Minimum,
                    nameof(ProductEditViewModel.Maximum) => P.Maximum, nameof(ProductEditViewModel.ReorderPoint) => P.Reorder,
                    nameof(ProductEditViewModel.Manufacturer) => P.Manufacturer, nameof(ProductEditViewModel.ManufacturerModel) => P.Model,
                    nameof(ProductEditViewModel.Specification) => P.Specification, nameof(ProductEditViewModel.Description) => P.Description,
                    nameof(ProductEditViewModel.Barcode) => P.Barcode, _ => P.Code
                }, result.ErrorMessage ?? "Không hợp lệ.");
            if (model.Barcode is { } barcode)
            {
                if (lookups.Barcodes.Contains(barcode)) Error(P.Barcode, $"Barcode {barcode} đã dùng cho sản phẩm khác.");
                else if (barcodesInFile.TryGetValue(barcode, out var barcodeRow)) Error(P.Barcode, $"Barcode {barcode} bị lặp (đã có ở dòng {barcodeRow}).");
                else barcodesInFile[barcode] = row.RowNumber;
            }
            if (analysis.IssueCount != issues) continue;
            analysis.Products.Add(new ProductInput(row.RowNumber, code, model.Name, unit.Id, unit.NewKey, unit.Label, category.Id, category.NewKey, category.Label,
                supplierId, model.Price, model.Minimum, model.Maximum, model.ReorderPoint, model.Manufacturer, model.ManufacturerModel,
                model.Specification, model.Description, model.Barcode));
        }
    }

    /// <summary>Tìm đơn vị tính/danh mục theo mã hoặc tên (không phân biệt hoa thường); chưa có thì đăng ký tạo mới.</summary>
    private static (int? Id, string? NewKey, string Label) Resolve(Analysis analysis, List<CodeName> existing, Dictionary<string, ImportNewItem> created,
        HashSet<string> usedCodes, string? text, string prefix, Action<string> error, string label)
    {
        if (text is null) { error($"Thiếu {label.ToLowerInvariant()}."); return (null, null, ""); }
        if (text.Length > 200) { error($"{label} tối đa 200 ký tự."); return (null, null, text); }
        var match = existing.FirstOrDefault(row => string.Equals(row.Code, text, StringComparison.OrdinalIgnoreCase))
            ?? existing.FirstOrDefault(row => Vietnamese.CompareInfo.Compare(row.Name, text, CompareOptions.IgnoreCase) == 0);
        if (match is not null)
        {
            if (!match.Active) error($"{label} \"{match.Name}\" đã ngừng sử dụng. Hãy dùng lại trên web hoặc chọn {label.ToLowerInvariant()} khác.");
            return (match.Id, null, match.Name);
        }
        var key = Vietnamese.TextInfo.ToUpper(Regex.Replace(text, "\\s+", " "));
        if (!created.ContainsKey(key))
        {
            var code = NewCode(text, prefix, usedCodes);
            usedCodes.Add(code);
            created[key] = new(code, Regex.Replace(text, "\\s+", " "));
        }
        return (null, key, created[key].Name);
    }

    private async Task AnalyzeOpeningAsync(Analysis analysis, Lookups lookups, IEnumerable<XlsxRow> rows, int[] columns, CancellationToken ct)
    {
        var newProducts = analysis.Products.Select(item => item.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pairs = new Dictionary<(string, int), int>();
        var lines = new List<OpeningInput>();
        foreach (var row in rows)
        {
            var issues = analysis.IssueCount;
            void Error(O column, string message) => analysis.Add(OpeningSheet, row.RowNumber, Header(OpeningColumns[(int)column]), message);
            string? Text(O column) => row[columns[(int)column]]?.Text;
            var productCode = Text(O.Product);
            var warehouseCode = Text(O.Warehouse);
            var locationCode = Text(O.Location);
            var quantity = ParseNumber(row[columns[(int)O.Quantity]], 15, 3, message => Error(O.Quantity, message));
            var price = ParseNumber(row[columns[(int)O.Price]], 14, 4, message => Error(O.Price, message));
            int? productId = null;
            if (productCode is null) Error(O.Product, "Thiếu mã sản phẩm.");
            else if (lookups.Products.TryGetValue(productCode, out var product))
            {
                if (!product.Usable) Error(O.Product, $"Sản phẩm {productCode} (hoặc danh mục/đơn vị tính của nó) đã ngừng sử dụng.");
                productId = product.Id;
            }
            else if (!newProducts.Contains(productCode)) Error(O.Product, $"Không có sản phẩm mã {productCode} trong hệ thống hoặc trong trang SanPham (dòng hợp lệ).");
            (int Id, string Label, bool Active) warehouse = default;
            if (warehouseCode is null) Error(O.Warehouse, "Thiếu mã kho.");
            else if (!lookups.Warehouses.TryGetValue(warehouseCode, out warehouse)) Error(O.Warehouse, $"Không có kho mã {warehouseCode}.");
            else if (!warehouse.Active) Error(O.Warehouse, $"Kho {warehouseCode} đã ngừng sử dụng.");
            int locationId = 0;
            if (locationCode is null) Error(O.Location, "Thiếu mã vị trí.");
            else if (warehouse.Id > 0)
            {
                if (!lookups.Locations.TryGetValue((warehouse.Id, locationCode.ToUpperInvariant()), out var location)) Error(O.Location, $"Kho {warehouseCode} không có vị trí mã {locationCode}.");
                else if (!location.Active) Error(O.Location, $"Vị trí {locationCode} của kho {warehouseCode} đã ngừng sử dụng.");
                else locationId = location.Id;
            }
            if (quantity is null && row[columns[(int)O.Quantity]] is null) Error(O.Quantity, "Thiếu số lượng.");
            else if (quantity == 0) Error(O.Quantity, "Số lượng phải lớn hơn 0.");
            if (price is null && row[columns[(int)O.Price]] is null) Error(O.Price, "Thiếu đơn giá (giá vốn). Nếu không có giá, ghi 0.");
            if (productCode is not null && locationId > 0)
            {
                if (pairs.TryGetValue((productCode.ToUpperInvariant(), locationId), out var firstRow)) Error(O.Location, $"Sản phẩm {productCode} tại vị trí này bị lặp (đã có ở dòng {firstRow}). Hãy gộp số lượng.");
                else pairs[(productCode.ToUpperInvariant(), locationId)] = row.RowNumber;
            }
            if (analysis.IssueCount != issues || quantity is null || price is null) continue;
            lines.Add(new OpeningInput(row.RowNumber, productCode!, productId, warehouse.Id, warehouseCode!, warehouse.Label!, locationId, locationCode!, quantity.Value, price.Value));
        }
        // Chỉ nhập tồn đầu kỳ cho cặp sản phẩm–vị trí chưa từng có tồn hoặc biến động.
        var existingIds = lines.Where(line => line.ProductId.HasValue).Select(line => line.ProductId!.Value).Distinct().ToList();
        var used = new HashSet<(int, int)>();
        foreach (var chunk in existingIds.Chunk(1000))
        {
            used.UnionWith((await db.TonKhos.AsNoTracking().Where(row => chunk.Contains(row.SanPhamId)).Select(row => new { row.SanPhamId, row.ViTriKhoId }).ToListAsync(ct)).Select(row => (row.SanPhamId, row.ViTriKhoId)));
            used.UnionWith((await db.LichSuKhos.AsNoTracking().Where(row => chunk.Contains(row.SanPhamId)).Select(row => new { row.SanPhamId, row.ViTriKhoId }).Distinct().ToListAsync(ct)).Select(row => (row.SanPhamId, row.ViTriKhoId)));
        }
        foreach (var line in lines)
        {
            if (line.ProductId is { } id && used.Contains((id, line.LocationId)))
            {
                analysis.Add(OpeningSheet, line.Row, Header(OpeningColumns[(int)O.Location]), $"Sản phẩm {line.ProductCode} tại {line.WarehouseCode}/{line.LocationCode} đã có tồn hoặc phiếu. Tồn đầu kỳ chỉ nhập cho hàng chưa có; hãy dùng phiếu nhập hoặc kiểm kê.");
                continue;
            }
            analysis.Opening.Add(line);
        }
        foreach (var group in analysis.Opening.GroupBy(line => line.WarehouseId))
        {
            decimal total = 0;
            foreach (var line in group)
            {
                try { total += InventoryValuation.Money(line.Quantity, line.Price); }
                catch (OverflowException) { analysis.Add(OpeningSheet, line.Row, null, "Thành tiền vượt giới hạn lưu trữ."); }
            }
            if (total >= InventoryValuation.MoneyLimit) analysis.Add(OpeningSheet, 0, null, $"Tổng giá trị tồn đầu kỳ của kho {group.First().WarehouseCode} vượt giới hạn lưu trữ.");
        }
    }

    /// <summary>Tìm vị trí từng cột theo dòng tiêu đề. Thiếu cột bắt buộc thì báo lỗi và bỏ qua trang.</summary>
    private static int[]? Columns(Analysis analysis, string sheet, XlsxRow header, string[] expected)
    {
        if (header.RowNumber != 1) { analysis.Add(sheet, header.RowNumber, null, "Dòng 1 phải là dòng tiêu đề của tệp mẫu (không xóa hay chèn dòng phía trên)."); return null; }
        var found = header.Cells.Where(cell => cell.Value.Text is not null).ToLookup(cell => Normalize(cell.Value.Text!), cell => cell.Key);
        var columns = expected.Select(name => found[Normalize(name)].DefaultIfEmpty(-1).First()).ToArray();
        var missing = expected.Where((name, index) => columns[index] < 0 && name.EndsWith('*')).ToList();
        if (missing.Count > 0) { analysis.Add(sheet, 1, null, "Thiếu cột: " + string.Join(", ", missing.Select(Header)) + ". Hãy dùng tệp mẫu mới nhất."); return null; }
        return columns;
    }

    /// <summary>
    /// Ô số của Excel dùng trực tiếp. Ô chữ đọc theo kiểu Việt Nam (1.234,5). Chữ như "1.500" không rõ là 1,5 hay 1500 nên báo lỗi.
    /// Trả về null nếu ô trống hoặc có lỗi (đã báo qua <paramref name="error"/>).
    /// </summary>
    public static decimal? ParseNumber(XlsxCell? cell, int integerDigits, int scale, Action<string> error)
    {
        if (cell is null || cell.IsEmpty) return null;
        decimal value;
        if (cell.Number is { } number) value = number;
        else
        {
            var text = cell.Text!.Replace(" ", "").Replace(" ", "").Replace("₫", "").Replace("đ", "");
            // Có dấu phẩy thập phân hoặc từ hai nhóm nghìn trở lên thì chắc chắn là kiểu Việt Nam: 1.234,5 / 1.000.000.
            if (Regex.IsMatch(text, "^-?\\d{1,3}(\\.\\d{3})+,\\d+$") || Regex.IsMatch(text, "^-?\\d{1,3}(\\.\\d{3}){2,}$")
                || Regex.IsMatch(text, "^-?\\d+,\\d+$") || Regex.IsMatch(text, "^-?\\d+$"))
                value = decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, Vietnamese);
            else if (Regex.IsMatch(text, "^-?\\d+\\.\\d{1,2}$|^-?\\d+\\.\\d{4,}$"))
                value = decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            else if (Regex.IsMatch(text, "^-?\\d+\\.\\d{3}$")) { error($"\"{cell.Text}\" không rõ là số thập phân hay số có dấu ngăn nghìn. Hãy gõ thành ô số trong Excel, hoặc viết {text.Replace('.', ',')} (thập phân) / {text.Replace(".", "")} (nghìn)."); return null; }
            else { error($"\"{Shorten(cell.Text!)}\" không phải là số."); return null; }
        }
        var limit = 1m;
        for (var index = 0; index < integerDigits; index++) limit *= 10m;
        if (value < 0) { error("Không được nhập số âm."); return null; }
        if (value >= limit) { error($"Số quá lớn (tối đa {integerDigits} chữ số phần nguyên)."); return null; }
        if (decimal.Round(value, scale) != value) { error($"Tối đa {scale} chữ số thập phân."); return null; }
        return value;
    }

    /// <summary>Mã cho đơn vị tính/danh mục mới: chữ không dấu viết hoa từ tên, ví dụ "Văn phòng phẩm" → VAN-PHONG-PHAM.</summary>
    public static string NewCode(string name, string prefix, HashSet<string> used)
    {
        var plain = new StringBuilder();
        foreach (var character in name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) plain.Append(character);
        var code = Regex.Replace(plain.ToString().ToUpperInvariant(), "[^A-Z0-9]+", "-").Trim('-');
        if (code.Length == 0) code = prefix;
        if (code.Length > 40) code = code[..40].TrimEnd('-');
        var candidate = code;
        for (var suffix = 2; used.Contains(candidate); suffix++) candidate = $"{code}-{suffix}";
        return candidate;
    }

    private static string Normalize(string header)
        => Regex.Replace(header.Replace("*", "").Trim(), "\\s+", " ").ToUpperInvariant();
    private static string Header(string column) => column.TrimEnd('*', ' ');
    private static string Shorten(string text) => text.Length > 40 ? text[..40] + "…" : text;
    private static string Truncate(string text, int length) => text.Length > length ? text[..length] : text;
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private static DataImportPreview Failed(string? fileName, string message)
        => new() { FileName = Path.GetFileName(fileName ?? ""), Issues = [new("Tệp", 0, null, message)], IssueCount = 1 };

    private sealed record CodeName(int Id, string Code, string Name, bool Active);
    private sealed class Lookups
    {
        public required Dictionary<string, (int Id, bool Usable)> Products { get; init; }
        public required HashSet<string> Barcodes { get; init; }
        public required List<CodeName> Categories { get; init; }
        public required List<CodeName> Units { get; init; }
        public required Dictionary<string, (int Id, bool Active)> Suppliers { get; init; }
        public required Dictionary<string, (int Id, string Label, bool Active)> Warehouses { get; init; }
        public required Dictionary<(int, string), (int Id, bool Active)> Locations { get; init; }
    }
    private sealed record ProductInput(int Row, string Code, string Name, int? UnitId, string? NewUnitKey, string UnitLabel,
        int? CategoryId, string? NewCategoryKey, string CategoryLabel, int? SupplierId, decimal Price, decimal Minimum, decimal? Maximum,
        decimal? Reorder, string? Manufacturer, string? Model, string? Specification, string? Description, string? Barcode);
    private sealed record OpeningInput(int Row, string ProductCode, int? ProductId, int WarehouseId, string WarehouseCode, string WarehouseLabel,
        int LocationId, string LocationCode, decimal Quantity, decimal Price);

    private sealed class Analysis
    {
        public List<ImportIssue> Issues { get; } = [];
        public int IssueCount { get; private set; }
        public int ProductRows { get; set; }
        public List<string> ExistingProducts { get; } = [];
        public List<ProductInput> Products { get; } = [];
        public Dictionary<string, ImportNewItem> NewCategories { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ImportNewItem> NewUnits { get; } = new(StringComparer.Ordinal);
        public List<OpeningInput> Opening { get; } = [];
        public bool HasWork => Products.Count > 0 || Opening.Count > 0;

        public void Add(string sheet, int row, string? column, string message)
        {
            IssueCount++;
            if (Issues.Count < DataImportPreview.MaxIssuesShown) Issues.Add(new(sheet, row, column, message));
        }

        public DataImportPreview ToPreview(string fileName, string hash, Guid? token)
        {
            // Đơn vị tính/danh mục mới chỉ tính những cái được dòng sản phẩm hợp lệ dùng tới.
            var usedUnits = Products.Where(item => item.NewUnitKey is not null).Select(item => item.NewUnitKey!).ToHashSet();
            var usedCategories = Products.Where(item => item.NewCategoryKey is not null).Select(item => item.NewCategoryKey!).ToHashSet();
            return new()
            {
                Token = token, FileName = fileName, FileHash = hash, ProductRows = ProductRows, NewProducts = Products.Count,
                ExistingProducts = ExistingProducts, Issues = Issues, IssueCount = IssueCount, OpeningLines = Opening.Count,
                NewCategories = NewCategories.Where(item => usedCategories.Contains(item.Key)).Select(item => item.Value).ToList(),
                NewUnits = NewUnits.Where(item => usedUnits.Contains(item.Key)).Select(item => item.Value).ToList(),
                SampleProducts = Products.Take(20).Select(item => new ImportProductPreview(item.Row, item.Code, item.Name, item.UnitLabel, item.CategoryLabel)).ToList(),
                OpeningByWarehouse = Opening.GroupBy(line => line.WarehouseLabel).OrderBy(group => group.Key)
                    .Select(group => new ImportWarehouseTotal(group.Key, group.Count(), group.Sum(line => line.Quantity), group.Sum(line => SafeMoney(line.Quantity, line.Price)))).ToList()
            };
        }

        private static decimal SafeMoney(decimal quantity, decimal price)
        {
            try { return InventoryValuation.Money(quantity, price); } catch (OverflowException) { return 0; }
        }
    }
}
