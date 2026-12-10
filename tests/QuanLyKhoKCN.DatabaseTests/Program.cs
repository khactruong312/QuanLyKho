using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;

var configuration = new ConfigurationBuilder()
    .AddUserSecrets<ApplicationDbContext>(optional: true)
    .AddEnvironmentVariables()
    .Build();
var connection = configuration.GetConnectionString("DefaultConnection");
var modelOnly = args.Contains("--model-only", StringComparer.OrdinalIgnoreCase);
if (!modelOnly && !args.Contains("--database", StringComparer.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Chọn --model-only hoặc --database. Các ca SQL chỉ dùng transaction được rollback; không tự tạo schema.");
    return 1;
}
if (!modelOnly && string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("Thiếu ConnectionStrings:DefaultConnection trong User Secrets hoặc môi trường.");
    return 1;
}

// Model-only không mở kết nối. Các ca SQL dùng cùng provider với ứng dụng.
var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer(connection ?? "Server=localhost;Database=ModelOnly;Integrated Security=True")
    .Options;
var passed = 0;
try
{
    await using (var context = new ApplicationDbContext(options))
    {
        var entities = context.Model.GetEntityTypes().ToArray();
        Assert(entities.Length == 30, "Phải có 23 bảng nghiệp vụ và 7 bảng Identity.");
        Assert(entities.All(entity => entity.BaseType is null), "Không dùng bảng kế thừa/discriminator cho các entity nghiệp vụ.");
        foreach (var entity in entities.Where(entity => typeof(Entity).IsAssignableFrom(entity.ClrType)))
        {
            var version = entity.FindProperty(nameof(Entity.RowVersion));
            Assert(version is { IsConcurrencyToken: true, ValueGenerated: ValueGenerated.OnAddOrUpdate }, $"Thiếu rowversion: {entity.Name}");
        }
        foreach (var entity in entities.Where(entity => entity.ClrType.Namespace == typeof(SanPham).Namespace))
        {
            Assert(entity.GetForeignKeys().All(key => key.DeleteBehavior == DeleteBehavior.NoAction), $"Cascade ngoài ý muốn: {entity.Name}");
            Assert(entity.GetForeignKeys().SelectMany(key => key.Properties).All(property => !property.IsShadowProperty()), $"Shadow FK ngoài ý muốn: {entity.Name}");
            Assert(entity.GetProperties().Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(decimal))
                .All(property => property.GetPrecision() is not null && property.GetScale() is not null), $"Thiếu precision decimal: {entity.Name}");
        }
        Pass("Model: bảng, rowversion, decimal, FK và hành vi xóa");
    }
    if (modelOnly)
        return 0;

    var countsBefore = await RowCountsAsync();
    await Case("Tính tiền, giá trị tồn, chênh lệch kiểm kê và GUID quét", async (db, data) =>
    {
        data.ReceiptLine.SoLuong = 1.234m;
        data.ReceiptLine.DonGia = 12.3456m;
        await db.SaveChangesAsync();
        Assert(data.ReceiptLine.ThanhTien == 15.2345m, "Sai làm tròn cột tiền tính toán.");
        Assert(data.Stock.GiaTriTon == 1000m, "Sai giá trị tồn tính toán.");
        Assert(data.CountLine.ChenhLech == -2m, "Sai chênh lệch kiểm kê.");
        Assert(data.History.GiaTriBienDong == 1000m, "Sai giá trị biến động.");
        Assert(data.Product.MaQuet != Guid.Empty, "SQL không sinh GUID quét.");
    });
    await Case("Mã sản phẩm trùng, không phân biệt hoa thường", async (db, data) =>
    {
        db.SanPhams.Add(new SanPham { MaSanPham = data.Product.MaSanPham.ToLowerInvariant(), TenSanPham = "Trùng mã", DanhMucId = data.Product.DanhMucId, DonViTinhId = data.Product.DonViTinhId });
        await RejectSql(() => db.SaveChangesAsync(), 2601, 2627);
    });
    await Case("Tồn âm bị SQL từ chối", async (db, data) =>
    {
        data.Stock.SoLuong = -1m;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Không tạo hai bản tồn cho cùng sản phẩm/vị trí", async (db, data) =>
    {
        db.TonKhos.Add(new TonKho { SanPhamId = data.Product.Id, ViTriKhoId = data.Location.Id });
        await RejectSql(() => db.SaveChangesAsync(), 2601, 2627);
    });
    await Case("Dòng nhập số lượng bằng 0 bị từ chối", async (db, data) =>
    {
        data.ReceiptLine.SoLuong = 0m;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Không gắn vị trí kho khác vào phiếu nhập", async (db, data) =>
    {
        db.ChiTietPhieuNhaps.Add(new ChiTietPhieuNhap { PhieuNhapId = data.ReceiptLine.PhieuNhapId, KhoId = data.Location.KhoId, SanPhamId = data.Product.Id, ViTriKhoId = data.OtherLocation.Id, SoLuong = 1m });
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Không xác nhận phiếu khi thiếu người/thời gian", async (db, data) =>
    {
        data.Receipt.NguoiXacNhanId = null;
        data.Receipt.NgayXacNhan = null;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Không duyệt vượt số lượng đề nghị", async (db, data) =>
    {
        data.RequestLine.SoLuongDuyet = data.RequestLine.SoLuongDeNghi + 1m;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Bộ đếm đã cấp không vượt số lượng duyệt", async (db, data) =>
    {
        data.RequestLine.SoLuongDuyet = 5m;
        data.RequestLine.SoLuongDaCap = 6m;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Phiếu xuất từ yêu cầu phải đúng kho/bộ phận", async (db, data) =>
    {
        var other = new BoPhan { MaBoPhan = $"OTHER-{Guid.NewGuid():N}", TenBoPhan = "Bộ phận khác" };
        db.BoPhans.Add(other);
        await db.SaveChangesAsync();
        data.Issue.YeuCauCapPhatId = data.RequestLine.YeuCauCapPhatId;
        data.Issue.BoPhanId = other.Id;
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Mỗi dòng chứng từ chỉ có một biến động kho", async (db, data) =>
    {
        db.LichSuKhos.Add(NewHistory(data));
        await RejectSql(() => db.SaveChangesAsync(), 2601, 2627);
    });
    await Case("Biến động không có chứng từ bị từ chối", async (db, data) =>
    {
        var history = NewHistory(data);
        history.ChiTietPhieuNhapId = null;
        db.LichSuKhos.Add(history);
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("Lịch sử phải đúng sản phẩm/vị trí của dòng nguồn", async (db, data) =>
    {
        var line = new ChiTietPhieuNhap { PhieuNhapId = data.Receipt.Id, KhoId = data.Location.KhoId, SanPhamId = data.OtherProduct.Id, ViTriKhoId = data.Location.Id, SoLuong = 1m };
        db.ChiTietPhieuNhaps.Add(line);
        await db.SaveChangesAsync();
        var history = NewHistory(data);
        history.ChiTietPhieuNhapId = line.Id;
        db.LichSuKhos.Add(history);
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("JSON nhật ký sai định dạng bị từ chối", async (db, data) =>
    {
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong { NguoiThucHienId = data.UserId, LoaiThaoTac = "Test", LoaiDoiTuong = "Test", DuLieuThayDoi = "invalid-json" });
        await RejectSql(() => db.SaveChangesAsync(), 547);
    });
    await Case("DbContext chặn sửa lịch sử", async (db, data) =>
    {
        data.History.LyDo = "Không được sửa";
        await Reject<InvalidOperationException>(() => db.SaveChangesAsync());
    });
    await Case("DbContext chặn xóa lịch sử", async (db, data) =>
    {
        db.LichSuKhos.Remove(data.History);
        await Reject<InvalidOperationException>(() => db.SaveChangesAsync());
    });
    await Case("DbContext chặn sửa và xóa nhật ký", async (db, data) =>
    {
        var audit = new NhatKyHoatDong { LoaiThaoTac = "Test", LoaiDoiTuong = "Test", ThanhCong = true };
        db.NhatKyHoatDongs.Add(audit);
        await db.SaveChangesAsync();
        audit.ThongDiep = "Không được sửa";
        await Reject<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(audit).State = EntityState.Unchanged;
        db.NhatKyHoatDongs.Remove(audit);
        await Reject<InvalidOperationException>(() => db.SaveChangesAsync());
    });
    await Case("Rowversion phát hiện hai context sửa cùng tồn kho", async (db, data) =>
    {
        var sharedOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.Database.GetDbConnection()).Options;
        await using var second = new ApplicationDbContext(sharedOptions);
        await second.Database.UseTransactionAsync(db.Database.CurrentTransaction!.GetDbTransaction());
        var stale = await second.TonKhos.SingleAsync(stock => stock.Id == data.Stock.Id);
        data.Stock.SoLuong = 9m;
        await db.SaveChangesAsync();
        stale.SoLuong = 8m;
        await Reject<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert(await db.TonKhos.AsNoTracking().Where(stock => stock.Id == stale.Id).Select(stock => stock.SoLuong).SingleAsync() == 9m, "Ghi đè mất cập nhật.");
    });
    var countsAfter = await RowCountsAsync();
    Assert(countsBefore.Count == countsAfter.Count && countsBefore.All(pair => countsAfter[pair.Key] == pair.Value), "Dữ liệu kiểm thử chưa được rollback đầy đủ.");
    Pass("Rollback: số bản ghi tất cả bảng giữ nguyên sau bộ kiểm thử");
    Console.WriteLine($"PASS: {passed} kiểm tra. Không lưu tài khoản/dữ liệu thử, không thay đổi schema.");
    return 0;
}
catch (Exception exception)
{
    // Chỉ in loại lỗi và thông báo kiểm thử; không ghi chuỗi kết nối.
    Console.Error.WriteLine($"FAIL sau {passed} kiểm tra: {exception.GetType().Name}");
    if (exception is TestFailureException)
        Console.Error.WriteLine(exception.Message);
    return 1;
}

void Pass(string name) { passed++; Console.WriteLine($"PASS {name}"); }
void Assert(bool condition, string message) { if (!condition) throw new TestFailureException(message); }

async Task Case(string name, Func<ApplicationDbContext, TestData, Task> test)
{
    await using var db = new ApplicationDbContext(options);
    await using var transaction = await db.Database.BeginTransactionAsync();
    try
    {
        var data = await TestData.CreateAsync(db);
        await test(db, data);
        Pass(name);
    }
    finally { await transaction.RollbackAsync(); }
}

async Task Reject<T>(Func<Task> action) where T : Exception
{
    try { await action(); }
    catch (T) { return; }
    throw new TestFailureException($"Thiếu lỗi mong đợi: {typeof(T).Name}");
}

async Task RejectSql(Func<Task> action, params int[] errorNumbers)
{
    try { await action(); }
    catch (DbUpdateException exception) when (exception.InnerException is SqlException sql && errorNumbers.Contains(sql.Number)) { return; }
    throw new TestFailureException($"SQL không từ chối dữ liệu với mã {string.Join('/', errorNumbers)}.");
}

async Task<Dictionary<string, long>> RowCountsAsync()
{
    await using var db = new ApplicationDbContext(options);
    await db.Database.OpenConnectionAsync();
    var counts = new Dictionary<string, long>();
    using var identifiers = new SqlCommandBuilder();
    foreach (var table in db.Model.GetEntityTypes().Select(entity => entity.GetTableName()!).Distinct())
    {
        // Tên bảng chỉ lấy từ EF model của ứng dụng, không lấy từ đầu vào người dùng.
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SELECT COUNT_BIG(*) FROM [dbo].{identifiers.QuoteIdentifier(table)}";
        counts[table] = Convert.ToInt64(await command.ExecuteScalarAsync());
    }
    return counts;
}

static LichSuKho NewHistory(TestData data) => new()
{
    SanPhamId = data.Product.Id, ViTriKhoId = data.Location.Id,
    LoaiBienDong = LoaiBienDongKho.NhapKho, ChiTietPhieuNhapId = data.ReceiptLine.Id,
    SoLuongTruoc = 0m, SoLuongBienDong = 10m, SoLuongSau = 10m,
    GiaTriTonTruoc = 0m, GiaTriTonSau = 1000m, LyDo = "Dữ liệu kiểm thử được rollback", NguoiThucHienId = data.UserId
};

internal sealed class TestFailureException(string message) : Exception(message);
