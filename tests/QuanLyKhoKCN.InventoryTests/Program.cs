using System.Text.RegularExpressions;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;
using Kind = QuanLyKhoKCN.Models.ViewModels.WarehouseDocumentKind;

if (!args.Contains("--isolated-database")) { Console.Error.WriteLine("Cần --isolated-database; chỉ dùng database kiểm thử riêng."); return 1; }
var directory = new DirectoryInfo(AppContext.BaseDirectory);
while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuanLyKhoKCN.csproj"))) directory = directory.Parent;
var root = directory?.FullName ?? throw new AuthTestFailure("Không tìm thấy dự án.");
var configuration = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
IsolatedDatabase? database = null;
IsolatedDatabase? legacyDatabase = null;
WebApplication? host = null;
AppServer? server = null;
var passed = 0; var failed = false;
string actor = ""; string keeperId = "";
var backupStatusFile = Path.Combine(Path.GetTempPath(), "qlk-backup-status-" + Guid.NewGuid().ToString("N") + ".json");
string? trialRoot = null;
var countKhoId = new Lazy<int>(() => { using var scope = host!.Services.CreateScope(); return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Khos.Single(row => row.MaKho == "KK").Id; });
var kho = new Kho { MaKho = "K1", TenKho = "Kho chính" };
var kho2 = new Kho { MaKho = "K2", TenKho = "Kho phụ" };
var location = new ViTriKho { MaViTri = "A", TenViTri = "Kệ A", Kho = kho };
var location2 = new ViTriKho { MaViTri = "B", TenViTri = "Kệ B", Kho = kho };
var otherLocation = new ViTriKho { MaViTri = "A", TenViTri = "Kệ kho khác", Kho = kho2 };
var supplier = new NhaCungCap { MaNhaCungCap = "NCC", TenNhaCungCap = "Nhà cung cấp thử" };
var department = new BoPhan { MaBoPhan = "BP", TenBoPhan = "Bộ phận thử" };
var category = new DanhMuc { MaDanhMuc = "DM", TenDanhMuc = "Vật tư thử" };
var unit = new DonViTinh { MaDonViTinh = "DVT", TenDonViTinh = "Cái" };
var products = Enumerable.Range(1, 8).Select(i => new SanPham { MaSanPham = "VT" + i, TenSanPham = "Vật tư " + i, DanhMuc = category, DonViTinh = unit, TonKhoToiThieu = 5 }).ToArray();
try
{
    database = new IsolatedDatabase(configuration.GetConnectionString("DefaultConnection") ?? throw new AuthTestFailure("Thiếu kết nối."));
    await database.CreateAsync();
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = root, EnvironmentName = "Development", ApplicationName = typeof(ApplicationDbContext).Assembly.GetName().Name });
    builder.Logging.ClearProviders();
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = database.ConnectionString });
    builder.Services.AddWarehouseData(builder.Configuration); builder.Services.AddWarehouseIdentity(builder.Configuration, builder.Environment);
    host = builder.Build();
    await Db(async db => { await db.Database.MigrateAsync(); Assert(!db.Database.HasPendingModelChanges(), "Model bị thay đổi."); });
    var admin = await Identity(AppRoles.Admin); actor = admin.Id;
    var manager = await Identity(AppRoles.ThuKho); keeperId = manager.Id; var employee = await Identity(AppRoles.NhanVien);
    await Db(async db => { db.AddRange(kho, kho2, location, location2, otherLocation, supplier, department); db.AddRange(products); await db.SaveChangesAsync(); });
    Pass("Dùng nguyên schema và fixture trong database riêng");
    // Máy chủ thử đọc tệp trạng thái sao lưu ở thư mục tạm, không đụng App_Data thật.
    Environment.SetEnvironmentVariable("Backup__StatusFile", backupStatusFile);
    server = await AppServer.StartAsync(root, database.ConnectionString);
    using var a = new HttpSession(server.Address); using var w = new HttpSession(server.Address); using var e = new HttpSession(server.Address); using var anonymous = new HttpSession(server.Address);
    Assert(Redirect(await a.LoginAsync(admin.Login, admin.Password)) && Redirect(await w.LoginAsync(manager.Login, manager.Password)) && Redirect(await e.LoginAsync(employee.Login, employee.Password)), "Đăng nhập thất bại.");
    foreach (var path in new[] { "/Receipts", "/Issues", "/Stocks", "/Receipts/Create", "/Issues/Create" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Chưa đăng nhập được truy cập."); Denied(await e.GetAsync(path));
        Assert((await w.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Thủ kho không đọc được " + path);
    }
    Pass("Quyền URL cho ba vai trò và khách");

    var fields = Fields(products[0].Id, 10, 100);
    fields["SoLuong"] = "99999"; fields["TrangThai"] = "1"; fields["Total"] = "1"; fields["NguoiTaoId"] = employee.Id;
    var response = await a.PostAsync("/Receipts/Create", fields);
    Assert(Redirect(response), "Không tạo được phiếu nhập HTTP.");
    var receiptId = await Query(db => db.PhieuNhaps.Select(row => row.Id).SingleAsync());
    Assert(await Query(db => db.TonKhos.CountAsync()) == 0 && await Query(db => db.LichSuKhos.CountAsync()) == 0, "Phiếu nháp thay đổi tồn.");
    Assert(await Query(db => db.PhieuNhaps.AllAsync(row => row.NguoiTaoId == actor && row.TrangThai == TrangThaiChungTu.Nhap)) && await Query(db => db.ChiTietPhieuNhaps.Select(row => row.ThanhTien).SingleAsync()) == 1000, "Tin trường giả mạo/tổng tiền client.");
    Pass("Phiếu nháp HTTP không đổi tồn, bỏ qua trạng thái/người tạo/tổng giả mạo");
    var initial = await Run(service => service.EditorAsync(Kind.Receipt, receiptId, default));
    var stale = await Run(service => service.EditorAsync(Kind.Receipt, receiptId, default));
    initial!.Lines[0].Quantity = 12;
    Assert((await Run(service => service.SaveAsync(Kind.Receipt, initial, default))).Succeeded, "Không sửa được dòng nháp.");
    Assert((await Run(service => service.SaveAsync(Kind.Receipt, stale!, default))).Conflict, "Sửa riêng dòng không cập nhật rowversion header.");
    initial = await Run(service => service.EditorAsync(Kind.Receipt, receiptId, default)); initial!.Lines[0].Quantity = 10;
    Assert((await Run(service => service.SaveAsync(Kind.Receipt, initial, default))).Succeeded, "Không phục hồi fixture nháp.");
    Pass("Sửa dòng nháp và rowversion chống ghi đè");

    foreach (var bad in new[] { "0", "-1", "1,000.2", "0.0001", "1000000000000000", "1.00000000000000000000000000001" })
    { var invalid = Fields(products[0].Id, 1, 1); invalid["Lines[0].Quantity"] = bad; Assert(!Redirect(await a.PostAsync("/Receipts/Create", invalid)), "Chấp nhận số lượng sai " + bad); }
    var wrong = Draft(products[0].Id, 1, 2); wrong.Lines[0].LocationId = otherLocation.Id;
    Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, wrong, default))).Succeeded, "Chấp nhận vị trí khác kho.");
    wrong = Draft(products[0].Id, 1, 2); wrong.Lines.Add(new() { ProductId = products[0].Id, LocationId = location.Id, Quantity = 1 });
    Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, wrong, default))).Succeeded, "Chấp nhận dòng trùng.");
    wrong = Draft(products[0].Id, 1, 2); wrong.Lines.Clear(); Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, wrong, default))).Succeeded, "Chấp nhận phiếu rỗng.");
    wrong = Draft(products[0].Id, 1, 2); wrong.Lines = Enumerable.Range(1, 101).Select(_ => new WarehouseLineInput { ProductId = products[0].Id, LocationId = location.Id, Quantity = 1 }).ToList();
    Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, wrong, default))).Succeeded, "Chấp nhận hơn 100 dòng.");
    Pass("Validation số lượng, dòng trùng/rỗng/quá giới hạn và vị trí khác kho");
    var fractional = Fields(products[1].Id, 1, 1); fractional["Lines[0].Quantity"] = "1,25"; fractional["Lines[0].Price"] = "12,5";
    Assert(Redirect(await a.PostAsync("/Receipts/Create", fractional)), "Nested binder không nhận dấu phẩy.");
    Assert(await Query(db => db.ChiTietPhieuNhaps.AnyAsync(row => row.SanPhamId == products[1].Id && row.SoLuong == 1.25m && row.DonGia == 12.5m && row.ThanhTien == 15.625m)), "Số thập phân nhiều dòng bị đổi nghĩa.");
    Assert((await Run(s => s.ConfirmAsync(Kind.Receipt, receiptId, stale!.RowVersion, default))).Conflict && await Quantity(products[0].Id) == 0, "Xác nhận bằng phiên bản cũ thay đổi tồn.");
    Pass("Số thập phân dấu phẩy trong dòng hàng và từ chối xác nhận bản cũ");
    var beforeCount = await Query(db => db.PhieuNhaps.CountAsync());
    var overflow = Draft(products[0].Id, 999999999999999.999m, 99999999999999.9999m);
    Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, overflow, default))).Succeeded && await Query(db => db.PhieuNhaps.CountAsync()) == beforeCount, "Tràn thành tiền lưu dở dang.");
    foreach (var (q, p) in new[] { (0.001m, 0.05m), (999999999999.999m, 999999999999.9999m), (12.345m, 6789.0123m) })
    {
        var sqlValue = await Query(db => db.Database.SqlQueryRaw<decimal>("SELECT CONVERT(decimal(28,4), @quantity * @price) AS [Value]",
            new Microsoft.Data.SqlClient.SqlParameter("@quantity", System.Data.SqlDbType.Decimal) { Precision = 18, Scale = 3, Value = q },
            new Microsoft.Data.SqlClient.SqlParameter("@price", System.Data.SqlDbType.Decimal) { Precision = 18, Scale = 4, Value = p }).SingleAsync());
        Assert(InventoryValuation.Money(q, p) == sqlValue, $"Làm tròn C# khác SQL: {q} * {p}: {InventoryValuation.Money(q, p)} != {sqlValue}.");
    }
    Pass("Tràn tiền rollback và tính decimal khớp SQL kể cả biên lớn/làm tròn");
    var token = await Version(Kind.Receipt, receiptId);
    Assert((await a.PostAsync($"/Receipts/Confirm/{receiptId}", new() { ["rowVersion"] = token }, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF được xác nhận.");
    Denied(await e.PostAsync($"/Receipts/Confirm/{receiptId}", new() { ["rowVersion"] = token }, formPath: "/Account/ChangePassword"));
    var getConfirmation = await a.GetAsync($"/Receipts/Confirm/{receiptId}");
    Assert(getConfirmation.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, "GET xác nhận không bị từ chối: " + getConfirmation.StatusCode);
    Pass("CSRF và POST bắt buộc khi xác nhận; Nhân viên bị từ chối");
    response = await w.PostAsync($"/Receipts/Confirm/{receiptId}", new() { ["rowVersion"] = token }, formPath: $"/Receipts/Details/{receiptId}");
    Assert(Redirect(response), "Xác nhận nhập HTTP thất bại.");
    Assert(await Quantity(products[0].Id) == 10 && await Query(db => db.TonKhos.Where(row => row.SanPhamId == products[0].Id).Select(row => row.DonGiaBinhQuan).SingleAsync()) == 100, "Nhập sai tồn/giá vốn.");
    var historyCount = await Query(db => db.LichSuKhos.CountAsync()); var auditCount = await Query(db => db.NhatKyHoatDongs.CountAsync());
    Assert((await Run(s => s.ConfirmAsync(Kind.Receipt, receiptId, token, default))).Succeeded && await Query(db => db.LichSuKhos.CountAsync()) == historyCount && await Query(db => db.NhatKyHoatDongs.CountAsync()) == auditCount, "Xác nhận lặp ghi tồn/audit.");
    Assert(!(await Run(s => s.SaveAsync(Kind.Receipt, initial, default))).Succeeded && !(await Run(s => s.CancelAsync(Kind.Receipt, receiptId, null, default))).Succeeded, "Sửa/hủy phiếu xác nhận.");
    Pass("Xác nhận nhập tăng tồn đúng một lần, khóa sửa/hủy sau xác nhận");

    var receipt2 = await Save(Kind.Receipt, Draft(products[0].Id, 10, 200)); await Confirm(Kind.Receipt, receipt2);
    Assert(await Quantity(products[0].Id) == 20 && await Query(db => db.TonKhos.Where(row => row.SanPhamId == products[0].Id).Select(row => row.DonGiaBinhQuan).SingleAsync()) == 150, "Bình quân di động sai.");
    fields = Fields(products[0].Id, 4, 999); fields["PartnerId"] = department.Id.ToString(); fields["YeuCauCapPhatId"] = "12345"; fields["Lines[0].ChiTietYeuCauId"] = "999";
    Assert(Redirect(await a.PostAsync("/Issues/Create", fields)), "Tạo phiếu xuất HTTP thất bại.");
    var issueId = await Query(db => db.PhieuXuats.Select(row => row.Id).SingleAsync());
    Assert(await Query(db => db.ChiTietPhieuXuats.Select(row => row.DonGia).SingleAsync()) == 0 && await Query(db => db.PhieuXuats.AllAsync(row => row.YeuCauCapPhatId == null)), "Tin giá xuất/yêu cầu nguồn client.");
    Assert(await Quantity(products[0].Id) == 20, "Xuất nháp trừ tồn.");
    await Confirm(Kind.Issue, issueId);
    Assert(await Quantity(products[0].Id) == 16 && await Query(db => db.ChiTietPhieuXuats.Select(row => row.ThanhTien).SingleAsync()) == 600, "Xuất sai số tồn/giá vốn.");
    var laterReceipt = await Save(Kind.Receipt, Draft(products[0].Id, 4, 300)); await Confirm(Kind.Receipt, laterReceipt);
    Assert(await Query(db => db.ChiTietPhieuXuats.Select(row => row.DonGia).SingleAsync()) == 150, "Giá xuất lịch sử bị tính lại.");
    Pass("Bình quân di động, chốt giá xuất server và giữ giá vốn lịch sử");

    var emptyIssue = await Save(Kind.Issue, Draft(products[1].Id, 1, 0, issue: true));
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Issue, emptyIssue, null, default))).Succeeded, "Thiếu version được xác nhận.");
    var emptyToken = await Version(Kind.Issue, emptyIssue);
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Issue, emptyIssue, emptyToken, default))).Succeeded, "Xuất sản phẩm không có tồn.");
    var multi = Draft(products[0].Id, 2, 0, issue: true); multi.Lines.Add(new() { ProductId = products[1].Id, LocationId = location.Id, Quantity = 1 });
    var multiId = await Save(Kind.Issue, multi); var multiVersion = await Version(Kind.Issue, multiId);
    var existingQuantity = await Quantity(products[0].Id); historyCount = await Query(db => db.LichSuKhos.CountAsync());
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Issue, multiId, multiVersion, default))).Succeeded && await Quantity(products[0].Id) == existingQuantity && await Query(db => db.LichSuKhos.CountAsync()) == historyCount, "Phiếu nhiều dòng bị ghi dở khi dòng sau thiếu tồn.");
    Pass("Thiếu tồn và lỗi dòng sau không để lại biến động từng phần");

    var cancelId = await Save(Kind.Receipt, Draft(products[0].Id, 1, 1)); token = await Version(Kind.Receipt, cancelId);
    Assert(Redirect(await a.PostAsync($"/Receipts/Cancel/{cancelId}", new() { ["rowVersion"] = token }, formPath: $"/Receipts/Details/{cancelId}")), "Hủy nháp HTTP thất bại.");
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Receipt, cancelId, token, default))).Succeeded && await Query(db => db.PhieuNhaps.AnyAsync(row => row.Id == cancelId && row.TrangThai == TrangThaiChungTu.DaHuy)), "Phiếu hủy bị mất hoặc xác nhận lại.");
    Pass("Hủy nháp giữ chứng từ và không cho xác nhận");

    var inactiveId = await Save(Kind.Receipt, Draft(products[2].Id, 1, 1));
    await Db(async db => { var item = await db.SanPhams.FindAsync(products[2].Id); item!.DangHoatDong = false; await db.SaveChangesAsync(); });
    token = await Version(Kind.Receipt, inactiveId);
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Receipt, inactiveId, token, default))).Succeeded, "Không kiểm tra lại trạng thái sản phẩm.");
    await Db(async db => { var item = await db.SanPhams.FindAsync(products[2].Id); item!.DangHoatDong = true; await db.SaveChangesAsync(); });
    Pass("Kiểm tra lại dữ liệu tham chiếu lúc xác nhận");

    var seed10 = await Save(Kind.Receipt, Draft(products[3].Id, 10, 10)); await Confirm(Kind.Receipt, seed10);
    var issueA = await Save(Kind.Issue, Draft(products[3].Id, 7, 0, issue: true)); var issueB = await Save(Kind.Issue, Draft(products[3].Id, 7, 0, issue: true));
    var versionA = await Version(Kind.Issue, issueA); var versionB = await Version(Kind.Issue, issueB);
    var concurrent = await Task.WhenAll(Run(s => s.ConfirmAsync(Kind.Issue, issueA, versionA, default)), Run(s => s.ConfirmAsync(Kind.Issue, issueB, versionB, default)));
    Assert(concurrent.Count(result => result.Succeeded) == 1 && await Quantity(products[3].Id) == 3, "Hai phiếu xuất cạnh tranh làm tồn sai.");
    Pass("Tồn 10, hai phiếu đồng thời xuất 7: chỉ một phiếu thành công, còn 3");
    var repeatedId = await Save(Kind.Receipt, Draft(products[4].Id, 5, 7)); token = await Version(Kind.Receipt, repeatedId);
    concurrent = await Task.WhenAll(Run(s => s.ConfirmAsync(Kind.Receipt, repeatedId, token, default)), Run(s => s.ConfirmAsync(Kind.Receipt, repeatedId, token, default)));
    Assert(concurrent.All(result => result.Succeeded) && await Quantity(products[4].Id) == 5 && await Query(db => db.LichSuKhos.CountAsync(row => row.SanPhamId == products[4].Id)) == 1, "Hai xác nhận cùng phiếu không idempotent.");
    Pass("Hai xác nhận đồng thời cùng phiếu chỉ ghi tồn/lịch sử một lần");
    var newA = await Save(Kind.Receipt, Draft(products[5].Id, 1, 10)); var newB = await Save(Kind.Receipt, Draft(products[5].Id, 2, 20));
    versionA = await Version(Kind.Receipt, newA); versionB = await Version(Kind.Receipt, newB);
    concurrent = await Task.WhenAll(Run(s => s.ConfirmAsync(Kind.Receipt, newA, versionA, default)), Run(s => s.ConfirmAsync(Kind.Receipt, newB, versionB, default)));
    Assert(concurrent.All(result => result.Succeeded) && await Quantity(products[5].Id) == 3 && await Query(db => db.TonKhos.CountAsync(row => row.SanPhamId == products[5].Id)) == 1, "Hai nhập đồng thời tạo trùng/mất dòng tồn mới.");
    Pass("Hai phiếu nhập đồng thời tạo đúng một dòng tồn mới");
    var raceId = await Save(Kind.Receipt, Draft(products[7].Id, 2, 5)); token = await Version(Kind.Receipt, raceId);
    concurrent = await Task.WhenAll(Run(s => s.ConfirmAsync(Kind.Receipt, raceId, token, default)), Run(s => s.CancelAsync(Kind.Receipt, raceId, token, default)));
    var raceStatus = await Query(db => db.PhieuNhaps.Where(row => row.Id == raceId).Select(row => row.TrangThai).SingleAsync());
    Assert(concurrent.Count(result => result.Succeeded) == 1 && await Quantity(products[7].Id) == (raceStatus == TrangThaiChungTu.DaXacNhan ? 2 : 0), "Hủy và xác nhận cạnh tranh gây trạng thái/tồn sai.");
    Pass("Hủy và xác nhận đồng thời chỉ cho một chuyển trạng thái");
    var maximumId = await Save(Kind.Receipt, Draft(products[2].Id, 999999999999999.999m, 0)); await Confirm(Kind.Receipt, maximumId);
    var excessId = await Save(Kind.Receipt, Draft(products[2].Id, 0.001m, 0)); token = await Version(Kind.Receipt, excessId);
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Receipt, excessId, token, default))).Succeeded && await Quantity(products[2].Id) == 999999999999999.999m, "Tổng tồn tràn precision.");
    Pass("Chặn tổng tồn vượt precision dù từng dòng nhập hợp lệ");

    var rollbackId = await Save(Kind.Receipt, Draft(products[6].Id, 3, 3)); token = await Version(Kind.Receipt, rollbackId);
    var auditBefore = await Query(db => db.NhatKyHoatDongs.CountAsync());
    await using (var scope = host.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>(); accessor.HttpContext = Context(actor, AppRoles.Admin);
        var interceptor = new FailSecondSave();
        await using var faultDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(database.ConnectionString).AddInterceptors(interceptor).Options);
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, new UserAccessService(faultDb, TimeProvider.System, accessor, scope.ServiceProvider.GetRequiredService<ILogger<UserAccessService>>()), scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
        var faultService = new InventoryDocumentService(faultDb, ops, TimeProvider.System);
        var injected = false;
        try { await faultService.ConfirmAsync(Kind.Receipt, rollbackId, token, default); } catch (InjectedFailure) { injected = true; }
        Assert(injected && interceptor.FirstSaved, "Chưa gây lỗi sau khi flush tồn/lịch sử.");
    }
    Assert(await Quantity(products[6].Id) == 0 && await Query(db => db.LichSuKhos.CountAsync(row => row.SanPhamId == products[6].Id)) == 0 && await Query(db => db.PhieuNhaps.AnyAsync(row => row.Id == rollbackId && row.TrangThai == TrangThaiChungTu.Nhap)) && await Query(db => db.NhatKyHoatDongs.CountAsync()) == auditBefore, "Lỗi audit không rollback toàn bộ transaction.");
    Pass("Gây lỗi sau khi ghi tồn/lịch sử: transaction hoàn tác cả phiếu, tồn và audit");

    var locationsDraft = Draft(products[0].Id, 2, 30); locationsDraft.Lines[0].LocationId = location2.Id;
    var locationId = await Save(Kind.Receipt, locationsDraft); await Confirm(Kind.Receipt, locationId);
    var noteDraft = Draft(products[7].Id, 1, 1); noteDraft.Notes = "<script>alert('x')</script>";
    var noteId = await Save(Kind.Receipt, noteDraft);
    foreach (var path in new[] { "/", $"/Receipts/Details/{receiptId}", $"/Receipts/Print/{receiptId}", $"/Issues/Details/{issueId}", $"/Issues/Print/{issueId}", $"/Stocks/Details/{products[0].Id}", "/Stocks?lowOnly=true", $"/Stocks?warehouseId={kho.Id}&locationId={location2.Id}", "/Receipts?status=1", "/Issues?search=PX" })
    {
        var page = await a.PageAsync(path); Assert(page.Response.StatusCode == HttpStatusCode.OK, "Không render được " + path);
        // Số hiện gọn như 1.500 hay 288.832.500, không kèm ",000"/",0000" dễ đọc nhầm.
        var shown = Regex.Replace(Regex.Replace(page.Html, @"<(script|style)[\s\S]*?</\1>", " "), "<[^>]+>", " ");
        var padded = Regex.Match(WebUtility.HtmlDecode(shown), @"\d,0{3,4}(?!\d)");
        Assert(!padded.Success, $"{path} còn hiện số có số 0 thừa: {padded.Value}");
    }
    var notePage = await a.PageAsync($"/Receipts/Details/{noteId}"); Assert(!notePage.Html.Contains("<script>alert") && notePage.Html.Contains("&lt;script&gt;"), "Ghi chú không HTML encode.");
    Assert((await a.GetAsync("/Receipts?from=2026-11-12&to=2026-11-11")).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc ngày đảo vẫn hợp lệ.");
    Denied(await e.GetAsync($"/Receipts/Print/{receiptId}"));
    Pass("Trang chi tiết/bản in/tồn/bộ lọc render đúng, số hiện gọn (không ,000), ngày hợp lệ và HTML encoding");

    await using (var scope = host.Services.CreateAsyncScope())
    {
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, AppRoles.Admin);
        var stockService = scope.ServiceProvider.GetRequiredService<StockQueryService>();
        var stock = await stockService.ListAsync("VT1", kho.Id, location2.Id, false, 1, default);
        Assert(stock.Results.Items.Single().Quantity == 2, "Lọc vị trí không đúng.");
        var low = await stockService.ListAsync(null, null, null, true, 1, default);
        Assert(low.Results.Items.Any(row => row.ProductId == products[1].Id && row.Quantity == 0), "Bỏ sót hàng chưa có tồn trong cảnh báo.");
    }
    for (var i = 0; i < 22; i++) { var draft = Draft(products[7].Id, 1, 1); await Save(Kind.Receipt, draft); }
    var page1 = await Run(s => s.ListAsync(Kind.Receipt, null, null, TrangThaiChungTu.Nhap, null, null, 1, default));
    var page2 = await Run(s => s.ListAsync(Kind.Receipt, null, null, TrangThaiChungTu.Nhap, null, null, 2, default));
    Assert(page1.Results.Items.Count == 20 && page2.Results.Items.Count > 0 && !page1.Results.Items.Select(row => row.Id).Intersect(page2.Results.Items.Select(row => row.Id)).Any(), "Phân trang sai.");
    Pass("Tra cứu tồn theo vị trí, cảnh báo cả sản phẩm tồn 0 và phân trang phiếu");
    var denied = false;
    try { await Run(s => s.SaveAsync(Kind.Receipt, Draft(products[0].Id, 1, 1), default), employee.Id, AppRoles.Admin); }
    catch (UnauthorizedAccessException) { denied = true; }
    Assert(denied, "Service tin claim Admin giả.");
    Pass("Service đối chiếu quyền thật trong SQL");

    // ----- Yêu cầu cấp phát -----
    var admin2 = await Identity(AppRoles.Admin); var employee2 = await Identity(AppRoles.NhanVien);
    var otherDepartment = new BoPhan { MaBoPhan = "BP2", TenBoPhan = "Bộ phận khác" };
    var supplies = Enumerable.Range(1, 7).Select(i => new SanPham { MaSanPham = "CP" + i, TenSanPham = "Vật tư cấp phát " + i, DanhMucId = category.Id, DonViTinhId = unit.Id, GiaNhap = 987654 }).ToArray();
    await Db(async db =>
    {
        db.Add(otherDepartment); db.AddRange(supplies); await db.SaveChangesAsync();
        await db.Users.Where(row => row.Id == employee2.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.BoPhanId, otherDepartment.Id));
    });
    var requestFields = new Dictionary<string, string>
    {
        ["WarehouseId"] = kho.Id.ToString(), ["DepartmentId"] = otherDepartment.Id.ToString(), ["Reason"] = "<script>alert('yc')</script>",
        ["Lines[0].ProductId"] = supplies[0].Id.ToString(), ["Lines[0].Quantity"] = "10,5", ["Lines[0].SoLuongDuyet"] = "99",
        ["TrangThai"] = "1", ["NguoiYeuCauId"] = admin.Id, ["NguoiDuyetId"] = admin.Id
    };
    Assert(Redirect(await anonymous.GetAsync("/SupplyRequests")), "Khách xem được yêu cầu cấp phát.");
    Assert(!Redirect(await e.PostAsync("/SupplyRequests/Create", new(requestFields))) && await Query(db => db.YeuCauCapPhats.CountAsync()) == 0, "Nhân viên chưa có bộ phận vẫn tạo được yêu cầu.");
    await Db(db => db.Users.Where(row => row.Id == employee.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.BoPhanId, department.Id)));
    var stockBefore = await Query(db => db.LichSuKhos.CountAsync());
    response = await e.PostAsync("/SupplyRequests/Create", new(requestFields));
    Assert(Redirect(response), "Nhân viên không tạo được yêu cầu qua HTTP.");
    var requestId = await Query(db => db.YeuCauCapPhats.Select(row => row.Id).SingleAsync());
    Assert(await Query(db => db.YeuCauCapPhats.AllAsync(row => row.NguoiYeuCauId == employee.Id && row.BoPhanId == department.Id && row.TrangThai == TrangThaiYeuCau.ChoDuyet && row.NguoiDuyetId == null))
        && await Query(db => db.ChiTietYeuCaus.AllAsync(row => row.SoLuongDeNghi == 10.5m && row.SoLuongDuyet == 0 && row.SoLuongDaCap == 0))
        && await Query(db => db.LichSuKhos.CountAsync()) == stockBefore, "Tin bộ phận/người tạo/trạng thái/số duyệt do client gửi hoặc làm đổi tồn.");
    Pass("Cấp phát: Nhân viên tạo yêu cầu; bộ phận, người tạo, trạng thái và số duyệt giả mạo bị bỏ qua");

    foreach (var invalid in new SupplyRequestCreate[]
    {
        Request((supplies[0].Id, 0)), Request((supplies[0].Id, -1)), Request(), Request((supplies[0].Id, 1), (supplies[0].Id, 2)), Request((int.MaxValue, 1)),
        new() { WarehouseId = kho.Id, Reason = "  ", Lines = [new() { ProductId = supplies[0].Id, Quantity = 1 }] },
        new() { WarehouseId = int.MaxValue, Reason = "Thử", Lines = [new() { ProductId = supplies[0].Id, Quantity = 1 }] },
        new() { WarehouseId = kho.Id, Reason = "Thử", Lines = Enumerable.Range(1, 101).Select(i => new SupplyLineInput { ProductId = i, Quantity = 1 }).ToList() }
    })
        Assert(!(await Supply(s => s.CreateAsync(invalid, default), employee.Id, AppRoles.NhanVien)).Succeeded, "Chấp nhận yêu cầu không hợp lệ.");
    Assert(await Query(db => db.YeuCauCapPhats.CountAsync()) == 1, "Yêu cầu lỗi vẫn được lưu.");
    Pass("Cấp phát: từ chối số lượng sai, dòng trùng/rỗng/quá 100, thiếu mục đích, kho/sản phẩm không tồn tại");

    using var e2 = new HttpSession(server.Address); using var a2 = new HttpSession(server.Address);
    Assert(Redirect(await e2.LoginAsync(employee2.Login, employee2.Password)) && Redirect(await a2.LoginAsync(admin2.Login, admin2.Password)), "Đăng nhập thất bại.");
    Assert((await e2.GetAsync($"/SupplyRequests/Details/{requestId}")).StatusCode == HttpStatusCode.NotFound, "Nhân viên xem được yêu cầu của người khác.");
    var requestCode = await Query(db => db.YeuCauCapPhats.Select(row => row.MaYeuCau).SingleAsync());
    Assert(!(await e2.PageAsync($"/SupplyRequests?selected={requestId}&departmentId={department.Id}")).Html.Contains(requestCode), "Danh sách lộ yêu cầu của người khác.");
    Assert((await Supply(s => s.CancelAsync(requestId, null, default), employee2.Id, AppRoles.NhanVien)).NotFound, "Hủy được hoặc dò được yêu cầu của người khác.");
    foreach (var session in new[] { e, w, a })
    {
        foreach (var path in new[] { "/SupplyRequests", $"/SupplyRequests/Details/{requestId}", "/SupplyRequests/Create", $"/SupplyRequests?search=YC&status=0&from=2020-01-01&selected={requestId}" })
            Assert((await session.PageAsync(path)).Response.StatusCode == HttpStatusCode.OK, "Không mở được " + path);
        var html = (await session.PageAsync($"/SupplyRequests/Details/{requestId}")).Html;
        Assert(!html.Contains("<script>alert('yc')") && !html.Contains("987654") && !html.Contains("987.654"), "Không HTML encode hoặc lộ giá nhập.");
    }
    Assert((await e.PageAsync("/")).Html.Contains("href=\"/SupplyRequests\""), "Menu của Nhân viên thiếu Yêu cầu cấp phát.");
    Assert(!WebUtility.HtmlDecode((await e.PageAsync($"/SupplyRequests/Details/{requestId}")).Html).Contains("Tồn tại kho"), "Nhân viên thấy tồn theo kho.");
    foreach (var path in new[] { "/SupplyRequests?status=99", "/SupplyRequests?from=2026-11-12&to=2026-11-11" })
        Assert((await a.GetAsync(path)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc sai vẫn hợp lệ: " + path);
    Pass("Cấp phát: Nhân viên chỉ xem/hủy yêu cầu của mình; không lộ giá, mục đích được HTML encode");

    var lineId = await Query(db => db.ChiTietYeuCaus.Select(row => row.Id).SingleAsync());
    var requestVersion = await RequestVersion(requestId);
    var approveFields = new Dictionary<string, string> { ["RowVersion"] = requestVersion, ["Lines[0].LineId"] = lineId.ToString(), ["Lines[0].Quantity"] = "8" };
    foreach (var session in new[] { e, w })
    {
        Denied(await session.PostAsync($"/SupplyRequests/Approve/{requestId}", new(approveFields), formPath: "/Account/ChangePassword"));
        Denied(await session.PostAsync($"/SupplyRequests/Reject/{requestId}", new() { ["rowVersion"] = requestVersion, ["reason"] = "Thử" }, formPath: "/Account/ChangePassword"));
    }
    Assert((await a.PostAsync($"/SupplyRequests/Approve/{requestId}", new(approveFields), antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF vẫn duyệt được.");
    await Forbidden(() => Supply(s => s.ApproveAsync(requestId, Approval(requestVersion, (lineId, 8)), default), manager.Id, AppRoles.Admin));
    foreach (var invalid in new[] { Approval(requestVersion, (lineId, 10.501m)), Approval(requestVersion, (lineId, -1)), Approval(requestVersion, (lineId, 0)), Approval(requestVersion),
        Approval(requestVersion, (lineId, 1), (lineId, 1)), Approval(requestVersion, (lineId + 999, 1)), Approval(null, (lineId, 8)), Approval("AAAAAAAAAAA=", (lineId, 8)) })
        Assert(!(await Supply(s => s.ApproveAsync(requestId, invalid, default), admin.Id, AppRoles.Admin)).Succeeded, "Chấp nhận dữ liệu duyệt sai.");
    var ownId = await CreateRequest(admin.Id, AppRoles.Admin, (supplies[0].Id, 1));
    Assert(!(await ApproveAll(ownId, admin.Id)).Succeeded && !(await Supply(async s => await s.RejectAsync(ownId, await RequestVersion(ownId), "Thử", default), admin.Id, AppRoles.Admin)).Succeeded, "Admin tự duyệt/từ chối yêu cầu của mình.");
    Assert((await ApproveAll(ownId, admin2.Id)).Succeeded, "Admin khác không duyệt được.");
    Assert(await Query(db => db.YeuCauCapPhats.AnyAsync(row => row.Id == requestId && row.TrangThai == TrangThaiYeuCau.ChoDuyet)), "Lần duyệt lỗi vẫn đổi trạng thái.");
    Pass("Cấp phát: chỉ Admin duyệt, không tự duyệt; kiểm tra quyền thật, CSRF, phiên bản và số duyệt");

    Assert(Redirect(await a.PostAsync($"/SupplyRequests/Approve/{requestId}", new(approveFields), formPath: $"/SupplyRequests/Details/{requestId}")), "Duyệt qua HTTP thất bại.");
    Assert(await Query(db => db.YeuCauCapPhats.AnyAsync(row => row.Id == requestId && row.TrangThai == TrangThaiYeuCau.DaDuyet && row.NguoiDuyetId == admin.Id && row.NgayDuyet != null))
        && await Query(db => db.ChiTietYeuCaus.AnyAsync(row => row.Id == lineId && row.SoLuongDuyet == 8)), "Duyệt ít hơn số đề nghị bị sai.");
    Assert(!(await Supply(async s => await s.CancelAsync(requestId, await RequestVersion(requestId), default), employee.Id, AppRoles.NhanVien)).Succeeded && !(await ApproveAll(requestId, admin2.Id)).Succeeded, "Hủy hoặc duyệt lại yêu cầu đã duyệt.");
    var rejectedId = await CreateRequest(employee.Id, AppRoles.NhanVien, (supplies[0].Id, 1));
    Assert(!(await Supply(async s => await s.RejectAsync(rejectedId, await RequestVersion(rejectedId), "  ", default), admin.Id, AppRoles.Admin)).Succeeded, "Từ chối không cần lý do.");
    Assert((await Supply(async s => await s.RejectAsync(rejectedId, await RequestVersion(rejectedId), new string('ậ', 1000), default), admin.Id, AppRoles.Admin)).Succeeded, "Không từ chối được với lý do dài hợp lệ.");
    var cancelledId = await CreateRequest(employee.Id, AppRoles.NhanVien, (supplies[0].Id, 1));
    Assert(Redirect(await e.PostAsync($"/SupplyRequests/Cancel/{cancelledId}", new() { ["rowVersion"] = await RequestVersion(cancelledId) }, formPath: $"/SupplyRequests/Details/{cancelledId}")), "Người tạo không hủy được yêu cầu chờ duyệt.");
    foreach (var closed in new[] { rejectedId, cancelledId })
        Assert((await w.GetAsync($"/Issues/FromRequest/{closed}")).StatusCode == HttpStatusCode.NotFound && !(await SaveLinked(closed, supplies[0].Id, 1)).Succeeded, "Xuất được cho yêu cầu đã từ chối/hủy.");
    var waitingId = await CreateRequest(employee.Id, AppRoles.NhanVien, (supplies[0].Id, 1));
    Assert(!(await SaveLinked(waitingId, supplies[0].Id, 1)).Succeeded, "Xuất được cho yêu cầu chưa duyệt.");
    Pass("Cấp phát: duyệt ít hơn đề nghị, từ chối cần lý do, chỉ hủy khi chờ duyệt, không xuất yêu cầu chưa duyệt/đã đóng");

    var printPage = await e.PageAsync($"/SupplyRequests/Print/{requestId}");
    var printText = WebUtility.HtmlDecode(printPage.Html);
    Assert(printPage.Response.StatusCode == HttpStatusCode.OK && printPage.Html.Contains("<body class=\"print-portrait\">") && printText.Contains("PHIẾU YÊU CẦU CẤP PHÁT") && printText.Contains(requestCode) && printText.Contains("Bộ phận thử")
        && printText.Contains("Vật tư cấp phát 1") && printText.Contains("10,5") && printText.Contains("Người đề nghị") && printText.Contains("Người duyệt") && printText.Contains("Thủ kho") && printText.Contains("Người nhận hàng")
        && !printText.Contains("CHƯA ĐƯỢC DUYỆT") && !printPage.Html.Contains("<script>alert('yc')") && !printText.Contains("987654") && !printText.Contains("987.654"),
        "Bản in yêu cầu cấp phát thiếu thông tin, lộ giá hoặc không HTML encode.");
    Assert(WebUtility.HtmlDecode((await e.PageAsync($"/SupplyRequests/Details/{requestId}")).Html).Contains($"/SupplyRequests/Print/{requestId}"), "Trang chi tiết thiếu nút Bản in.");
    Assert(WebUtility.HtmlDecode((await e.PageAsync($"/SupplyRequests/Print/{waitingId}")).Html).Contains("CHƯA ĐƯỢC DUYỆT, KHÔNG DÙNG ĐỂ NHẬN HÀNG"), "Bản in yêu cầu chưa duyệt không ghi rõ.");
    Assert((await e2.GetAsync($"/SupplyRequests/Print/{requestId}")).StatusCode == HttpStatusCode.NotFound && Redirect(await anonymous.GetAsync($"/SupplyRequests/Print/{requestId}"))
        && (await w.PageAsync($"/SupplyRequests/Print/{requestId}")).Response.StatusCode == HttpStatusCode.OK && (await a.GetAsync("/SupplyRequests/Print/999999")).StatusCode == HttpStatusCode.NotFound,
        "Quyền xem bản in yêu cầu cấp phát sai.");
    Pass("Cấp phát: bản in có thông tin, số đề nghị/duyệt, 4 chỗ ký; ghi rõ khi chưa duyệt; chỉ người xem được yêu cầu mới in được");

    await Receive(supplies[0].Id, 5); await Receive(supplies[0].Id, 4, location2.Id); await Receive(supplies[1].Id, 5);
    Denied(await a.GetAsync($"/Issues/FromRequest/{requestId}")); Denied(await e.GetAsync($"/Issues/FromRequest/{requestId}"));
    await Forbidden(() => SaveLinked(requestId, supplies[0].Id, 1, actorId: admin.Id, role: AppRoles.ThuKho));
    var prefilled = await Run(s => s.RequestEditorAsync(requestId, default), manager.Id, AppRoles.ThuKho);
    Assert(prefilled!.Lines.Count == 2 && prefilled.Lines[0].Quantity == 5 && prefilled.Lines[1].Quantity == 3 && prefilled.Lines[1].LocationId == location2.Id && prefilled.PartnerId == department.Id, "Gợi ý vị trí xuất sai.");
    var linkedFields = new Dictionary<string, string>
    {
        ["Id"] = "777", ["RequestId"] = ownId.ToString(), ["WarehouseId"] = kho.Id.ToString(), ["PartnerId"] = department.Id.ToString(),
        ["Lines[0].ProductId"] = supplies[0].Id.ToString(), ["Lines[0].LocationId"] = location.Id.ToString(), ["Lines[0].Quantity"] = "3", ["Lines[0].Price"] = "0"
    };
    var createForm = await w.PageAsync($"/Issues/FromRequest/{requestId}");
    Assert(createForm.Response.StatusCode == HttpStatusCode.OK && HttpSession.Form(createForm.Html)["Id"] == "0" && createForm.Html.Contains($"action=\"/Issues/FromRequest/{requestId}\""), "Form xuất theo yêu cầu sai Id/đường dẫn.");
    Assert(Redirect(await w.PostAsync($"/Issues/FromRequest/{requestId}", linkedFields)), "Thủ kho không lập được phiếu xuất theo yêu cầu.");
    var linkedId = await Query(db => db.PhieuXuats.Where(row => row.YeuCauCapPhatId == requestId).Select(row => row.Id).SingleAsync());
    Assert(await Query(db => db.ChiTietPhieuXuats.Where(row => row.PhieuXuatId == linkedId).AllAsync(row => row.ChiTietYeuCauId == lineId)) && await Quantity(supplies[0].Id) == 9, "Dòng xuất thiếu liên kết hoặc phiếu nháp trừ tồn.");
    Assert(!(await SaveLinked(requestId, supplies[0].Id, 5.001m)).Succeeded, "Phiếu nháp khác không được tính vào số còn được cấp.");
    Assert(!(await SaveLinked(requestId, supplies[1].Id, 1)).Succeeded && !(await SaveLinked(requestId, supplies[0].Id, 1, partner: otherDepartment.Id)).Succeeded, "Xuất sản phẩm/bộ phận ngoài yêu cầu.");
    var linkedEdit = await Run(s => s.EditorAsync(Kind.Issue, linkedId, default), manager.Id, AppRoles.ThuKho);
    linkedEdit!.Lines[0].Quantity = 8.001m; linkedEdit.RequestId = null;
    Assert(!(await Run(s => s.SaveAsync(Kind.Issue, linkedEdit, default), manager.Id, AppRoles.ThuKho)).Succeeded, "Sửa phiếu nháp vượt số duyệt hoặc gỡ được liên kết.");
    linkedEdit.Lines[0].Quantity = 4;
    Assert((await Run(s => s.SaveAsync(Kind.Issue, linkedEdit, default), manager.Id, AppRoles.ThuKho)).Succeeded
        && await Query(db => db.ChiTietPhieuXuats.AnyAsync(row => row.PhieuXuatId == linkedId && row.SoLuong == 4 && row.ChiTietYeuCauId == lineId)), "Sửa phiếu nháp hợp lệ thất bại hoặc mất liên kết.");
    var linkedVersion = await Version(Kind.Issue, linkedId);
    Denied(await a.GetAsync($"/Issues/Edit/{linkedId}"));
    foreach (var action in new[] { "Confirm", "Cancel" })
        Denied(await a.PostAsync($"/Issues/{action}/{linkedId}", new() { ["rowVersion"] = linkedVersion }, formPath: "/Account/ChangePassword"));
    Assert(await Query(db => db.PhieuXuats.AnyAsync(row => row.Id == linkedId && row.TrangThai == TrangThaiChungTu.Nhap)), "Admin xử lý được phiếu cấp phát.");
    Pass("Cấp phát: chỉ Thủ kho xuất; phiếu giữ đúng yêu cầu nguồn, phiếu nháp giữ phần số lượng được cấp");

    Assert(Redirect(await w.PostAsync($"/Issues/Confirm/{linkedId}", new() { ["rowVersion"] = linkedVersion }, formPath: $"/Issues/Details/{linkedId}")), "Không xác nhận được phiếu cấp phát.");
    Assert((await Run(s => s.ConfirmAsync(Kind.Issue, linkedId, linkedVersion, default), manager.Id, AppRoles.ThuKho)).Succeeded, "Xác nhận lặp phải không có tác dụng thêm.");
    Assert(await State(requestId) == (TrangThaiYeuCau.DangCapPhat, 4m) && await Quantity(supplies[0].Id) == 5, "Xuất một phần cập nhật sai.");
    var spare = await SaveLinked(requestId, supplies[0].Id, 4, location2.Id);
    Assert(spare.Succeeded && !(await SaveLinked(requestId, supplies[0].Id, 0.001m)).Succeeded, "Không giữ đủ phần còn lại cho phiếu nháp.");
    Assert((await w.GetAsync($"/Issues/FromRequest/{requestId}")).StatusCode == HttpStatusCode.NotFound, "Vẫn mở phiếu mới khi phiếu nháp đã giữ hết.");
    Assert((await Run(async s => await s.CancelAsync(Kind.Issue, spare.Id, await Version(Kind.Issue, spare.Id), default), manager.Id, AppRoles.ThuKho)).Succeeded, "Không hủy được phiếu nháp cấp phát.");
    var final = await SaveLinked(requestId, supplies[0].Id, 4, location2.Id);
    Assert(final.Succeeded && (await ConfirmLinked(final.Id)).Succeeded && await State(requestId) == (TrangThaiYeuCau.HoanThanh, 8m) && await Quantity(supplies[0].Id) == 1, "Hủy nháp không trả lại số lượng hoặc xuất đủ không hoàn thành.");
    Assert(!(await SaveLinked(requestId, supplies[0].Id, 0.001m)).Succeeded, "Xuất thêm sau khi hoàn thành.");
    foreach (var (session, path) in new[] { (w, $"/Issues/Details/{linkedId}"), (w, $"/Issues/Print/{linkedId}"), (a, $"/SupplyRequests/Details/{requestId}") })
    { var page = await session.PageAsync(path); Assert(page.Response.StatusCode == HttpStatusCode.OK && page.Html.Contains(requestCode), "Thiếu mã yêu cầu tại " + path); }
    Assert((await a.PageAsync("/")).Html.Contains(requestCode) && await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == "YeuCauCapPhat" && row.KhoaDoiTuong == requestId.ToString())) == 4, "Nhật ký/tổng quan thiếu hoặc ghi lặp thao tác của yêu cầu.");
    Pass("Cấp phát: xuất nhiều lần, xác nhận lặp không cộng thêm, hủy nháp trả lại số lượng, đủ hàng thì hoàn thành");

    var shortId = await ApprovedRequest(supplies[1].Id, 7); var shortIssue = await SaveLinked(shortId, supplies[1].Id, 7);
    Assert(shortIssue.Succeeded && !(await ConfirmLinked(shortIssue.Id)).Succeeded && await State(shortId) == (TrangThaiYeuCau.DaDuyet, 0m) && await Quantity(supplies[1].Id) == 5, "Thiếu tồn vẫn cộng số đã cấp.");
    await Receive(supplies[2].Id, 10);
    var faultId = await ApprovedRequest(supplies[2].Id, 6); var faultIssue = await SaveLinked(faultId, supplies[2].Id, 6); var faultVersion = await Version(Kind.Issue, faultIssue.Id);
    auditBefore = await Query(db => db.NhatKyHoatDongs.CountAsync());
    await using (var scope = host.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>(); accessor.HttpContext = Context(manager.Id, AppRoles.ThuKho);
        var interceptor = new FailSecondSave();
        await using var faultDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(database.ConnectionString).AddInterceptors(interceptor).Options);
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, new UserAccessService(faultDb, TimeProvider.System, accessor, scope.ServiceProvider.GetRequiredService<ILogger<UserAccessService>>()), scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
        var injected = false;
        try { await new InventoryDocumentService(faultDb, ops, TimeProvider.System).ConfirmAsync(Kind.Issue, faultIssue.Id, faultVersion, default); } catch (InjectedFailure) { injected = true; }
        Assert(injected && interceptor.FirstSaved, "Chưa gây lỗi sau khi lưu số đã cấp.");
    }
    Assert(await State(faultId) == (TrangThaiYeuCau.DaDuyet, 0m) && await Quantity(supplies[2].Id) == 10 && await Query(db => db.NhatKyHoatDongs.CountAsync()) == auditBefore, "Lỗi giữa chừng không hoàn tác số đã cấp/tồn.");
    Assert((await ConfirmLinked(faultIssue.Id)).Succeeded && await State(faultId) == (TrangThaiYeuCau.HoanThanh, 6m), "Không xuất lại được sau khi hoàn tác.");
    Pass("Cấp phát: thiếu tồn hoặc lỗi giữa chừng thì hoàn tác cả tồn, số đã cấp, trạng thái và nhật ký");

    await Receive(supplies[3].Id, 1000);
    for (var round = 0; round < 5; round++)
    {
        var raceRequest = await ApprovedRequest(supplies[3].Id, 10);
        var drafts = await Task.WhenAll(SaveLinked(raceRequest, supplies[3].Id, 6), SaveLinked(raceRequest, supplies[3].Id, 6));
        Assert(drafts.Count(result => result.Succeeded) == 1, "Hai phiếu nháp đồng thời vượt số duyệt, hoặc cả hai đều bị chặn.");
        var first = drafts.Single(result => result.Succeeded).Id; var second = await SaveLinked(raceRequest, supplies[3].Id, 4);
        Assert(second.Succeeded, "Không lập được phần còn lại.");
        var before = await Quantity(supplies[3].Id);
        var versions = (First: await Version(Kind.Issue, first), Second: await Version(Kind.Issue, second.Id));
        // Cùng lúc: bấm xác nhận phiếu 1 hai lần và xác nhận phiếu 2 của cùng yêu cầu.
        var confirms = await Task.WhenAll(
            Run(s => s.ConfirmAsync(Kind.Issue, first, versions.First, default), manager.Id, AppRoles.ThuKho),
            Run(s => s.ConfirmAsync(Kind.Issue, first, versions.First, default), manager.Id, AppRoles.ThuKho),
            Run(s => s.ConfirmAsync(Kind.Issue, second.Id, versions.Second, default), manager.Id, AppRoles.ThuKho));
        Assert(confirms.All(result => result.Succeeded), "Xác nhận đồng thời bị chặn: " + string.Join("; ", confirms.SelectMany(result => result.Errors)));
        Assert(await State(raceRequest) == (TrangThaiYeuCau.HoanThanh, 10m) && await Quantity(supplies[3].Id) == before - 10, "Xác nhận đồng thời cộng/trừ sai.");

        var decision = await CreateRequest(employee.Id, AppRoles.NhanVien, (supplies[3].Id, 1));
        var decisionVersion = await RequestVersion(decision); var decisionLine = await Query(db => db.ChiTietYeuCaus.Where(row => row.YeuCauCapPhatId == decision).Select(row => row.Id).SingleAsync());
        var decisions = await Task.WhenAll(
            Supply(s => s.ApproveAsync(decision, Approval(decisionVersion, (decisionLine, 1)), default), admin.Id, AppRoles.Admin),
            Supply(s => s.RejectAsync(decision, decisionVersion, "Thử", default), admin2.Id, AppRoles.Admin),
            Supply(s => s.CancelAsync(decision, decisionVersion, default), employee.Id, AppRoles.NhanVien));
        Assert(decisions.Count(result => result.Succeeded) == 1, "Duyệt/từ chối/hủy đồng thời không cho đúng một kết quả.");
    }
    Pass("Cấp phát: 5 vòng đồng thời lập phiếu, xác nhận (kể cả bấm hai lần) và duyệt/từ chối/hủy đều đúng");

    // ----- Đóng yêu cầu xuất dở -----
    await Receive(supplies[4].Id, 20);
    var closeDepartment = new BoPhan { MaBoPhan = "BPD", TenBoPhan = "Bộ phận có yêu cầu bị đóng" };
    await Db(async db => { db.Add(closeDepartment); await db.SaveChangesAsync(); });
    var closeCreate = await Supply(s => s.CreateAsync(new SupplyRequestCreate { WarehouseId = kho.Id, DepartmentId = closeDepartment.Id, Reason = "Yêu cầu sẽ bị đóng",
        Lines = [new() { ProductId = supplies[4].Id, Quantity = 10 }] }, default), admin2.Id, AppRoles.Admin);
    Assert(closeCreate.Succeeded && (await ApproveAll(closeCreate.Id, admin.Id)).Succeeded, "Không tạo/duyệt được yêu cầu để đóng.");
    var closeId = closeCreate.Id;
    var closeCode = await Query(db => db.YeuCauCapPhats.Where(row => row.Id == closeId).Select(row => row.MaYeuCau).SingleAsync());
    var partial = await SaveLinked(closeId, supplies[4].Id, 4, partner: closeDepartment.Id);
    Assert(partial.Succeeded && (await ConfirmLinked(partial.Id)).Succeeded && await State(closeId) == (TrangThaiYeuCau.DangCapPhat, 4m), "Không xuất được một phần.");
    Assert(!(await DeactivateDepartment(closeDepartment.Id)).Succeeded, "Ngừng được bộ phận còn yêu cầu đang cấp phát.");
    var closeDraft = await SaveLinked(closeId, supplies[4].Id, 2, partner: closeDepartment.Id);
    Assert(closeDraft.Succeeded, "Không lập được phiếu nháp.");
    var blockedClose = await Supply(async s => await s.CloseAsync(closeId, await RequestVersion(closeId), "Hết hàng", default), admin.Id, AppRoles.Admin);
    Assert(!blockedClose.Succeeded && blockedClose.Errors.Any(error => error.Contains("phiếu xuất nháp")), "Đóng được yêu cầu còn phiếu xuất nháp.");
    var blockedPage = WebUtility.HtmlDecode((await a.PageAsync($"/SupplyRequests/Details/{closeId}")).Html);
    Assert(blockedPage.Contains("thủ kho cần xác nhận hoặc hủy phiếu nháp trước") && !blockedPage.Contains("Đóng yêu cầu…"), "Trang chi tiết không nhắc phiếu nháp hoặc vẫn hiện nút đóng.");
    Assert((await Run(async s => await s.CancelAsync(Kind.Issue, closeDraft.Id, await Version(Kind.Issue, closeDraft.Id), default), manager.Id, AppRoles.ThuKho)).Succeeded, "Không hủy được phiếu nháp.");
    Pass("Đóng yêu cầu: không đóng khi còn phiếu xuất nháp, trang chi tiết nhắc thủ kho xử lý phiếu nháp");

    var closeVersion = await RequestVersion(closeId);
    foreach (var session in new[] { e, w })
        Denied(await session.PostAsync($"/SupplyRequests/Close/{closeId}", new() { ["rowVersion"] = closeVersion, ["reason"] = "Thử" }, formPath: "/Account/ChangePassword"));
    await Forbidden(() => Supply(s => s.CloseAsync(closeId, closeVersion, "Thử", default), manager.Id, AppRoles.Admin));
    Assert((await a.PostAsync($"/SupplyRequests/Close/{closeId}", new() { ["rowVersion"] = closeVersion, ["reason"] = "Thử" }, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF vẫn đóng được.");
    foreach (var (version, reason) in new (string?, string?)[] { (closeVersion, "   "), (closeVersion, null), (closeVersion, new string('a', 1001)), (null, "Thử"), ("AAAAAAAAAAA=", "Thử") })
        Assert(!(await Supply(s => s.CloseAsync(closeId, version, reason, default), admin.Id, AppRoles.Admin)).Succeeded, "Đóng được với lý do hoặc phiên bản sai.");
    foreach (var other in new[] { waitingId, rejectedId, cancelledId, requestId })
        Assert((await Supply(async s => await s.CloseAsync(other, await RequestVersion(other), "Thử", default), admin.Id, AppRoles.Admin)).Conflict, "Đóng được yêu cầu chờ duyệt/từ chối/đã hủy/hoàn thành.");
    Assert(await State(closeId) == (TrangThaiYeuCau.DangCapPhat, 4m) && await RequestVersion(closeId) == closeVersion, "Lần đóng lỗi vẫn thay đổi yêu cầu.");
    Assert(!WebUtility.HtmlDecode((await w.PageAsync($"/SupplyRequests/Details/{closeId}")).Html).Contains("Đóng yêu cầu…")
        && WebUtility.HtmlDecode((await a.PageAsync($"/SupplyRequests/Details/{closeId}")).Html).Contains("Đóng yêu cầu…"), "Nút đóng hiện sai vai trò.");
    Pass("Đóng yêu cầu: chỉ Admin, có CSRF, bắt buộc lý do ≤ 1.000 ký tự, đúng phiên bản và chỉ khi đã duyệt/đang cấp phát");

    response = await a.PostAsync($"/SupplyRequests/Close/{closeId}", new() { ["rowVersion"] = closeVersion, ["reason"] = "  <b>Hết hàng</b>, nhà cung cấp ngừng bán  " }, formPath: $"/SupplyRequests/Details/{closeId}");
    Assert(Redirect(response), "Admin không đóng được yêu cầu qua HTTP.");
    var closedRow = await Query(db => db.YeuCauCapPhats.AsNoTracking().SingleAsync(row => row.Id == closeId));
    Assert(closedRow.TrangThai == TrangThaiYeuCau.DaDong && closedRow.NguoiDongId == admin.Id && closedRow.NgayDong >= closedRow.NgayDuyet
        && closedRow.LyDoDong == "<b>Hết hàng</b>, nhà cung cấp ngừng bán" && closedRow.NguoiDuyetId == admin.Id
        && await Query(db => db.ChiTietYeuCaus.AnyAsync(row => row.YeuCauCapPhatId == closeId && row.SoLuongDuyet == 10 && row.SoLuongDaCap == 4)), "Đóng yêu cầu lưu sai trạng thái, người, thời điểm, lý do hoặc số lượng.");
    Assert(await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == "YeuCauCapPhat" && row.KhoaDoiTuong == closeId.ToString() && row.LoaiThaoTac == "Đóng yêu cầu" && row.NguoiThucHienId == admin.Id)) == 1, "Nhật ký đóng yêu cầu thiếu hoặc lặp.");
    Assert(!(await SaveLinked(closeId, supplies[4].Id, 1, partner: closeDepartment.Id)).Succeeded && (await w.GetAsync($"/Issues/FromRequest/{closeId}")).StatusCode == HttpStatusCode.NotFound, "Vẫn xuất được cho yêu cầu đã đóng.");
    Assert((await Supply(async s => await s.CloseAsync(closeId, await RequestVersion(closeId), "Lần hai", default), admin.Id, AppRoles.Admin)).Conflict, "Đóng lần hai không bị chặn.");
    var closedHtml = (await a.PageAsync($"/SupplyRequests/Details/{closeId}")).Html;
    var closedText = WebUtility.HtmlDecode(closedHtml);
    Assert(closedText.Contains("Đã đóng") && closedText.Contains("Lý do đóng yêu cầu") && closedText.Contains("Không cấp") && closedText.Contains("<b>Hết hàng</b>, nhà cung cấp ngừng bán")
        && !closedHtml.Contains("<b>H") && !closedText.Contains("Đóng yêu cầu…") && !closedText.Contains("Lập phiếu xuất kho"), "Trang yêu cầu đã đóng hiển thị sai hoặc không HTML encode lý do.");
    Assert((await a.PageAsync("/SupplyRequests?status=6")).Html.Contains(closeCode) && (await e.GetAsync("/SupplyRequests?status=6")).StatusCode == HttpStatusCode.OK, "Lọc trạng thái Đã đóng sai.");
    Assert((await DeactivateDepartment(closeDepartment.Id)).Succeeded, "Yêu cầu đã đóng vẫn chặn ngừng sử dụng bộ phận.");
    Pass("Đóng yêu cầu: giữ số đã cấp, ghi người/thời điểm/lý do và nhật ký, không xuất thêm, không còn chặn ngừng sử dụng bộ phận");

    var untouched = await ApprovedRequest(supplies[5].Id, 3);
    Assert(!(await SetProductActive(supplies[5].Id, false)).Succeeded, "Ngừng được sản phẩm còn yêu cầu chờ xuất.");
    Assert((await Supply(async s => await s.CloseAsync(untouched, await RequestVersion(untouched), "Bộ phận không cần nữa", default), admin.Id, AppRoles.Admin)).Succeeded
        && await State(untouched) == (TrangThaiYeuCau.DaDong, 0m), "Không đóng được yêu cầu chưa xuất lần nào.");
    Assert(WebUtility.HtmlDecode((await e.PageAsync($"/SupplyRequests/Details/{untouched}")).Html).Contains("Chưa xuất lần nào"), "Người yêu cầu không thấy yêu cầu đã đóng khi chưa xuất.");
    Assert((await SetProductActive(supplies[5].Id, false)).Succeeded && (await SetProductActive(supplies[5].Id, true)).Succeeded, "Yêu cầu đã đóng vẫn chặn ngừng sử dụng sản phẩm.");
    for (var round = 0; round < 3; round++)
    {
        var closeRaceId = await ApprovedRequest(supplies[4].Id, 2);
        var closeRaceVersion = await RequestVersion(closeRaceId);
        var race = await Task.WhenAll(Supply(s => s.CloseAsync(closeRaceId, closeRaceVersion, "Đóng đồng thời", default), admin.Id, AppRoles.Admin), SaveLinked(closeRaceId, supplies[4].Id, 1));
        Assert(race.Count(result => result.Succeeded) == 1, "Đóng và lập phiếu nháp đồng thời không cho đúng một kết quả: " + string.Join("; ", race.SelectMany(result => result.Errors)));
        var raceState = await Query(db => db.YeuCauCapPhats.Where(row => row.Id == closeRaceId).Select(row => row.TrangThai).SingleAsync());
        var raceDrafts = await Query(db => db.PhieuXuats.CountAsync(row => row.YeuCauCapPhatId == closeRaceId && row.TrangThai == TrangThaiChungTu.Nhap));
        Assert(raceState == TrangThaiYeuCau.DaDong ? raceDrafts == 0 : raceDrafts == 1, "Yêu cầu đã đóng vẫn còn phiếu nháp.");
        if (raceDrafts == 1)
        {
            var leftover = race[1].Id;
            Assert((await Run(async s => await s.CancelAsync(Kind.Issue, leftover, await Version(Kind.Issue, leftover), default), manager.Id, AppRoles.ThuKho)).Succeeded, "Không hủy được phiếu nháp còn lại.");
        }
    }
    Pass("Đóng yêu cầu chưa xuất lần nào; không còn chặn ngừng sử dụng sản phẩm; đóng và lập phiếu đồng thời chỉ một bên thành công");

    // ----- Lệnh cập nhật cấu trúc database mà script cài đặt gọi khi bản mới có migration -----
    legacyDatabase = new IsolatedDatabase(configuration.GetConnectionString("DefaultConnection")!);
    await legacyDatabase.CreateAsync();
    var legacyOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(legacyDatabase.ConnectionString).Options;
    // Giống chuỗi kết nối của web (tài khoản SQL riêng): lệnh phải bỏ tài khoản này, dùng tài khoản Windows và không in mật khẩu.
    var webStyle = legacyDatabase.ConnectionString + ";User ID=qlk_khong_ton_tai;Password=MatKhauGia_123";
    var tool = await DatabaseTool(webStyle, "--update-database");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("chưa có migration nào") && !tool.Output.Contains("MatKhauGia"), "Lệnh cập nhật chạy trên database trống hoặc in mật khẩu: " + tool.Output);
    tool = await DatabaseTool(webStyle, "--clear-trial-data", "XOA DU LIEU THU");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("chưa có migration nào") && !tool.Output.Contains("MatKhauGia"), "Lệnh xóa dữ liệu thử chạy trên database trống hoặc in mật khẩu: " + tool.Output);
    var missingName = IsolatedDatabase.Prefix + "khongco_" + Guid.NewGuid().ToString("N");
    var missing = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(legacyDatabase.ConnectionString) { InitialCatalog = missingName };
    tool = await DatabaseTool(missing.ConnectionString, "--update-database");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("Không có database"), "Lệnh cập nhật không báo database không tồn tại: " + tool.Output);
    tool = await DatabaseTool(missing.ConnectionString, "--trial-data-summary");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("Không có database"), "Lệnh xem dữ liệu thử không báo database không tồn tại: " + tool.Output);
    Assert(await Query(db => db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.databases WHERE name = {missingName}").SingleAsync()) == 0, "Lệnh cập nhật tự tạo database mới.");
    await using (var legacyDb = new ApplicationDbContext(legacyOptions))
    {
        Assert(await legacyDb.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.tables").SingleAsync() == 0, "Lệnh cập nhật tạo bảng trong database trống.");
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(legacyDb).MigrateAsync("20261111173241_ProductMetadata");
        await legacyDb.Database.ExecuteSqlRawAsync("""
            INSERT dbo.AspNetUsers (Id, HoTen, DangHoatDong, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount) VALUES (N'nguoi-cu', N'Người dùng cũ', 1, 0, 0, 0, 0, 0);
            INSERT dbo.Kho (MaKho, TenKho, DangHoatDong) VALUES (N'KC', N'Kho cũ', 1);
            INSERT dbo.BoPhan (MaBoPhan, TenBoPhan, DangHoatDong) VALUES (N'BC', N'Bộ phận cũ', 1);
            INSERT dbo.YeuCauCapPhat (MaYeuCau, KhoId, BoPhanId, NguoiYeuCauId, LyDoSuDung, TrangThai, NguoiDuyetId, NgayTao, NgayDuyet)
            SELECT N'YC-CU', k.Id, b.Id, N'nguoi-cu', N'Dữ liệu có trước khi cập nhật', 3, N'nguoi-cu', '2026-11-20T01:00:00+00:00', '2026-11-20T02:00:00+00:00' FROM dbo.Kho k CROSS JOIN dbo.BoPhan b;
            """);
    }
    tool = await DatabaseTool(webStyle, "--pending-migrations");
    Assert(tool.ExitCode == 2 && tool.Output.Contains("20261206041649_SupplyRequestClose") && tool.Output.Contains("20261209083204_DocumentCancelAndTransfer") && tool.Output.Contains("20261209112502_NotificationSeen") && tool.Output.Contains("20261209125627_MonthClose") && tool.Output.Contains("20261210054048_ReturnDocuments") && !tool.Output.Contains("MatKhauGia"), "Không báo migration cần áp dụng: " + tool.Output);
    tool = await DatabaseTool(webStyle, "--clear-trial-data", "XOA DU LIEU THU");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("chưa được cập nhật cấu trúc"), "Lệnh xóa dữ liệu thử chạy trên database chưa cập nhật: " + tool.Output);
    await using (var legacyDb = new ApplicationDbContext(legacyOptions))
        Assert(await legacyDb.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM dbo.__EFMigrationsHistory").SingleAsync() == 2, "Lệnh chỉ xem lại thay đổi database.");
    tool = await DatabaseTool(webStyle, "--update-database");
    Assert(tool.ExitCode == 0 && tool.Output.Contains("Đã cập nhật cấu trúc database (5 migration)"), "Cập nhật cấu trúc thất bại: " + tool.Output);
    tool = await DatabaseTool(webStyle, "--pending-migrations");
    Assert(tool.ExitCode == 0 && tool.Output.Contains("đã đúng với bản web này"), "Sau khi cập nhật vẫn còn migration: " + tool.Output);
    await using (var legacyDb = new ApplicationDbContext(legacyOptions))
    {
        var old = await legacyDb.YeuCauCapPhats.AsNoTracking().SingleAsync();
        Assert(!(await legacyDb.Database.GetPendingMigrationsAsync()).Any() && old.MaYeuCau == "YC-CU" && old.TrangThai == TrangThaiYeuCau.DangCapPhat
            && old.NguoiDongId == null && old.NgayDong == null && old.LyDoDong == null, "Cập nhật làm đổi dữ liệu cũ.");
        foreach (var bad in new[]
        {
            "UPDATE dbo.YeuCauCapPhat SET TrangThai = 6",
            "UPDATE dbo.YeuCauCapPhat SET TrangThai = 6, NguoiDongId = N'nguoi-cu', NgayDong = '2026-11-20T01:30:00+00:00', LyDoDong = N'Đóng trước lúc duyệt'",
            "UPDATE dbo.YeuCauCapPhat SET TrangThai = 6, NguoiDongId = N'nguoi-cu', NgayDong = '2026-11-21T00:00:00+00:00', LyDoDong = N'   '",
            "UPDATE dbo.YeuCauCapPhat SET LyDoDong = N'Yêu cầu chưa đóng'",
            "UPDATE dbo.YeuCauCapPhat SET TrangThai = 7"
        })
        {
            var rejected = false;
            try { await legacyDb.Database.ExecuteSqlRawAsync(bad); } catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { rejected = true; }
            Assert(rejected, "SQL nhận trạng thái đóng sai: " + bad);
        }
        Assert(await legacyDb.Database.ExecuteSqlRawAsync("UPDATE dbo.YeuCauCapPhat SET TrangThai = 6, NguoiDongId = N'nguoi-cu', NgayDong = '2026-11-21T00:00:00+00:00', LyDoDong = N'Hết hàng'") == 1, "SQL từ chối yêu cầu đóng hợp lệ.");
        await legacyDb.Database.ExecuteSqlRawAsync("INSERT dbo.__EFMigrationsHistory (MigrationId, ProductVersion) VALUES (N'29991231000000_BanMoiHon', N'10.0.15')");
    }
    tool = await DatabaseTool(webStyle, "--update-database");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("bản web mới hơn"), "Lệnh cập nhật chạy trên database của bản web mới hơn: " + tool.Output);
    tool = await DatabaseTool(webStyle, "--clear-trial-data", "XOA DU LIEU THU");
    Assert(tool.ExitCode == 1 && tool.Output.Contains("bản web mới hơn"), "Lệnh xóa dữ liệu thử chạy trên database của bản web mới hơn: " + tool.Output);
    await using (var legacyDb = new ApplicationDbContext(legacyOptions))
        Assert(await legacyDb.YeuCauCapPhats.CountAsync() == 1 && await legacyDb.Khos.CountAsync() == 1, "Lệnh bị từ chối vẫn xóa dữ liệu.");
    await legacyDatabase.DropAsync(); legacyDatabase = null;
    Pass("Cập nhật cấu trúc database và lệnh xóa dữ liệu thử: dùng tài khoản Windows, không tạo/sửa database lạ, chưa cập nhật hoặc mới hơn, chỉ xem thì không ghi, giữ dữ liệu cũ, SQL ràng buộc trạng thái Đã đóng");

    await Db(async db =>
    {
        foreach (var line in await db.ChiTietYeuCaus.AsNoTracking().ToListAsync())
        {
            var issued = await db.ChiTietPhieuXuats.Where(row => row.ChiTietYeuCauId == line.Id && row.PhieuXuat.TrangThai == TrangThaiChungTu.DaXacNhan).SumAsync(row => row.SoLuong);
            Assert(issued == line.SoLuongDaCap && issued <= line.SoLuongDuyet, "Số đã cấp không khớp các phiếu xuất đã xác nhận.");
        }
    });
    Pass("Cấp phát: đối soát số đã cấp với mọi phiếu xuất đã xác nhận");

    // ----- Kiểm kê -----
    var countWarehouse = new Kho { MaKho = "KK", TenKho = "Kho kiểm kê" };
    var shelfA = new ViTriKho { MaViTri = "KA", TenViTri = "Kệ KA", Kho = countWarehouse };
    var shelfB = new ViTriKho { MaViTri = "KB", TenViTri = "Kệ KB", Kho = countWarehouse };
    var goods = Enumerable.Range(1, 9).Select(i => new SanPham { MaSanPham = "KK" + i, TenSanPham = "Hàng kiểm kê " + i, DanhMucId = category.Id, DonViTinhId = unit.Id }).ToArray();
    await Db(async db => { db.AddRange(countWarehouse, shelfA, shelfB); db.AddRange(goods); await db.SaveChangesAsync(); });
    await Stock(Kind.Receipt, goods[0].Id, shelfA.Id, 90, 1000); await Stock(Kind.Receipt, goods[1].Id, shelfA.Id, 10, 500);
    await Stock(Kind.Receipt, goods[2].Id, shelfB.Id, 5, 200); await Stock(Kind.Receipt, goods[3].Id, shelfA.Id, 4, 0);

    foreach (var path in new[] { "/StockCounts", "/StockCounts/Create" }) { Assert(Redirect(await anonymous.GetAsync(path)), "Khách xem được kiểm kê."); Denied(await e.GetAsync(path)); }
    Denied(await a.GetAsync("/StockCounts/Create"));
    Assert((await w.PageAsync("/")).Html.Contains("href=\"/StockCounts\"") && !(await e.PageAsync("/")).Html.Contains("href=\"/StockCounts\""), "Menu kiểm kê sai quyền.");
    Assert((await a.GetAsync("/StockCounts?status=99")).StatusCode == HttpStatusCode.BadRequest && (await a.GetAsync("/StockCounts?from=2026-11-12&to=2026-11-11")).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc kiểm kê sai vẫn hợp lệ.");
    await Forbidden(() => Count(s => s.CreateAsync(NewCount(), default), admin.Id, AppRoles.ThuKho));
    await Forbidden(() => Count(s => s.ListAsync(new(), default), employee.Id, AppRoles.Admin));
    foreach (var invalid in new[] { NewCount(reason: "  "), NewCount(warehouse: int.MaxValue), NewCount(warehouse: 0), NewCount(locations: [location.Id]), NewCount(locations: [shelfA.Id, location.Id]) })
        Assert(!(await Count(s => s.CreateAsync(invalid, default), keeperId, AppRoles.ThuKho)).Succeeded, "Tạo được phiếu kiểm kê không hợp lệ.");
    Assert(await Query(db => db.KiemKes.CountAsync()) == 0, "Phiếu kiểm kê lỗi vẫn được lưu.");
    Pass("Kiểm kê: chỉ Thủ kho tạo, Nhân viên không xem được; từ chối kho, vị trí hoặc lý do sai");

    var historyBefore = await Query(db => db.LichSuKhos.CountAsync());
    response = await w.PostAsync("/StockCounts/Create", new() { ["WarehouseId"] = countWarehouse.Id.ToString(), ["LocationIds"] = shelfA.Id.ToString(), ["Reason"] = "<script>alert('kk')</script>", ["TrangThai"] = "3", ["NguoiTaoId"] = admin.Id });
    Assert(Redirect(response), "Thủ kho không tạo được phiếu kiểm kê.");
    var countId = await Query(db => db.KiemKes.Select(row => row.Id).SingleAsync());
    Assert(await Query(db => db.KiemKes.AllAsync(row => row.NguoiTaoId == manager.Id && row.TrangThai == TrangThaiKiemKe.DangKiemKe && row.NguoiDuyetId == null && row.NgayChotSoLieu != null))
        && await Query(db => db.ChiTietKiemKes.CountAsync()) == 3 && await Query(db => db.ChiTietKiemKes.AllAsync(row => row.ViTriKhoId == shelfA.Id && row.SoLuongThucTe == null && row.PhienBanTonKho != null)),
        "Chốt số sai phạm vi hoặc tin dữ liệu giả mạo.");
    var line0 = await CountLine(countId, goods[0].Id); var line1 = await CountLine(countId, goods[1].Id); var line3 = await CountLine(countId, goods[3].Id);
    var countPage = await w.PageAsync($"/StockCounts/Details/{countId}");
    Assert(countPage.Response.StatusCode == HttpStatusCode.OK && !countPage.Html.Contains("<script>alert('kk')") && (await a.PageAsync($"/StockCounts/Details/{countId}")).Response.StatusCode == HttpStatusCode.OK, "Trang phiếu lỗi hoặc không HTML encode.");
    var countVersion = await CountVersion(countId);
    Denied(await a.PostAsync($"/StockCounts/Update/{countId}", new() { ["RowVersion"] = countVersion, ["command"] = "Save" }, formPath: "/Account/ChangePassword"));
    Assert((await w.PostAsync($"/StockCounts/Update/{countId}", new() { ["RowVersion"] = countVersion, ["command"] = "Save" }, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF vẫn lưu số đếm.");
    Assert(Redirect(await w.PostAsync($"/StockCounts/Update/{countId}", new() { ["RowVersion"] = countVersion, ["command"] = "Save", ["Lines[0].LineId"] = line0.ToString(), ["Lines[0].Quantity"] = "87,5", ["Lines[1].LineId"] = line1.ToString(), ["Lines[1].Quantity"] = "" }, formPath: $"/StockCounts/Details/{countId}")), "Không lưu được số đếm.");
    Assert(await Query(db => db.ChiTietKiemKes.AnyAsync(row => row.Id == line0 && row.SoLuongThucTe == 87.5m && row.ChenhLech == -2.5m)) && await Query(db => db.ChiTietKiemKes.AnyAsync(row => row.Id == line1 && row.SoLuongThucTe == null)), "Số đếm thập phân hoặc ô trống bị lưu sai.");
    Assert((await Update(countId, StockCountCommand.Save, version: countVersion)).Conflict, "Phiên bản cũ ghi đè số đếm mới.");
    var badPost = await w.PostAsync($"/StockCounts/Update/{countId}", new() { ["RowVersion"] = await CountVersion(countId), ["command"] = "Save", ["Lines[0].LineId"] = line1.ToString(), ["Lines[0].Quantity"] = "abc" }, formPath: $"/StockCounts/Details/{countId}");
    Assert(badPost.StatusCode == HttpStatusCode.OK && (await badPost.Content.ReadAsStringAsync()).Contains("value=\"abc\""), "Không giữ lại số đang nhập khi có lỗi.");
    Assert(!(await Update(countId, StockCountCommand.Save, lines: [(line0, -1)])).Succeeded && !(await Update(countId, StockCountCommand.Save, lines: [(line0, 1), (line0, 2)])).Succeeded
        && !(await Update(countId, StockCountCommand.Save, lines: [(line3 + 9999, 1)])).Succeeded && !(await Update(countId, StockCountCommand.Save, lines: [(line0, 0.0001m)])).Succeeded, "Chấp nhận số đếm hoặc dòng sai.");
    Assert(await Query(db => db.LichSuKhos.CountAsync()) == historyBefore && await Quantity(goods[0].Id) == 90, "Tồn thay đổi khi mới đếm.");
    Pass("Kiểm kê: chốt đúng phạm vi, phân biệt ô trống với 0, chống ghi đè, CSRF và HTML encoding; chưa đổi tồn");

    Assert(!(await Update(countId, StockCountCommand.AddLine)).Succeeded && !(await Update(countId, StockCountCommand.AddLine, product: goods[0].Id, at: shelfA.Id)).Succeeded
        && !(await Update(countId, StockCountCommand.AddLine, product: goods[4].Id, at: location.Id)).Succeeded && !(await Update(countId, StockCountCommand.AddLine, product: int.MaxValue, at: shelfA.Id)).Succeeded, "Thêm được dòng trùng, thiếu hoặc ngoài kho.");
    Assert((await Update(countId, StockCountCommand.AddLine, lines: [(line1, 12)], product: goods[4].Id, at: shelfB.Id)).Succeeded, "Không thêm được hàng tìm thấy.");
    var line4 = await CountLine(countId, goods[4].Id);
    Assert(await Query(db => db.ChiTietKiemKes.AnyAsync(row => row.Id == line4 && row.SoLuongSoSach == 0 && row.PhienBanTonKho == null && row.SoLuongThucTe == null)) && await Query(db => db.ChiTietKiemKes.AnyAsync(row => row.Id == line1 && row.SoLuongThucTe == 12)), "Thêm dòng làm mất số đếm hoặc chốt số sai.");
    Assert(!(await Update(countId, StockCountCommand.Submit, explanation: "Thử")).Succeeded, "Gửi duyệt khi chưa đếm đủ.");
    Assert(!(await Update(countId, StockCountCommand.Submit, lines: [(line3, 6), (line4, 3)], explanation: " ")).Succeeded, "Gửi duyệt chênh lệch không có giải thích.");
    Assert(await Query(db => db.ChiTietKiemKes.AnyAsync(row => row.Id == line4 && row.SoLuongThucTe == null)), "Gửi duyệt lỗi vẫn lưu một phần.");
    Assert(!(await ApproveCount(countId)).Succeeded, "Duyệt phiếu chưa gửi.");
    Assert(!(await Update(countId, StockCountCommand.Refresh)).Succeeded, "Chốt lại khi không có dòng thay đổi.");
    Assert((await Update(countId, StockCountCommand.Submit, lines: [(line3, 6), (line4, 3)], explanation: new string('ậ', 1000))).Succeeded, "Không gửi duyệt được với giải thích dài hợp lệ.");
    Assert(!(await Update(countId, StockCountCommand.Save, lines: [(line0, 1)])).Succeeded, "Sửa số đếm khi đang chờ duyệt.");
    Pass("Kiểm kê: thêm hàng tìm thấy; phải đếm đủ và giải thích chênh lệch; chờ duyệt thì khóa số đếm");

    countVersion = await CountVersion(countId);
    foreach (var action in new[] { "Approve", "Return" })
        Denied(await w.PostAsync($"/StockCounts/{action}/{countId}", new() { ["RowVersion"] = countVersion, ["reason"] = "Thử" }, formPath: "/Account/ChangePassword"));
    await Forbidden(() => Count(s => s.ApproveAsync(countId, new() { RowVersion = countVersion }, default), keeperId, AppRoles.Admin));
    Assert(!(await Count(s => s.ReturnAsync(countId, countVersion, " ", default), admin.Id, AppRoles.Admin)).Succeeded, "Trả lại không cần lý do.");
    Assert(Redirect(await a.PostAsync($"/StockCounts/Return/{countId}", new() { ["rowVersion"] = countVersion, ["reason"] = "Đếm lại kệ KA" }, formPath: $"/StockCounts/Details/{countId}")), "Admin không trả lại được.");
    Assert(WebUtility.HtmlDecode((await w.PageAsync($"/StockCounts/Details/{countId}")).Html).Contains("Trả lại để đếm lại: Đếm lại kệ KA"), "Thủ kho không thấy lý do trả lại.");
    Assert((await Update(countId, StockCountCommand.Submit, lines: [(line0, 88)], explanation: "Hỏng 2 cái")).Succeeded, "Không gửi lại được.");
    // Giả lập người tạo được chuyển từ Thủ kho sang Admin: vẫn không được tự duyệt.
    await Db(db => db.KiemKes.Where(row => row.Id == countId).ExecuteUpdateAsync(set => set.SetProperty(row => row.NguoiTaoId, admin2.Id)));
    Assert(!(await ApproveCount(countId, admin2.Id, (line3, 50, "Giá"), (line4, 70, "Giá"))).Succeeded && (await a2.PageAsync($"/StockCounts/Details/{countId}")).Html.Contains("supply-hint"), "Tự duyệt phiếu của mình.");
    await Db(db => db.KiemKes.Where(row => row.Id == countId).ExecuteUpdateAsync(set => set.SetProperty(row => row.NguoiTaoId, manager.Id)));
    foreach (var bad in new (int, decimal?, string?)[][]
    {
        [], [(line3, 50, "Giá")], [(line3, 50, "Giá"), (line4, 0, "Giá")], [(line3, 50, "Giá"), (line4, null, "Giá")], [(line3, 50, "Giá"), (line4, 70, "  ")],
        [(line3, 50, "Giá"), (line4, 70, "Giá"), (line1, 1, "Giá")], [(line3, 50, "Giá"), (line4, 70, "Giá"), (line4, 70, "Giá")], [(line3, 50, "Giá"), (line4, 70, "Giá"), (line4 + 9999, 70, "Giá")]
    })
        Assert(!(await ApproveCount(countId, admin.Id, bad)).Succeeded, "Duyệt được với giá thiếu, bằng 0, thừa hoặc trùng.");
    Assert(await Query(db => db.LichSuKhos.CountAsync()) == historyBefore && await Quantity(goods[0].Id) == 90 && await Quantity(goods[4].Id) == 0, "Duyệt lỗi vẫn điều chỉnh một phần.");
    Pass("Kiểm kê: chỉ Admin duyệt/trả lại, không tự duyệt; hàng thừa chưa có giá vốn bắt buộc có giá và lý do");

    countVersion = await CountVersion(countId);
    var approvalFields = new Dictionary<string, string>
    {
        ["RowVersion"] = countVersion, ["Prices[0].LineId"] = line3.ToString(), ["Prices[0].Price"] = "60", ["Prices[0].Reason"] = "Theo hóa đơn",
        ["Prices[1].LineId"] = line4.ToString(), ["Prices[1].Price"] = "70,5", ["Prices[1].Reason"] = "Báo giá gần nhất"
    };
    Assert(Redirect(await a.PostAsync($"/StockCounts/Approve/{countId}", approvalFields, formPath: $"/StockCounts/Details/{countId}")), "Admin không duyệt được qua HTTP.");
    Assert(await StockState(goods[0].Id) == (88m, 1000m, 88000m), "Hàng thiếu phải giữ giá vốn hiện tại.");
    Assert(await StockState(goods[1].Id) == (12m, 500m, 6000m), "Hàng thừa phải dùng giá vốn hiện tại.");
    Assert(await StockState(goods[3].Id) == (6m, 20m, 120m), "Còn tồn nhưng giá vốn 0: chỉ phần thừa nhận giá mới rồi tính bình quân.");
    Assert(await StockState(goods[4].Id) == (3m, 70.5m, 211.5m), "Tồn 0 phải dùng đúng giá Admin nhập.");
    Assert(await StockState(goods[2].Id) == (5m, 200m, 1000m), "Hàng ngoài phạm vi bị điều chỉnh.");
    Assert(await Query(db => db.KiemKes.AnyAsync(row => row.Id == countId && row.TrangThai == TrangThaiKiemKe.DaDuyet && row.NguoiDuyetId == admin.Id && row.NgayDuyet >= row.NgayChotSoLieu))
        && await Query(db => db.LichSuKhos.CountAsync(row => row.LoaiBienDong == LoaiBienDongKho.KiemKe && row.ChiTietKiemKe!.KiemKeId == countId && row.NguoiThucHienId == admin.Id)) == 4
        && await Query(db => db.LichSuKhos.AnyAsync(row => row.ChiTietKiemKeId == line4 && row.LyDo.Contains("70.5") && row.LyDo.Contains("Báo giá gần nhất"))), "Lịch sử thiếu dòng, người duyệt, giá hoặc lý do.");
    var countAudits = await Query(db => db.NhatKyHoatDongs.CountAsync());
    Assert((await Count(s => s.ApproveAsync(countId, new() { RowVersion = countVersion }, default), admin.Id, AppRoles.Admin)).Succeeded && await Query(db => db.NhatKyHoatDongs.CountAsync()) == countAudits && await Quantity(goods[0].Id) == 88, "Bấm duyệt lặp điều chỉnh hoặc ghi nhật ký lần nữa.");
    Assert(!(await CancelCount(countId)).Succeeded && !(await Update(countId, StockCountCommand.Save)).Succeeded && !(await Count(async s => await s.ReturnAsync(countId, await CountVersion(countId), "Thử", default), admin.Id, AppRoles.Admin)).Succeeded, "Sửa/hủy/trả lại phiếu đã duyệt.");
    var countCode = await Query(db => db.KiemKes.Where(row => row.Id == countId).Select(row => row.MaKiemKe).SingleAsync());
    foreach (var path in new[] { "/", $"/StockCounts/Details/{countId}", "/StockCounts?status=3&search=KK-" }) { var page = await a.PageAsync(path); Assert(page.Response.StatusCode == HttpStatusCode.OK && page.Html.Contains(countCode), "Thiếu mã phiếu tại " + path); }
    Pass("Kiểm kê: duyệt đúng số lượng và giá vốn cho 4 trường hợp, ghi lịch sử, bấm lặp không tác động, duyệt xong thì khóa");

    // Nhập/xuất trong lúc đếm và khi đang chờ duyệt.
    var staleId = await StartCount(shelfB.Id); var line2 = await CountLine(staleId, goods[2].Id); var staleOther = await CountLine(staleId, goods[4].Id);
    Assert((await Update(staleId, StockCountCommand.AddLine, lines: [(line2, 4), (staleOther, 2)], product: goods[5].Id, at: shelfB.Id)).Succeeded, "Không thêm được dòng.");
    var line5 = await CountLine(staleId, goods[5].Id);
    await Stock(Kind.Issue, goods[2].Id, shelfB.Id, 1, 0); await Stock(Kind.Receipt, goods[5].Id, shelfB.Id, 2, 10);
    Assert(!(await Update(staleId, StockCountCommand.Submit, lines: [(line5, 2)], explanation: "Thử")).Succeeded, "Gửi duyệt số đếm đã cũ.");
    Assert((await Update(staleId, StockCountCommand.Refresh, lines: [(line5, 2)])).Succeeded, "Không chốt lại được số tồn.");
    Assert(await Query(db => db.ChiTietKiemKes.Where(row => row.Id == line2).AnyAsync(row => row.SoLuongSoSach == 4 && row.SoLuongThucTe == null)) && await Query(db => db.ChiTietKiemKes.Where(row => row.Id == line5).AnyAsync(row => row.SoLuongSoSach == 2 && row.PhienBanTonKho != null && row.SoLuongThucTe == null))
        && await Query(db => db.ChiTietKiemKes.Where(row => row.Id == staleOther).AnyAsync(row => row.SoLuongThucTe == 2)), "Chốt lại sai dòng hoặc giữ số đếm đã cũ.");
    Assert((await Update(staleId, StockCountCommand.Submit, lines: [(line2, 3), (line5, 2)], explanation: "Thiếu")).Succeeded, "Không gửi được sau khi đếm lại.");
    // Nhập 1 rồi xuất 1: số lượng như cũ nhưng hàng đã di chuyển, vẫn phải đếm lại.
    await Stock(Kind.Receipt, goods[5].Id, shelfB.Id, 1, 10); await Stock(Kind.Issue, goods[5].Id, shelfB.Id, 1, 0);
    historyBefore = await Query(db => db.LichSuKhos.CountAsync());
    var staleResult = await ApproveCount(staleId);
    Assert(staleResult.Conflict && await Query(db => db.LichSuKhos.CountAsync()) == historyBefore && await Quantity(goods[2].Id) == 4 && await Quantity(goods[4].Id) == 3, "Duyệt khi có dòng (kể cả dòng khớp) đã thay đổi tồn, hoặc điều chỉnh một phần.");
    Assert(!(await a.PageAsync($"/StockCounts/Details/{staleId}")).Html.Contains("id=\"approve-form\""), "Vẫn hiện nút duyệt khi tồn đã thay đổi.");
    Assert(Redirect(await a.PostAsync($"/StockCounts/Cancel/{staleId}", new() { ["rowVersion"] = await CountVersion(staleId) }, formPath: $"/StockCounts/Details/{staleId}")) && !(await ApproveCount(staleId)).Succeeded && await Quantity(goods[2].Id) == 4, "Không hủy được phiếu hoặc phiếu hủy vẫn duyệt được.");
    Pass("Kiểm kê: có nhập/xuất sau khi chốt thì phải đếm lại, kể cả khi số lượng trở về như cũ; hủy không đổi tồn");

    // Hai phiếu cùng dòng: phiếu duyệt sau phải bị chặn. Kho không còn hàng thì phiếu trống không gửi được.
    await Stock(Kind.Receipt, goods[6].Id, shelfA.Id, 10, 100);
    var twinA = await ReadyCount(goods[6].Id, shelfA.Id, 8); var twinB = await ReadyCount(goods[6].Id, shelfA.Id, 8);
    Assert((await ApproveCount(twinA)).Succeeded && (await ApproveCount(twinB)).Conflict && await Quantity(goods[6].Id) == 8, "Hai phiếu cùng dòng trừ tồn hai lần.");
    Assert((await CancelCount(twinB, keeperId, AppRoles.ThuKho)).Succeeded, "Thủ kho không hủy được phiếu chưa duyệt.");
    var emptyWarehouse = new Kho { MaKho = "KT", TenKho = "Kho trống" };
    await Db(async db => { db.AddRange(emptyWarehouse, new ViTriKho { MaViTri = "T", TenViTri = "Kệ T", Kho = emptyWarehouse }); await db.SaveChangesAsync(); });
    var emptyResult = await Count(s => s.CreateAsync(NewCount(warehouse: emptyWarehouse.Id), default), keeperId, AppRoles.ThuKho);
    Assert(emptyResult.Succeeded && !(await Update(emptyResult.Id, StockCountCommand.Submit)).Succeeded && (await w.PageAsync($"/StockCounts/Details/{emptyResult.Id}")).Response.StatusCode == HttpStatusCode.OK, "Phiếu trống gửi duyệt được hoặc không mở được.");
    Assert((await CancelCount(emptyResult.Id)).Succeeded, "Không hủy được phiếu trống.");
    var exact = await ReadyCount(goods[6].Id, shelfA.Id, 8, explanation: null);
    historyBefore = await Query(db => db.LichSuKhos.CountAsync());
    Assert((await ApproveCount(exact)).Succeeded && await Query(db => db.LichSuKhos.CountAsync()) == historyBefore && await Quantity(goods[6].Id) == 8, "Phiếu khớp hoàn toàn vẫn ghi biến động.");
    var zero = await ReadyCount(goods[6].Id, shelfA.Id, 0);
    Assert((await ApproveCount(zero)).Succeeded && await StockState(goods[6].Id) == (0m, 100m, 0m), "Đếm được 0 điều chỉnh sai.");
    var found = await ReadyCount(goods[6].Id, shelfA.Id, 2, add: true); var foundLine = await CountLine(found, goods[6].Id);
    Assert(!(await ApproveCount(found)).Succeeded && (await ApproveCount(found, admin.Id, (foundLine, 130, "Giá mua mới"))).Succeeded && await StockState(goods[6].Id) == (2m, 130m, 260m), "Tồn đang 0 phải dùng giá Admin nhập, không dùng giá vốn cũ.");
    Pass("Kiểm kê: hai phiếu cùng dòng không trừ lặp; xử lý đúng phiếu trống, phiếu khớp, đếm được 0 và hàng tìm thấy lại");

    await Stock(Kind.Receipt, goods[7].Id, shelfA.Id, 10, 100);
    var faultCount = await ReadyCount(goods[7].Id, shelfA.Id, 7); var faultCountVersion = await CountVersion(faultCount);
    historyBefore = await Query(db => db.LichSuKhos.CountAsync()); auditBefore = await Query(db => db.NhatKyHoatDongs.CountAsync());
    await using (var scope = host.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>(); accessor.HttpContext = Context(admin.Id, AppRoles.Admin);
        var interceptor = new FailSecondSave();
        await using var faultDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(database.ConnectionString).AddInterceptors(interceptor).Options);
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, new UserAccessService(faultDb, TimeProvider.System, accessor, scope.ServiceProvider.GetRequiredService<ILogger<UserAccessService>>()), scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
        var injected = false;
        try { await new StockCountService(faultDb, ops, TimeProvider.System).ApproveAsync(faultCount, new() { RowVersion = faultCountVersion }, default); } catch (InjectedFailure) { injected = true; }
        Assert(injected && interceptor.FirstSaved, "Chưa gây lỗi sau khi điều chỉnh tồn.");
    }
    Assert(await Quantity(goods[7].Id) == 10 && await Query(db => db.LichSuKhos.CountAsync()) == historyBefore && await Query(db => db.NhatKyHoatDongs.CountAsync()) == auditBefore
        && await Query(db => db.KiemKes.AnyAsync(row => row.Id == faultCount && row.TrangThai == TrangThaiKiemKe.ChoDuyet && row.NguoiDuyetId == null)), "Lỗi giữa chừng không hoàn tác kiểm kê.");
    Assert((await ApproveCount(faultCount)).Succeeded && await Quantity(goods[7].Id) == 7, "Không duyệt lại được sau khi hoàn tác.");
    Pass("Kiểm kê: lỗi giữa chừng hoàn tác tồn, lịch sử, trạng thái và nhật ký");

    await Stock(Kind.Receipt, goods[8].Id, shelfB.Id, 100, 100);
    int countWins = 0, issueWins = 0;
    for (var round = 0; round < 6; round++)
    {
        var before = await Quantity(goods[8].Id);
        var raceCount = await ReadyCount(goods[8].Id, shelfB.Id, before - 2); var raceCountVersion = await CountVersion(raceCount);
        var issueDraft = Draft(goods[8].Id, 5, 0, issue: true); issueDraft.WarehouseId = countWarehouse.Id; issueDraft.Lines[0].LocationId = shelfB.Id;
        var raceIssue = await Save(Kind.Issue, issueDraft); var raceIssueVersion = await Version(Kind.Issue, raceIssue);
        // Cùng lúc: bấm duyệt kiểm kê hai lần và xác nhận một phiếu xuất của cùng dòng tồn.
        // Vòng lẻ: ép phiếu xuất giữ khóa tồn và dừng ngay trước khi ghi, rồi mới bấm duyệt kiểm kê.
        var pause = round % 2 == 1 ? new PauseFirstSave() : null;
        var issueTask = pause is null ? null : PausedIssue(raceIssue, raceIssueVersion, pause);
        if (pause is not null) await pause.Reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var approve1 = Count(s => s.ApproveAsync(raceCount, new() { RowVersion = raceCountVersion }, default), admin.Id, AppRoles.Admin);
        var approve2 = Count(s => s.ApproveAsync(raceCount, new() { RowVersion = raceCountVersion }, default), admin.Id, AppRoles.Admin);
        if (pause is not null)
        {
            await Task.Delay(500);
            Assert(!approve1.IsCompleted && !approve2.IsCompleted, "Duyệt kiểm kê không chờ phiếu xuất đang giữ dòng tồn.");
            pause.Release.SetResult();
        }
        issueTask ??= Run(s => s.ConfirmAsync(Kind.Issue, raceIssue, raceIssueVersion, default));
        await Task.WhenAll(approve1, approve2, issueTask);
        Assert((await issueTask).Succeeded, "Kiểm kê làm hỏng phiếu xuất: " + string.Join("; ", (await issueTask).Errors));
        var counted = await Query(db => db.KiemKes.AnyAsync(row => row.Id == raceCount && row.TrangThai == TrangThaiKiemKe.DaDuyet));
        Assert((await approve1).Succeeded == counted && (await approve2).Succeeded == counted, "Hai lần duyệt cùng phiếu trả kết quả khác nhau.");
        Assert(await Quantity(goods[8].Id) == before - 5 - (counted ? 2 : 0), "Duyệt kiểm kê ghi đè phiếu xuất đồng thời.");
        Assert(pause is null || !counted, "Duyệt kiểm kê bằng số đã cũ sau khi phiếu xuất ghi xong.");
        if (counted) countWins++; else { issueWins++; Assert((await CancelCount(raceCount)).Succeeded, "Không hủy được phiếu đã cũ."); }

        var decisionId = await ReadyCount(goods[8].Id, shelfB.Id, await Quantity(goods[8].Id), explanation: null); var decisionToken = await CountVersion(decisionId);
        var outcomes = await Task.WhenAll(
            Count(s => s.ApproveAsync(decisionId, new() { RowVersion = decisionToken }, default), admin.Id, AppRoles.Admin),
            Count(s => s.ReturnAsync(decisionId, decisionToken, "Thử", default), admin2.Id, AppRoles.Admin),
            Count(s => s.CancelAsync(decisionId, decisionToken, default), keeperId, AppRoles.ThuKho));
        Assert(outcomes.Count(result => result.Succeeded) == 1, "Duyệt/trả lại/hủy đồng thời không cho đúng một kết quả.");
    }
    Assert(issueWins >= 3, "Chưa kiểm tra được tình huống xuất kho trước.");
    Pass($"Kiểm kê: 6 vòng duyệt (bấm hai lần) cùng lúc với xuất kho không ghi đè nhau; kiểm kê trước {countWins}, xuất trước {issueWins}");

    await Db(async db =>
    {
        foreach (var row in await db.ChiTietKiemKes.AsNoTracking().Where(row => row.KiemKe.TrangThai == TrangThaiKiemKe.DaDuyet).ToListAsync())
        {
            var changes = await db.LichSuKhos.AsNoTracking().Where(history => history.ChiTietKiemKeId == row.Id).ToListAsync();
            Assert(row.ChenhLech == 0 ? changes.Count == 0 : changes.Count == 1 && changes[0].SoLuongBienDong == row.ChenhLech && changes[0].SoLuongSau == row.SoLuongThucTe, "Phiếu kiểm kê đã duyệt không khớp lịch sử.");
        }
        Assert(!await db.LichSuKhos.AnyAsync(row => row.ChiTietKiemKeId != null && row.ChiTietKiemKe!.KiemKe.TrangThai != TrangThaiKiemKe.DaDuyet), "Phiếu chưa duyệt đã điều chỉnh tồn.");
    });
    Pass("Kiểm kê: đối soát mọi phiếu đã duyệt với lịch sử kho; phiếu chưa duyệt không đổi tồn");

    // ----- Thẻ kho -----
    var cardProduct = new SanPham { MaSanPham = "TK1", TenSanPham = "=HYPERLINK(\"x\") <b>thẻ kho</b>", DanhMucId = category.Id, DonViTinhId = unit.Id };
    var emptyProduct = new SanPham { MaSanPham = "TK2", TenSanPham = "Chưa có biến động", DanhMucId = category.Id, DonViTinhId = unit.Id };
    await Db(async db => { db.AddRange(cardProduct, emptyProduct); await db.SaveChangesAsync(); });
    var cardId = cardProduct.Id;
    await Receive(cardId, 10);                                     // 1. kho chính, kệ A: +10
    await Stock(Kind.Receipt, cardId, shelfA.Id, 20, 50);          // 2. kho kiểm kê, kệ KA: +20
    await Receive(cardId, 5, location2.Id);                        // 3. kho chính, kệ B: +5
    var cardRequest = await ApprovedRequest(cardId, 4); var cardIssue = await SaveLinked(cardRequest, cardId, 4);
    Assert(cardIssue.Succeeded && (await ConfirmLinked(cardIssue.Id)).Succeeded, "Không tạo được phiếu cấp phát cho thẻ kho."); // 4. kệ A: -4
    await Stock(Kind.Issue, cardId, shelfA.Id, 3, 0);              // 5. kệ KA: -3
    var cardDown = await ReadyCount(cardId, shelfA.Id, 15); Assert((await ApproveCount(cardDown)).Succeeded, "Không duyệt được kiểm kê thiếu."); // 6. kệ KA: -2
    var cardUp = await ReadyCount(cardId, shelfA.Id, 16.5m); Assert((await ApproveCount(cardUp)).Succeeded, "Không duyệt được kiểm kê thừa."); // 7. kệ KA: +1.5
    // Đặt thời điểm để thử ranh giới ngày Việt Nam (17:00 UTC). Dòng 2 và 3 cùng thời điểm, thứ tự phải theo Id.
    var cardIds = await Query(db => db.LichSuKhos.Where(row => row.SanPhamId == cardId).OrderBy(row => row.Id).Select(row => row.Id).ToListAsync());
    string[] cardTimes = ["2026-11-01T03:00:00Z", "2026-11-09T16:59:59.999Z", "2026-11-09T16:59:59.999Z", "2026-11-09T17:00:00Z", "2026-11-10T05:00:00Z", "2026-11-10T16:59:59.999Z", "2026-11-10T17:00:00Z"];
    Assert(cardIds.Count == 7, "Thiếu biến động cho thẻ kho.");
    for (var i = 0; i < 7; i++)
    {
        var (rowId, at) = (cardIds[i], DateTimeOffset.Parse(cardTimes[i], System.Globalization.CultureInfo.InvariantCulture));
        await Db(db => db.LichSuKhos.Where(row => row.Id == rowId).ExecuteUpdateAsync(set => set.SetProperty(row => row.NgayTao, at)));
    }

    foreach (var path in new[] { "/StockCards", $"/StockCards?productId={cardId}", $"/StockCards/Export?productId={cardId}" })
    { Assert(Redirect(await anonymous.GetAsync(path)), "Khách xem được thẻ kho."); Denied(await e.GetAsync(path)); Assert(path == "/StockCards" || (await w.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Thủ kho không xem được " + path); }
    await Forbidden(() => Card(s => s.PageAsync(new() { ProductId = cardId }, default), employee.Id, AppRoles.Admin));
    await Forbidden(() => Card(s => s.ExportAsync(new() { ProductId = cardId }, default), employee.Id, AppRoles.Admin));
    Assert((await a.GetAsync("/StockCards")).StatusCode == HttpStatusCode.OK && (await a.GetAsync($"/StockCards?productId={emptyProduct.Id}")).StatusCode == HttpStatusCode.OK
        && (await a.GetAsync("/StockCards?productId=2147483647")).StatusCode == HttpStatusCode.NotFound && (await a.GetAsync("/StockCards/Export")).StatusCode == HttpStatusCode.NotFound, "Trang chưa chọn/không có sản phẩm sai.");
    foreach (var query in new[] { "type=12", "type=0", "from=2026-11-12&to=2026-11-11", "from=abc", "productId=abc" })
        Assert((await a.GetAsync("/StockCards?" + query)).StatusCode == HttpStatusCode.BadRequest && (await a.GetAsync("/StockCards/Export?" + query)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc thẻ kho sai vẫn hợp lệ: " + query);
    foreach (var query in new[] { "from=0001-01-01&to=9999-12-31", "page=0", "page=999999" })
        Assert((await a.GetAsync($"/StockCards?productId={cardId}&{query}")).StatusCode == HttpStatusCode.OK, "Giá trị biên làm lỗi thẻ kho: " + query);
    Assert((await e.PageAsync("/")).Html.Contains("/StockCards") == false && (await w.PageAsync("/")).Html.Contains("href=\"/StockCards\""), "Menu thẻ kho sai quyền.");
    Pass("Thẻ kho: chỉ Admin/Thủ kho xem và xuất; kiểm tra quyền thật, bộ lọc sai, giá trị biên và sản phẩm không tồn tại");

    var all = (await Card(s => s.PageAsync(new() { ProductId = cardId }, default)))!;
    Assert(all.Results.Items.Select(row => row.Id).SequenceEqual(cardIds) && all.Results.Items.Select(row => row.Balance).SequenceEqual([10m, 30m, 35m, 31m, 28m, 26m, 27.5m]), "Tồn sau khi xem nhiều kho/vị trí bị sai: " + string.Join(", ", all.Results.Items.Select(row => row.Balance)));
    Assert(all.Results.Items.Select(row => row.Label).SequenceEqual(["Nhập kho", "Nhập kho", "Nhập kho", "Xuất theo yêu cầu", "Xuất kho", "Kiểm kê thiếu", "Kiểm kê thừa"])
        && all.Results.Items[3].DocumentId == cardIssue.Id && all.Results.Items[5].DocumentId == cardDown && all.Results.Items[5].Controller == "StockCounts", "Loại hoặc phiếu gốc sai.");
    Assert(all.Summary.Opening.Quantity == 0 && all.Summary.Received.Quantity == 35 && all.Summary.Issued.Quantity == -7 && all.Summary.CountUp.Quantity == 1.5m && all.Summary.CountDown.Quantity == -2
        && all.Summary.Closing.Quantity == 27.5m && all.CurrentStock == 27.5m && all.HistoryStock == 27.5m, "Tổng hợp hoặc đối chiếu sai.");
    Assert(all.Summary.Closing.Value == await Query(db => db.TonKhos.Where(row => row.SanPhamId == cardId).SumAsync(row => row.GiaTriTon)) && all.Results.Items[^1].ValueBalance == all.Summary.Closing.Value, "Giá trị cuối kỳ không khớp giá trị tồn.");
    var cardHtml = await a.PageAsync($"/StockCards?productId={cardId}");
    Assert(!cardHtml.Html.Contains("<b>thẻ kho</b>") && cardHtml.Html.Contains($"/Issues/Details/{cardIssue.Id}") && cardHtml.Html.Contains($"/StockCounts/Details/{cardDown}") && cardHtml.Html.Contains("card-check"), "Thẻ kho không HTML encode, thiếu liên kết hoặc đối chiếu.");
    foreach (var row in all.Results.Items) Assert((await w.GetAsync($"/{row.Controller}/Details/{row.DocumentId}")).StatusCode == HttpStatusCode.OK, "Không mở được phiếu gốc " + row.Code);
    Pass("Thẻ kho: cộng dồn đúng số lượng và giá trị qua nhiều kho/vị trí, dòng cùng thời điểm theo đúng thứ tự, mở được mọi phiếu gốc");

    var tenth = new DateOnly(2026, 11, 10);
    var day = (await Card(s => s.PageAsync(new() { ProductId = cardId, From = tenth, To = tenth }, default)))!;
    Assert(day.Results.Items.Select(row => row.Id).SequenceEqual(cardIds[3..6]) && day.Summary.Opening.Quantity == 35 && day.Summary.Closing.Quantity == 26 && day.Results.Items[0].Balance == 31, "Ranh giới ngày Việt Nam hoặc tồn đầu kỳ sai.");
    var before10 = (await Card(s => s.PageAsync(new() { ProductId = cardId, To = tenth.AddDays(-1) }, default)))!;
    var after10 = (await Card(s => s.PageAsync(new() { ProductId = cardId, From = tenth.AddDays(1) }, default)))!;
    Assert(before10.Summary.Closing == day.Summary.Opening && day.Summary.Closing == after10.Summary.Opening && after10.Summary.Closing == all.Summary.Closing, "Tồn cuối kỳ trước không bằng tồn đầu kỳ sau.");
    var typed = (await Card(s => s.PageAsync(new() { ProductId = cardId, From = tenth, To = tenth, Type = LoaiBienDongKho.KiemKe }, default)))!;
    Assert(typed.Results.Items.Single().Balance == 26 && typed.Summary.Opening == day.Summary.Opening && typed.Summary.Closing == day.Summary.Closing && typed.Summary.Issued == day.Summary.Issued, "Lọc loại làm sai tồn sau hoặc tổng hợp.");
    var main = (await Card(s => s.PageAsync(new() { ProductId = cardId, WarehouseId = kho.Id }, default)))!;
    Assert(main.Results.Items.Select(row => row.Balance).SequenceEqual([10m, 15m, 11m]) && main.CurrentStock == 11 && main.HistoryStock == 11, "Lọc kho sai.");
    var shelf = (await Card(s => s.PageAsync(new() { ProductId = cardId, LocationId = location2.Id }, default)))!;
    Assert(shelf.Results.Items.Single().Balance == 5 && shelf.CurrentStock == 5, "Lọc vị trí sai.");
    var mixed = (await Card(s => s.PageAsync(new() { ProductId = cardId, WarehouseId = kho.Id, LocationId = shelfA.Id }, default)))!;
    Assert(mixed.Filter.LocationId is null && mixed.Summary.Closing.Quantity == 11, "Vị trí của kho khác làm thẻ kho trống.");
    Pass("Thẻ kho: đúng ranh giới ngày Việt Nam, tồn các kỳ nối tiếp nhau; lọc loại không làm sai tồn; lọc đúng kho và vị trí");

    foreach (var sample in new StockCardFilter[] { new() { ProductId = cardId }, new() { ProductId = cardId, From = tenth }, new() { ProductId = cardId, From = tenth, To = tenth, Type = LoaiBienDongKho.XuatKho }, new() { ProductId = cardId, WarehouseId = countWarehouse.Id, Type = LoaiBienDongKho.KiemKe } })
    {
        var screen = (await Card(s => s.PageAsync(sample, default)))!; var file = (await Card(s => s.ExportAsync(sample, default)))!;
        Assert(screen.Results.Items.Select(row => (row.Id, row.Balance, row.ValueBalance)).SequenceEqual(file.Rows.Select(row => (row.Id, row.Balance, row.ValueBalance))), "Excel khác các dòng trên màn hình.");
        Assert((screen.Summary.Opening, screen.Summary.Increase, screen.Summary.Decrease, screen.Summary.Closing) == (file.Summary.Opening, file.Summary.Increase, file.Summary.Decrease, file.Summary.Closing), "Tổng hợp Excel khác màn hình.");
    }
    var download = await w.GetAsync($"/StockCards/Export?productId={cardId}&type=3");
    Assert(download.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType, "Không xuất được Excel thẻ kho.");
    using (var zip = new System.IO.Compression.ZipArchive(await download.Content.ReadAsStreamAsync()))
    {
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        var sheetRows = sheet.Descendants().Where(node => node.Name.LocalName == "row").ToList();
        Assert(!sheet.Descendants().Any(node => node.Name.LocalName == "f") && sheetRows.Count == 6 && sheetRows.All(row => row.Elements().Count() == 15)
            && sheetRows[4].Value.Contains("Tổng trong kỳ (mọi loại)") && sheetRows[5].Value.Contains("27.5"), "Tệp Excel có công thức, thiếu dòng tổng hoặc lệch cột.");
    }
    // 45 biến động nữa: tồn sau phải nối liền giữa các trang.
    await Db(async db =>
    {
        var source = await db.LichSuKhos.AsNoTracking().SingleAsync(row => row.Id == cardIds[0]);
        var header = new PhieuNhap { MaPhieuNhap = "PN-THEKHO", KhoId = kho.Id, NhaCungCapId = supplier.Id, NguoiTaoId = actor };
        db.Add(header); await db.SaveChangesAsync();
        var shelves = Enumerable.Range(1, 45).Select(i => new ViTriKho { MaViTri = "TK" + i, TenViTri = "Kệ TK" + i, KhoId = kho.Id }).ToList();
        db.AddRange(shelves); await db.SaveChangesAsync();
        var lines = shelves.Select(row => new ChiTietPhieuNhap { PhieuNhapId = header.Id, KhoId = kho.Id, SanPhamId = cardId, ViTriKhoId = row.Id, SoLuong = 1, DonGia = 2 }).ToList();
        db.AddRange(lines); await db.SaveChangesAsync();
        // Ghi đủ cả tồn và lịch sử để dữ liệu thử vẫn khớp khi đối soát cuối bài.
        db.AddRange(lines.Select(line => new TonKho { SanPhamId = cardId, ViTriKhoId = line.ViTriKhoId, SoLuong = 1, DonGiaBinhQuan = 2 }));
        db.AddRange(lines.Select(line => new LichSuKho { SanPhamId = cardId, ViTriKhoId = line.ViTriKhoId, LoaiBienDong = LoaiBienDongKho.NhapKho, ChiTietPhieuNhapId = line.Id,
            SoLuongTruoc = 0, SoLuongBienDong = 1, SoLuongSau = 1, GiaTriTonTruoc = 0, GiaTriTonSau = 2, NguoiThucHienId = actor, LyDo = source.LyDo }));
        await db.SaveChangesAsync();
    });
    var paged = new List<StockCardRow>();
    for (var number = 1; number <= 3; number++) paged.AddRange((await Card(s => s.PageAsync(new() { ProductId = cardId, Page = number }, default)))!.Results.Items);
    Assert(paged.Count == 52 && paged.Select(row => row.Id).Distinct().Count() == 52 && paged[^1].Balance == 72.5m, "Phân trang thẻ kho thiếu hoặc trùng dòng.");
    for (var i = 1; i < paged.Count; i++) Assert(paged[i].Balance == paged[i - 1].Balance + paged[i].Change && paged[i].ValueBalance == paged[i - 1].ValueBalance + paged[i].ValueChange, "Tồn sau đứt đoạn giữa các trang.");
    Pass("Thẻ kho: Excel khớp màn hình, ghi rõ tổng khi lọc loại và không có công thức; tồn sau nối liền giữa các trang");

    // Giả lập có người sửa tồn trực tiếp trong SQL Server rồi trả lại giá trị cũ.
    await Db(db => db.TonKhos.Where(row => row.SanPhamId == cardId && row.ViTriKhoId == location2.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.SoLuong, 99)));
    var tampered = (await Card(s => s.PageAsync(new() { ProductId = cardId }, default)))!;
    var tamperedHtml = (await a.PageAsync($"/StockCards?productId={cardId}")).Html;
    await Db(db => db.TonKhos.Where(row => row.SanPhamId == cardId && row.ViTriKhoId == location2.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.SoLuong, 5)));
    Assert(tampered.CurrentStock - tampered.HistoryStock == 94 && tamperedHtml.Contains("alert-danger") && !tamperedHtml.Contains("card-check"), "Không cảnh báo khi tồn bị sửa trực tiếp.");
    foreach (var product in await Query(db => db.SanPhams.Select(row => row.Id).ToListAsync()))
    {
        var card = (await Card(s => s.PageAsync(new() { ProductId = product }, default)))!;
        Assert(card.CurrentStock == card.HistoryStock && card.Summary.Closing.Quantity == card.CurrentStock, "Thẻ kho không khớp tồn của sản phẩm #" + product);
    }
    Pass("Thẻ kho: cảnh báo khi tồn bị sửa trực tiếp trong SQL; thẻ kho của mọi sản phẩm thử đều khớp tồn hiện tại");

    // ----- Báo cáo nhập–xuất–tồn (dùng lại dữ liệu thẻ kho: 52 biến động, có mốc nửa đêm giờ Việt Nam) -----
    foreach (var path in new[] { "/Reports", "/Reports/Print", "/Reports/Export" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Khách xem được báo cáo."); Denied(await e.GetAsync(path));
        foreach (var session in new[] { a, w }) Assert((await session.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Admin/Thủ kho không mở được " + path);
        foreach (var query in new[] { "from=2026-11-12&to=2026-11-11", "from=abc", "warehouseId=abc", "search=" + new string('a', 201) })
            Assert((await a.GetAsync(path + "?" + query)).StatusCode == HttpStatusCode.BadRequest, $"Bộ lọc báo cáo sai vẫn hợp lệ: {path}?{query}");
        foreach (var query in new[] { "from=0001-01-01&to=9999-12-31", "to=0001-01-01", "from=9999-12-31", "page=0", "page=999999", "warehouseId=2147483647", "showEmpty=true" })
            Assert((await a.GetAsync(path + "?" + query)).StatusCode == HttpStatusCode.OK, $"Giá trị biên làm lỗi báo cáo: {path}?{query}");
    }
    await Forbidden(() => Report(new(), employee.Id));
    Assert((await w.PageAsync("/")).Html.Contains("href=\"/Reports\"") && !(await e.PageAsync("/")).Html.Contains("href=\"/Reports\""), "Menu báo cáo sai quyền.");
    Pass("Báo cáo: chỉ Admin/Thủ kho xem, in và xuất; kiểm tra quyền thật, bộ lọc sai và giá trị biên");

    var vietnamToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
    var defaultReport = await Report(new());
    Assert(defaultReport.From == new DateOnly(defaultReport.To.Year, defaultReport.To.Month, 1) && defaultReport.To.DayNumber - vietnamToday.DayNumber is 0 or 1, "Kỳ mặc định không phải tháng này theo giờ Việt Nam.");
    var onlyTo = await Report(new() { To = new(2026, 11, 10) }); var future = await Report(new() { From = vietnamToday.AddDays(40) });
    Assert(onlyTo.From == new DateOnly(2026, 11, 1) && future.From == future.To, "Tự điền ngày còn thiếu sai.");
    // Kiểm tra mốc nửa đêm bằng đồng hồ cố định: 17:00 UTC ngày 30/11 đã là 01/12 ở Việt Nam.
    foreach (var (utc, expected) in new[] { ("2026-11-30T16:59:59Z", new DateOnly(2026, 11, 30)), ("2026-11-30T17:00:00Z", new DateOnly(2026, 12, 1)) })
    {
        await using var scope = host.Services.CreateAsyncScope(); var services = scope.ServiceProvider;
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, AppRoles.Admin);
        var fixedReport = await new StockReportService(services.GetRequiredService<ApplicationDbContext>(), services.GetRequiredService<CatalogOperations>(), new FixedClock(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture))).GetAsync(new(), default);
        Assert(fixedReport.To == expected && fixedReport.From == new DateOnly(expected.Year, expected.Month, 1), "Tháng mặc định sai lúc nửa đêm: " + utc);
    }
    var dayReport = await Report(new() { From = tenth, To = tenth, Search = "TK1" }); var dayRow = dayReport.Rows.Single(row => row.ProductId == cardId);
    Assert((dayRow.Opening.Quantity, dayRow.Received.Quantity, dayRow.Issued.Quantity, dayRow.Adjusted.Quantity, dayRow.Closing.Quantity) == (35m, 0m, 7m, -2m, 26m), "Tồn đầu, nhập, xuất, điều chỉnh hoặc tồn cuối kỳ sai.");
    var beforeReport = await Report(new() { From = new(2026, 11, 1), To = tenth.AddDays(-1) }); var laterReport = await Report(new() { From = tenth.AddDays(1), To = vietnamToday.AddDays(1) });
    var fullDay = await Report(new() { From = tenth, To = tenth });
    Assert(beforeReport.Rows.Single(row => row.ProductId == cardId).Closing == dayRow.Opening && dayRow.Closing == laterReport.Rows.Single(row => row.ProductId == cardId).Opening
        && beforeReport.Totals.Closing == fullDay.Totals.Opening && fullDay.Totals.Closing == laterReport.Totals.Opening, "Tồn cuối kỳ trước không bằng tồn đầu kỳ sau.");
    Assert(laterReport.Totals.Closing == await Query(db => db.TonKhos.SumAsync(row => row.GiaTriTon)), "Giá trị cuối kỳ không khớp tổng giá trị tồn hiện tại.");
    Pass("Báo cáo: đúng kỳ mặc định (kể cả lúc nửa đêm), mốc ngày Việt Nam, các kỳ nối tiếp và tổng giá trị khớp tồn hiện tại");

    var allProducts = await Query(db => db.SanPhams.Select(row => row.Id).ToListAsync());
    foreach (var sample in new StockReportFilter[]
    {
        new() { From = new(2026, 11, 1), To = vietnamToday.AddDays(1), ShowEmpty = true }, new() { From = tenth, To = tenth, ShowEmpty = true },
        new() { From = tenth, To = vietnamToday.AddDays(1), WarehouseId = kho.Id, ShowEmpty = true }, new() { From = tenth, To = tenth, WarehouseId = countWarehouse.Id, ShowEmpty = true }
    })
    {
        var report = await Report(sample);
        Assert(report.Rows.Select(row => row.ProductId).Order().SequenceEqual(allProducts.Order()) && report.Mismatches.Count == 0, "Báo cáo thiếu/trùng sản phẩm hoặc báo lệch sai.");
        foreach (var row in report.Rows)
        {
            var card = (await Card(s => s.PageAsync(new() { ProductId = row.ProductId, WarehouseId = sample.WarehouseId, From = sample.From, To = sample.To }, default)))!.Summary;
            var issued = card.Issued + card.CancelledIssues;
            Assert(row.Opening == card.Opening && row.Received == card.Received + card.CancelledReceipts && row.Issued == new StockCardAmount(-issued.Quantity, -issued.Value)
                && row.Adjusted == card.CountUp + card.CountDown && row.Transferred == card.TransferIn + card.TransferOut && row.Closing == card.Closing, $"Báo cáo khác thẻ kho: {row.Code}.");
        }
        Assert(report.Totals == new StockReportTotals(report.Rows.Sum(row => row.Opening.Value), report.Rows.Sum(row => row.Received.Value), report.Rows.Sum(row => row.Issued.Value), report.Rows.Sum(row => row.Adjusted.Value), report.Rows.Sum(row => row.Transferred.Value), report.Rows.Sum(row => row.Closing.Value))
            && report.Totals.Closing == report.Totals.Opening + report.Totals.Received - report.Totals.Issued + report.Totals.Adjusted + report.Totals.Transferred, "Dòng tổng sai.");
    }
    Pass("Báo cáo: mọi sản phẩm khớp thẻ kho cả số lượng và giá trị ở 4 kỳ/kho khác nhau; dòng tổng cân đối");

    // Thừa 2 rồi thiếu 2: điều chỉnh ròng bằng 0 nhưng vẫn phải hiện. Dùng kho và danh mục riêng để bộ lọc không lẫn dữ liệu khác.
    var reportCategory = new DanhMuc { MaDanhMuc = "BC", TenDanhMuc = "Danh mục báo cáo" };
    var reportProducts = Enumerable.Range(1, 60).Select(i => new SanPham { MaSanPham = $"BC{i:00}", TenSanPham = i == 1 ? "<i>bù trừ</i>" : "Hàng báo cáo " + i, DanhMuc = reportCategory, DonViTinhId = unit.Id, Barcode = i == 2 ? "8939999000017" : null }).ToArray();
    await Db(async db => { db.AddRange(reportProducts); await db.SaveChangesAsync(); });
    var offset = reportProducts[0].Id;
    var offsetUp = await ReadyCount(offset, shelfA.Id, 2, add: true); Assert((await ApproveCount(offsetUp, admin.Id, (await CountLine(offsetUp, offset), 10, "Giá thử"))).Succeeded, "Không tạo được điều chỉnh tăng.");
    var offsetDown = await ReadyCount(offset, shelfA.Id, 0); Assert((await ApproveCount(offsetDown)).Succeeded, "Không tạo được điều chỉnh giảm.");
    var netZero = await Report(new() { CategoryId = reportCategory.Id });
    Assert(netZero.Rows.Single().ProductId == offset && netZero.Rows[0].Adjusted.Quantity == 0 && netZero.Category == "Danh mục báo cáo", "Ẩn sản phẩm có thay đổi bù trừ, hoặc hiện sản phẩm không phát sinh.");
    Assert((await Report(new() { CategoryId = reportCategory.Id, WarehouseId = kho.Id })).Rows.Count == 0 && (await Report(new() { CategoryId = reportCategory.Id, WarehouseId = countWarehouse.Id })).Rows.Count == 1, "Lọc kho sai.");
    Assert((await Report(new() { Search = "8939999000017", ShowEmpty = true })).Rows.Single().Code == "BC02" && (await Report(new() { Search = "bù trừ" })).Rows.Single().ProductId == offset, "Tìm theo barcode hoặc tên sai.");
    var firstPage = await Report(new() { CategoryId = reportCategory.Id, ShowEmpty = true }); var lastPage = await Report(new() { CategoryId = reportCategory.Id, ShowEmpty = true, Page = 99 });
    Assert(firstPage.Results.Items.Count == 50 && lastPage.Results.Page == 2 && lastPage.Results.Items.Count == 10 && firstPage.Results.Items.Concat(lastPage.Results.Items).Select(row => row.ProductId).Distinct().Count() == 60
        && firstPage.Totals == lastPage.Totals && firstPage.Rows.Count == 60, "Phân trang báo cáo sai hoặc dòng tổng thay đổi theo trang.");
    var reportPage = await a.PageAsync($"/Reports?categoryId={reportCategory.Id}&warehouseId={countWarehouse.Id}&from=2026-11-01&to=2027-12-31");
    Assert(!reportPage.Html.Contains("<i>bù trừ</i>") && WebUtility.HtmlDecode(reportPage.Html).Contains($"/StockCards?productId={offset}&warehouseId={countWarehouse.Id}&from=2026-11-01&to=2027-12-31"), "Báo cáo không HTML encode hoặc liên kết thẻ kho mất kỳ/kho.");
    Pass("Báo cáo: hiện thay đổi bù trừ về 0, đúng bộ lọc kho/danh mục/barcode/tên; phân trang không đổi tổng; liên kết thẻ kho giữ kỳ và kho");

    var exportQuery = $"categoryId={reportCategory.Id}&showEmpty=true&search=BC&from=2026-11-01&to=2027-12-31&page=2";
    var printed = await w.PageAsync("/Reports/Print?" + exportQuery);
    Assert(reportProducts.All(product => printed.Html.Contains(product.MaSanPham)) && !printed.Html.Contains("<i>bù trừ</i>") && printed.Html.Split("report-total").Length == 2 && WebUtility.HtmlDecode(printed.Html).Contains("Danh mục báo cáo"), "Bản in thiếu dòng, lặp dòng tổng, thiếu bộ lọc hoặc không HTML encode.");
    var stockBeforeTamper = await Query(db => db.TonKhos.Where(row => row.SanPhamId == offset).Select(row => row.SoLuong).SingleAsync());
    await Db(db => db.TonKhos.Where(row => row.SanPhamId == offset).ExecuteUpdateAsync(set => set.SetProperty(row => row.SoLuong, 77)));
    var warned = await Report(new() { From = new(2026, 11, 1), To = new(2026, 11, 2) });
    var warnedPages = new[] { (await a.PageAsync("/Reports")).Html, (await a.PageAsync("/Reports/Print")).Html };
    var reportFile = await w.GetAsync("/Reports/Export?" + exportQuery);
    await Db(db => db.TonKhos.Where(row => row.SanPhamId == offset).ExecuteUpdateAsync(set => set.SetProperty(row => row.SoLuong, stockBeforeTamper)));
    Assert(warned.Mismatches.Single().Id == offset && warned.Rows.All(row => row.ProductId != offset) && warnedPages[0].Contains("alert-danger") && WebUtility.HtmlDecode(warnedPages[1]).Contains("CẢNH BÁO"), "Không cảnh báo khi tồn bị sửa trực tiếp, kể cả khi sản phẩm không có trong kỳ.");
    Assert(reportFile.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType && reportFile.Content.Headers.ContentDisposition?.FileName?.Contains("nhap-xuat-ton-20261101-20271231") == true, "Không xuất được Excel báo cáo.");
    using (var zip = new System.IO.Compression.ZipArchive(await reportFile.Content.ReadAsStreamAsync()))
    {
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        var sheetRows = sheet.Descendants().Where(node => node.Name.LocalName == "row").ToList();
        // 1 tiêu đề + 60 sản phẩm + 1 tổng + kỳ, kho, danh mục, tìm kiếm, cảnh báo.
        Assert(sheetRows.Count == 67 && sheetRows.All(row => row.Elements().Count() == 20) && !sheet.Descendants().Any(node => node.Name.LocalName == "f")
            && sheetRows[61].Value.StartsWith("Tổng giá trị") && sheetRows[62].Value.Contains("01/11/2026 - 31/12/2027") && sheetRows[66].Value.Contains("CẢNH BÁO"), "Excel thiếu dòng (hoặc chỉ xuất một trang), lệch cột, thiếu bộ lọc/cảnh báo hoặc có công thức.");
    }
    Assert((await Report(new())).Mismatches.Count == 0, "Chưa trả lại tồn sau khi thử cảnh báo.");
    Pass("Báo cáo: bản in và Excel có đủ mọi trang, ghi rõ bộ lọc, không có công thức; cả ba nơi đều cảnh báo khi lịch sử lệch tồn");

    // ----- Quét mã trong phiếu -----
    var scanCategory = new DanhMuc { MaDanhMuc = "QM", TenDanhMuc = "Danh mục quét" };
    var scanGood = new SanPham { MaSanPham = "QM-01", TenSanPham = "<b>Hàng quét</b>", DanhMucId = category.Id, DonViTinhId = unit.Id, Barcode = "8930000000011" };
    var scanPlain = new SanPham { MaSanPham = "QM-02", TenSanPham = "Không có barcode", DanhMucId = category.Id, DonViTinhId = unit.Id };
    var scanOff = new SanPham { MaSanPham = "QM-03", TenSanPham = "Đã ngừng", DanhMucId = category.Id, DonViTinhId = unit.Id, Barcode = "8930000000035", DangHoatDong = false };
    var scanClash = new SanPham { MaSanPham = "QM-04", TenSanPham = "Barcode trùng mã khác", DanhMucId = category.Id, DonViTinhId = unit.Id, Barcode = "QM-02" };
    var scanOffCategory = new SanPham { MaSanPham = "QM-05", TenSanPham = "Danh mục ngừng", DanhMuc = scanCategory, DonViTinhId = unit.Id };
    await Db(async db => { db.AddRange(scanGood, scanPlain, scanOff, scanOffCategory); await db.SaveChangesAsync(); scanCategory.DangHoatDong = false; await db.SaveChangesAsync(); });
    var scanGuid = await Query(db => db.SanPhams.Where(row => row.Id == scanGood.Id).Select(row => row.MaQuet).SingleAsync());
    // Chuỗi QR lấy từ đúng hàm tạo tem, nên đổi nội dung tem mà quên phần quét thì kiểm thử sẽ báo lỗi.
    foreach (var code in new[] { "8930000000011", "QM-01", "qm-01", "  QM-01  ", LabelCodes.QrText(scanGuid), LabelCodes.QrText(scanGuid).ToLowerInvariant(), scanGuid.ToString() })
    { var scanned = await Run(s => s.ScanAsync(Kind.Receipt, code, default)); Assert(scanned.Ok && scanned.ProductId == scanGood.Id && scanned.Name.StartsWith("QM-01"), "Không nhận mã hợp lệ: " + code); }
    Assert((await Run(s => s.ScanAsync(Kind.Receipt, "QM-02", default))).ProductId == scanPlain.Id, "Sản phẩm chưa có barcode không tìm được bằng mã.");
    foreach (var code in new string?[] { null, "", "   ", "QM-0", "QM", "893000000001", "89300000000111", "QM-01'", "%", "QM_01", "QM－01", Guid.Empty.ToString("N"), Guid.NewGuid().ToString("N"), new string('9', 201) })
        Assert(!(await Run(s => s.ScanAsync(Kind.Receipt, code, default))).Ok, "Mã sai hoặc gần giống vẫn được chấp nhận: " + code);
    Assert((await Run(s => s.ScanAsync(Kind.Receipt, "KHÔNG-CÓ", default))).Message.Contains("Unikey"), "Không nhắc tắt bộ gõ tiếng Việt.");
    foreach (var code in new[] { "8930000000035", "QM-03", "QM-05" }) { var off = await Run(s => s.ScanAsync(Kind.Receipt, code, default)); Assert(!off.Ok && off.Message.Contains("ngừng sử dụng"), "Chọn sản phẩm/danh mục đã ngừng: " + code); }
    await Db(async db => { db.Add(scanClash); await db.SaveChangesAsync(); });
    var clash = await Run(s => s.ScanAsync(Kind.Receipt, "QM-02", default));
    await Db(db => db.SanPhams.Where(row => row.Id == scanClash.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.DangHoatDong, false)));
    var clashOff = await Run(s => s.ScanAsync(Kind.Receipt, "QM-02", default));
    Assert(!clash.Ok && !clashOff.Ok && clash.Message.Contains("QM-02, QM-04") && clashOff.Message.Contains("2 sản phẩm"), "Mã trùng hai sản phẩm (kể cả khi một sản phẩm đã ngừng) vẫn tự chọn.");
    Pass("Quét mã: nhận đúng barcode, QR từ hàm tạo tem và mã sản phẩm; từ chối mã gần giống, mã trùng và hàng đã ngừng");

    var scanCounts = await Query(async db => (await db.PhieuNhaps.CountAsync(), await db.PhieuXuats.CountAsync(), await db.LichSuKhos.CountAsync(), await db.NhatKyHoatDongs.CountAsync()));
    foreach (var path in new[] { "/Receipts/Scan?code=QM-01", "/Issues/Scan?code=QM-01" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Khách tra được mã."); Denied(await e.GetAsync(path));
        foreach (var session in new[] { a, w })
        {
            var json = await session.GetAsync(path); using var document = System.Text.Json.JsonDocument.Parse(await json.Content.ReadAsStringAsync());
            Assert(json.Content.Headers.ContentType?.MediaType == "application/json" && document.RootElement.GetProperty("ok").GetBoolean() && document.RootElement.GetProperty("productId").GetInt32() == scanGood.Id, "Kết quả quét sai: " + path);
        }
    }
    await Forbidden(() => Run(s => s.ScanAsync(Kind.Receipt, "QM-01", default), employee.Id));
    Assert(await Query(async db => (await db.PhieuNhaps.CountAsync(), await db.PhieuXuats.CountAsync(), await db.LichSuKhos.CountAsync(), await db.NhatKyHoatDongs.CountAsync())) == scanCounts, "Quét mã làm thay đổi dữ liệu.");
    var scanRequest = await ApprovedRequest(cardId, 5); Assert((await SaveLinked(scanRequest, cardId, 2)).Succeeded, "Không tạo được phiếu nháp để thử số còn lại.");
    foreach (var (session, path, marker) in new[] { (a, "/Receipts/Create", "data-scan-url=\"/Receipts/Scan\""), (a, "/Issues/Create", "data-scan-url=\"/Issues/Scan\""), (w, $"/Issues/FromRequest/{scanRequest}", $"data-request-product=\"{cardId}\" data-remaining=\"3\"") })
    { var html = (await session.PageAsync(path)).Html; Assert(html.Contains(marker) && html.Contains("document-scan.js") && !html.Contains("name=\"document-scan\""), "Form thiếu ô quét hoặc số còn được cấp: " + path); }
    Pass("Quét mã: chỉ Admin/Thủ kho dùng, không ghi dữ liệu; phiếu cấp phát có đúng số còn lại sau khi trừ phiếu nháp khác");

    // ----- 8. In & Quét Barcode/QR -----
    var iqGood = new SanPham { MaSanPham = "IQ-01", TenSanPham = "<i>Tem & quét</i>", DanhMucId = category.Id, DonViTinhId = unit.Id, Barcode = "8930000000097", KhoMacDinhId = kho.Id, ViTriMacDinhId = location2.Id, GiaNhap = 987654m };
    var iqOff = new SanPham { MaSanPham = "IQ-02", TenSanPham = "Tem đã ngừng", DanhMucId = category.Id, DonViTinhId = unit.Id, Barcode = "8930000000103", DangHoatDong = false };
    var iqShelf = new ViTriKho { MaViTri = "IQ-X", TenViTri = "Kệ sắp bỏ", KhoId = kho.Id };
    await Db(async db => { db.AddRange(iqGood, iqOff, iqShelf); await db.SaveChangesAsync(); });
    await Receive(iqGood.Id, 7); await Receive(iqGood.Id, 3, location2.Id); await Receive(iqGood.Id, 2, iqShelf.Id);
    await Db(db => db.ViTriKhos.Where(row => row.Id == iqShelf.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.DangHoatDong, false)));
    var iqGuid = await Query(db => db.SanPhams.Where(row => row.Id == iqGood.Id).Select(row => row.MaQuet).SingleAsync());
    var iqCounts = await Query(async db => (await db.PhieuNhaps.CountAsync(), await db.PhieuXuats.CountAsync(), await db.LichSuKhos.CountAsync(), await db.NhatKyHoatDongs.CountAsync()));
    foreach (var code in new[] { "8930000000097", "iq-01", "  IQ-01  ", LabelCodes.QrText(iqGuid), LabelCodes.QrText(iqGuid).ToLowerInvariant(), iqGuid.ToString() })
    {
        var iqFound = await Barcode(s => s.LookupAsync(code, default), keeperId, AppRoles.ThuKho);
        Assert(iqFound.Product?.Id == iqGood.Id && iqFound.Usable && iqFound.Message is null && iqFound.Product.Price is null, "Tra mã sai hoặc lộ giá: " + code);
        Assert(iqFound.Positions.Select(row => (row.LocationId, row.Quantity, row.LocationActive)).SequenceEqual(new[] { (location.Id, 7m, true), (location2.Id, 3m, true), (iqShelf.Id, 2m, false) }), "Tồn theo vị trí sai: " + code);
    }
    var iqClash = await Barcode(s => s.LookupAsync("QM-02", default));
    Assert(iqClash.Product is null && iqClash.Matches.Select(row => row.Code).SequenceEqual(new[] { "QM-02", "QM-04" }) && iqClash.Message!.Contains("2 sản phẩm"), "Mã trùng hai sản phẩm vẫn tự chọn.");
    var iqMissing = await Barcode(s => s.LookupAsync("KHÔNG-CÓ", default)); var iqLong = await Barcode(s => s.LookupAsync(new string('9', 201), default));
    Assert(iqMissing.Product is null && iqMissing.Message!.Contains("Unikey") && iqLong.Product is null && iqLong.Message!.Contains("quá dài") && (await Barcode(s => s.LookupAsync("   ", default))).Code is null, "Mã không có/quá dài/ô trống xử lý sai.");
    foreach (var code in new[] { "QM-0", "893000000009", "IQ_01", Guid.Empty.ToString("N") }) Assert((await Barcode(s => s.LookupAsync(code, default))).Product is null, "Mã gần giống vẫn ra sản phẩm: " + code);
    var iqOffLookup = await Barcode(s => s.LookupAsync("8930000000103", default)); var iqOffCategory = await Barcode(s => s.LookupAsync("QM-05", default));
    Assert(iqOffLookup.Product?.Id == iqOff.Id && !iqOffLookup.Usable && iqOffCategory.Product?.Id == scanOffCategory.Id && iqOffCategory.Product.Active && !iqOffCategory.Usable, "Sản phẩm/danh mục ngừng sử dụng phải hiện nhưng không lập phiếu được.");
    await Forbidden(() => Barcode(s => s.LookupAsync("IQ-01", default), employee.Id));
    await Forbidden(() => Barcode(s => s.LabelsAsync(new(), default), employee.Id));

    foreach (var path in new[] { "/Barcodes", "/Barcodes?code=IQ-01", "/Barcodes/Labels" })
    { Assert(Redirect(await anonymous.GetAsync(path)), "Khách mở được trang In & Quét: " + path); Denied(await e.GetAsync(path)); }
    foreach (var session in new[] { a, w })
    {
        var (page, html) = await session.PageAsync("/Barcodes?code=" + Uri.EscapeDataString(LabelCodes.QrText(iqGuid)));
        var text = WebUtility.HtmlDecode(html);
        Assert(page.StatusCode == HttpStatusCode.OK && !html.Contains("<i>Tem") && text.Contains("<i>Tem & quét</i>") && text.Contains("A — Kệ A") && text.Contains("B — Kệ B") && text.Contains("IQ-X — Kệ sắp bỏ")
            && html.Contains($"href=\"/Receipts/Create?productId={iqGood.Id}\"") && html.Contains($"href=\"/StockCards?productId={iqGood.Id}\"") && html.Contains($"href=\"/Products/Labels?ids={iqGood.Id}\"")
            && html.Contains($"href=\"/Issues/Create?productId={iqGood.Id}&amp;locationId={location.Id}\"") && html.Contains($"href=\"/Issues/Create?productId={iqGood.Id}&amp;locationId={location2.Id}\"")
            && !html.Contains($"locationId={iqShelf.Id}\"") && text.Contains("Vị trí hoặc kho đã ngừng sử dụng")
            && !text.Contains("987.654") && !text.Contains("987654") && html.Contains("autofocus") && html.Contains("barcodes.js") && !System.Text.RegularExpressions.Regex.IsMatch(html, "name=\"code\"[^>]*value=\"[^\"]+\""),
            "Trang tra mã thiếu thông tin/nút, lộ giá hoặc ô quét không trống.");
    }
    var iqOffHtml = (await a.PageAsync("/Barcodes?code=IQ-02")).Html; var iqClashHtml = (await a.PageAsync("/Barcodes?code=QM-02")).Html;
    Assert(WebUtility.HtmlDecode(iqOffHtml).Contains("Sản phẩm đã ngừng sử dụng") && !iqOffHtml.Contains("/Receipts/Create?") && !iqOffHtml.Contains("/Issues/Create?") && iqOffHtml.Contains($"/Products/Labels?ids={iqOff.Id}")
        && iqClashHtml.Contains($"href=\"/Products/Details/{scanPlain.Id}\"") && iqClashHtml.Contains($"href=\"/Products/Details/{scanClash.Id}\"") && !iqClashHtml.Contains("/Receipts/Create?"), "Trang tra mã hiện nút lập phiếu cho hàng ngừng/mã trùng.");
    foreach (var (path, marker) in new[] { ("/Barcodes", "Chưa quét mã nào"), ("/Barcodes?code=" + Uri.EscapeDataString("KHÔNG-CÓ"), "Unikey"), ("/Barcodes?code=" + new string('9', 201), "Mã quá dài") })
    { var (page, html) = await a.PageAsync(path); Assert(page.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(html).Contains(marker), "Trang tra mã báo sai: " + marker); }
    foreach (var (session, visible) in new[] { (a, true), (w, true), (e, false) })
    {
        var html = (await session.PageAsync("/")).Html;
        Assert(html.Contains("href=\"/Barcodes\"") == visible && !html.Contains("nav-unavailable"), "Menu 8. In & Quét hiện sai theo vai trò.");
    }
    Assert(await Query(async db => (await db.PhieuNhaps.CountAsync(), await db.PhieuXuats.CountAsync(), await db.LichSuKhos.CountAsync(), await db.NhatKyHoatDongs.CountAsync())) == iqCounts, "Tra mã làm thay đổi dữ liệu.");
    Pass("In & Quét: chỉ Admin/Thủ kho; tra đúng barcode, QR, mã sản phẩm; tồn theo vị trí, nút lập phiếu/thẻ kho/in tem; mã trùng, ngừng, sai báo rõ; không lộ giá, không ghi dữ liệu");

    var receiptStart = HttpSession.Form((await a.PageAsync($"/Receipts/Create?productId={iqGood.Id}")).Html);
    Assert(receiptStart["Lines[0].ProductId"] == $"{iqGood.Id}" && receiptStart["Lines[0].LocationId"] == $"{location2.Id}" && receiptStart["WarehouseId"] == $"{kho.Id}" && receiptStart["Lines[0].Quantity"] == "1", "Phiếu nhập không điền sẵn sản phẩm và vị trí mặc định.");
    var issuePath = $"/Issues/Create?productId={iqGood.Id}&locationId={location.Id}";
    var issueStart = HttpSession.Form((await w.PageAsync(issuePath)).Html);
    Assert(issueStart["Lines[0].ProductId"] == $"{iqGood.Id}" && issueStart["Lines[0].LocationId"] == $"{location.Id}" && issueStart["WarehouseId"] == $"{kho.Id}" && issueStart["Lines[0].Quantity"] == "1", "Phiếu xuất không điền sẵn vị trí đã chọn.");
    var otherStart = HttpSession.Form((await w.PageAsync($"/Issues/Create?productId={iqGood.Id}&locationId={otherLocation.Id}")).Html);
    Assert(otherStart["WarehouseId"] == $"{kho2.Id}" && otherStart["Lines[0].LocationId"] == $"{otherLocation.Id}", "Kho của phiếu không theo vị trí đã chọn.");
    foreach (var path in new[] { $"/Receipts/Create?productId={iqOff.Id}", "/Receipts/Create?productId=999999", $"/Issues/Create?productId={scanOffCategory.Id}&locationId={location.Id}", "/Issues/Create?productId=-5&locationId=-1" })
    {
        var (page, html) = await a.PageAsync(path); var form = HttpSession.Form(html);
        Assert(page.StatusCode == HttpStatusCode.OK && form["Lines[0].ProductId"] == "" && form["WarehouseId"] == "", "Điền sẵn sản phẩm không dùng được: " + path);
    }
    var shelfStart = HttpSession.Form((await a.PageAsync($"/Issues/Create?productId={iqGood.Id}&locationId={iqShelf.Id}")).Html);
    Assert(shelfStart["Lines[0].ProductId"] == $"{iqGood.Id}" && shelfStart["Lines[0].LocationId"] == "" && shelfStart["WarehouseId"] == "", "Điền sẵn vị trí đã ngừng sử dụng.");
    foreach (var path in new[] { "/Receipts/Create?productId=abc", "/Issues/Create?locationId=1x" }) Assert((await a.GetAsync(path)).StatusCode == HttpStatusCode.BadRequest, "Tham số sai không bị từ chối: " + path);
    Denied(await e.GetAsync($"/Receipts/Create?productId={iqGood.Id}"));
    Assert(await Query(async db => (await db.PhieuNhaps.CountAsync(), await db.PhieuXuats.CountAsync(), await db.LichSuKhos.CountAsync(), await db.NhatKyHoatDongs.CountAsync())) == iqCounts, "Mở phiếu điền sẵn làm thay đổi dữ liệu.");
    // Form điền sẵn vẫn là form bình thường: chọn bộ phận, sửa số lượng rồi lưu nháp.
    issueStart["PartnerId"] = $"{department.Id}"; issueStart["Lines[0].Quantity"] = "2";
    var iqSaved = await w.PostAsync("/Issues/Create", issueStart, formPath: issuePath);
    Assert(Redirect(iqSaved), "Không lưu được phiếu xuất điền sẵn.");
    var iqDraft = int.Parse(iqSaved.Headers.Location!.OriginalString.Split('/').Last());
    var iqLine = await Query(db => db.ChiTietPhieuXuats.Where(row => row.PhieuXuatId == iqDraft).Select(row => new { row.SanPhamId, row.ViTriKhoId, row.SoLuong }).SingleAsync());
    Assert(iqLine.SanPhamId == iqGood.Id && iqLine.ViTriKhoId == location.Id && iqLine.SoLuong == 2 && await Quantity(iqGood.Id) == 12, "Phiếu xuất điền sẵn lưu sai dòng hoặc đã trừ tồn.");
    var iqDraftVersion = await Version(Kind.Issue, iqDraft);
    Assert((await Run(s => s.CancelAsync(Kind.Issue, iqDraft, iqDraftVersion, default))).Succeeded, "Không hủy được phiếu nháp thử.");
    Pass("In & Quét: lập phiếu nhập/xuất điền sẵn sản phẩm, vị trí và kho; bỏ qua sản phẩm/vị trí ngừng hoặc không có; tham số sai bị từ chối; lưu nháp như form thường");

    var iqCategory = new DanhMuc { MaDanhMuc = "IQT", TenDanhMuc = "Tem hàng loạt" };
    var iqBatch = Enumerable.Range(1, 105).Select(i => new SanPham { MaSanPham = $"IQT-{i:000}", TenSanPham = i == 1 ? "<b>Tem</b> 001" : $"Tem hàng loạt {i:000}", DanhMuc = iqCategory, DonViTinhId = unit.Id, Barcode = i % 2 == 0 ? $"IQB{i:000}" : null, GiaNhap = 987654m }).ToList();
    await Db(async db => { db.AddRange(iqBatch); await db.SaveChangesAsync(); });
    async Task<List<int>> LabelIds(string query)
    {
        var (page, html) = await a.PageAsync("/Barcodes/Labels?" + query);
        Assert(page.StatusCode == HttpStatusCode.OK, "Không mở được trang in tem: " + query);
        return System.Text.RegularExpressions.Regex.Matches(html, "name=\"ids\" value=\"(\\d+)\"").Select(match => int.Parse(match.Groups[1].Value)).ToList();
    }
    var iqFirst = await LabelIds($"categoryId={iqCategory.Id}"); var iqSecond = await LabelIds($"categoryId={iqCategory.Id}&page=2");
    Assert(iqFirst.Count == 100 && iqSecond.Count == 5 && iqFirst.Concat(iqSecond).Order().SequenceEqual(iqBatch.Select(row => row.Id).Order()), "Chia trang 100 sản phẩm để in tem sai.");
    var (iqLabelPage, iqLabelHtml) = await w.PageAsync($"/Barcodes/Labels?categoryId={iqCategory.Id}");
    var iqLabelText = WebUtility.HtmlDecode(iqLabelHtml);
    var iqPrintTag = System.Text.RegularExpressions.Regex.Match(iqLabelHtml, "<form\\b[^>]*id=\"label-print\"[^>]*>").Value;
    Assert(iqLabelPage.StatusCode == HttpStatusCode.OK && iqPrintTag.Contains("action=\"/Products/Labels\"") && iqPrintTag.Contains("target=\"_blank\"") && iqPrintTag.Contains("method=\"get\"")
        && System.Text.RegularExpressions.Regex.Matches(iqLabelHtml, "name=\"ids\" value=\"\\d+\" checked").Count == 100 && iqLabelHtml.Contains("page=2")
        && iqLabelHtml.Contains("name=\"copies\"") && iqLabelHtml.Contains("name=\"size\"") && iqLabelHtml.Contains("name=\"code\"")
        && !iqLabelHtml.Contains("<b>Tem</b>") && iqLabelText.Contains("<b>Tem</b> 001") && iqLabelText.Contains("105 sản phẩm") && iqLabelText.Contains("Chưa có barcode, tem dùng mã sản phẩm")
        && !iqLabelText.Contains("987.654") && !iqLabelText.Contains("987654"), "Trang in tem thiếu form in, chưa chọn sẵn, lộ giá hoặc không mã hóa HTML.");
    var iqPrint = await a.GetAsync("/Products/Labels?" + string.Join("&", iqFirst.Select(id => "ids=" + id)) + "&size=Small&code=Both&copies=5");
    Assert(iqPrint.StatusCode == HttpStatusCode.OK, "Không in được cả trang 100 sản phẩm x 5 tem.");
    Assert((await LabelIds("search=IQT-10")).Count == 6 && (await LabelIds("search=IQB004")).SequenceEqual(new[] { iqBatch[3].Id }), "Tìm sản phẩm để in tem sai.");
    await Db(db => db.SanPhams.Where(row => row.Id == iqBatch[104].Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.DangHoatDong, false)));
    Assert((await LabelIds("search=IQT-10")).Count == 5 && (await LabelIds("search=IQT-10&inactive=true")).Count == 6, "Lọc sản phẩm ngừng sử dụng khi in tem sai.");
    Assert((await LabelIds($"categoryId={iqCategory.Id}&warehouseId={kho2.Id}")).Count == 0, "Lọc theo kho lấy cả sản phẩm không có hàng trong kho.");
    var iqOther = Draft(iqBatch[0].Id, 4, 10); iqOther.WarehouseId = kho2.Id; iqOther.Lines[0].LocationId = otherLocation.Id; await Confirm(Kind.Receipt, await Save(Kind.Receipt, iqOther));
    Assert((await LabelIds($"categoryId={iqCategory.Id}&warehouseId={kho2.Id}")).SequenceEqual(new[] { iqBatch[0].Id }), "Lọc theo kho sai.");
    var (iqEmpty, iqEmptyHtml) = await a.PageAsync("/Barcodes/Labels?search=KHONG-CO-SAN-PHAM-NAY");
    Assert(iqEmpty.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(iqEmptyHtml).Contains("Không có sản phẩm phù hợp"), "Không báo khi không có sản phẩm để in.");
    foreach (var query in new[] { "search=" + new string('x', 201), "categoryId=abc", "warehouseId=1x", "page=abc", "inactive=maybe" })
        Assert((await a.GetAsync("/Barcodes/Labels?" + query)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc in tem sai không bị từ chối: " + query);
    Assert((await a.GetAsync($"/Barcodes/Labels?categoryId={iqCategory.Id}&page=999")).StatusCode == HttpStatusCode.OK, "Trang vượt quá không về trang cuối.");
    await Db(db => db.ViTriKhos.Where(row => row.Id == iqShelf.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.DangHoatDong, true)));
    Pass("In & Quét: in tem hàng loạt theo tìm kiếm, danh mục, kho; chia trang 100 sản phẩm, chọn sẵn, mở đúng bản in; không lộ giá; bộ lọc sai bị từ chối");

    // ----- Nhật ký hoạt động -----
    foreach (var session in new[] { e, w }) Denied(await session.GetAsync("/AuditLogs"));
    Assert(Redirect(await anonymous.GetAsync("/AuditLogs")), "Khách xem được nhật ký.");
    foreach (var session in new[] { e, w }) Denied(await session.PostAsync("/AuditLogs/Export", [], formPath: "/Account/ChangePassword"));
    var logsBefore = await Query(db => db.NhatKyHoatDongs.CountAsync());
    Assert((await a.PostAsync("/AuditLogs/Export", [], antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Xuất nhật ký không cần mã chống giả mạo.");
    Assert((await a.GetAsync("/AuditLogs/Export")).StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, "Xuất nhật ký được bằng GET.");
    foreach (var path in new[] { "/AuditLogs/Delete/1", "/AuditLogs/Edit/1", "/AuditLogs/Clear" })
        Assert((await a.PostAsync(path, [], formPath: "/AuditLogs")).StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, "Có địa chỉ sửa/xóa nhật ký: " + path);
    var auditActions = typeof(QuanLyKhoKCN.Controllers.AuditLogsController).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly).Select(method => method.Name).Order();
    Assert(auditActions.SequenceEqual(["Export", "Index"]), "Trang nhật ký có thêm chức năng ngoài xem và xuất: " + string.Join(", ", auditActions));
    await Forbidden(() => Log(s => s.PageAsync(new(), default), manager.Id)); await Forbidden(() => Log(s => s.ExportAsync(new(), default), manager.Id));
    foreach (var query in new[] { "type=abc", "success=abc", "from=2026-11-12&to=2026-11-11", "from=abc", "selected=abc", "search=" + new string('a', 201), "actorId=" + new string('a', 129) })
        Assert((await a.GetAsync("/AuditLogs?" + query)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc nhật ký sai vẫn hợp lệ: " + query);
    foreach (var query in new[] { "from=0001-01-01&to=9999-12-31", "page=0", "page=999999", "selected=-1", "actorId=khong-co", "actorId=-", "search=%25", "search=%5C%22'" })
        Assert((await a.GetAsync("/AuditLogs?" + query)).StatusCode == HttpStatusCode.OK, "Giá trị biên làm lỗi nhật ký: " + query);
    Assert((await a.PageAsync("/")).Html.Contains("href=\"/AuditLogs\"") && !(await w.PageAsync("/")).Html.Contains("href=\"/AuditLogs\""), "Menu nhật ký sai quyền.");
    Assert(await Query(db => db.NhatKyHoatDongs.CountAsync()) == logsBefore, "Xem nhật ký hoặc yêu cầu bị từ chối làm thay đổi nhật ký.");
    Pass("Nhật ký: chỉ Admin xem/xuất, kiểm tra quyền thật; xuất cần POST và CSRF; không có địa chỉ sửa/xóa; bộ lọc sai và giá trị biên");

    // Tạo, sửa và đặt lại mật khẩu qua web thật rồi tìm mọi bí mật trong toàn bộ nhật ký.
    var secretLogin = "nhatky_" + Guid.NewGuid().ToString("N")[..8]; var secret1 = "Mk1!" + Guid.NewGuid().ToString("N") + "z"; var secret2 = "Mk2!" + Guid.NewGuid().ToString("N") + "z"; var wrongSecret = "Sai!" + Guid.NewGuid().ToString("N");
    Assert(Redirect(await a.PostAsync("/Users/Create", new() { ["UserName"] = secretLogin, ["HoTen"] = "Ngô Thị Ánh", ["Email"] = secretLogin + "@example.test", ["Role"] = AppRoles.NhanVien, ["Password"] = secret1, ["ConfirmPassword"] = secret1 })), "Không tạo được tài khoản thử.");
    var secretUser = await Query(db => db.Users.Where(row => row.UserName == secretLogin).Select(row => row.Id).SingleAsync());
    var editForm = HttpSession.Form((await a.PageAsync($"/Users/Edit/{secretUser}")).Html); editForm["Role"] = AppRoles.ThuKho; editForm["BoPhanId"] = department.Id.ToString(); editForm.Remove("__RequestVerificationToken");
    Assert(Redirect(await a.PostAsync($"/Users/Edit/{secretUser}", editForm)), "Không sửa được tài khoản thử.");
    var resetForm = HttpSession.Form((await a.PageAsync($"/Users/ResetPassword/{secretUser}")).Html); resetForm["Password"] = resetForm["ConfirmPassword"] = secret2; resetForm.Remove("__RequestVerificationToken");
    Assert(Redirect(await a.PostAsync($"/Users/ResetPassword/{secretUser}", resetForm)), "Không đặt lại được mật khẩu thử.");
    using (var attacker = new HttpSession(server.Address)) { await attacker.LoginAsync(secretLogin, wrongSecret); await attacker.LoginAsync("khong_ton_tai_" + secretLogin, wrongSecret); }
    var secrets = new List<string> { secret1, secret2, wrongSecret, admin.Password, manager.Password, employee.Password };
    foreach (var user in await Query(db => db.Users.AsNoTracking().ToListAsync())) secrets.AddRange(new[] { user.PasswordHash, user.SecurityStamp, user.ConcurrencyStamp }.OfType<string>());
    var allLogs = await Query(db => db.NhatKyHoatDongs.AsNoTracking().ToListAsync());
    Assert(!allLogs.Any(row => secrets.Any(secret => $"{row.DuLieuThayDoi}|{row.ThongDiep}|{row.KhoaDoiTuong}|{row.LoaiThaoTac}".Contains(secret, StringComparison.Ordinal))), "Nhật ký lưu mật khẩu, hash hoặc stamp.");
    // Giả lập một dòng ghi nhầm bí mật, kể cả khi lồng bên trong hoặc đổi kiểu chữ.
    await Db(async db => { db.Add(new NhatKyHoatDong { NguoiThucHienId = admin.Id, LoaiThaoTac = "ThuAnBiMat", LoaiDoiTuong = "SanPham", KhoaDoiTuong = scanGood.Id.ToString(), ThanhCong = true, ThongDiep = "<script>alert('nk')</script>",
        DuLieuThayDoi = """{"Before":{"password_hash":"BIMAT-A","MaSanPham":"Cũ"},"After":{"password_hash":"BIMAT-B","MaSanPham":"=1+1 <i>Mới</i>","Nested":{"accessToken":"BIMAT-C","Ten":"ổn"},"List":[{"matKhau":"BIMAT-D"}],"ConnectionString":["BIMAT-E"],"SecretKey":12345678}}""" }); await db.SaveChangesAsync(); });
    var hiddenPage = (await a.PageAsync("/AuditLogs?search=ThuAnBiMat")).Html; var hiddenText = WebUtility.HtmlDecode(hiddenPage);
    Assert(!hiddenText.Contains("BIMAT-") && !hiddenText.Contains("12345678") && !hiddenText.Contains("12.345.678") && hiddenText.Contains("[Đã ẩn]") && hiddenText.Contains("Ten: ổn") && !hiddenPage.Contains("<script>alert('nk')") && !hiddenPage.Contains("<i>Mới</i>"), "Trang nhật ký lộ trường nhạy cảm hoặc không HTML encode.");
    var resetPage = WebUtility.HtmlDecode((await a.PageAsync($"/AuditLogs?search={secretLogin}&type=TaiKhoan&success=true")).Html);
    Assert(resetPage.Contains("Đặt lại mật khẩu") && resetPage.Contains("Đã đặt lại mật khẩu"), "Không hiện được sự kiện đặt lại mật khẩu.");
    Pass("Nhật ký: không lưu mật khẩu/hash/stamp sau khi tạo, sửa, đặt lại và đăng nhập sai; trường nhạy cảm ghi nhầm vẫn bị ẩn, kể cả khi lồng nhau");

    var failures = (await Log(s => s.PageAsync(new() { Search = secretLogin, Success = false }, default))).Results.Items;
    Assert(failures.Count == 1 && failures[0].Unverified && failures[0].Actor == "Chưa xác thực" && failures[0].Login is null && failures[0].Code == secretLogin && failures[0].Ip is not null, "Đăng nhập sai bị quy cho chủ tài khoản, thiếu IP hoặc không tìm được.");
    Assert((await Log(s => s.PageAsync(new() { ActorId = secretUser }, default))).Results.TotalCount == 0, "Lọc theo người thực hiện gộp cả lần người khác thử mật khẩu.");
    var nobody = (await Log(s => s.PageAsync(new() { ActorId = AuditLogFilter.NoActor }, default))).Results.Items;
    Assert(nobody.Count > 0 && nobody.All(row => row.ActorId is null), "Không lọc được dòng không có tài khoản.");
    var roleChange = (await Log(s => s.PageAsync(new() { Search = "Cập nhật tài khoản" }, default))).Selected!;
    Assert(roleChange.Comparison && roleChange.Changes.Single(change => change.Field == "Vai trò") == new AuditChange("Vai trò", "Nhân viên", "Thủ kho", true)
        && roleChange.Changes.Single(change => change.Field == "Bộ phận") == new AuditChange("Bộ phận", "—", $"BP (#{department.Id})", true) && roleChange.Changes.Single(change => change.Field == "Họ tên") is { Changed: false, After: "Ngô Thị Ánh" }, "So sánh trước/sau của tài khoản sai.");
    // Phiếu tạo qua web thật phải có IP (trước đây bị thiếu).
    Assert(Redirect(await a.PostAsync("/Receipts/Create", Fields(scanGood.Id, 1, 1000))), "Không tạo được phiếu để thử nhật ký.");
    var receiptLog = (await Log(s => s.PageAsync(new() { Type = "PhieuNhap" }, default))).Selected!;
    Assert(receiptLog.Row.Ip is "127.0.0.1" or "::1" or "::ffff:127.0.0.1" && receiptLog.Row.Code!.StartsWith("PN-") && receiptLog.Changes.Any(change => change is { Field: "Kho", After: var text } && text == $"K1 (#{kho.Id})")
        && receiptLog.Changes.Any(change => change is { Field: "Nhà cung cấp / Bộ phận", After: var text } && text == $"NCC (#{supplier.Id})") && receiptLog.Changes.Any(change => change is { Field: "Trạng thái", After: "Nháp" }), "Phiếu thiếu IP, mã, kho, nhà cung cấp hoặc trạng thái dễ đọc.");
    foreach (var (path, formPath, data, type) in new[]
    {
        ("/SupplyRequests/Create", (string?)null, new Dictionary<string, string> { ["WarehouseId"] = kho.Id.ToString(), ["DepartmentId"] = department.Id.ToString(), ["Reason"] = "Thử IP", ["Lines[0].ProductId"] = scanGood.Id.ToString(), ["Lines[0].Quantity"] = "1" }, "YeuCauCapPhat"),
        ("/StockCounts/Create", null, new() { ["WarehouseId"] = kho.Id.ToString(), ["LocationIds"] = location2.Id.ToString(), ["Reason"] = "Thử IP" }, "KiemKe")
    })
    {
        Assert(Redirect(await w.PostAsync(path, data, formPath: formPath)), "Không tạo được dữ liệu để thử IP: " + path);
        Assert((await Log(s => s.PageAsync(new() { Type = type }, default))).Results.Items[0].Ip is not null, "Thiếu IP cho loại " + type);
    }
    Pass("Nhật ký: đăng nhập sai không quy cho chủ tài khoản; so sánh trước/sau dễ đọc; phiếu, cấp phát và kiểm kê đã có IP");

    // Tìm theo tên có dấu trong JSON dạng \uXXXX, tên thao tác, mã phiếu và IP; mọi liên kết phải mở được.
    var encodedLog = allLogs.Single(row => row.LoaiThaoTac == "TaoTaiKhoan");
    Assert(!encodedLog.DuLieuThayDoi!.Contains("Ánh") && (await Log(s => s.PageAsync(new() { Search = "Thị Ánh", Type = "TaiKhoan" }, default))).Results.Items.Any(row => row.Id == encodedLog.Id), "Không tìm được chữ có dấu dạng \\uXXXX.");
    foreach (var (search, expected) in new[] { (receiptLog.Row.Code!, receiptLog.Row.Id), ("tạo tài khoản", encodedLog.Id) })
        Assert((await Log(s => s.PageAsync(new() { Search = search }, default))).Results.Items.Any(row => row.Id == expected), "Không tìm được: " + search);
    Assert((await Log(s => s.PageAsync(new() { Search = receiptLog.Row.Ip }, default))).Results.TotalCount > 0 && (await Log(s => s.PageAsync(new() { Search = "khong-the-co-chuoi-nay" }, default))).Results.TotalCount == 0, "Tìm theo IP hoặc chuỗi không tồn tại sai.");
    var linkedTypes = new HashSet<string>();
    foreach (var type in AuditCatalog.Types)
    {
        var typedPage = await Log(s => s.PageAsync(new() { Type = type }, default));
        Assert(typedPage.Results.Items.All(row => row.Type == type), "Lọc loại sai: " + type);
        if (typedPage.Results.Items.FirstOrDefault(row => row.Code is not null) is not { } sample || AuditCatalog.Link(type) is not { } link) continue;
        var url = $"/{link.Controller}/{link.Action}/{sample.Key}" + (link.Kind is null ? "" : "?kind=" + link.Kind);
        Assert((await a.GetAsync(url)).StatusCode == HttpStatusCode.OK && (await a.PageAsync($"/AuditLogs?type={type}&selected={sample.Id}")).Html.Contains($"href=\"{url}\""), "Liên kết từ nhật ký sai: " + url);
        linkedTypes.Add(type);
    }
    Assert(linkedTypes.IsSupersetOf(["PhieuNhap", "PhieuXuat", "KiemKe", "YeuCauCapPhat", "SanPham", "TaiKhoan"]), "Chưa thử đủ liên kết: " + string.Join(", ", linkedTypes));
    // Danh mục và nhà cung cấp không được tạo qua web trong bộ này nên thử trực tiếp địa chỉ.
    foreach (var (type, key) in new[] { ("NhaCungCap", supplier.Id), ("Categories", category.Id), ("Units", unit.Id), ("Warehouses", kho.Id), ("Locations", location.Id), ("Departments", department.Id) })
    { var link = AuditCatalog.Link(type)!.Value; Assert((await a.GetAsync($"/{link.Controller}/{link.Action}/{key}" + (link.Kind is null ? "" : "?kind=" + link.Kind))).StatusCode == HttpStatusCode.OK, "Liên kết danh mục sai: " + type); }
    // Ranh giới ngày Việt Nam, thứ tự khi trùng thời điểm và phân trang.
    var boundary = new[] { "2025-03-09T16:59:59.999Z", "2025-03-09T17:00:00Z", "2025-03-10T16:59:59.999Z", "2025-03-10T17:00:00Z" };
    await Db(async db => { db.AddRange(boundary.Select(at => new NhatKyHoatDong { ThoiGian = DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), LoaiThaoTac = "MocNgay", LoaiDoiTuong = "SanPham", KhoaDoiTuong = "999999", ThanhCong = true })); await db.SaveChangesAsync(); });
    var marchTenth = (await Log(s => s.PageAsync(new() { From = new(2025, 3, 10), To = new(2025, 3, 10) }, default))).Results.Items;
    Assert(marchTenth.Count == 2 && marchTenth[0].At > marchTenth[1].At && marchTenth.All(row => row.Code is null && row.ObjectText == "#999999"), "Mốc ngày, thứ tự hoặc đối tượng không tồn tại sai.");
    var logPage1 = (await Log(s => s.PageAsync(new(), default))).Results; var logPage2 = (await Log(s => s.PageAsync(new() { Page = 2 }, default))).Results;
    Assert(logPage1.Items.Count == 20 && logPage2.Items.Count == 20 && !logPage1.Items.Select(row => row.Id).Intersect(logPage2.Items.Select(row => row.Id)).Any() && logPage1.Items.Concat(logPage2.Items).Select(row => row.At).SequenceEqual(logPage1.Items.Concat(logPage2.Items).Select(row => row.At).OrderDescending()), "Phân trang nhật ký sai.");
    var logStats = (await Log(s => s.PageAsync(new(), default))).Stats;
    Assert(logStats.FailedLogins >= 2 && logStats.FailedToday >= 2 && logStats.Today > logStats.FailedToday && logStats.ActorsToday >= 2, "Số liệu tổng hợp nhật ký sai.");
    Pass("Nhật ký: tìm được chữ có dấu, tên thao tác, mã phiếu và IP; mọi loại liên kết mở được; đúng mốc ngày, thứ tự và phân trang");

    var beforeExport = await Query(db => db.NhatKyHoatDongs.CountAsync());
    var logFile = await a.PostAsync("/AuditLogs/Export", new() { ["Search"] = "ThuAnBiMat", ["Type"] = "SanPham", ["Success"] = "true", ["From"] = "", ["To"] = "", ["ActorId"] = "" }, formPath: "/AuditLogs");
    Assert(logFile.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType, "Không xuất được nhật ký.");
    using (var zip = new System.IO.Compression.ZipArchive(await logFile.Content.ReadAsStreamAsync()))
    {
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        var sheetRows = sheet.Descendants().Where(node => node.Name.LocalName == "row").ToList();
        Assert(sheetRows.Count == 2 && sheetRows.All(row => row.Elements().Count() == 11) && !sheet.Descendants().Any(node => node.Name.LocalName == "f") && !sheet.Root!.Value.Contains("BIMAT-") && !sheet.Root.Value.Contains("12345678") && sheet.Root.Value.Contains("[Đã ẩn]") && sheet.Root.Value.Contains("Cũ → =1+1"), "Excel nhật ký sai bộ lọc, lộ bí mật, có công thức hoặc thiếu thay đổi.");
    }
    var exportLog = (await Log(s => s.PageAsync(new() { Type = AuditCatalog.Log }, default))).Selected!;
    Assert(await Query(db => db.NhatKyHoatDongs.CountAsync()) == beforeExport + 1 && exportLog.Row.ActorId == admin.Id && exportLog.Row.Ip is not null && exportLog.Row.ActionLabel == "Xuất nhật ký"
        && exportLog.Changes.Any(change => change is { Field: "Tìm kiếm", After: "ThuAnBiMat" }) && exportLog.Changes.Any(change => change is { Field: "Số dòng", After: "1" }), "Xuất nhật ký không ghi đúng một dòng kèm người, IP, bộ lọc và số dòng.");
    // Đúng 10.000 dòng (mỗi dòng một khóa khác nhau) xuất được; 10.001 dòng thì không xuất và không ghi nhật ký.
    await Db(db => db.Database.ExecuteSqlRawAsync("INSERT dbo.NhatKyHoatDong (ThoiGian, LoaiThaoTac, LoaiDoiTuong, KhoaDoiTuong, ThanhCong) SELECT '2024-01-01', N'GioiHan', N'SanPham', CONVERT(nvarchar(20), 1000000 + value), 1 FROM GENERATE_SERIES(1, 10000)"));
    var limitFilter = new AuditLogFilter { Search = "GioiHan" };
    Assert(await Log(s => s.ExportAsync(limitFilter, default)) is { TooMany: false, Rows.Count: AuditLogService.MaxExportRows }, "Không xuất được đúng giới hạn.");
    await Db(async db => { db.Add(new NhatKyHoatDong { LoaiThaoTac = "GioiHan", LoaiDoiTuong = "SanPham", ThanhCong = true }); await db.SaveChangesAsync(); });
    beforeExport = await Query(db => db.NhatKyHoatDongs.CountAsync());
    // Lần xuất trước có từ khóa "GioiHan" trong dữ liệu nên cũng khớp; kết quả chắc chắn vượt giới hạn.
    var tooMany = await a.PostAsync("/AuditLogs/Export", new() { ["Search"] = "GioiHan" }, formPath: "/AuditLogs");
    Assert(Redirect(tooMany) && tooMany.Headers.Location!.OriginalString.Contains("GioiHan", StringComparison.Ordinal) && await Query(db => db.NhatKyHoatDongs.CountAsync()) == beforeExport, "Vượt giới hạn vẫn xuất/ghi nhật ký hoặc mất bộ lọc.");
    // Không ghi được nhật ký thì không được trả dữ liệu xuất.
    await using (var scope = host.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>(); accessor.HttpContext = Context(admin.Id, AppRoles.Admin);
        await using var faultDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(database.ConnectionString).AddInterceptors(new FailEverySave()).Options);
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, new UserAccessService(faultDb, TimeProvider.System, accessor, scope.ServiceProvider.GetRequiredService<ILogger<UserAccessService>>()), scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
        var blocked = false;
        try { await new AuditLogService(faultDb, ops, TimeProvider.System).ExportAsync(new() { Search = "ThuAnBiMat" }, default); } catch (InjectedFailure) { blocked = true; }
        Assert(blocked && await Query(db => db.NhatKyHoatDongs.CountAsync()) == beforeExport, "Vẫn xuất khi không ghi được nhật ký.");
    }
    Pass("Nhật ký: Excel đúng bộ lọc và ẩn bí mật; mỗi lần xuất ghi một dòng; đúng giới hạn 10.000; không ghi được nhật ký thì không xuất");

    // ----- Trạng thái sao lưu trên Tổng quan -----
    var backupNow = DateTimeOffset.Parse("2026-12-03T10:00:00+07:00", System.Globalization.CultureInfo.InvariantCulture);
    string BackupJson(bool ok, string? success) => $$"""{"ok":{{(ok ? "true" : "false")}},"lastAttempt":"2026-12-03T09:00:00+07:00","lastSuccess":{{(success is null ? "null" : $"\"{success}\"")}},"message":"<b>Không thấy ổ E:\\</b>","folder":null}""";
    Assert(BackupStatusService.Evaluate(BackupJson(true, "2026-12-02T22:00:00+07:00"), backupNow).State == BackupState.Ok
        && BackupStatusService.Evaluate(BackupJson(true, "2026-12-01T09:59:00+07:00"), backupNow).State == BackupState.Overdue
        && BackupStatusService.Evaluate(BackupJson(false, "2026-12-02T22:00:00+07:00"), backupNow).State == BackupState.Failed
        && BackupStatusService.Evaluate(BackupJson(true, null), backupNow).State == BackupState.Overdue
        && BackupStatusService.Evaluate("{không phải json", backupNow).State == BackupState.Unreadable
        && BackupStatusService.Evaluate("[]", backupNow).State == BackupState.Unreadable, "Đánh giá trạng thái sao lưu sai.");
    // Máy chủ thử đọc tệp trạng thái ở thư mục tạm (Backup__StatusFile), không đụng App_Data thật.
    foreach (var (json, expected) in new[] { ((string?)null, "Missing"), (BackupJson(false, null), "Failed"), (BackupJson(true, DateTimeOffset.Now.AddHours(-3).ToString("o")), "Ok"), (BackupJson(true, DateTimeOffset.Now.AddDays(-3).ToString("o")), "Overdue") })
    {
        if (json is null) File.Delete(backupStatusFile); else File.WriteAllText(backupStatusFile, json);
        var adminHome = (await a.PageAsync("/")).Html;
        Assert(adminHome.Contains($"data-backup-state=\"{expected}\""), "Tổng quan không hiện đúng trạng thái sao lưu: " + expected);
        if (expected == "Failed") Assert(!adminHome.Contains("<b>Không thấy") && WebUtility.HtmlDecode(adminHome).Contains("<b>Không thấy ổ E:"), "Thông báo lỗi sao lưu không được HTML encode.");
        Assert(!(await w.PageAsync("/")).Html.Contains("data-backup-state") && !(await e.PageAsync("/")).Html.Contains("data-backup-state"), "Thủ kho/Nhân viên thấy trạng thái sao lưu.");
    }
    File.Delete(backupStatusFile);
    Pass("Sao lưu: Tổng quan của Admin cảnh báo khi chưa có, bị lỗi hoặc quá 2 ngày; chỉ Admin thấy; thông báo được HTML encode");

    // ----- Nhập dữ liệu từ Excel -----
    var importWarehouse = new Kho { MaKho = "NX", TenKho = "Kho nhập Excel" };
    var importWarehouse2 = new Kho { MaKho = "NY", TenKho = "Kho nhập Excel 2" };
    var importShelf = new ViTriKho { MaViTri = "N1", TenViTri = "Kệ N1", Kho = importWarehouse };
    var importShelf2 = new ViTriKho { MaViTri = "N2", TenViTri = "Kệ N2", Kho = importWarehouse };
    var closedShelf = new ViTriKho { MaViTri = "N9", TenViTri = "Kệ đã đóng", Kho = importWarehouse, DangHoatDong = false };
    var importShelf3 = new ViTriKho { MaViTri = "M1", TenViTri = "Kệ M1", Kho = importWarehouse2 };
    var closedUnit = new DonViTinh { MaDonViTinh = "THUNGCU", TenDonViTinh = "Thùng cũ", DangHoatDong = false };
    await Db(async db => { db.AddRange(importWarehouse, importWarehouse2, importShelf, importShelf2, closedShelf, importShelf3, closedUnit); await db.SaveChangesAsync(); });
    async Task<string> ImportState() => string.Join("/", await Query(db => db.SanPhams.CountAsync()), await Query(db => db.DanhMucs.CountAsync()), await Query(db => db.DonViTinhs.CountAsync()),
        await Query(db => db.NhaCungCaps.CountAsync()), await Query(db => db.PhieuNhaps.CountAsync()), await Query(db => db.TonKhos.CountAsync()), await Query(db => db.LichSuKhos.CountAsync()), await Query(db => db.NhatKyHoatDongs.CountAsync()));
    Task<HttpResponseMessage> Upload(HttpSession session, byte[] data, string name = "du-lieu.xlsx") => session.UploadAsync("/DataImports/Preview", "file", name, data, "/DataImports");
    async Task<string> UploadPage(byte[] data, string name = "du-lieu.xlsx")
    {
        var uploaded = await Upload(a, data, name);
        Assert(uploaded.StatusCode == HttpStatusCode.OK, "Trang kiểm tra tệp lỗi: " + uploaded.StatusCode);
        return WebUtility.HtmlDecode(await uploaded.Content.ReadAsStringAsync());
    }
    bool HasIssue(string page, string sheet, int row, string text) => ImportFiles.Issues(page).Any(issue => issue.Sheet == sheet && issue.Row == row.ToString() && issue.Message.Contains(text, StringComparison.Ordinal));

    // Quyền: chỉ Admin; Thủ kho và Nhân viên bị từ chối cả trang, tệp mẫu và gửi tệp.
    foreach (var path in new[] { "/DataImports", "/DataImports/Template" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Khách vào được " + path);
        Denied(await w.GetAsync(path)); Denied(await e.GetAsync(path));
    }
    var stateBefore = await ImportState();
    Denied(await w.UploadAsync("/DataImports/Preview", "file", "a.xlsx", ImportFiles.Excel(("SanPham", [ImportFiles.ProductHeaders, ["Z-1", "Tên", "Cái", "DM"]])), "/Account/ChangePassword"));
    Denied(await w.PostAsync("/DataImports/Confirm", new() { ["token"] = Guid.NewGuid().ToString() }, formPath: "/Account/ChangePassword"));
    Assert((await a.PostAsync("/DataImports/Confirm", new() { ["token"] = Guid.NewGuid().ToString() }, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Xác nhận nhập không cần CSRF.");
    var template = await a.GetAsync("/DataImports/Template");
    Assert(template.StatusCode == HttpStatusCode.OK && template.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType, "Không tải được tệp mẫu.");
    Dictionary<string, List<XlsxRow>> templateSheets;
    using (var templateStream = new MemoryStream(await template.Content.ReadAsByteArrayAsync()))
        templateSheets = XlsxReader.Read(templateStream, ["HuongDan", "SanPham", "TonDauKy", "MaHienCo"], 10000);
    Assert(templateSheets.Count == 4 && templateSheets["SanPham"].Single().Cells.Values.Select(cell => cell.Text).SequenceEqual(ImportFiles.ProductHeaders)
        && templateSheets["TonDauKy"].Single().Cells.Values.Select(cell => cell.Text).SequenceEqual(ImportFiles.OpeningHeaders), "Tiêu đề tệp mẫu sai.");
    var codeRows = templateSheets["MaHienCo"].Select(row => (row[0]?.Text, row[1]?.Text, row[3]?.Text)).ToList();
    Assert(codeRows.Contains(("Kho", "NX", null)) && codeRows.Contains(("Vị trí", "N1", "NX")) && !codeRows.Any(row => row.Item2 == "N9") && !codeRows.Any(row => row.Item2 == "THUNGCU")
        && codeRows.Contains(("Nhà cung cấp", "NCC", null)), "Trang MaHienCo thiếu mã đang dùng hoặc có mã đã ngừng.");
    Assert(await ImportState() == stateBefore, "Tải mẫu hoặc request bị từ chối làm đổi dữ liệu.");
    Pass("Nhập Excel: chỉ Admin; CSRF; tệp mẫu đúng tiêu đề và chỉ liệt kê mã đang dùng");

    // Tệp nhiều lỗi: báo đúng dòng/cột, không ghi gì và không cho xác nhận.
    var badImport = ImportFiles.Excel(
        ("SanPham", [ImportFiles.ProductHeaders,
            ["X-001", "Ống nhựa", "Cái", "Vật tư thử", null, "#15000"],
            ["x-001", "Trùng mã (khác hoa thường)", "Cái", "DM"],
            ["X-003", null, "Cái", "DM"],
            ["X-004", "Đơn vị ngừng", "Thùng cũ", "DM"],
            ["X-005", "NCC sai", "Cái", "DM", "KHONGCO"],
            ["X-006", "Số mơ hồ", "Cái", "DM", null, "1.500"],
            ["X-007", "Tối đa nhỏ hơn tối thiểu", "Cái", "DM", null, null, "#10", "#5"],
            ["X-008", "Barcode sai", "Cái", "DM", null, null, null, null, null, null, null, null, "SAI MA!"],
            ["X-009", "Giá âm", "Cái", "DM", null, "#-1"],
            ["X-010", "Giá chữ", "Cái", "DM", null, "mười nghìn"],
            ["X-011", "Barcode trùng", "Cái", "DM", null, null, null, null, null, null, null, null, "BC-9"],
            ["X-012", "Barcode trùng 2", "Cái", "DM", null, null, null, null, null, null, null, null, "bc-9"]]),
        ("TonDauKy", [ImportFiles.OpeningHeaders,
            ["X-001", "NX", "N1", "#10", "#15000"],
            ["X-001", "nx", "n1", "#1", "#1"],
            [products[0].MaSanPham, "K1", "A", "#5", "#100"],
            ["KHONG", "NX", "N1", "#1", "#1"],
            ["X-001", "NX", "N9", "#1", "#1"],
            ["X-001", "ZZ", "N1", "#1", "#1"],
            ["X-001", "NX", "N2", "#0", "#1"],
            ["X-001", "NY", "M1", "#1.0001", "#1"],
            ["X-001", "NY", "M1", null, "#1"]]));
    var importHtml = await UploadPage(badImport);
    Assert(HasIssue(importHtml, "SanPham", 3, "bị lặp (đã có ở dòng 2)") && HasIssue(importHtml, "SanPham", 4, "tên sản phẩm") && HasIssue(importHtml, "SanPham", 5, "Thùng cũ")
        && HasIssue(importHtml, "SanPham", 6, "KHONGCO") && HasIssue(importHtml, "SanPham", 7, "1.500") && HasIssue(importHtml, "SanPham", 8, "tối đa")
        && HasIssue(importHtml, "SanPham", 9, "Barcode chỉ gồm") && HasIssue(importHtml, "SanPham", 10, "số âm") && HasIssue(importHtml, "SanPham", 11, "không phải là số")
        && HasIssue(importHtml, "SanPham", 13, "bị lặp (đã có ở dòng 12)"), "Thiếu lỗi trang SanPham: " + string.Join(" | ", ImportFiles.Issues(importHtml)));
    Assert(HasIssue(importHtml, "TonDauKy", 3, "bị lặp") && HasIssue(importHtml, "TonDauKy", 4, "đã có tồn hoặc phiếu") && HasIssue(importHtml, "TonDauKy", 5, "Không có sản phẩm mã KHONG")
        && HasIssue(importHtml, "TonDauKy", 6, "ngừng sử dụng") && HasIssue(importHtml, "TonDauKy", 7, "Không có kho mã ZZ") && HasIssue(importHtml, "TonDauKy", 8, "lớn hơn 0")
        && HasIssue(importHtml, "TonDauKy", 9, "3 chữ số thập phân") && HasIssue(importHtml, "TonDauKy", 10, "Thiếu số lượng"), "Thiếu lỗi trang TonDauKy: " + string.Join(" | ", ImportFiles.Issues(importHtml)));
    Assert(!ImportFiles.Issues(importHtml).Any(issue => issue.Row is "2" && issue.Sheet == "SanPham") && ImportFiles.Issues(importHtml).Single(issue => issue.Sheet == "SanPham" && issue.Row == "6").Column == "Mã nhà cung cấp", "Báo lỗi sai dòng/cột.");
    Assert(ImportFiles.Token(importHtml) is null && await ImportState() == stateBefore, "Tệp lỗi vẫn cho xác nhận hoặc đã ghi dữ liệu.");
    Pass("Nhập Excel: tệp lỗi báo đúng dòng/cột (trùng mã, thiếu tên, đơn vị/vị trí ngừng, số mơ hồ, âm, sai barcode, tồn đã có...) và không ghi gì");

    // Tệp đúng như Excel thật: chuỗi dùng chung, chữ nhiều định dạng, số nhị phân 12.500000000000002, cột TonDauKy đổi thứ tự.
    var good = ImportFiles.Excel(
        ("HuongDan", [["Bỏ qua trang này"]]),
        ("SanPham", [ImportFiles.ProductHeaders,
            ["X-101", "Ống nhựa |PVC 21", "cái", "Văn phòng phẩm", "NCC", "15.000,5", "#2", "10", "5", "Bình Minh", null, "Ø21", null, "Ống nước"],
            ["X-102", "Băng keo", "Cuộn", "dm", null, null, null, null, null, null, null, null, "BK-102"],
            [products[1].MaSanPham, "Tên mới không được ghi đè", "Cái", "DM"],
            ["X-103", "Băng keo trong", " cuộn ", "Văn  phòng phẩm"]]),
        ("TonDauKy", [["Số lượng", "Mã sản phẩm", "Mã vị trí", "Mã kho", "Đơn giá"],
            ["#12.500000000000002", "X-101", "N1", "NX", "#15000.5"],
            ["#3", "X-102", "N2", "NX", "0"],
            ["#4", products[1].MaSanPham, "N1", "NX", "200"],
            ["#2", "x-101", "m1", "ny", "15000,5"]]));
    importHtml = await UploadPage(good, "ton-dau-ky.xlsx");
    var importToken = ImportFiles.Token(importHtml);
    Assert(importToken is not null && ImportFiles.Issues(importHtml).Count == 0, "Tệp đúng bị báo lỗi: " + string.Join(" | ", ImportFiles.Issues(importHtml)));
    Assert(importHtml.Contains("Ống nhựa PVC 21") && !importHtml.Contains("PHIENAM") && importHtml.Contains("VAN-PHONG-PHAM") && importHtml.Contains("CUON") && importHtml.Contains(products[1].MaSanPham)
        && importHtml.Contains("NX — Kho nhập Excel") && importHtml.Contains("NY — Kho nhập Excel 2"), "Tóm tắt kiểm tra sai.");
    Assert(await ImportState() == stateBefore, "Bước kiểm tra đã ghi dữ liệu.");
    // Token chỉ dùng được bởi người đã tải lên (Admin khác không dùng được, cũng không làm mất token).
    var otherAdmin = await Identity(AppRoles.Admin);
    using (var otherAdminSession = new HttpSession(server.Address))
    {
        Assert(Redirect(await otherAdminSession.LoginAsync(otherAdmin.Login, otherAdmin.Password)), "Admin thứ hai không đăng nhập được.");
        stateBefore = await ImportState(); // Đăng nhập ghi một dòng nhật ký.
        var stolen = await otherAdminSession.PostAsync("/DataImports/Confirm", new() { ["token"] = importToken! }, formPath: "/DataImports");
        Assert(Redirect(stolen) && stolen.Headers.Location!.OriginalString.EndsWith("/DataImports", StringComparison.Ordinal) && await ImportState() == stateBefore,
            "Admin khác dùng được tệp của người khác: " + stolen.StatusCode + " " + stolen.Headers.Location + " " + stateBefore + " → " + await ImportState());
    }
    var adminId = admin.Id;
    // Gửi đúng form Xác nhận trên trang kết quả như trình duyệt: địa chỉ action và mọi ô ẩn lấy từ chính form đó.
    var confirmForm = System.Text.RegularExpressions.Regex.Match(importHtml, "<form\\b(?<attributes>[^>]*)>(?<body>(?:(?!</form>).)*name=\"token\"(?:(?!</form>).)*)</form>", System.Text.RegularExpressions.RegexOptions.Singleline);
    Assert(confirmForm.Success, "Trang kết quả không có form Xác nhận.");
    // Nút Xác nhận phải ở đầu trang (trước các thẻ tóm tắt), kèm lời nhắc chưa ghi gì; trước đây nằm cuối trang nên người dùng tưởng đã nhập xong.
    Assert(importHtml.IndexOf("name=\"token\"", StringComparison.Ordinal) < importHtml.IndexOf("class=\"supply-cards\"", StringComparison.Ordinal) && importHtml.Contains("CHƯA ghi gì vào hệ thống"), "Nút Xác nhận không nằm ở đầu trang.");
    var confirmAction = System.Text.RegularExpressions.Regex.Match(confirmForm.Groups["attributes"].Value, "action=\"([^\"]*)\"").Groups[1].Value;
    var confirmFields = HttpSession.Form(confirmForm.Value);
    Console.WriteLine($"     (form Xác nhận: action=\"{confirmAction}\", các ô: {string.Join(", ", confirmFields.Keys)})");
    Assert(confirmAction == "/DataImports/Confirm" && confirmFields.ContainsKey("__RequestVerificationToken") && confirmFields["token"] == importToken, "Form Xác nhận thiếu action, mã chống giả mạo hoặc token.");
    var confirmed = await a.Client.PostAsync(confirmAction, new FormUrlEncodedContent(confirmFields));
    var confirmedHtml = WebUtility.HtmlDecode(await confirmed.Content.ReadAsStringAsync());
    Assert(Redirect(confirmed) && confirmed.Headers.Location!.OriginalString.Contains("/DataImports/Done", StringComparison.Ordinal),
        "Xác nhận nhập thất bại: " + confirmed.StatusCode + " " + string.Join(" | ", ImportFiles.Issues(confirmedHtml)) + " " + ImportFiles.Summary(confirmedHtml));
    Assert((await a.GetAsync(confirmed.Headers.Location!.OriginalString)).StatusCode == HttpStatusCode.OK, "Trang hoàn tất lỗi.");
    await Db(async db =>
    {
        var x101 = await db.SanPhams.Include(row => row.DanhMuc).Include(row => row.DonViTinh).SingleAsync(row => row.MaSanPham == "X-101");
        Assert(x101 is { TenSanPham: "Ống nhựa PVC 21", GiaNhap: 15000.5m, TonKhoToiThieu: 2m, TonKhoToiDa: 10m, DiemDatHangLai: 5m, HangSanXuat: "Bình Minh", QuyCach: "Ø21", MoTa: "Ống nước", DangHoatDong: true }
            && x101.DanhMuc.MaDanhMuc == "VAN-PHONG-PHAM" && x101.DanhMuc.TenDanhMuc == "Văn phòng phẩm" && x101.DonViTinh.MaDonViTinh == "DVT" && x101.NhaCungCapId == supplier.Id, "Sản phẩm X-101 ghi sai.");
        var x102 = await db.SanPhams.Include(row => row.DanhMuc).Include(row => row.DonViTinh).SingleAsync(row => row.MaSanPham == "X-102");
        var x103 = await db.SanPhams.SingleAsync(row => row.MaSanPham == "X-103");
        Assert(x102.DonViTinh is { MaDonViTinh: "CUON", TenDonViTinh: "Cuộn" } && x102.DanhMuc.MaDanhMuc == "DM" && x102.Barcode == "BK-102" && x103.DonViTinhId == x102.DonViTinhId && x103.DanhMucId == x101.DanhMucId, "Đơn vị/danh mục mới bị tạo trùng hoặc sai.");
        Assert(await db.SanPhams.Where(row => row.Id == products[1].Id).Select(row => row.TenSanPham).SingleAsync() == products[1].TenSanPham, "Ghi đè sản phẩm đã có.");
        var openingSupplier = await db.NhaCungCaps.SingleAsync(row => row.MaNhaCungCap == DataImportService.OpeningSupplierCode);
        Assert(!openingSupplier.DangHoatDong, "Nhà cung cấp tồn đầu kỳ đang hoạt động.");
        var openingReceipts = await db.PhieuNhaps.Include(row => row.ChiTiets).Where(row => row.NhaCungCapId == openingSupplier.Id).ToListAsync();
        Assert(openingReceipts.Count == 2 && openingReceipts.All(row => row.TrangThai == TrangThaiChungTu.DaXacNhan && row.NguoiTaoId == adminId && row.NguoiXacNhanId == adminId && row.NgayXacNhan != null && row.GhiChu!.Contains("ton-dau-ky.xlsx"))
            && openingReceipts.Single(row => row.KhoId == importWarehouse.Id).ChiTiets.Count == 3 && openingReceipts.Single(row => row.KhoId == importWarehouse2.Id).ChiTiets.Count == 1, "Phiếu nhập tồn đầu kỳ sai.");
        var stock = await db.TonKhos.AsNoTracking().SingleAsync(row => row.SanPhamId == x101.Id && row.ViTriKhoId == importShelf.Id);
        Assert(stock is { SoLuong: 12.5m, DonGiaBinhQuan: 15000.5m, GiaTriTon: 187506.25m }, "Tồn X-101 sai: " + stock.SoLuong + " " + stock.DonGiaBinhQuan + " " + stock.GiaTriTon);
        var history = await db.LichSuKhos.AsNoTracking().SingleAsync(row => row.SanPhamId == x101.Id && row.ViTriKhoId == importShelf.Id);
        Assert(history is { LoaiBienDong: LoaiBienDongKho.NhapKho, SoLuongTruoc: 0, SoLuongBienDong: 12.5m, SoLuongSau: 12.5m, GiaTriTonTruoc: 0, GiaTriTonSau: 187506.25m, ChiTietPhieuNhapId: not null } && history.NguoiThucHienId == adminId, "Lịch sử kho tồn đầu kỳ sai.");
        Assert(await db.TonKhos.AnyAsync(row => row.SanPhamId == products[1].Id && row.ViTriKhoId == importShelf.Id && row.SoLuong == 4 && row.DonGiaBinhQuan == 200)
            && await db.TonKhos.AnyAsync(row => row.SanPhamId == x102.Id && row.SoLuong == 3 && row.DonGiaBinhQuan == 0)
            && await db.TonKhos.AnyAsync(row => row.SanPhamId == x101.Id && row.ViTriKhoId == importShelf3.Id && row.SoLuong == 2), "Tồn các dòng khác sai.");
        var audits = await db.NhatKyHoatDongs.AsNoTracking().Where(row => row.NguoiThucHienId == adminId).ToListAsync();
        var summary = audits.Single(row => row.LoaiDoiTuong == AuditCatalog.Import);
        Assert(summary.LoaiThaoTac == AuditCatalog.ImportExcel && summary.DuLieuThayDoi!.Contains("\"SanPhamMoi\":3") && summary.DuLieuThayDoi.Contains("\"DongTonDauKy\":4") && summary.DuLieuThayDoi.Contains("ton-dau-ky.xlsx")
            && audits.Count(row => row.LoaiThaoTac == AuditCatalog.OpeningStock && row.LoaiDoiTuong == "PhieuNhap") == 2
            && audits.Count(row => row.LoaiDoiTuong == "SanPham" && row.LoaiThaoTac == "ThemMoi" && row.DuLieuThayDoi!.Contains("Nhập Excel")) == 3
            && audits.Count(row => row.LoaiDoiTuong == nameof(CatalogKind.Categories) && row.LoaiThaoTac == "ThemMoi") == 1
            && audits.Count(row => row.LoaiDoiTuong == nameof(CatalogKind.Units) && row.LoaiThaoTac == "ThemMoi") == 1
            && audits.Count(row => row.LoaiDoiTuong == "NhaCungCap") == 1, "Nhật ký nhập Excel thiếu hoặc sai.");
    });
    var afterImport = await ImportState();
    // Dùng lại token sau khi nhập: không ghi lần hai.
    var reused = await a.PostAsync("/DataImports/Confirm", new() { ["token"] = importToken! }, formPath: "/DataImports");
    Assert(Redirect(reused) && reused.Headers.Location!.OriginalString.EndsWith("/DataImports", StringComparison.Ordinal) && await ImportState() == afterImport, "Token dùng lại được.");
    // Tải lại đúng tệp đó: sản phẩm đã có thì giữ nguyên, tồn đầu kỳ bị chặn vì đã có tồn/phiếu.
    importHtml = await UploadPage(good, "ton-dau-ky.xlsx");
    Assert(ImportFiles.Token(importHtml) is null && Enumerable.Range(2, 4).All(row => HasIssue(importHtml, "TonDauKy", row, "đã có tồn hoặc phiếu")) && !ImportFiles.Issues(importHtml).Any(issue => issue.Sheet == "SanPham"), "Nhập lại cùng tệp không bị chặn đúng.");
    importHtml = await UploadPage(ImportFiles.Excel(("SanPham", [ImportFiles.ProductHeaders, ["X-101", "Đã có", "Cái", "DM"]])));
    Assert(ImportFiles.Token(importHtml) is null && importHtml.Contains("Không có gì để nhập") && await ImportState() == afterImport, "Tệp không có gì mới vẫn cho nhập.");
    // Thẻ kho đọc được tồn đầu kỳ như phiếu nhập thường.
    var openingReport = await Report(new StockReportFilter { WarehouseId = importWarehouse.Id });
    Assert(openingReport.Mismatches.Count == 0 && openingReport.Totals.Closing == 187506.25m + 800m, "Báo cáo sau nhập Excel sai: " + openingReport.Totals.Closing);
    Pass("Nhập Excel: tệp như Excel thật được kiểm tra, xác nhận ghi đúng sản phẩm/danh mục/đơn vị/phiếu/tồn/lịch sử/nhật ký; token chỉ chủ dùng một lần; nhập lại bị chặn");

    // Tệp hỏng, độc hại hoặc quá lớn: chỉ báo lỗi, máy chủ vẫn chạy, không ghi gì.
    importHtml = await UploadPage(System.Text.Encoding.UTF8.GetBytes("Mã,Tên\nA,B"), "du-lieu.csv");
    Assert(importHtml.Contains("Chỉ nhận tệp Excel .xlsx"), "Nhận tệp .csv.");
    importHtml = await UploadPage(System.Text.Encoding.UTF8.GetBytes("không phải zip"));
    Assert(importHtml.Contains("không phải Excel .xlsx hợp lệ"), "Không báo tệp hỏng.");
    importHtml = await UploadPage(ImportFiles.Package(["SanPham"], [("xl/worksheets/sheet1.xml", "<?xml version=\"1.0\"?><worksheet/>")],
        "<?xml version=\"1.0\"?><!DOCTYPE lol [<!ENTITY lol \"lol\"><!ENTITY lol2 \"&lol;&lol;&lol;&lol;\">]><workbook>&lol2;</workbook>"));
    Assert(importHtml.Contains("không phải Excel .xlsx hợp lệ") && !importHtml.Contains("lollol"), "DTD/entity không bị chặn.");
    var bomb = ImportFiles.Bomb();
    Assert(bomb.Length < DataImportService.MaxFileBytes, "Tệp bom quá lớn để thử.");
    importHtml = await UploadPage(bomb);
    Assert(importHtml.Contains("quá lớn sau khi giải nén"), "Không chặn zip bomb.");
    importHtml = await UploadPage(ImportFiles.Excel(("SanPham", [ImportFiles.ProductHeaders, .. Enumerable.Range(1, DataImportService.MaxDataRows + 1).Select(i => new string?[] { "R-" + i, "Tên " + i, "Cái", "DM" })])));
    Assert(importHtml.Contains("quá 5.000 dòng"), "Không chặn quá 5.000 dòng.");
    importHtml = await UploadPage(new byte[DataImportService.MaxFileBytes + 1]);
    Assert(importHtml.Contains("lớn hơn 5 MB"), "Không chặn tệp lớn hơn 5 MB.");
    // Request quá giới hạn: máy chủ trả 413/400 hoặc đóng kết nối trước khi nhận hết (phía gửi thấy lỗi mạng). Cả hai đều là bị chặn.
    HttpStatusCode? hugeStatus;
    try { hugeStatus = (await Upload(a, new byte[8 * 1024 * 1024])).StatusCode; } catch (HttpRequestException) { hugeStatus = null; }
    Assert(hugeStatus is null or HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest, "Request quá lớn không bị chặn: " + hugeStatus);
    importHtml = await UploadPage(ImportFiles.Excel(("SanPham", [["Mã", "Tên"], ["A", "B"]])));
    Assert(importHtml.Contains("Thiếu cột: Đơn vị tính, Danh mục") || importHtml.Contains("Thiếu cột: Mã sản phẩm"), "Không báo thiếu cột.");
    importHtml = await UploadPage(ImportFiles.Excel(("Trang1", [["A"]])));
    Assert(importHtml.Contains("Không thấy trang"), "Không báo thiếu trang.");
    Assert((await a.GetAsync("/DataImports")).StatusCode == HttpStatusCode.OK && await ImportState() == afterImport, "Tệp độc hại làm hỏng máy chủ hoặc ghi dữ liệu.");
    Pass("Nhập Excel: chặn .csv, tệp hỏng, DTD, zip bomb, quá 5.000 dòng, quá 5 MB, thiếu cột/trang");

    // Tệp lớn nhất cho phép: 5.000 sản phẩm mới + 5.000 dòng tồn đầu kỳ, kiểm tra và ghi trong thời gian chấp nhận được.
    var bigShelf = new ViTriKho { MaViTri = "BIG", TenViTri = "Kệ lớn", Kho = importWarehouse2 };
    await Db(async db => { db.Attach(importWarehouse2); db.Add(bigShelf); await db.SaveChangesAsync(); });
    var bigFile = ImportFiles.Excel(
        ("SanPham", [ImportFiles.ProductHeaders, .. Enumerable.Range(1, DataImportService.MaxDataRows).Select(i => new string?[] { $"L-{i:0000}", "Hàng lớn " + i, "Cái", "DM", null, "#" + (1000 + i) })]),
        ("TonDauKy", [ImportFiles.OpeningHeaders, .. Enumerable.Range(1, DataImportService.MaxDataRows).Select(i => new string?[] { $"L-{i:0000}", "NY", "BIG", "#" + (i % 7 + 1), "#" + (1000 + i) })]));
    // Phiên riêng của cùng Admin, chờ tới 2 phút: ghi 25.000 dòng mất khoảng 15 giây và dao động theo tải máy.
    using var slowAdmin = new HttpSession(server.Address, TimeSpan.FromMinutes(2));
    Assert(Redirect(await slowAdmin.LoginAsync(admin.Login, admin.Password)), "Không đăng nhập được phiên Admin chờ lâu.");
    var bigWatch = System.Diagnostics.Stopwatch.StartNew();
    var bigUpload = await slowAdmin.UploadAsync("/DataImports/Preview", "file", "lon.xlsx", bigFile, "/DataImports");
    importHtml = WebUtility.HtmlDecode(await bigUpload.Content.ReadAsStringAsync());
    var bigPreview = bigWatch.Elapsed;
    var bigToken = ImportFiles.Token(importHtml);
    Assert(bigToken is not null, "Tệp 5.000 dòng bị lỗi: " + string.Join(" | ", ImportFiles.Issues(importHtml).Take(5)));
    bigWatch.Restart();
    var bigConfirm = await slowAdmin.PostAsync("/DataImports/Confirm", new() { ["token"] = bigToken! }, formPath: "/DataImports");
    var bigWrite = bigWatch.Elapsed;
    Assert(Redirect(bigConfirm) && bigConfirm.Headers.Location!.OriginalString.Contains("/DataImports/Done", StringComparison.Ordinal), "Không nhập được tệp 5.000 dòng.");
    Assert(await Query(db => db.TonKhos.CountAsync(row => row.ViTriKhoId == bigShelf.Id)) == DataImportService.MaxDataRows
        && await Query(db => db.LichSuKhos.CountAsync(row => row.ViTriKhoId == bigShelf.Id)) == DataImportService.MaxDataRows, "Tệp lớn ghi thiếu tồn/lịch sử.");
    Console.WriteLine($"     (5.000 + 5.000 dòng: kiểm tra {bigPreview.TotalSeconds:0.0} giây, xác nhận {bigWrite.TotalSeconds:0.0} giây)");
    // Ngưỡng rộng: chỉ bắt lỗi chậm bất thường (ví dụ thuật toán bình phương), không đo hiệu năng chính xác.
    Assert(bigPreview < TimeSpan.FromSeconds(20) && bigWrite < TimeSpan.FromSeconds(60), "Tệp lớn xử lý quá chậm.");
    Pass("Nhập Excel: tệp tối đa 5.000 sản phẩm + 5.000 dòng tồn đầu kỳ kiểm tra và ghi đủ trong thời gian cho phép");

    // Đọc số và tạo mã: các trường hợp biên.
    decimal? Parse(XlsxCell cell, int digits = 15, int scale = 3) { string? error = null; var value = DataImportService.ParseNumber(cell, digits, scale, message => error = message); return error is null ? value : -1; }
    XlsxCell T(string text) => new(text, null);
    Assert(Parse(T("1.234,5")) == 1234.5m && Parse(T("1234,5")) == 1234.5m && Parse(T("1234")) == 1234 && Parse(T("1.5")) == 1.5m && Parse(T("1.25")) == 1.25m
        && Parse(T("1.2345"), 14, 4) == 1.2345m && Parse(T("1.000.000")) == 1000000 && Parse(T("1.000.000 ₫")) == 1000000 && Parse(T("15.000")) == -1 && Parse(T("1.500")) == -1 && Parse(T("1,000.5")) == -1
        && Parse(T("abc")) == -1 && Parse(T("-1")) == -1 && Parse(T("1,2345")) == -1 && Parse(new XlsxCell("100000000000000", 100000000000000m), 14, 4) == -1
        && Parse(new XlsxCell("99999999999999.9999", 99999999999999.9999m), 14, 4) == 99999999999999.9999m && Parse(new XlsxCell(null, null)) is null, "Đọc số sai.");
    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "VAN-PHONG-PHAM" };
    Assert(DataImportService.NewCode("Văn phòng phẩm", "DM", used) == "VAN-PHONG-PHAM-2" && DataImportService.NewCode("Đồng hồ đo", "DM", used) == "DONG-HO-DO"
        && DataImportService.NewCode("###", "DVT", used) == "DVT" && DataImportService.NewCode(new string('a', 60), "DM", used).Length == 40, "Tạo mã từ tên sai.");
    var clock = new MovingClock(DateTimeOffset.UtcNow);
    var uploads = new ImportUploadStore(clock);
    var kept = uploads.Add("owner", [1, 2, 3], "a.xlsx");
    Assert(uploads.Get(kept, "other") is null && uploads.Get(kept, "owner") is { FileName: "a.xlsx" }, "Kho tạm cho người khác dùng tệp.");
    clock.Now += ImportUploadStore.Lifetime + TimeSpan.FromSeconds(1);
    Assert(uploads.Get(kept, "owner") is null, "Tệp tạm không hết hạn sau 30 phút.");
    var tokens = Enumerable.Range(0, 25).Select(i => uploads.Add("owner", [], i + ".xlsx")).ToList();
    Assert(tokens.Count(token => uploads.Get(token, "owner") is not null) == 20 && uploads.Get(tokens[^1], "owner") is not null, "Kho tạm không giới hạn 20 tệp.");
    Pass("Nhập Excel: đọc số kiểu Việt Nam, chặn số mơ hồ/âm/quá lớn; tạo mã không dấu không trùng; tệp tạm theo người, hết hạn 30 phút, tối đa 20");







    // ----- Hủy phiếu đã xác nhận (chỉ Admin) và chuyển kho. Dùng kho/sản phẩm riêng để không phụ thuộc các phần trên. -----
    var ckCategory = new DanhMuc { MaDanhMuc = "CK", TenDanhMuc = "Chuyển kho thử" };
    var ckUnit = new DonViTinh { MaDonViTinh = "CKDV", TenDonViTinh = "Hộp" };
    var ckFrom = new Kho { MaKho = "CK1", TenKho = "Kho chuyển đi" }; var ckTo = new Kho { MaKho = "CK2", TenKho = "Kho chuyển đến" };
    var ckShelf = new ViTriKho { MaViTri = "CA1", TenViTri = "Kệ CA1", Kho = ckFrom }; var ckShelf2 = new ViTriKho { MaViTri = "CA2", TenViTri = "Kệ CA2", Kho = ckFrom };
    var ckShelf3 = new ViTriKho { MaViTri = "CA3", TenViTri = "Kệ CA3", Kho = ckFrom };
    var ckTarget = new ViTriKho { MaViTri = "CB1", TenViTri = "Kệ CB1", Kho = ckTo }; var ckTarget2 = new ViTriKho { MaViTri = "CB2", TenViTri = "Kệ CB2", Kho = ckTo };
    var ckSupplier = new NhaCungCap { MaNhaCungCap = "NCC-CK", TenNhaCungCap = "Nhà cung cấp chuyển kho" };
    var ckDepartment = new BoPhan { MaBoPhan = "BP-CK", TenBoPhan = "Bộ phận chuyển kho" };
    var ckItem = new SanPham { MaSanPham = "VT-CK", TenSanPham = "Vật tư chuyển kho", DanhMuc = ckCategory, DonViTinh = ckUnit };
    await Db(async db => { db.AddRange(ckCategory, ckUnit, ckFrom, ckTo, ckShelf, ckShelf2, ckShelf3, ckTarget, ckTarget2, ckSupplier, ckDepartment, ckItem); await db.SaveChangesAsync(); });
    async Task<int> Posted(Kind kind, int shelf, decimal quantity, decimal price, int? warehouse = null)
    {
        var model = new WarehouseDocumentEdit { WarehouseId = warehouse ?? ckFrom.Id, PartnerId = kind == Kind.Receipt ? ckSupplier.Id : ckDepartment.Id, Notes = "Ghi chú gốc",
            Lines = [new() { ProductId = ckItem.Id, LocationId = shelf, Quantity = quantity, Price = price }] };
        var id = await Save(kind, model); await Confirm(kind, id); return id;
    }
    async Task<CatalogResult> CancelPosted(Kind kind, int id, string? reason, string? userId = null, string role = AppRoles.Admin)
    { var version = await Version(kind, id); return await Run(s => s.CancelConfirmedAsync(kind, id, version, reason, default), userId, role); }
    Task<TonKho> Shelf(int shelf) => Query(db => db.TonKhos.AsNoTracking().SingleAsync(row => row.SanPhamId == ckItem.Id && row.ViTriKhoId == shelf));
    Task<int> HistoryCount() => Query(db => db.LichSuKhos.CountAsync(row => row.SanPhamId == ckItem.Id));

    var firstReceipt = await Posted(Kind.Receipt, ckShelf.Id, 10, 100);
    var wrongReceipt = await Posted(Kind.Receipt, ckShelf.Id, 10, 200);
    var shelfState = await Shelf(ckShelf.Id);
    Assert(shelfState.SoLuong == 20 && shelfState.DonGiaBinhQuan == 150, "Fixture hủy phiếu sai.");
    var wrongVersion = await Version(Kind.Receipt, wrongReceipt);
    Denied(await w.PostAsync($"/Receipts/CancelConfirmed/{wrongReceipt}", new() { ["rowVersion"] = wrongVersion, ["reason"] = "Thủ kho thử" }, formPath: $"/Receipts/Details/{wrongReceipt}"));
    Denied(await e.PostAsync($"/Receipts/CancelConfirmed/{wrongReceipt}", new() { ["rowVersion"] = wrongVersion, ["reason"] = "Nhân viên thử" }, formPath: "/Account/ChangePassword"));
    await Forbidden(() => CancelPosted(Kind.Receipt, wrongReceipt, "Thủ kho thử", keeperId, AppRoles.ThuKho));
    Assert(!(await CancelPosted(Kind.Receipt, wrongReceipt, "   ")).Succeeded && !(await CancelPosted(Kind.Receipt, wrongReceipt, new string('x', 501))).Succeeded, "Hủy được khi thiếu lý do hoặc lý do quá dài.");
    Assert((await Run(s => s.CancelConfirmedAsync(Kind.Receipt, wrongReceipt, "AAAAAAAAAAA=", "Bản cũ", default))).Conflict, "Hủy bằng phiên bản cũ.");
    var keeperPage = (await w.PageAsync($"/Receipts/Details/{wrongReceipt}")).Html;
    var adminPage = (await a.PageAsync($"/Receipts/Details/{wrongReceipt}")).Html;
    Assert(!keeperPage.Contains("CancelConfirmed") && adminPage.Contains($"/Receipts/CancelConfirmed/{wrongReceipt}") && adminPage.Contains("name=\"reason\""), "Nút hủy phiếu đã xác nhận hiện sai vai trò.");
    Assert(await HistoryCount() == 2 && (await Shelf(ckShelf.Id)).SoLuong == 20 && await Query(db => db.PhieuNhaps.Where(row => row.Id == wrongReceipt).Select(row => row.TrangThai).SingleAsync()) == TrangThaiChungTu.DaXacNhan, "Lần hủy bị từ chối vẫn đổi dữ liệu.");
    Pass("Hủy phiếu đã xác nhận: chỉ Admin (Thủ kho/Nhân viên bị chặn cả URL lẫn service, không thấy nút); bắt buộc lý do ≤ 500 ký tự; chống bản cũ");

    var response2 = await a.PostAsync($"/Receipts/CancelConfirmed/{wrongReceipt}", new() { ["rowVersion"] = wrongVersion, ["reason"] = "Nhập sai giá, đúng là 100" }, formPath: $"/Receipts/Details/{wrongReceipt}");
    Assert(Redirect(response2), "Admin không hủy được phiếu nhập đã xác nhận.");
    shelfState = await Shelf(ckShelf.Id);
    Assert(shelfState.SoLuong == 10 && shelfState.DonGiaBinhQuan == 100 && shelfState.GiaTriTon == 1000, "Hủy phiếu nhập không trả tồn/giá vốn về như trước.");
    var cancelledReceipt = await Query(db => db.PhieuNhaps.AsNoTracking().SingleAsync(row => row.Id == wrongReceipt));
    Assert(cancelledReceipt.TrangThai == TrangThaiChungTu.DaHuySauXacNhan && cancelledReceipt.NguoiHuyId == actor && cancelledReceipt.NgayHuy.HasValue && cancelledReceipt.LyDoHuy == "Nhập sai giá, đúng là 100", "Không lưu người/thời điểm/lý do hủy.");
    var cancelHistory = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == ckItem.Id).OrderBy(row => row.Id).ToListAsync());
    Assert(cancelHistory.Count == 3 && cancelHistory[2].LoaiBienDong == LoaiBienDongKho.HuyNhapKho && cancelHistory[2].SoLuongBienDong == -10 && cancelHistory[2].GiaTriTonSau == 1000
        && cancelHistory[2].LyDo!.Contains(cancelledReceipt.MaPhieuNhap) && cancelHistory[2].LyDo!.Contains("Nhập sai giá"), "Lịch sử hủy phiếu nhập sai.");
    Assert((await CancelPosted(Kind.Receipt, wrongReceipt, "Bấm lặp")).Succeeded && await HistoryCount() == 3 && (await Shelf(ckShelf.Id)).SoLuong == 10, "Hủy lặp trả tồn lần nữa.");
    Assert(!(await Run(s => s.ConfirmAsync(Kind.Receipt, wrongReceipt, null, default))).Succeeded && (await Shelf(ckShelf.Id)).SoLuong == 10, "Xác nhận lại được phiếu đã hủy.");
    var cancelledPage = WebUtility.HtmlDecode((await a.PageAsync($"/Receipts/Details/{wrongReceipt}")).Html);
    var cancelledPrint = WebUtility.HtmlDecode((await a.PageAsync($"/Receipts/Print/{wrongReceipt}")).Html);
    Assert(cancelledPage.Contains("Đã hủy sau xác nhận") && cancelledPage.Contains("Nhập sai giá, đúng là 100") && cancelledPage.Contains($"copyFrom={wrongReceipt}") && !cancelledPage.Contains("CancelConfirmed")
        && cancelledPrint.Contains("ĐÃ HỦY SAU XÁC NHẬN"), "Trang/bản in phiếu đã hủy thiếu trạng thái, lý do hoặc nút tạo lại.");
    var listed = await Query(db => db.PhieuNhaps.CountAsync());
    var copyPage = await a.PageAsync($"/Receipts/Create?copyFrom={wrongReceipt}");
    var copyForm = HttpSession.Form(copyPage.Html);
    Assert(copyPage.Response.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(copyPage.Html).Contains("Lập lại từ phiếu") && copyForm["WarehouseId"] == ckFrom.Id.ToString() && copyForm["PartnerId"] == ckSupplier.Id.ToString()
        && copyForm["Lines[0].ProductId"] == ckItem.Id.ToString() && copyForm["Lines[0].LocationId"] == ckShelf.Id.ToString() && copyForm["Lines[0].Quantity"] == "10" && copyForm["Lines[0].Price"] == "200", "Tạo lại phiếu không điền sẵn đúng dữ liệu.");
    copyForm["Lines[0].Price"] = "100";
    Assert(Redirect(await a.PostAsync("/Receipts/Create", copyForm, formPath: $"/Receipts/Create?copyFrom={wrongReceipt}")) && await Query(db => db.PhieuNhaps.CountAsync()) == listed + 1
        && await Query(db => db.PhieuNhaps.OrderByDescending(row => row.Id).Select(row => row.TrangThai).FirstAsync()) == TrangThaiChungTu.Nhap && (await Shelf(ckShelf.Id)).SoLuong == 10, "Lưu phiếu tạo lại không thành phiếu nháp mới.");
    Assert((await a.GetAsync($"/Receipts/Create?copyFrom={int.MaxValue}")).StatusCode == HttpStatusCode.NotFound, "Tạo lại từ phiếu không tồn tại.");
    Pass("Hủy phiếu nhập đã xác nhận: trả đúng tồn, giá vốn, ghi lịch sử loại riêng, lưu lý do; hủy lặp không tác động; trang và bản in ghi rõ; Tạo lại phiếu điền sẵn và lưu thành nháp");

    var ckIssue = await Posted(Kind.Issue, ckShelf.Id, 6, 0);
    var cancelBlocked = await CancelPosted(Kind.Receipt, firstReceipt, "Muốn hủy khi hàng đã xuất");
    Assert(!cancelBlocked.Succeeded && cancelBlocked.Errors.Any(error => error.Contains("vị trí CA1")) && (await Shelf(ckShelf.Id)).SoLuong == 4
        && await Query(db => db.PhieuNhaps.Where(row => row.Id == firstReceipt).Select(row => row.TrangThai).SingleAsync()) == TrangThaiChungTu.DaXacNhan, "Hủy được phiếu nhập khi hàng đã xuất bớt.");
    Assert((await CancelPosted(Kind.Issue, ckIssue, "Xuất nhầm bộ phận")).Succeeded, "Không hủy được phiếu xuất.");
    shelfState = await Shelf(ckShelf.Id);
    var issueHistory = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == ckItem.Id).OrderByDescending(row => row.Id).FirstAsync());
    Assert(shelfState.SoLuong == 10 && shelfState.DonGiaBinhQuan == 100 && issueHistory.LoaiBienDong == LoaiBienDongKho.HuyXuatKho && issueHistory.SoLuongBienDong == 6, "Hủy phiếu xuất không cộng lại đúng tồn/giá.");
    Assert((await CancelPosted(Kind.Receipt, firstReceipt, "Nhập trùng")).Succeeded && (await Shelf(ckShelf.Id)).SoLuong == 0 && (await Shelf(ckShelf.Id)).GiaTriTon == 0, "Không hủy được phiếu nhập sau khi đã trả hàng.");
    Pass("Hủy phiếu: không hủy được phiếu nhập khi vị trí không còn đủ hàng (báo rõ vị trí); hủy phiếu xuất cộng lại đúng giá đã xuất");

    var ckRequestOwner = await Query(db => db.Users.Where(row => row.BoPhanId == department.Id).Select(row => row.Id).FirstAsync());
    await Receive(ckItem.Id, 5);
    var ckRequest = await CreateRequest(ckRequestOwner, AppRoles.NhanVien, (ckItem.Id, 5)); Assert((await ApproveAll(ckRequest, actor)).Succeeded, "Không duyệt được yêu cầu thử.");
    var linkedFirst = await SaveLinked(ckRequest, ckItem.Id, 3); Assert(linkedFirst.Succeeded && (await ConfirmLinked(linkedFirst.Id)).Succeeded, "Không xuất được theo yêu cầu.");
    var linkedSecond = await SaveLinked(ckRequest, ckItem.Id, 2); Assert(linkedSecond.Succeeded && (await ConfirmLinked(linkedSecond.Id)).Succeeded, "Không xuất phần còn lại.");
    Assert(await State(ckRequest) == (TrangThaiYeuCau.HoanThanh, 5), "Fixture yêu cầu sai.");
    Assert(await Run(s => s.CopyAsync(Kind.Issue, linkedSecond.Id, default)) is null && (await Run(s => s.DetailsAsync(Kind.Issue, linkedSecond.Id, default)))!.CanCopy == false, "Phiếu theo yêu cầu vẫn tạo lại được.");
    Assert((await CancelPosted(Kind.Issue, linkedSecond.Id, "Bộ phận trả lại")).Succeeded && await State(ckRequest) == (TrangThaiYeuCau.DangCapPhat, 3), "Hủy phiếu xuất không trả số đã cấp.");
    Assert((await CancelPosted(Kind.Issue, linkedFirst.Id, "Bộ phận trả lại")).Succeeded && await State(ckRequest) == (TrangThaiYeuCau.DaDuyet, 0) && await Quantity(ckItem.Id) == 5, "Hủy hết phiếu không đưa yêu cầu về đã duyệt.");
    var (ckRequestKey, linkedKeys) = (ckRequest.ToString(), new[] { linkedFirst.Id.ToString(), linkedSecond.Id.ToString() });
    Assert(await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == "YeuCauCapPhat" && row.KhoaDoiTuong == ckRequestKey && row.LoaiThaoTac == "Hủy phiếu xuất, trả lại số đã cấp")) == 2
        && await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == "PhieuXuat" && row.LoaiThaoTac == "Hủy phiếu đã xác nhận" && linkedKeys.Contains(row.KhoaDoiTuong!))) == 2, "Nhật ký hủy phiếu thiếu.");
    var again = await SaveLinked(ckRequest, ckItem.Id, 5); Assert(again.Succeeded && (await ConfirmLinked(again.Id)).Succeeded && await State(ckRequest) == (TrangThaiYeuCau.HoanThanh, 5), "Không xuất lại được sau khi hủy.");
    Pass("Hủy phiếu xuất theo yêu cầu: trả số đã cấp, yêu cầu về Đang cấp phát/Đã duyệt, ghi nhật ký; không có Tạo lại phiếu; xuất lại được");

    async Task<T> Move<T>(Func<TransferService, Task<T>> action, string? userId = null, string role = AppRoles.ThuKho)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? keeperId, role);
        return await action(scope.ServiceProvider.GetRequiredService<TransferService>());
    }
    TransferEdit MoveDraft(int fromWarehouse, int toWarehouse, params (int From, int To, decimal Quantity)[] lines)
        => new() { FromWarehouseId = fromWarehouse, ToWarehouseId = toWarehouse, Lines = lines.Select(line => new TransferLineInput { ProductId = ckItem.Id, FromLocationId = line.From, ToLocationId = line.To, Quantity = line.Quantity }).ToList() };
    async Task<string> MoveVersion(int id) => Convert.ToBase64String(await Query(db => db.PhieuChuyenKhos.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync()));
    foreach (var path in new[] { "/Transfers", "/Transfers/Create" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Khách vào được " + path); Denied(await e.GetAsync(path));
        Assert((await w.GetAsync(path)).StatusCode == HttpStatusCode.OK && (await a.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Admin/Thủ kho không mở được " + path);
    }
    await Forbidden(() => Move(s => s.SaveAsync(MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckTarget.Id, 1)), default), employee.Id, AppRoles.NhanVien));
    Assert((await a.GetAsync("/Transfers?status=3")).StatusCode == HttpStatusCode.BadRequest && (await a.GetAsync("/Transfers/Details/2147483647")).StatusCode == HttpStatusCode.NotFound, "Bộ lọc/phiếu chuyển sai vẫn hợp lệ.");
    var transferCount = await Query(db => db.PhieuChuyenKhos.CountAsync());
    foreach (var bad in new[] { MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckShelf.Id, 1)), MoveDraft(ckFrom.Id, ckFrom.Id, (ckShelf.Id, ckShelf.Id, 1)), MoveDraft(ckFrom.Id, ckTo.Id, (ckTarget.Id, ckShelf.Id, 1)),
        MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckShelf2.Id, 1)), MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckTarget.Id, 0)), MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckTarget.Id, 1), (ckShelf.Id, ckTarget.Id, 2)),
        MoveDraft(ckFrom.Id, ckTo.Id), MoveDraft(ckFrom.Id, ckTo.Id, Enumerable.Range(0, 101).Select(_ => (ckShelf.Id, ckTarget.Id, 1m)).ToArray()) })
        Assert(!(await Move(s => s.SaveAsync(bad, default))).Succeeded, "Chấp nhận phiếu chuyển sai (cùng vị trí, vị trí khác kho, số 0, dòng trùng, rỗng, quá 100 dòng).");
    var ckBadPost = await w.PostAsync("/Transfers/Create", new() { ["FromWarehouseId"] = ckFrom.Id.ToString(), ["ToWarehouseId"] = ckTo.Id.ToString(), ["Lines[0].ProductId"] = ckItem.Id.ToString(),
        ["Lines[0].FromLocationId"] = ckShelf.Id.ToString(), ["Lines[0].ToLocationId"] = ckTarget.Id.ToString(), ["Lines[0].Quantity"] = "1.500" });
    Assert(ckBadPost.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await ckBadPost.Content.ReadAsStringAsync()).Contains("1.500") && await Query(db => db.PhieuChuyenKhos.CountAsync()) == transferCount, "Chấp nhận số mơ hồ 1.500 khi chuyển kho.");
    Pass("Chuyển kho: chỉ Admin/Thủ kho; từ chối cùng vị trí, vị trí không thuộc kho, số 0 hoặc mơ hồ, dòng trùng, phiếu rỗng hoặc quá 100 dòng");

    await Posted(Kind.Receipt, ckShelf.Id, 10, 120);
    await Posted(Kind.Receipt, ckTarget.Id, 5, 200, ckTo.Id);
    var moveFields = new Dictionary<string, string> { ["FromWarehouseId"] = ckFrom.Id.ToString(), ["ToWarehouseId"] = ckTo.Id.ToString(), ["Notes"] = "Chuyển sang kho phụ",
        ["Lines[0].ProductId"] = ckItem.Id.ToString(), ["Lines[0].FromLocationId"] = ckShelf.Id.ToString(), ["Lines[0].ToLocationId"] = ckTarget.Id.ToString(), ["Lines[0].Quantity"] = "4",
        ["Lines[1].ProductId"] = ckItem.Id.ToString(), ["Lines[1].FromLocationId"] = ckShelf.Id.ToString(), ["Lines[1].ToLocationId"] = ckTarget2.Id.ToString(), ["Lines[1].Quantity"] = "1,5",
        ["NguoiTaoId"] = employee.Id, ["TrangThai"] = "1" };
    var historyBeforeMove = await HistoryCount();
    var moveSaved = await w.PostAsync("/Transfers/Create", moveFields);
    Assert(Redirect(moveSaved), "Thủ kho không lưu được phiếu chuyển: " + string.Join(" | ", Regex.Matches(WebUtility.HtmlDecode(await moveSaved.Content.ReadAsStringAsync()), "<li>([^<]*)</li>").Select(match => match.Groups[1].Value).Take(5)));
    var moveId = await Query(db => db.PhieuChuyenKhos.OrderByDescending(row => row.Id).Select(row => row.Id).FirstAsync());
    var moveDoc = await Query(db => db.PhieuChuyenKhos.AsNoTracking().Include(row => row.ChiTiets).SingleAsync(row => row.Id == moveId));
    Assert(moveDoc.TrangThai == TrangThaiChungTu.Nhap && moveDoc.NguoiTaoId == keeperId && moveDoc.ChiTiets.Count == 2 && moveDoc.ChiTiets.Any(line => line.SoLuong == 1.5m)
        && await HistoryCount() == historyBeforeMove && (await Shelf(ckShelf.Id)).SoLuong == 10, "Phiếu chuyển nháp đổi tồn hoặc tin trường giả mạo.");
    var moveEditor = await Move(s => s.EditorAsync(moveId, default));
    moveEditor!.FromWarehouseId = ckTo.Id;
    Assert(!(await Move(s => s.SaveAsync(moveEditor, default))).Succeeded, "Đổi được kho của phiếu chuyển đã lưu.");
    var draftPage = WebUtility.HtmlDecode((await w.PageAsync($"/Transfers/Details/{moveId}")).Html);
    Assert(draftPage.Contains(moveDoc.MaPhieuChuyen) && draftPage.Contains("Xác nhận chuyển kho") && draftPage.Contains("Chốt khi xác nhận") && (await w.GetAsync($"/Transfers/Edit/{moveId}")).StatusCode == HttpStatusCode.OK, "Trang phiếu chuyển nháp sai.");
    var moveVersion = await MoveVersion(moveId);
    Denied(await e.PostAsync($"/Transfers/Confirm/{moveId}", new() { ["rowVersion"] = moveVersion }, formPath: "/Account/ChangePassword"));
    Assert(Redirect(await w.PostAsync($"/Transfers/Confirm/{moveId}", new() { ["rowVersion"] = moveVersion }, formPath: $"/Transfers/Details/{moveId}")), "Không xác nhận được phiếu chuyển.");
    var (fromShelf, sideShelf, targetShelf) = (await Shelf(ckShelf.Id), await Shelf(ckTarget2.Id), await Shelf(ckTarget.Id));
    Assert(fromShelf.SoLuong == 4.5m && fromShelf.DonGiaBinhQuan == 120 && fromShelf.GiaTriTon == 540 && sideShelf.SoLuong == 1.5m && sideShelf.DonGiaBinhQuan == 120
        && targetShelf.SoLuong == 9 && targetShelf.DonGiaBinhQuan == InventoryValuation.Average(1000, 480, 9), "Chuyển kho sai số lượng hoặc giá vốn.");
    moveDoc = await Query(db => db.PhieuChuyenKhos.AsNoTracking().Include(row => row.ChiTiets).SingleAsync(row => row.Id == moveId));
    var moveHistory = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.ChiTietPhieuChuyenId != null && row.ChiTietPhieuChuyen!.PhieuChuyenKhoId == moveId).OrderBy(row => row.Id).ToListAsync());
    Assert(moveDoc.TrangThai == TrangThaiChungTu.DaXacNhan && moveDoc.NguoiXacNhanId == keeperId && moveDoc.ChiTiets.All(line => line.DonGia == 120) && moveDoc.ChiTiets.Sum(line => line.ThanhTien) == 660
        && moveHistory.Count == 4 && moveHistory.Count(row => row.LoaiBienDong == LoaiBienDongKho.ChuyenDi && row.SoLuongBienDong < 0) == 2 && moveHistory.Count(row => row.LoaiBienDong == LoaiBienDongKho.ChuyenDen && row.SoLuongBienDong > 0) == 2
        && moveHistory.All(row => row.LyDo!.Contains(moveDoc.MaPhieuChuyen)), "Phiếu/lịch sử chuyển kho sai.");
    Assert((await Move(s => s.ConfirmAsync(moveId, null, default))).Succeeded && await HistoryCount() == historyBeforeMove + 4 && (await Shelf(ckShelf.Id)).SoLuong == 4.5m, "Xác nhận lặp chuyển hàng lần nữa.");
    Assert(!(await Move(async s => await s.CancelAsync(moveId, await MoveVersion(moveId), default))).Succeeded && !(await Move(s => s.SaveAsync(moveEditor, default))).Succeeded, "Hủy/sửa được phiếu chuyển đã xác nhận.");
    Pass("Chuyển kho: lưu nháp không đổi tồn; đổi kho bị chặn; xác nhận trừ vị trí đi, cộng vị trí đến theo giá vốn bình quân; ghi lịch sử đi/đến; bấm lặp không tác động; đã xác nhận thì khóa");

    var chain = await Move(s => s.SaveAsync(MoveDraft(ckFrom.Id, ckFrom.Id, (ckShelf.Id, ckShelf2.Id, 2), (ckShelf2.Id, ckShelf3.Id, 2)), default));
    var chainConfirm = chain.Succeeded ? await Move(async s => await s.ConfirmAsync(chain.Id, await MoveVersion(chain.Id), default)) : chain;
    Assert(chain.Succeeded && chainConfirm.Succeeded, "Không chuyển nối tiếp qua vị trí trung gian: " + string.Join("; ", chainConfirm.Errors));
    Assert((await Shelf(ckShelf.Id)).SoLuong == 2.5m && (await Shelf(ckShelf2.Id)).SoLuong == 0 && (await Shelf(ckShelf3.Id)).SoLuong == 2 && (await Shelf(ckShelf3.Id)).DonGiaBinhQuan == 120, "Chuyển nối tiếp sai số lượng.");
    var tooMuch = await Move(s => s.SaveAsync(MoveDraft(ckFrom.Id, ckTo.Id, (ckShelf.Id, ckTarget.Id, 100)), default));
    var historyBeforeFail = await HistoryCount();
    var tooMuchResult = await Move(async s => await s.ConfirmAsync(tooMuch.Id, await MoveVersion(tooMuch.Id), default));
    Assert(tooMuch.Succeeded && !tooMuchResult.Succeeded && tooMuchResult.Errors.Any(error => error.Contains("Không đủ tồn để chuyển")) && await HistoryCount() == historyBeforeFail && (await Shelf(ckShelf.Id)).SoLuong == 2.5m, "Chuyển được khi không đủ hàng.");
    Assert((await Move(async s => await s.CancelAsync(tooMuch.Id, await MoveVersion(tooMuch.Id), default))).Succeeded && await Query(db => db.PhieuChuyenKhos.Where(row => row.Id == tooMuch.Id).Select(row => row.TrangThai).SingleAsync()) == TrangThaiChungTu.DaHuy
        && !(await Move(async s => await s.ConfirmAsync(tooMuch.Id, await MoveVersion(tooMuch.Id), default))).Succeeded, "Hủy phiếu chuyển nháp sai.");
    Pass("Chuyển kho: trong cùng một kho, một vị trí vừa nhận vừa chuyển tiếp trong cùng phiếu; thiếu hàng thì cả phiếu không đổi gì; hủy nháp thì không xác nhận được nữa");

    var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    var ckFilter = new StockReportFilter { From = today.AddDays(-1), To = today.AddDays(1), Search = "VT-CK" };
    var toRow = (await Report(new() { From = ckFilter.From, To = ckFilter.To, Search = ckFilter.Search, WarehouseId = ckTo.Id })).Rows.Single(row => row.ProductId == ckItem.Id);
    var fromRow = (await Report(new() { From = ckFilter.From, To = ckFilter.To, Search = ckFilter.Search, WarehouseId = ckFrom.Id })).Rows.Single(row => row.ProductId == ckItem.Id);
    var allRow = (await Report(ckFilter)).Rows.Single(row => row.ProductId == ckItem.Id);
    Assert(toRow.Transferred.Quantity == 5.5m && toRow.Received.Quantity == 5 && toRow.Closing.Quantity == 10.5m && fromRow.Transferred.Quantity == -5.5m && fromRow.Received.Quantity == 10 && fromRow.Received.Value == 1200
        && fromRow.Issued.Quantity == 0 && fromRow.Closing.Quantity == 4.5m && allRow.Transferred.Quantity == 0 && allRow.Closing.Quantity == await Quantity(ckItem.Id), "Báo cáo tính sai chuyển kho hoặc phiếu bị hủy.");
    var ckExport = await w.GetAsync($"/Reports/Export?from={ckFilter.From:yyyy-MM-dd}&to={ckFilter.To:yyyy-MM-dd}&warehouseId={ckTo.Id}&search=VT-CK");
    using (var zip = new System.IO.Compression.ZipArchive(await ckExport.Content.ReadAsStreamAsync()))
    {
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()); var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        var sheetRows = sheet.Descendants().Where(node => node.Name.LocalName == "row").ToList();
        Assert(sheetRows[0].Value.Contains("Chuyển kho - SL") && sheetRows[0].Value.Contains("Chuyển kho - Giá trị (đ)") && sheetRows.All(row => row.Elements().Count() == 20), "Excel báo cáo thiếu cột chuyển kho.");
    }
    var reportHtml = WebUtility.HtmlDecode((await w.PageAsync($"/Reports?from={ckFilter.From:yyyy-MM-dd}&to={ckFilter.To:yyyy-MM-dd}&warehouseId={ckTo.Id}&search=VT-CK")).Html);
    Assert(reportHtml.Contains("Chuyển kho (đến") && reportHtml.Contains(">Chuyển kho</th>"), "Trang báo cáo thiếu cột/thẻ chuyển kho.");
    foreach (var (row, scope) in new[] { (toRow, (int?)ckTo.Id), (fromRow, ckFrom.Id), (allRow, null) })
    {
        var scoped = (await Card(s => s.PageAsync(new StockCardFilter { ProductId = ckItem.Id, WarehouseId = scope, From = ckFilter.From, To = ckFilter.To }, default)))!.Summary;
        var scopedIssued = scoped.Issued + scoped.CancelledIssues;
        Assert(row.Received == scoped.Received + scoped.CancelledReceipts && row.Issued == new StockCardAmount(-scopedIssued.Quantity, -scopedIssued.Value)
            && row.Transferred == scoped.TransferIn + scoped.TransferOut && row.Closing == scoped.Closing, "Báo cáo khác thẻ kho khi có chuyển kho/hủy phiếu.");
    }
    var ckCard = await Card(s => s.PageAsync(new StockCardFilter { ProductId = ckItem.Id, From = ckFilter.From, To = ckFilter.To }, default));
    Assert(ckCard!.Summary.TransferIn.Quantity == 9.5m && ckCard.Summary.TransferOut.Quantity == -9.5m && ckCard.Summary.CancelledReceipts.Quantity == -20 && ckCard.Summary.CancelledIssues.Quantity == 11
        && ckCard.Summary.Closing.Quantity == await Quantity(ckItem.Id) && ckCard.Results.Items.Where(row => row.Type is LoaiBienDongKho.ChuyenDi or LoaiBienDongKho.ChuyenDen).All(row => row.DocumentId == moveId || row.DocumentId == chain.Id)
        && ckCard.Results.Items.Any(row => row.Type == LoaiBienDongKho.ChuyenDen && row.Code == moveDoc.MaPhieuChuyen) && ckCard.Results.Items.Any(row => row.Type == LoaiBienDongKho.HuyNhapKho && row.DocumentId == wrongReceipt), "Thẻ kho sai loại chuyển kho/hủy phiếu.");
    var ckCardHtml = (await w.PageAsync($"/StockCards?productId={ckItem.Id}&from={ckFilter.From:yyyy-MM-dd}&to={ckFilter.To:yyyy-MM-dd}")).Html;
    Assert(ckCardHtml.Contains($"/Transfers/Details/{moveId}") && ckCardHtml.Contains($"/Receipts/Details/{wrongReceipt}"), "Thẻ kho không mở được phiếu chuyển/phiếu đã hủy.");
    Pass("Chuyển kho và hủy phiếu trên báo cáo (cột riêng, đến − đi, toàn công ty bằng 0, Excel 20 cột) và thẻ kho (loại riêng, tổng hợp, liên kết phiếu)");

    var listHtml = WebUtility.HtmlDecode((await w.PageAsync($"/Transfers?status=1&warehouseId={ckTo.Id}")).Html);
    var printHtml = WebUtility.HtmlDecode((await w.PageAsync($"/Transfers/Print/{moveId}")).Html);
    var confirmedPage = WebUtility.HtmlDecode((await w.PageAsync($"/Transfers/Details/{moveId}")).Html);
    Assert(listHtml.Contains(moveDoc.MaPhieuChuyen) && !listHtml.Contains(await Query(db => db.PhieuChuyenKhos.Where(row => row.Id == tooMuch.Id).Select(row => row.MaPhieuChuyen).SingleAsync()))
        && printHtml.Contains("PHIẾU CHUYỂN KHO") && printHtml.Contains("Kho chuyển đến") && printHtml.Contains("660") && !confirmedPage.Contains("Xác nhận chuyển kho</button>") && confirmedPage.Contains("1,5"), "Danh sách/bản in/chi tiết phiếu chuyển sai.");
    var auditHtml = WebUtility.HtmlDecode((await a.PageAsync("/AuditLogs?type=PhieuChuyenKho")).Html);
    Assert(auditHtml.Contains(moveDoc.MaPhieuChuyen) && auditHtml.Contains("href=\"/Transfers/Details/") && auditHtml.Contains("Chuyển kho"), "Nhật ký không có phiếu chuyển kho.");
    var sideDraft = await Move(s => s.SaveAsync(MoveDraft(ckFrom.Id, ckFrom.Id, (ckShelf.Id, ckShelf2.Id, 1)), default));
    Assert(sideDraft.Succeeded && !(await SetProductActive(ckItem.Id, false)).Succeeded, "Ngừng được sản phẩm còn phiếu chuyển nháp.");
    var sidebar = WebUtility.HtmlDecode((await w.PageAsync("/")).Html);
    Assert(sidebar.Contains(">Chuyển kho</span>") && !WebUtility.HtmlDecode((await e.PageAsync("/")).Html).Contains(">Chuyển kho</span>"), "Menu chuyển kho hiện sai vai trò.");
    Pass("Chuyển kho: danh sách lọc theo kho/trạng thái, bản in, nhật ký có liên kết; menu chỉ cho Admin/Thủ kho; phiếu nháp chặn ngừng sử dụng sản phẩm");

    // ----- Trả hàng: bộ phận trả lại (từ phiếu xuất) và trả nhà cung cấp (từ phiếu nhập). Dùng kho/sản phẩm riêng (mã TRH-). -----
    var trCategory = new DanhMuc { MaDanhMuc = "TRH", TenDanhMuc = "Trả hàng thử" };
    var trUnit = new DonViTinh { MaDonViTinh = "TRHDV", TenDonViTinh = "Cái" };
    var trKho = new Kho { MaKho = "TRH", TenKho = "Kho trả hàng thử" };
    var trShelf = new ViTriKho { MaViTri = "TR1", TenViTri = "Kệ TR1", Kho = trKho }; var trShelf2 = new ViTriKho { MaViTri = "TR2", TenViTri = "Kệ TR2", Kho = trKho };
    var trSupplier = new NhaCungCap { MaNhaCungCap = "NCC-TRH", TenNhaCungCap = "Nhà cung cấp trả hàng" };
    var trDepartment = new BoPhan { MaBoPhan = "BP-TRH", TenBoPhan = "Bộ phận trả hàng" };
    var trItem = new SanPham { MaSanPham = "TRH-1", TenSanPham = "Vật tư trả hàng", DanhMuc = trCategory, DonViTinh = trUnit };
    await Db(async db => { db.AddRange(trCategory, trUnit, trKho, trShelf, trShelf2, trSupplier, trDepartment, trItem); await db.SaveChangesAsync(); });
    async Task<T> Back<T>(Func<ReturnService, Task<T>> action, string? userId = null, string role = AppRoles.ThuKho)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? keeperId, role);
        return await action(scope.ServiceProvider.GetRequiredService<ReturnService>());
    }
    async Task<int> TrPosted(Kind kind, int shelf, decimal quantity, decimal price)
    {
        var id = await Save(kind, new WarehouseDocumentEdit { WarehouseId = trKho.Id, PartnerId = kind == Kind.Receipt ? trSupplier.Id : trDepartment.Id,
            Lines = [new() { ProductId = trItem.Id, LocationId = shelf, Quantity = quantity, Price = price }] });
        await Confirm(kind, id); return id;
    }
    Task<int> TrLine(Kind kind, int id) => kind == Kind.Receipt
        ? Query(db => db.ChiTietPhieuNhaps.Where(row => row.PhieuNhapId == id).Select(row => row.Id).SingleAsync())
        : Query(db => db.ChiTietPhieuXuats.Where(row => row.PhieuXuatId == id).Select(row => row.Id).SingleAsync());
    ReturnEdit TrReturn(string? reason, params (int Line, int Location, decimal? Quantity)[] lines)
        => new() { Reason = reason, Lines = lines.Select(line => new ReturnLineInput { SourceLineId = line.Line, LocationId = line.Location, Quantity = line.Quantity }).ToList() };
    Task<TonKho> TrStock(int shelf) => Query(db => db.TonKhos.AsNoTracking().SingleAsync(row => row.SanPhamId == trItem.Id && row.ViTriKhoId == shelf));
    Task<int> TrHistory() => Query(db => db.LichSuKhos.CountAsync(row => row.SanPhamId == trItem.Id));
    async Task<string> TrVersion(int id) => Convert.ToBase64String(await Query(db => db.PhieuTraHangs.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync()));
    async Task<ConsumptionReport> TrUsage()
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(keeperId, AppRoles.ThuKho);
        return await scope.ServiceProvider.GetRequiredService<ConsumptionService>().GetAsync(new() { CategoryId = trCategory.Id }, default);
    }

    var trReceipt = await TrPosted(Kind.Receipt, trShelf.Id, 10, 100);
    var trIssue = await TrPosted(Kind.Issue, trShelf.Id, 6, 0);
    var trReceipt2 = await TrPosted(Kind.Receipt, trShelf.Id, 4, 200);
    var (trIssueLine, trReceipt2Line) = (await TrLine(Kind.Issue, trIssue), await TrLine(Kind.Receipt, trReceipt2));
    var trState = await TrStock(trShelf.Id);
    Assert(trState.SoLuong == 8 && trState.DonGiaBinhQuan == 150, "Fixture trả hàng sai.");
    var trDraft = await Save(Kind.Issue, new WarehouseDocumentEdit { WarehouseId = trKho.Id, PartnerId = trDepartment.Id, Lines = [new() { ProductId = trItem.Id, LocationId = trShelf.Id, Quantity = 1 }] });
    foreach (var path in new[] { "/Returns", $"/Returns/FromIssue/{trIssue}", $"/Returns/FromReceipt/{trReceipt2}" })
    {
        Assert(Redirect(await anonymous.GetAsync(path)), "Khách vào được " + path); Denied(await e.GetAsync(path));
        Assert((await w.GetAsync(path)).StatusCode == HttpStatusCode.OK && (await a.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Admin/Thủ kho không mở được " + path);
    }
    var trDraftOpen = await w.GetAsync($"/Returns/FromIssue/{trDraft}");
    Assert(Redirect(trDraftOpen) && trDraftOpen.Headers.Location!.OriginalString.Contains($"/Issues/Details/{trDraft}") && (await w.GetAsync($"/Returns/FromReceipt/{int.MaxValue}")).StatusCode == HttpStatusCode.Found
        && (await w.GetAsync("/Returns?status=9")).StatusCode == HttpStatusCode.BadRequest && (await w.GetAsync("/Returns?kind=7")).StatusCode == HttpStatusCode.BadRequest
        && (await w.GetAsync($"/Returns/Details/{int.MaxValue}")).StatusCode == HttpStatusCode.NotFound, "Trả hàng từ phiếu nháp/không tồn tại hoặc bộ lọc sai vẫn mở được.");
    await Forbidden(() => Back(s => s.CreateAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, TrReturn("Nhân viên thử", (trIssueLine, trShelf.Id, 1)), default), employee.Id, AppRoles.NhanVien));
    var trHistoryBefore = await TrHistory();
    foreach (var (bad, why) in new[]
    {
        (TrReturn("Lĩnh thừa", (trIssueLine, trShelf.Id, 6.5m)), "trả quá số đã xuất"), (TrReturn("Lĩnh thừa", (trIssueLine, trShelf.Id, null)), "không có dòng nào"),
        (TrReturn("Lĩnh thừa", (trIssueLine, trShelf.Id, 0)), "số 0"), (TrReturn("   ", (trIssueLine, trShelf.Id, 1)), "thiếu lý do"),
        (TrReturn(new string('x', 501), (trIssueLine, trShelf.Id, 1)), "lý do quá dài"), (TrReturn("Lĩnh thừa", (trIssueLine, trShelf.Id, 1), (trIssueLine, trShelf2.Id, 1)), "dòng trùng"),
        (TrReturn("Lĩnh thừa", (trIssueLine, ckTarget.Id, 1)), "vị trí kho khác"), (TrReturn("Lĩnh thừa", (trReceipt2Line, trShelf.Id, 1)), "dòng của phiếu khác")
    })
        Assert(!(await Back(s => s.CreateAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, bad, default))).Succeeded, "Chấp nhận phiếu trả sai: " + why);
    Assert(!(await Back(s => s.CreateAsync(LoaiPhieuTra.BoPhanTraLai, trDraft, TrReturn("Lĩnh thừa", (trIssueLine, trShelf.Id, 1)), default))).Succeeded
        && await TrHistory() == trHistoryBefore && await Query(db => db.PhieuTraHangs.CountAsync()) == 0, "Phiếu trả sai vẫn đổi dữ liệu hoặc trả được từ phiếu nháp.");
    Pass("Trả hàng: chỉ Admin/Thủ kho; chỉ từ phiếu đã xác nhận; từ chối trả quá số, số 0/trống, thiếu hoặc quá dài lý do, dòng trùng, vị trí kho khác, dòng của phiếu khác");

    var trForm = HttpSession.Form((await w.PageAsync($"/Returns/FromIssue/{trIssue}")).Html);
    Assert(trForm["Lines[0].SourceLineId"] == trIssueLine.ToString() && trForm["Lines[0].LocationId"] == trShelf.Id.ToString(), "Form trả hàng không điền sẵn dòng/vị trí của phiếu xuất.");
    trForm["Lines[0].Quantity"] = "2"; trForm["Reason"] = "Lĩnh thừa, công việc đã xong"; trForm["NguoiTaoId"] = employee.Id; trForm["TrangThai"] = "3";
    var trSaved = await w.PostAsync($"/Returns/FromIssue/{trIssue}", trForm, formPath: $"/Returns/FromIssue/{trIssue}");
    Assert(Redirect(trSaved), "Thủ kho không nhận trả lại được: " + string.Join(" | ", Regex.Matches(WebUtility.HtmlDecode(await trSaved.Content.ReadAsStringAsync()), "<li>([^<]*)</li>").Select(match => match.Groups[1].Value).Take(5)));
    var trBackA = await Query(db => db.PhieuTraHangs.AsNoTracking().Include(row => row.ChiTiets).SingleAsync());
    trState = await TrStock(trShelf.Id);
    var trHistoryA = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == trItem.Id).OrderByDescending(row => row.Id).FirstAsync());
    Assert(trBackA.Loai == LoaiPhieuTra.BoPhanTraLai && trBackA.TrangThai == TrangThaiChungTu.DaXacNhan && trBackA.PhieuXuatId == trIssue && trBackA.NguoiTaoId == keeperId && trBackA.NguoiXacNhanId == keeperId
        && trBackA.GhiChu == "Lĩnh thừa, công việc đã xong" && trBackA.ChiTiets.Single() is { SoLuong: 2, DonGia: 100, ThanhTien: 200 }
        && trState.SoLuong == 10 && trState.DonGiaBinhQuan == 140 && trState.GiaTriTon == 1400
        && trHistoryA.LoaiBienDong == LoaiBienDongKho.TraLaiTuBoPhan && trHistoryA.SoLuongBienDong == 2 && trHistoryA.GiaTriBienDong == 200 && trHistoryA.ChiTietPhieuTraId == trBackA.ChiTiets.Single().Id
        && trHistoryA.LyDo!.Contains(trBackA.MaPhieuTra), "Bộ phận trả lại sai phiếu, tồn, giá vốn hoặc lịch sử.");
    Assert(await Query(db => db.YeuCauCapPhats.CountAsync(row => row.ChiTiets.Any(line => line.SanPhamId == trItem.Id))) == 0
        && await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == ReturnService.AuditType && row.KhoaDoiTuong == trBackA.Id.ToString() && row.LoaiThaoTac == "Lập và xác nhận phiếu trả hàng" && row.DiaChiIp != null)) == 1,
        "Nhật ký phiếu trả hàng thiếu.");
    var trAgain = await Back(s => s.StarterAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, default));
    Assert(trAgain!.Sources.Single() is { Original: 6, Returned: 2, Returnable: 4 } && !(await Back(s => s.CreateAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, TrReturn("Trả thêm", (trIssueLine, trShelf.Id, 4.5m)), default))).Succeeded,
        "Không trừ số đã trả khi tính số còn trả được.");
    Pass("Bộ phận trả lại: form điền sẵn từ phiếu xuất, bỏ qua trường giả mạo; tồn cộng theo giá đã xuất, giá vốn bình quân đúng; lịch sử loại riêng; nhật ký có IP; lần sau chỉ trả phần còn lại");

    var trShort = await Back(s => s.CreateAsync(LoaiPhieuTra.TraNhaCungCap, trReceipt2, TrReturn("Hàng lỗi", (trReceipt2Line, trShelf2.Id, 3)), default));
    Assert(!trShort.Succeeded && trShort.Errors.Any(error => error.Contains("Không đủ tồn") && error.Contains("TR2")) && await Query(db => db.PhieuTraHangs.CountAsync()) == 1, "Trả nhà cung cấp được khi vị trí không đủ hàng.");
    Assert(!(await Back(s => s.CreateAsync(LoaiPhieuTra.TraNhaCungCap, trReceipt2, TrReturn("Hàng lỗi", (trReceipt2Line, trShelf.Id, 5)), default))).Succeeded, "Trả nhà cung cấp quá số đã nhập.");
    var trSupplierBack = await Back(s => s.CreateAsync(LoaiPhieuTra.TraNhaCungCap, trReceipt2, TrReturn("Hàng lỗi, sai quy cách", (trReceipt2Line, trShelf.Id, 3)), default));
    Assert(trSupplierBack.Succeeded, "Không trả nhà cung cấp được: " + string.Join("; ", trSupplierBack.Errors));
    trState = await TrStock(trShelf.Id);
    var trBackB = await Query(db => db.PhieuTraHangs.AsNoTracking().Include(row => row.ChiTiets).SingleAsync(row => row.Id == trSupplierBack.Id));
    var trHistoryB = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == trItem.Id).OrderByDescending(row => row.Id).FirstAsync());
    Assert(trBackB.Loai == LoaiPhieuTra.TraNhaCungCap && trBackB.PhieuNhapId == trReceipt2 && trBackB.ChiTiets.Single() is { SoLuong: 3, DonGia: 200, ThanhTien: 600 }
        && trState.SoLuong == 7 && trState.DonGiaBinhQuan == InventoryValuation.Average(800, 0, 7) && trHistoryB.LoaiBienDong == LoaiBienDongKho.TraNhaCungCap && trHistoryB.SoLuongBienDong == -3
        && trHistoryB.GiaTriTonTruoc == 1400, "Trả nhà cung cấp sai giá mua, tồn hoặc lịch sử.");
    Pass("Trả nhà cung cấp: theo giá mua của dòng nhập; vị trí không đủ hàng thì báo rõ và không đổi gì; không trả quá số đã nhập");

    var trBlockedIssue = await Run(async s => await s.CancelConfirmedAsync(Kind.Issue, trIssue, await Version(Kind.Issue, trIssue), "Muốn hủy", default));
    var trBlockedReceipt = await Run(async s => await s.CancelConfirmedAsync(Kind.Receipt, trReceipt2, await Version(Kind.Receipt, trReceipt2), "Muốn hủy", default));
    Assert(!trBlockedIssue.Succeeded && trBlockedIssue.Errors.Any(error => error.Contains(trBackA.MaPhieuTra)) && !trBlockedReceipt.Succeeded && trBlockedReceipt.Errors.Any(error => error.Contains(trBackB.MaPhieuTra))
        && await Query(db => db.PhieuXuats.Where(row => row.Id == trIssue).Select(row => row.TrangThai).SingleAsync()) == TrangThaiChungTu.DaXacNhan, "Hủy được phiếu gốc khi còn phiếu trả hàng.");
    var trIssuePage = WebUtility.HtmlDecode((await w.PageAsync($"/Issues/Details/{trIssue}")).Html);
    var trReceiptPage = WebUtility.HtmlDecode((await w.PageAsync($"/Receipts/Details/{trReceipt}")).Html);
    var trDraftPage = WebUtility.HtmlDecode((await w.PageAsync($"/Issues/Details/{trDraft}")).Html);
    Assert(trIssuePage.Contains($"/Returns/FromIssue/{trIssue}") && trIssuePage.Contains("Bộ phận đã trả lại") && trIssuePage.Contains($"/Returns/Details/{trBackA.Id}") && trReceiptPage.Contains($"/Returns/FromReceipt/{trReceipt}")
        && !trDraftPage.Contains("/Returns/FromIssue/"), "Trang phiếu gốc thiếu nút trả hàng hoặc danh sách phiếu trả.");
    var trList = WebUtility.HtmlDecode((await w.PageAsync($"/Returns?kind=1&warehouseId={trKho.Id}")).Html);
    var trDetails = WebUtility.HtmlDecode((await w.PageAsync($"/Returns/Details/{trBackA.Id}")).Html);
    var trExport = await Xlsx(await w.GetAsync($"/Returns/Export?warehouseId={trKho.Id}"), "tra-hang");
    Assert(trList.Contains(trBackA.MaPhieuTra) && !trList.Contains(trBackB.MaPhieuTra) && trDetails.Contains("Lĩnh thừa, công việc đã xong") && trDetails.Contains($"/Issues/Details/{trIssue}") && !trDetails.Contains("/Returns/Cancel/")
        && trExport.Count == 3 && trExport.Skip(1).All(row => row[11].Number && row[13].Number) && trExport.Any(row => row[0].Text == trBackB.MaPhieuTra && Num(row[13], 600)), "Danh sách, chi tiết hoặc Excel phiếu trả sai.");
    Pass("Trả hàng: không hủy được phiếu gốc khi còn phiếu trả; phiếu gốc có nút trả và danh sách phiếu trả; danh sách lọc loại/kho; Excel số là ô số; Thủ kho không thấy nút hủy");

    var trToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    var trFilter = new StockReportFilter { From = trToday.AddDays(-1), To = trToday.AddDays(1), Search = "TRH-1" };
    var trRow = (await Report(trFilter)).Rows.Single(row => row.ProductId == trItem.Id);
    // Trả 3 × 200 khỏi tồn 1.400: giá trị còn lại 800 chia 7 làm tròn 4 chữ số, nên giá trị trả là 1.400 trừ giá trị tồn sau khi trả (lệch vài phần chục nghìn đồng).
    var trSupplierValue = 1400 - InventoryValuation.Money(7, InventoryValuation.Average(800, 0, 7));
    Assert(Math.Abs(trSupplierValue - 600) < 0.01m, "Giá trị trả nhà cung cấp lệch quá mức làm tròn.");
    Assert(trRow.Received == new StockCardAmount(14, 1800) && trRow.Issued == new StockCardAmount(6, 600) && trRow.DepartmentReturned == new StockCardAmount(2, 200)
        && trRow.SupplierReturned == new StockCardAmount(3, trSupplierValue) && trRow.Closing.Quantity == 7 && trRow.Closing.Quantity == await Quantity(trItem.Id)
        && trRow.Closing.Value == await Query(db => db.TonKhos.Where(row => row.SanPhamId == trItem.Id).SumAsync(row => row.GiaTriTon)),
        $"Báo cáo nhập–xuất–tồn tính sai trả hàng: nhập {trRow.Received}, xuất {trRow.Issued}, bộ phận trả {trRow.DepartmentReturned}, trả NCC {trRow.SupplierReturned}, cuối {trRow.Closing}.");
    var trCard = (await Card(s => s.PageAsync(new StockCardFilter { ProductId = trItem.Id, From = trFilter.From, To = trFilter.To }, default)))!;
    Assert(trCard.Summary.DepartmentReturns == new StockCardAmount(2, 200) && trCard.Summary.SupplierReturns.Quantity == -3 && trCard.Summary.Closing == trRow.Closing
        && trCard.Results.Items.Any(row => row.Type == LoaiBienDongKho.TraLaiTuBoPhan && row.DocumentId == trBackA.Id && row.Code == trBackA.MaPhieuTra && row.Controller == "Returns" && row.Label == "Bộ phận trả lại"),
        "Thẻ kho sai loại trả hàng.");
    var trCardHtml = (await w.PageAsync($"/StockCards?productId={trItem.Id}&from={trFilter.From:yyyy-MM-dd}&to={trFilter.To:yyyy-MM-dd}")).Html;
    var trReportHtml = WebUtility.HtmlDecode((await w.PageAsync($"/Reports?from={trFilter.From:yyyy-MM-dd}&to={trFilter.To:yyyy-MM-dd}&search=TRH-1")).Html);
    Assert(trCardHtml.Contains($"/Returns/Details/{trBackB.Id}") && trReportHtml.Contains(">Bộ phận trả</th>") && trReportHtml.Contains(">Trả NCC</th>") && trReportHtml.Contains("Trả lại (bộ phận trả"), "Thẻ kho/báo cáo thiếu liên kết hoặc cột trả hàng.");
    var trReportExport = await w.GetAsync($"/Reports/Export?from={trFilter.From:yyyy-MM-dd}&to={trFilter.To:yyyy-MM-dd}&search=TRH-1");
    var trReportSheet = await Xlsx(trReportExport, "nhap-xuat-ton");
    Assert(trReportSheet[0].Count == 20 && trReportSheet[0][10].Text == "Bộ phận trả - SL" && Num(trReportSheet[1][11], 200) && Num(trReportSheet[1][13], trSupplierValue), "Excel báo cáo thiếu cột trả hàng.");
    var trUsage = await TrUsage();
    Assert(trUsage.Departments.Single() is { Value: 400, Documents: 1 } && trUsage.Lines.Single() is { Quantity: 4, Value: 400 }, "Tiêu hao không trừ phần bộ phận trả lại.");
    Pass("Trả hàng trên báo cáo (cột Bộ phận trả, Trả NCC; Nhập/Xuất giữ số gốc; tồn cuối khớp; Excel 20 cột), thẻ kho (loại riêng, liên kết) và tiêu hao (trừ phần trả lại)");

    var trRace = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Back(s => s.CreateAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, TrReturn("Trả đồng thời", (trIssueLine, trShelf.Id, 3)), default))));
    Assert(trRace.Count(result => result.Succeeded) == 1 && (await TrStock(trShelf.Id)).SoLuong == 10, "Hai phiếu trả đồng thời trả quá số đã xuất: " + string.Join("; ", trRace.SelectMany(result => result.Errors)));
    var trBackC = trRace.Single(result => result.Succeeded).Id;
    Pass("Trả hàng: hai phiếu trả đồng thời cùng một dòng chỉ một phiếu thành công");

    Denied(await w.PostAsync($"/Returns/Cancel/{trBackB.Id}", new() { ["rowVersion"] = await TrVersion(trBackB.Id), ["reason"] = "Thủ kho thử" }, formPath: $"/Returns/Details/{trBackB.Id}"));
    await Forbidden(async () => await Back(async s => await s.CancelAsync(trBackB.Id, await TrVersion(trBackB.Id), "Thủ kho thử", default)));
    Assert(!(await Back(async s => await s.CancelAsync(trBackB.Id, await TrVersion(trBackB.Id), "  ", default), actor, AppRoles.Admin)).Succeeded
        && (await Back(s => s.CancelAsync(trBackB.Id, "AAAAAAAAAAA=", "Bản cũ", default), actor, AppRoles.Admin)).Conflict, "Hủy phiếu trả khi thiếu lý do hoặc bằng bản cũ.");
    Assert(WebUtility.HtmlDecode((await a.PageAsync($"/Returns/Details/{trBackB.Id}")).Html).Contains($"/Returns/Cancel/{trBackB.Id}"), "Admin không thấy nút hủy phiếu trả.");
    Assert(Redirect(await a.PostAsync($"/Returns/Cancel/{trBackB.Id}", new() { ["rowVersion"] = await TrVersion(trBackB.Id), ["reason"] = "Nhà cung cấp không nhận lại" }, formPath: $"/Returns/Details/{trBackB.Id}")),
        "Admin không hủy được phiếu trả nhà cung cấp.");
    var trHistoryCancel = await TrHistory();
    Assert((await Back(s => s.CancelAsync(trBackB.Id, null, "Bấm lặp", default), actor, AppRoles.Admin)).Succeeded && await TrHistory() == trHistoryCancel, "Hủy lặp đổi tồn lần nữa.");
    trBackB = await Query(db => db.PhieuTraHangs.AsNoTracking().Include(row => row.ChiTiets).SingleAsync(row => row.Id == trSupplierBack.Id));
    var trHistoryUndo = await Query(db => db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == trItem.Id).OrderByDescending(row => row.Id).FirstAsync());
    Assert(trBackB.TrangThai == TrangThaiChungTu.DaHuySauXacNhan && trBackB.NguoiHuyId == actor && trBackB.LyDoHuy == "Nhà cung cấp không nhận lại" && (await TrStock(trShelf.Id)).SoLuong == 13
        && trHistoryUndo.LoaiBienDong == LoaiBienDongKho.HuyTraNhaCungCap && trHistoryUndo.SoLuongBienDong == 3 && trHistoryUndo.LyDo!.Contains("Nhà cung cấp không nhận lại"), "Hủy phiếu trả nhà cung cấp sai.");
    foreach (var id in new[] { trBackA.Id, trBackC })
        Assert((await Back(async s => await s.CancelAsync(id, await TrVersion(id), "Ghi nhầm", default), actor, AppRoles.Admin)).Succeeded, "Không hủy được phiếu bộ phận trả lại.");
    Assert((await TrStock(trShelf.Id)).SoLuong == 8 && await Query(db => db.LichSuKhos.CountAsync(row => row.SanPhamId == trItem.Id && row.LoaiBienDong == LoaiBienDongKho.HuyTraLaiTuBoPhan)) == 2
        && (await Back(s => s.StarterAsync(LoaiPhieuTra.BoPhanTraLai, trIssue, default)))!.Sources.Single().Returnable == 6, "Hủy phiếu bộ phận trả lại không trừ lại tồn hoặc không trả lại số được trả.");
    var trCancelledPage = WebUtility.HtmlDecode((await a.PageAsync($"/Returns/Details/{trBackB.Id}")).Html);
    Assert(trCancelledPage.Contains("Đã hủy") && trCancelledPage.Contains("Nhà cung cấp không nhận lại") && !trCancelledPage.Contains("/Returns/Cancel/"), "Trang phiếu trả đã hủy sai.");
    Assert((await Run(async s => await s.CancelConfirmedAsync(Kind.Issue, trIssue, await Version(Kind.Issue, trIssue), "Xuất nhầm", default))).Succeeded && (await TrStock(trShelf.Id)).SoLuong == 14,
        "Hủy hết phiếu trả rồi vẫn không hủy được phiếu xuất gốc.");
    trRow = (await Report(trFilter)).Rows.Single(row => row.ProductId == trItem.Id);
    // Giá trị về 0 trong mức làm tròn giá vốn 4 chữ số (hủy trừ theo giá bình quân đã làm tròn); tiêu hao luôn bằng Xuất − Bộ phận trả của báo cáo.
    var trUsageAfter = (await TrUsage()).Total;
    Assert(trRow.DepartmentReturned.Quantity == 0 && trRow.SupplierReturned.Quantity == 0 && trRow.Issued.Quantity == 0 && trRow.Closing.Quantity == await Quantity(trItem.Id)
        && Math.Abs(trUsageAfter) < 0.01m && Math.Abs(trRow.DepartmentReturned.Value) < 0.01m && Math.Abs(trRow.SupplierReturned.Value) < 0.01m
        && trUsageAfter == trRow.Issued.Value - trRow.DepartmentReturned.Value,
        $"Sau khi hủy, báo cáo/tiêu hao vẫn còn phần trả hàng: xuất {trRow.Issued}, bộ phận trả {trRow.DepartmentReturned}, trả NCC {trRow.SupplierReturned}, tiêu hao {trUsageAfter}.");
    var trAudit = WebUtility.HtmlDecode((await a.PageAsync("/AuditLogs?type=PhieuTraHang")).Html);
    var trSidebar = WebUtility.HtmlDecode((await w.PageAsync("/")).Html);
    Assert(trAudit.Contains(trBackB.MaPhieuTra) && trAudit.Contains("href=\"/Returns/Details/") && trAudit.Contains("Hủy phiếu trả hàng")
        && trSidebar.Contains(">Trả hàng</span>") && !WebUtility.HtmlDecode((await e.PageAsync("/")).Html).Contains(">Trả hàng</span>"), "Nhật ký hoặc menu trả hàng sai.");
    Pass("Hủy phiếu trả: chỉ Admin, bắt buộc lý do, chống bản cũ, bấm lặp không tác động; tồn trở về như trước; phiếu gốc hủy được sau đó; nhật ký có liên kết; menu đúng vai trò");

    // ----- Xuất Excel các danh sách và trang Cần đặt hàng. Dùng kho/sản phẩm riêng (mã DHX-) để không phụ thuộc các phần trên. -----
    var dhCategory = new DanhMuc { MaDanhMuc = "DHX1", TenDanhMuc = "Đặt hàng thử" }; var dhCategory2 = new DanhMuc { MaDanhMuc = "DHX2", TenDanhMuc = "Đặt hàng thử 2" };
    var dhUnit = new DonViTinh { MaDonViTinh = "DHXDV", TenDonViTinh = "Thùng" };
    var dhKho = new Kho { MaKho = "DHX", TenKho = "Kho đặt hàng thử" }; var dhShelf = new ViTriKho { MaViTri = "DX1", TenViTri = "Kệ DX1", Kho = dhKho };
    var dhSupplier = new NhaCungCap { MaNhaCungCap = "NCC-DHX1", TenNhaCungCap = "Nhà cung cấp ưu tiên thử" }; var dhSupplier2 = new NhaCungCap { MaNhaCungCap = "NCC-DHX2", TenNhaCungCap = "Nhà cung cấp lần trước thử" };
    SanPham DhProduct(string code, decimal minimum, decimal? point = null, decimal? maximum = null, NhaCungCap? preferred = null, decimal price = 0, DanhMuc? group = null, bool active = true)
        => new() { MaSanPham = code, TenSanPham = "Vật tư " + code, DanhMuc = group ?? dhCategory, DonViTinh = dhUnit, TonKhoToiThieu = minimum, DiemDatHangLai = point, TonKhoToiDa = maximum, NhaCungCap = preferred, GiaNhap = price, DangHoatDong = active };
    // A: đủ dữ liệu, gợi ý lên tồn tối đa. B: chưa nhập lần nào, dùng giá tham khảo. C: còn trên mức đặt hàng. D: không đặt mức nào. E: ngừng sử dụng.
    // F: lấy nhà cung cấp/giá của lần nhập gần nhất. G: chỉ để thử xuất kho. H: chưa có giá, chưa có nhà cung cấp.
    var dhA = DhProduct("DHX-A", 10, 20, 50, dhSupplier); var dhB = DhProduct("DHX-B", 5, price: 120, group: dhCategory2); var dhC = DhProduct("DHX-C", 5, 8, 30);
    var dhD = DhProduct("DHX-D", 0); var dhE = DhProduct("DHX-E", 10, active: false); var dhF = DhProduct("DHX-F", 4); var dhG = DhProduct("DHX-G", 0); var dhH = DhProduct("DHX-H", 3);
    await Db(async db => { db.AddRange(dhCategory, dhCategory2, dhUnit, dhKho, dhShelf, dhSupplier, dhSupplier2, dhA, dhB, dhC, dhD, dhE, dhF, dhG, dhH); await db.SaveChangesAsync(); });
    async Task<int> DhDocument(Kind kind, SanPham product, decimal quantity, decimal price = 0, NhaCungCap? partner = null, bool confirm = true)
    {
        var id = await Save(kind, new WarehouseDocumentEdit { WarehouseId = dhKho.Id, PartnerId = kind == Kind.Receipt ? (partner ?? dhSupplier2).Id : department.Id,
            Lines = [new() { ProductId = product.Id, LocationId = dhShelf.Id, Quantity = quantity, Price = price }] });
        if (confirm) await Confirm(kind, id);
        return id;
    }
    async Task<T> Reorder<T>(Func<ReorderService, Task<T>> action, string? userId = null, string role = AppRoles.ThuKho)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? keeperId, role);
        return await action(scope.ServiceProvider.GetRequiredService<ReorderService>());
    }
    async Task<List<List<(string? Text, bool Number)>>> Xlsx(HttpResponseMessage response, string file)
    {
        Assert(response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType
            && response.Content.Headers.ContentDisposition?.FileName?.Contains(file) == true, "Không tải được Excel " + file + ": " + (int)response.StatusCode);
        using var zip = new System.IO.Compression.ZipArchive(await response.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        Assert(!sheet.Descendants().Any(node => node.Name.LocalName == "f"), "Excel " + file + " có công thức.");
        return sheet.Descendants().Where(node => node.Name.LocalName == "row")
            .Select(row => row.Elements().Select(cell => cell.Attribute("t") is null ? (cell.Elements().FirstOrDefault()?.Value, cell.HasElements) : ((string?)cell.Value, false)).ToList()).ToList();
    }
    static bool Num((string? Text, bool Number) cell, decimal value) => cell.Number && decimal.Parse(cell.Text!, System.Globalization.CultureInfo.InvariantCulture) == value;

    await DhDocument(Kind.Receipt, dhA, 15, 300);
    var dhIncoming = await DhDocument(Kind.Receipt, dhA, 4, 999, dhSupplier, confirm: false);
    await DhDocument(Kind.Receipt, dhC, 9, 100);
    await DhDocument(Kind.Receipt, dhF, 1, 50, dhSupplier);
    await DhDocument(Kind.Receipt, dhF, 1, 70, dhSupplier2);
    await DhDocument(Kind.Receipt, dhG, 5, 40);
    var dhIssue = await DhDocument(Kind.Issue, dhG, 2);
    var dhIssueDraft = await DhDocument(Kind.Issue, dhC, 1, confirm: false);
    var dhApproved = await ApprovedRequest(dhA.Id, 3);
    var dhPending = await CreateRequest(employee.Id, AppRoles.NhanVien, (dhA.Id, 100));

    Assert(Redirect(await anonymous.GetAsync("/Reorders")), "Khách vào được trang Cần đặt hàng.");
    foreach (var path in new[] { "/Reorders", "/Reorders/Export", "/Stocks/Export", "/Receipts/Export", "/Issues/Export", "/Transfers/Export" }) Denied(await e.GetAsync(path));
    await Forbidden(() => Reorder(s => s.ListAsync(new(), default), employee.Id, AppRoles.Admin));
    var dhList = await Reorder(s => s.ListAsync(new() { Search = "DHX-" }, default));
    var dhRows = dhList.Results.Items;
    Assert(dhRows.Select(row => row.Code).SequenceEqual(["DHX-B", "DHX-H", "DHX-F", "DHX-A"]) && dhList.Results.TotalCount == 4, "Chọn sai hàng cần đặt hoặc sai thứ tự: " + string.Join(", ", dhRows.Select(row => row.Code)));
    var rowA = dhRows.Single(row => row.Code == "DHX-A"); var rowB = dhRows.Single(row => row.Code == "DHX-B"); var rowF = dhRows.Single(row => row.Code == "DHX-F"); var rowH = dhRows.Single(row => row.Code == "DHX-H");
    Assert(rowA is { Stock: 15, Reserved: 3, Incoming: 4, Projected: 16, Threshold: 20, Suggested: 34, NoMaximum: false, Price: 300, EstimatedCost: 10200, Supplier: "Nhà cung cấp ưu tiên thử", SupplierSource: "Nhà cung cấp ưu tiên", PriceSource: "Giá lần nhập gần nhất" }
        && rowA.SupplierId == dhSupplier.Id, "Tính sai dòng có tồn, chờ xuất, đang nhập và tồn tối đa.");
    Assert(rowB is { Stock: 0, Projected: 0, Threshold: 5, Suggested: 5, NoMaximum: true, Price: 120, EstimatedCost: 600, Supplier: null, PriceSource: "Giá tham khảo của sản phẩm" }
        && rowF is { Projected: 2, Suggested: 2, Price: 70, EstimatedCost: 140, Supplier: "Nhà cung cấp lần trước thử", SupplierSource: "Lần nhập gần nhất" } && rowF.LastReceiptAt != null
        && rowH is { Suggested: 3, Price: null, EstimatedCost: null, Supplier: null }, "Sai gợi ý khi chưa có tồn tối đa, sai nguồn giá/nhà cung cấp.");
    Assert(dhList.EstimatedTotal == 10940 && dhList.MissingPrice == 1 && dhList.MissingSupplier == 2, "Tổng tiền ước tính hoặc số mặt hàng thiếu giá/nhà cung cấp sai.");
    Assert((await Reorder(s => s.ListAsync(new() { Search = "DHX-", CategoryId = dhCategory2.Id }, default))).Results.Items.Select(row => row.Code).SequenceEqual(["DHX-B"])
        && (await Reorder(s => s.ListAsync(new() { Search = "DHX-", SupplierId = dhSupplier.Id }, default))).Results.Items.Select(row => row.Code).SequenceEqual(["DHX-A"])
        && (await Reorder(s => s.ListAsync(new() { Search = "DHX-", SupplierId = dhSupplier2.Id }, default))).Results.Items.Select(row => row.Code).SequenceEqual(["DHX-F"]), "Lọc theo danh mục/nhà cung cấp sai.");
    var dhPage = WebUtility.HtmlDecode((await w.PageAsync("/Reorders?search=DHX-")).Html);
    Assert(new[] { "DHX-A", "DHX-B", "DHX-F", "DHX-H", "Chưa có giá", "Lập phiếu nhập", $"/Receipts/Create?productId={dhA.Id}", "/Reorders/Export?search=DHX-" }.All(dhPage.Contains)
        && !dhPage.Contains("DHX-C") && !dhPage.Contains("DHX-E") && (await a.GetAsync("/Reorders")).StatusCode == HttpStatusCode.OK
        && (await w.GetAsync($"/Receipts/Create?productId={dhA.Id}")).StatusCode == HttpStatusCode.OK, "Trang Cần đặt hàng sai hoặc thiếu nút.");
    Assert(WebUtility.HtmlDecode((await w.PageAsync("/")).Html).Contains(">Cần đặt hàng</span>") && !WebUtility.HtmlDecode((await e.PageAsync("/")).Html).Contains(">Cần đặt hàng</span>"), "Menu Cần đặt hàng hiện sai vai trò.");
    var dhSheet = await Xlsx(await w.GetAsync("/Reorders/Export?search=DHX-"), "can-dat-hang");
    var sheetA = dhSheet.Single(row => row[0].Text == "DHX-A");
    Assert(dhSheet.Count == 8 && dhSheet.All(row => row.Count == 17) && dhSheet[1][0].Text == "DHX-B" && dhSheet[2][14].Text is null && dhSheet[2][16].Text is null
        && Num(sheetA[4], 15) && Num(sheetA[5], 3) && Num(sheetA[6], 4) && Num(sheetA[7], 16) && Num(sheetA[11], 34) && sheetA[12].Text == "Nhà cung cấp ưu tiên thử" && Num(sheetA[14], 300) && Num(sheetA[16], 10200)
        && dhSheet[6][0].Text == "Tổng tiền ước tính (đ)" && Num(dhSheet[6][16], 10940) && dhSheet[7][0].Text == "Cách tính", "Excel Cần đặt hàng sai cột, số hoặc dòng tổng.");
    Pass("Cần đặt hàng: chỉ Admin/Thủ kho; tính dự kiến còn (trừ chờ xuất, cộng phiếu nhập nháp); gợi ý lên tồn tối đa; nguồn giá/nhà cung cấp; lọc; menu; Excel có dòng tổng");

    var stockSheet = await Xlsx(await w.GetAsync($"/Stocks/Export?search=DHX-&warehouseId={dhKho.Id}"), "ton-kho");
    var stockA = stockSheet.Single(row => row[0].Text == "DHX-A");
    Assert(stockSheet.All(row => row.Count == 9) && stockSheet[0][5].Text == "Tồn thực" && Num(stockA[5], 15) && Num(stockA[7], 4500)
        && stockSheet.Any(row => row[0].Text == "Phạm vi tồn" && row[1].Text?.Contains("Kho đặt hàng thử") == true) && stockSheet[^1][0].Text == "Tổng giá trị tồn (đ)" && stockSheet[^1][7].Number, "Excel tồn kho sai.");
    var receiptSheet = await Xlsx(await w.GetAsync($"/Receipts/Export?warehouseId={dhKho.Id}"), "phieu-nhap");
    var incomingCode = await Query(db => db.PhieuNhaps.Where(row => row.Id == dhIncoming).Select(row => row.MaPhieuNhap).SingleAsync());
    var incomingRow = receiptSheet.Single(row => row[0].Text == incomingCode);
    Assert(receiptSheet.Count == 7 && receiptSheet.All(row => row.Count == 13) && incomingRow[2].Text is null && Num(incomingRow[10], 4) && Num(incomingRow[11], 999)
        && (await Xlsx(await w.GetAsync($"/Receipts/Export?warehouseId={dhKho.Id}&status=1"), "phieu-nhap")).Count == 6, "Excel phiếu nhập sai bộ lọc hoặc cột.");
    var issueSheet = await Xlsx(await w.GetAsync($"/Issues/Export?warehouseId={dhKho.Id}"), "phieu-xuat");
    var issueCodes = await Query(db => db.PhieuXuats.Where(row => row.Id == dhIssue || row.Id == dhIssueDraft).ToDictionaryAsync(row => row.Id, row => row.MaPhieuXuat));
    var postedIssue = issueSheet.Single(row => row[0].Text == issueCodes[dhIssue]); var draftIssue = issueSheet.Single(row => row[0].Text == issueCodes[dhIssueDraft]);
    Assert(issueSheet.Count == 3 && issueSheet.All(row => row.Count == 14) && issueSheet[0][6].Text == "Yêu cầu cấp phát" && Num(postedIssue[11], 2) && Num(postedIssue[12], 40) && Num(postedIssue[13], 80)
        && Num(draftIssue[11], 1) && draftIssue[12].Text is null && draftIssue[13].Text is null, "Excel phiếu xuất sai giá (phiếu nháp phải để trống) hoặc sai cột.");
    var transferSheet = await Xlsx(await w.GetAsync($"/Transfers/Export?warehouseId={ckTo.Id}&status=1"), "chuyen-kho");
    Assert(transferSheet.Count == 3 && transferSheet.All(row => row.Count == 14) && transferSheet.Skip(1).All(row => row[0].Text == moveDoc.MaPhieuChuyen && Num(row[12], 120))
        && transferSheet.Skip(1).Select(row => decimal.Parse(row[11].Text!, System.Globalization.CultureInfo.InvariantCulture)).Order().SequenceEqual([1.5m, 4m]), "Excel chuyển kho sai.");
    var ownCodes = await Query(db => db.YeuCauCapPhats.Where(row => row.NguoiYeuCauId == employee.Id).Select(row => row.MaYeuCau).ToListAsync());
    var employeeSheet = await Xlsx(await e.GetAsync("/SupplyRequests/Export"), "yeu-cau-cap-phat");
    Assert(employeeSheet.Count > 1 && employeeSheet.All(row => row.Count == 14) && employeeSheet.Skip(1).Select(row => row[0].Text!).ToHashSet().SetEquals(ownCodes), "Nhân viên xuất được yêu cầu của người khác hoặc thiếu yêu cầu của mình.");
    var requestCodes = await Query(db => db.YeuCauCapPhats.Where(row => row.Id == dhApproved || row.Id == dhPending).ToDictionaryAsync(row => row.Id, row => row.MaYeuCau));
    var approvedSheet = await Xlsx(await a.GetAsync("/SupplyRequests/Export?search=" + requestCodes[dhApproved]), "yeu-cau-cap-phat");
    var pendingSheet = await Xlsx(await a.GetAsync("/SupplyRequests/Export?search=" + requestCodes[dhPending]), "yeu-cau-cap-phat");
    Assert(approvedSheet.Count == 2 && Num(approvedSheet[1][11], 3) && Num(approvedSheet[1][12], 0) && Num(approvedSheet[1][13], 3) && pendingSheet.Count == 2 && pendingSheet[1][13].Text is null, "Excel yêu cầu cấp phát sai số còn phải cấp.");
    var receiptList = WebUtility.HtmlDecode((await w.PageAsync($"/Receipts?warehouseId={dhKho.Id}")).Html);
    Assert(receiptList.Contains($"/Receipts/Export?warehouseId={dhKho.Id}") && WebUtility.HtmlDecode((await e.PageAsync("/SupplyRequests")).Html).Contains("/SupplyRequests/Export"), "Thiếu nút Xuất Excel hoặc nút không giữ bộ lọc.");
    foreach (var path in new[] { "/Stocks", "/Issues", "/Transfers" }) Assert(WebUtility.HtmlDecode((await w.PageAsync(path)).Html).Contains(path + "/Export"), "Thiếu nút Xuất Excel ở " + path);
    Pass("Xuất Excel: tồn kho, phiếu nhập, phiếu xuất, chuyển kho, yêu cầu cấp phát theo đúng bộ lọc và quyền; số là ô số; phiếu xuất nháp để trống giá; nhân viên chỉ xuất yêu cầu của mình");

    // ----- Thông báo trong web. Người yêu cầu riêng để số tin không phụ thuộc các phần trên. -----
    async Task<T> Notify<T>(Func<NotificationService, Task<T>> action, string userId, string role)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId, role);
        return await action(scope.ServiceProvider.GetRequiredService<NotificationService>());
    }
    var asker = await Identity(AppRoles.NhanVien);
    await Db(db => db.Users.Where(row => row.Id == asker.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.BoPhanId, department.Id)));
    var tbItem = new SanPham { MaSanPham = "TB-1", TenSanPham = "Vật tư thông báo", DanhMucId = category.Id, DonViTinhId = unit.Id };
    await Db(async db => { db.Add(tbItem); await db.SaveChangesAsync(); });
    await Receive(tbItem.Id, 10);
    using var askerSession = new HttpSession(server.Address);
    Assert(Redirect(await askerSession.LoginAsync(asker.Login, asker.Password)), "Người yêu cầu không đăng nhập được.");
    Assert(Redirect(await anonymous.GetAsync("/Notifications")), "Khách mở được trang Thông báo.");
    var askerHome = (await askerSession.PageAsync("/")).Html;
    Assert(askerHome.Contains("href=\"/Notifications\"") && !askerHome.Contains("notification-badge") && await Notify(s => s.BadgeAsync(default), asker.Id, AppRoles.NhanVien) == 0, "Chuông của người mới có số hoặc không có liên kết.");

    var tbApproved = await CreateRequest(asker.Id, AppRoles.NhanVien, (tbItem.Id, 4));
    var tbRejected = await CreateRequest(asker.Id, AppRoles.NhanVien, (tbItem.Id, 1));
    Assert(await Notify(s => s.BadgeAsync(default), asker.Id, AppRoles.NhanVien) == 0, "Tự gửi yêu cầu cũng thành thông báo.");
    var tbLine = await Query(db => db.ChiTietYeuCaus.Where(row => row.YeuCauCapPhatId == tbApproved).Select(row => row.Id).SingleAsync());
    Assert((await Supply(async s => await s.ApproveAsync(tbApproved, Approval(await RequestVersion(tbApproved), (tbLine, 3)), default), admin.Id, AppRoles.Admin)).Succeeded, "Không duyệt được.");
    Assert((await Supply(async s => await s.RejectAsync(tbRejected, await RequestVersion(tbRejected), "Hết ngân sách quý", default), admin.Id, AppRoles.Admin)).Succeeded, "Không từ chối được.");
    var tbIssue = await SaveLinked(tbApproved, tbItem.Id, 2);
    Assert(tbIssue.Succeeded && (await ConfirmLinked(tbIssue.Id)).Succeeded, "Không xuất được theo yêu cầu.");
    var tbIssueCode = await Query(db => db.PhieuXuats.Where(row => row.Id == tbIssue.Id).Select(row => row.MaPhieuXuat).SingleAsync());
    var tbCodes = await Query(db => db.YeuCauCapPhats.Where(row => row.Id == tbApproved || row.Id == tbRejected).ToDictionaryAsync(row => row.Id, row => row.MaYeuCau));
    Assert(await Notify(s => s.BadgeAsync(default), asker.Id, AppRoles.NhanVien) == 3, "Chuông không đếm đủ: duyệt, từ chối, xuất hàng.");
    var askerBell = (await askerSession.PageAsync("/Products")).Html;
    Assert(Regex.IsMatch(askerBell, "<span class=\"notification-badge\"[^>]*>3</span>"), "Chuông trên trang không hiện số 3.");
    var noticePage = await askerSession.PageAsync("/Notifications");
    var noticeHtml = WebUtility.HtmlDecode(noticePage.Html);
    Assert(noticePage.Response.Headers.CacheControl?.NoStore == true && Regex.Matches(noticeHtml, ">Mới</span>").Count == 3
        && noticeHtml.Contains($"Yêu cầu {tbCodes[tbApproved]} đã được duyệt, nhưng ít hơn số bạn đề nghị.") && noticeHtml.Contains($"Yêu cầu {tbCodes[tbRejected]} bị từ chối. Lý do: Hết ngân sách quý")
        && noticeHtml.Contains($"(phiếu {tbIssueCode})") && noticeHtml.Contains($"/SupplyRequests/Details/{tbApproved}") && noticeHtml.Contains("Không có việc nào đang chờ bạn."), "Trang Thông báo của nhân viên sai.");
    Assert(await Query(db => db.Users.Where(row => row.Id == asker.Id).Select(row => row.ThongBaoDaXemLuc).SingleAsync()) != null
        && await Notify(s => s.BadgeAsync(default), asker.Id, AppRoles.NhanVien) == 0 && !(await askerSession.PageAsync("/")).Html.Contains("notification-badge")
        && !WebUtility.HtmlDecode((await askerSession.PageAsync("/Notifications")).Html).Contains(">Mới</span>"), "Mở trang Thông báo rồi mà tin vẫn là Mới.");
    Pass("Thông báo: nhân viên nhận tin duyệt (ghi rõ duyệt ít hơn), từ chối (kèm lý do), xuất hàng; tự gửi không thành tin; mở trang là đã xem");

    var tbIssueVersion = await Version(Kind.Issue, tbIssue.Id);
    Assert((await Run(s => s.CancelConfirmedAsync(Kind.Issue, tbIssue.Id, tbIssueVersion, "Xuất nhầm", default))).Succeeded, "Không hủy được phiếu xuất.");
    Assert((await Supply(async s => await s.CloseAsync(tbApproved, await RequestVersion(tbApproved), "Ngừng cấp vật tư này", default), admin.Id, AppRoles.Admin)).Succeeded, "Không đóng được yêu cầu.");
    var laterEvents = (await Notify(s => s.PageAsync(default), asker.Id, AppRoles.NhanVien)).Events;
    Assert(laterEvents.Count(item => item.IsNew) == 2 && laterEvents.Any(item => item is { Kind: NotificationEventKind.IssueCancelled, IsNew: true, Reason: "Xuất nhầm" } && item.IssueCode == tbIssueCode)
        && laterEvents.Any(item => item is { Kind: NotificationEventKind.Closed, IsNew: true, Reason: "Ngừng cấp vật tư này" }) && laterEvents.Count == 5, "Thiếu tin hủy phiếu xuất/đóng yêu cầu hoặc đánh dấu Mới sai.");
    await Db(db => db.YeuCauCapPhats.Where(row => row.Id == tbRejected).ExecuteUpdateAsync(set => set.SetProperty(row => row.NgayTao, DateTimeOffset.UtcNow.AddDays(-NotificationService.Days - 2)).SetProperty(row => row.NgayDuyet, DateTimeOffset.UtcNow.AddDays(-NotificationService.Days - 1))));
    Assert((await Notify(s => s.PageAsync(default), asker.Id, AppRoles.NhanVien)).Events.All(item => item.RequestId != tbRejected), "Tin quá 30 ngày vẫn hiện.");
    // Thủ kho tự xin vật tư rồi tự xuất: có tin được duyệt, không có tin xuất hàng do chính mình làm.
    var ownRequest = await CreateRequest(keeperId, AppRoles.ThuKho, (tbItem.Id, 1));
    Assert((await ApproveAll(ownRequest, admin.Id)).Succeeded, "Không duyệt được yêu cầu của Thủ kho.");
    var ownIssue = await SaveLinked(ownRequest, tbItem.Id, 1);
    Assert(ownIssue.Succeeded && (await ConfirmLinked(ownIssue.Id)).Succeeded, "Thủ kho không tự xuất được.");
    var ownEvents = (await Notify(s => s.PageAsync(default), keeperId, AppRoles.ThuKho)).Events.Where(item => item.RequestId == ownRequest).ToList();
    Assert(ownEvents.Count == 1 && ownEvents[0].Kind == NotificationEventKind.Approved, "Tự xuất hàng cho yêu cầu của mình cũng thành tin.");
    Assert((await ApproveAll(await CreateRequest(asker.Id, AppRoles.NhanVien, (tbItem.Id, 1)), admin.Id)).Succeeded, "Không duyệt được yêu cầu chờ xuất.");

    await CreateRequest(asker.Id, AppRoles.NhanVien, (tbItem.Id, 1));
    var adminTasks = (await Notify(s => s.PageAsync(default), admin.Id, AppRoles.Admin)).Tasks;
    var (waiting, countsWaiting) = (await Query(db => db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.ChoDuyet)), await Query(db => db.KiemKes.CountAsync(row => row.TrangThai == TrangThaiKiemKe.ChoDuyet)));
    Assert(waiting > 0 && adminTasks.SingleOrDefault(task => task.Kind == NotificationTaskKind.ApproveRequests)?.Count == waiting
        && (adminTasks.SingleOrDefault(task => task.Kind == NotificationTaskKind.ApproveCounts)?.Count ?? 0) == countsWaiting
        && adminTasks.Any(task => task is { Kind: NotificationTaskKind.Reorder, Counted: false }) && adminTasks.All(task => task.Kind is not (NotificationTaskKind.IssueRequests or NotificationTaskKind.FinishRequests))
        && await Notify(s => s.BadgeAsync(default), admin.Id, AppRoles.Admin) == waiting + countsWaiting, "Việc chờ của Quản trị viên sai hoặc tính cả hàng cần đặt vào chuông.");
    var keeperTasks = (await Notify(s => s.PageAsync(default), keeperId, AppRoles.ThuKho)).Tasks;
    var (toIssue, issuing) = (await Query(db => db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.DaDuyet)), await Query(db => db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.DangCapPhat)));
    Assert(toIssue > 0 && keeperTasks.SingleOrDefault(task => task.Kind == NotificationTaskKind.IssueRequests)?.Count == toIssue
        && (keeperTasks.SingleOrDefault(task => task.Kind == NotificationTaskKind.FinishRequests)?.Count ?? 0) == issuing
        && keeperTasks.All(task => task.Kind is not (NotificationTaskKind.ApproveRequests or NotificationTaskKind.ApproveCounts)), "Việc chờ của Thủ kho sai.");
    var keeperNotice = WebUtility.HtmlDecode((await w.PageAsync("/Notifications")).Html);
    Assert(keeperNotice.Contains($"{toIssue} yêu cầu đã duyệt, chờ xuất hàng") && keeperNotice.Contains($"/SupplyRequests?status={(int)TrangThaiYeuCau.DaDuyet}") && keeperNotice.Contains("/Reorders") && keeperNotice.Contains("Để biết")
        && WebUtility.HtmlDecode((await a.PageAsync("/Notifications")).Html).Contains($"{waiting} yêu cầu cấp phát chờ bạn duyệt")
        && Regex.IsMatch((await w.PageAsync("/Stocks")).Html, "<span class=\"notification-badge\"[^>]*>\\d+</span>"), "Trang Thông báo/chuông của Thủ kho hoặc Quản trị viên sai.");
    Pass("Thông báo: tin hủy phiếu xuất và đóng yêu cầu; bỏ tin quá 30 ngày và tin do chính mình làm; việc chờ đúng vai trò, tự khớp số liệu; hàng cần đặt chỉ để biết");

    // ----- Tiêu hao theo bộ phận. Danh mục, bộ phận, sản phẩm riêng; dời ngày lịch sử để có tháng trước. -----
    async Task<T> Consume<T>(Func<ConsumptionService, Task<T>> action, string? userId = null, string role = AppRoles.ThuKho)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? keeperId, role);
        return await action(scope.ServiceProvider.GetRequiredService<ConsumptionService>());
    }
    var thCategory = new DanhMuc { MaDanhMuc = "TH", TenDanhMuc = "Tiêu hao thử" };
    var thA = new BoPhan { MaBoPhan = "TH-A", TenBoPhan = "Phân xưởng A" }; var thB = new BoPhan { MaBoPhan = "TH-B", TenBoPhan = "Phân xưởng B" };
    var th1 = new SanPham { MaSanPham = "TH-1", TenSanPham = "Găng tay", DanhMuc = thCategory, DonViTinhId = unit.Id };
    var th2 = new SanPham { MaSanPham = "TH-2", TenSanPham = "Khẩu trang", DanhMuc = thCategory, DonViTinhId = unit.Id };
    await Db(async db => { db.AddRange(thCategory, thA, thB, th1, th2); await db.SaveChangesAsync(); });
    await Confirm(Kind.Receipt, await Save(Kind.Receipt, Draft(th1.Id, 100, 10)));
    await Confirm(Kind.Receipt, await Save(Kind.Receipt, Draft(th2.Id, 50, 20)));
    async Task<int> Consumed(BoPhan to, SanPham item, decimal quantity)
    {
        var id = await Save(Kind.Issue, new WarehouseDocumentEdit { WarehouseId = kho.Id, PartnerId = to.Id, Lines = [new() { ProductId = item.Id, LocationId = location.Id, Quantity = quantity }] });
        await Confirm(Kind.Issue, id); return id;
    }
    async Task CancelIssue(int id) { var version = await Version(Kind.Issue, id); Assert((await Run(s => s.CancelConfirmedAsync(Kind.Issue, id, version, "Xuất nhầm", default))).Succeeded, "Không hủy được phiếu xuất."); }
    var vnNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
    var thisMonth = new DateOnly(vnNow.Year, vnNow.Month, 1);
    // Ngày 2 lúc 12:00 giờ Việt Nam của tháng cách đây <paramref name="back"/> tháng.
    DateTimeOffset MonthDay(int back) => new(thisMonth.AddMonths(-back).AddDays(1).ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(7));
    Task MoveIssue(int id, int back) => Db(db => db.LichSuKhos.Where(row => row.ChiTietPhieuXuat!.PhieuXuatId == id).ExecuteUpdateAsync(set => set.SetProperty(row => row.NgayTao, MonthDay(back))));
    await Consumed(thA, th1, 5);
    await Consumed(thA, th2, 2);
    await Consumed(thB, th1, 3);
    await MoveIssue(await Consumed(thA, th1, 4), 1);
    await CancelIssue(await Consumed(thB, th2, 1));
    await MoveIssue(await Consumed(thB, th1, 2), 2);
    var crossing = await Consumed(thA, th2, 1); await MoveIssue(crossing, 1); await CancelIssue(crossing);

    Assert(Redirect(await anonymous.GetAsync("/Consumption")), "Khách mở được báo cáo tiêu hao.");
    Denied(await e.GetAsync("/Consumption")); Denied(await e.GetAsync("/Consumption/Export"));
    await Forbidden(() => Consume(s => s.GetAsync(new(), default), employee.Id, AppRoles.Admin));
    var usage = await Consume(s => s.GetAsync(new() { CategoryId = thCategory.Id }, default));
    var (usageA, usageB) = (usage.Departments[0], usage.Departments[1]);
    Assert(usage.Month == thisMonth && usage.Departments.Count == 2 && usageA.Id == thA.Id && usageB.Id == thB.Id
        && usageA is { Value: 70, Previous: 60, Documents: 2 } && usageA.Trend.SequenceEqual([0m, 0m, 0m, 0m, 60m, 70m])
        && usageB is { Value: 30, Previous: 0, Documents: 1 } && usageB.Trend.SequenceEqual([0m, 0m, 0m, 20m, 0m, 30m]) && usage.Total == 100 && usage.PreviousTotal == 60,
        "Tiêu hao theo bộ phận sai: " + string.Join("; ", usage.Departments.Select(row => $"{row.Code} {row.Value}/{row.Previous}/{row.Documents} [{string.Join(",", row.Trend)}]")));
    Assert(usage.Lines.Select(line => (line.DepartmentId, line.Code, line.Quantity, line.Value, line.PreviousQuantity, line.PreviousValue))
        .SequenceEqual([(thA.Id, "TH-1", 5m, 50m, 4m, 40m), (thA.Id, "TH-2", 1m, 20m, 1m, 20m), (thB.Id, "TH-1", 3m, 30m, 0m, 0m)]), "Chi tiết vật tư theo bộ phận sai (phiếu hủy phải trừ ở tháng hủy).");
    var stockIssued = (await Report(new() { From = thisMonth, To = DateOnly.FromDateTime(vnNow.DateTime), CategoryId = thCategory.Id })).Totals.Issued;
    Assert(stockIssued == usage.Total, $"Tiêu hao ({usage.Total}) khác cột Xuất của báo cáo nhập–xuất–tồn ({stockIssued}).");
    var previousUsage = await Consume(s => s.GetAsync(new() { CategoryId = thCategory.Id, Month = thisMonth.AddMonths(-1).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture) }, default));
    var onlyB = await Consume(s => s.GetAsync(new() { CategoryId = thCategory.Id, DepartmentId = thB.Id }, default));
    Assert(previousUsage.Total == 60 && previousUsage.PreviousTotal == 20 && onlyB.Departments.Single().Id == thB.Id && onlyB.Lines.All(line => line.DepartmentId == thB.Id) && onlyB.Total == 30,
        "Chọn tháng trước hoặc lọc bộ phận sai.");
    Pass("Tiêu hao theo bộ phận: chỉ Admin/Thủ kho; giá trị theo tháng xác nhận, phiếu hủy trừ ở tháng hủy; so với tháng trước; 6 tháng; khớp cột Xuất của báo cáo nhập–xuất–tồn; lọc tháng/bộ phận");

    var usageQuery = $"categoryId={thCategory.Id}";
    var usageHtml = WebUtility.HtmlDecode((await w.PageAsync("/Consumption?" + usageQuery)).Html);
    Assert(usageHtml.Contains("Phân xưởng A") && usageHtml.Contains("Găng tay") && usageHtml.Contains("+10 (+16,7%)") && usageHtml.Contains($"/Consumption/Export?month={thisMonth:yyyy-MM}&categoryId={thCategory.Id}") && WebUtility.HtmlDecode((await w.PageAsync("/")).Html).Contains(">Tiêu hao theo bộ phận</span>")
        && !WebUtility.HtmlDecode((await e.PageAsync("/")).Html).Contains(">Tiêu hao theo bộ phận</span>"), "Trang/menu tiêu hao sai.");
    foreach (var bad in new[] { "month=2026-13", "month=1999-01", "month=abc" }) Assert((await w.GetAsync("/Consumption?" + bad)).StatusCode == HttpStatusCode.BadRequest, "Nhận tháng không hợp lệ: " + bad);
    var usageSheet = await Xlsx(await w.GetAsync($"/Consumption/Export?{usageQuery}&month={thisMonth:yyyy-MM}"), $"tieu-hao-bo-phan-{thisMonth:yyyyMM}");
    var sumRows = usageSheet.SkipWhile(row => row[0].Text != "TỔNG THEO BỘ PHẬN").ToList();
    Assert(usageSheet.All(row => row.Count == 10) && usageSheet[1][0].Text == "Phân xưởng A" && usageSheet[1][1].Text == "TH-1" && Num(usageSheet[1][5], 5) && Num(usageSheet[1][6], 50) && Num(usageSheet[1][8], 40) && Num(usageSheet[1][9], 10)
        && sumRows[1][0].Text == "Phân xưởng A" && Num(sumRows[1][2], 2) && Num(sumRows[1][6], 70) && Num(sumRows[1][8], 60) && Num(sumRows[1][9], 10)
        && sumRows[3][0].Text == "Tổng cộng" && Num(sumRows[3][6], 100) && usageSheet.Any(row => row[0].Text == "6 THÁNG GẦN NHẤT (đ)" && row[6].Text == thisMonth.ToString("MM/yyyy", System.Globalization.CultureInfo.InvariantCulture))
        && usageSheet.Any(row => row[0].Text == "Phân xưởng B" && Num(row[4], 20) && Num(row[6], 30)), "Excel tiêu hao sai cột, số hoặc dòng tổng.");
    Pass("Tiêu hao theo bộ phận: trang, menu đúng vai trò, từ chối tháng không hợp lệ; Excel có chi tiết, tổng theo bộ phận và 6 tháng (ô số)");

    // ----- Chốt sổ tháng. Tháng trước đã có lịch sử TH-* (dời ngày ở phần tiêu hao). Cuối phần mở lại sổ để không ảnh hưởng phần sau. -----
    async Task<T> Closing<T>(Func<MonthCloseService, Task<T>> action, string? userId = null, string role = AppRoles.Admin)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? admin.Id, role);
        return await action(scope.ServiceProvider.GetRequiredService<MonthCloseService>());
    }
    var lastMonth = thisMonth.AddMonths(-1);
    var lastKey = MonthCloseService.Key(lastMonth);
    var lastLabel = MonthCloseService.Label(lastMonth);
    Assert(Redirect(await anonymous.GetAsync("/MonthCloses")), "Khách mở được chốt sổ.");
    foreach (var session in new[] { w, e })
    {
        Denied(await session.GetAsync("/MonthCloses"));
        Denied(await session.PostAsync("/MonthCloses/Close", new() { ["month"] = lastKey }, formPath: "/Account/ChangePassword"));
    }
    await Forbidden(() => Closing(s => s.CloseAsync(lastKey, default), keeperId, AppRoles.ThuKho));
    await Forbidden(() => Closing(s => s.ListAsync(default), employee.Id, AppRoles.Admin));
    Assert((await a.PostAsync("/MonthCloses/Close", new() { ["month"] = lastKey }, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Chốt sổ không cần mã chống giả mạo.");
    foreach (var bad in new string?[] { MonthCloseService.Key(thisMonth), MonthCloseService.Key(thisMonth.AddMonths(1)), "2026-13", "1999-12", "abc", "", null })
        Assert(!(await Closing(s => s.CloseAsync(bad, default))).Succeeded, "Chốt được tháng chưa qua hoặc không hợp lệ: " + bad);
    var notYet = await Closing(s => s.CloseAsync(MonthCloseService.Key(thisMonth), default));
    Assert(notYet.Errors.Any(error => error.Contains("chưa kết thúc")) && !await Query(db => db.ChotSoThangs.AnyAsync()), "Thông báo chốt tháng đang diễn ra sai hoặc vẫn lưu.");
    // Chỉ tháng gần nhất chưa chốt có nút chính; tháng trước khi có biến động kho ghi rõ.
    var primaryClose = new Regex("btn btn-primary btn-sm\">Chốt sổ tháng (\\d\\d/\\d{4})<");
    string PrimaryClose(string html) => string.Join(",", primaryClose.Matches(html).Select(match => match.Groups[1].Value));
    var openList = await Closing(s => s.ListAsync(default));
    var firstAt = (await Query(db => db.LichSuKhos.MinAsync(row => row.NgayTao))).ToOffset(TimeSpan.FromHours(7));
    var openListHtml = WebUtility.HtmlDecode((await a.PageAsync("/MonthCloses")).Html);
    Assert(PrimaryClose(openListHtml) == lastLabel && openList.FirstActivity == new DateOnly(firstAt.Year, firstAt.Month, 1)
        && openListHtml.Contains("Chưa có biến động kho") == openList.Months.Any(item => item.Ended && !item.Closed && item.Month < openList.FirstActivity)
        && openListHtml.Contains("<span class=\"visually-hidden\">Thao tác</span>") && openListHtml.Contains("/Guide#chot-so"),
        "Danh sách tháng chưa chốt sai nút chính, ghi chú tháng chưa có biến động, tiêu đề cột thao tác hoặc liên kết hướng dẫn: " + PrimaryClose(openListHtml));
    Assert(Redirect(await a.PostAsync("/MonthCloses/Close", new() { ["month"] = lastKey }, formPath: "/MonthCloses")), "Chốt sổ qua HTTP thất bại.");
    var monthRow = await Query(db => db.ChotSoThangs.AsNoTracking().SingleAsync());
    Assert(monthRow.Thang == lastMonth && monthRow.NguoiChotId == admin.Id && monthRow.SoDong > 0, "Bản chốt lưu sai tháng/người chốt.");
    Assert((await Closing(s => s.CloseAsync(lastKey, default))).Errors.Any(error => error.Contains("đã chốt sổ rồi")), "Chốt một tháng hai lần.");
    var closedDetails = (await Closing(s => s.DetailsAsync(lastMonth, default)))!;
    var th1Row = closedDetails.Rows.Single(row => row.Code == "TH-1");
    Assert(closedDetails.Check.Matches && th1Row is { OpeningQuantity: -2, IssuedQuantity: 4, IssuedValue: 40, ClosingQuantity: -6, ReceivedQuantity: 0 }
        && closedDetails.Rows.Single(row => row.Code == "TH-2") is { IssuedQuantity: 1, ClosingQuantity: -1 },
        "Số liệu bản chốt sai: " + string.Join("; ", closedDetails.Rows.Where(row => row.Code.StartsWith("TH-")).Select(row => $"{row.Code} {row.OpeningQuantity}/{row.IssuedQuantity}/{row.ClosingQuantity}")));
    var reportTotals = (await Report(new() { From = lastMonth, To = thisMonth.AddDays(-1) })).Totals;
    Assert(reportTotals.Issued == monthRow.GiaTriXuat && reportTotals.Received == monthRow.GiaTriNhap, $"Bản chốt ({monthRow.GiaTriNhap}/{monthRow.GiaTriXuat}) khác báo cáo nhập–xuất–tồn ({reportTotals.Received}/{reportTotals.Issued}).");
    var monthListHtml = WebUtility.HtmlDecode((await a.PageAsync("/MonthCloses")).Html);
    Assert(monthListHtml.Contains($"Đã chốt sổ tháng {lastLabel}") && monthListHtml.Contains("Đã chốt") && monthListHtml.Contains("Đang diễn ra") && monthListHtml.Contains($"/MonthCloses/Details/{lastKey}")
        && !monthListHtml.Contains($"Chốt sổ tháng {MonthCloseService.Label(thisMonth)}"), "Trang danh sách chốt sổ sai.");
    var closeHtml = WebUtility.HtmlDecode((await a.PageAsync($"/MonthCloses/Details/{lastKey}")).Html);
    Assert(closeHtml.Contains("Khớp.") && closeHtml.Contains("Tải bản đã chốt (Excel)") && closeHtml.Contains($"/MonthCloses/Export/{lastKey}"), "Trang bản chốt sai.");
    foreach (var bad in new[] { "/MonthCloses/Details/2026-13", "/MonthCloses/Details/" + MonthCloseService.Key(lastMonth.AddMonths(-1)), "/MonthCloses/Export/abc" })
        Assert((await a.GetAsync(bad)).StatusCode == HttpStatusCode.NotFound, "Mở được tháng chưa chốt hoặc sai: " + bad);
    var closeSheet = await Xlsx(await a.GetAsync($"/MonthCloses/Export/{lastKey}"), $"chot-so-{lastMonth:yyyyMM}");
    var th1Cells = closeSheet.Single(row => row[0].Text == "TH-1");
    Assert(closeSheet[0].Count == 20 && th1Cells.Count == 20 && Num(th1Cells[4], -2) && Num(th1Cells[8], 4) && Num(th1Cells[9], 40) && Num(th1Cells[10], 0) && Num(th1Cells[12], 0) && Num(th1Cells[18], -6)
        && closeSheet.Any(row => row[0].Text == "Tổng giá trị" && Num(row[9], monthRow.GiaTriXuat)) && closeSheet.Any(row => row[0].Text == "Đối chiếu hiện tại" && row[1].Text == "Khớp bản đã chốt"),
        "Excel bản chốt sai cột, số hoặc ghi chú.");
    var monthQuery = $"/Reports?from={lastMonth:yyyy-MM-dd}&to={thisMonth.AddDays(-1):yyyy-MM-dd}";
    var bannerHtml = WebUtility.HtmlDecode((await w.PageAsync(monthQuery)).Html);
    Assert(bannerHtml.Contains($"Tháng {lastLabel} đã chốt sổ") && bannerHtml.Contains("Số liệu khớp bản đã chốt")
        && !WebUtility.HtmlDecode((await w.PageAsync($"/Reports?from={lastMonth:yyyy-MM-dd}&to={lastMonth.AddDays(9):yyyy-MM-dd}")).Html).Contains("đã chốt sổ"), "Báo cáo không ghi tháng đã chốt (hoặc ghi cả khi kỳ không trọn tháng).");
    Pass("Chốt sổ tháng: chỉ Admin, có CSRF; chỉ chốt tháng đã qua, không chốt hai lần; bản chốt khớp báo cáo; trang, Excel (ô số) và báo cáo tháng ghi Đã chốt");

    // Chốt thêm tháng trước nữa: danh sách đối chiếu nhiều tháng bằng một lần tính, mỗi tháng phải đúng số của riêng nó.
    var olderMonth = lastMonth.AddMonths(-1); var olderKey = MonthCloseService.Key(olderMonth);
    Assert((await Closing(s => s.CloseAsync(olderKey, default))).Succeeded, "Không chốt được tháng trước nữa.");
    var older = (await Closing(s => s.DetailsAsync(olderMonth, default)))!;
    Assert(older.Check.Matches && older.Rows.Single(row => row.Code == "TH-1") is { OpeningQuantity: 0, IssuedQuantity: 2, IssuedValue: 20, ClosingQuantity: -2 } && !older.Rows.Any(row => row.Code == "TH-2"),
        "Bản chốt tháng trước nữa sai: " + string.Join("; ", older.Rows.Where(row => row.Code.StartsWith("TH-")).Select(row => $"{row.Code} {row.OpeningQuantity}/{row.IssuedQuantity}/{row.ClosingQuantity}")));
    var twoList = await Closing(s => s.ListAsync(default));
    var twoListHtml = WebUtility.HtmlDecode((await a.PageAsync("/MonthCloses")).Html);
    Assert(twoList.Months.Count(item => item.Closed && item.Check!.Matches) == 2 && PrimaryClose(twoListHtml) == MonthCloseService.Label(olderMonth.AddMonths(-1))
        && twoListHtml.Contains("Giá trị của tháng đã chốt lấy từ bản chốt"), "Danh sách hai tháng đã chốt sai đối chiếu hoặc nút chính.");
    Pass("Chốt sổ tháng: đối chiếu nhiều tháng đã chốt cùng lúc, mỗi tháng đúng số riêng; nút chính chuyển sang tháng kế tiếp cần chốt");

    var movedHistory = await Query(db => db.LichSuKhos.Where(row => row.SanPham.MaSanPham == "TH-1" && row.NgayTao >= CatalogOperations.VietnamStart(lastMonth) && row.NgayTao < CatalogOperations.VietnamStart(thisMonth))
        .Select(row => new { row.Id, row.NgayTao }).FirstAsync());
    await Db(db => db.LichSuKhos.Where(row => row.Id == movedHistory.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.NgayTao, DateTimeOffset.UtcNow)));
    var drift = (await Closing(s => s.DetailsAsync(lastMonth, default)))!.Check;
    var driftHtml = WebUtility.HtmlDecode((await w.PageAsync(monthQuery)).Html);
    var driftList = await Closing(s => s.ListAsync(default));
    Assert(!drift.Matches && drift.Mismatches == 1 && drift.Examples.Single().StartsWith("TH-1") && driftHtml.Contains("lệch 1 dòng")
        && WebUtility.HtmlDecode((await a.PageAsync("/MonthCloses")).Html).Contains("Lệch 1 dòng")
        && driftList.Months.Single(item => item.Month == lastMonth).Check!.Mismatches == 1 && driftList.Months.Single(item => item.Month == olderMonth).Check!.Matches,
        "Không phát hiện số liệu bị sửa sau khi chốt, hoặc báo lệch cả tháng không bị sửa.");
    await Db(db => db.LichSuKhos.Where(row => row.Id == movedHistory.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.NgayTao, movedHistory.NgayTao)));
    Assert((await Closing(s => s.DetailsAsync(lastMonth, default)))!.Check.Matches, "Trả lại lịch sử mà vẫn báo lệch.");

    await Db(async db => { db.ChotSoThangs.Add(new ChotSoThang { Thang = thisMonth, NguoiChotId = admin.Id, SoLieu = "[]" }); await db.SaveChangesAsync(); });
    var blockedDraft = await Save(Kind.Receipt, Draft(th1.Id, 1, 10));
    var historyAtClose = await Query(db => db.LichSuKhos.CountAsync());
    var blockedConfirm = await Run(async s => await s.ConfirmAsync(Kind.Receipt, blockedDraft, await Version(Kind.Receipt, blockedDraft), default));
    Assert(!blockedConfirm.Succeeded && blockedConfirm.Errors.Any(error => error.Contains("Sổ kho đã chốt")) && await Query(db => db.LichSuKhos.CountAsync()) == historyAtClose
        && await Query(db => db.PhieuNhaps.AnyAsync(row => row.Id == blockedDraft && row.TrangThai == TrangThaiChungTu.Nhap)), "Ghi được thay đổi tồn vào tháng đã chốt.");
    await Db(db => db.ChotSoThangs.Where(row => row.Thang == thisMonth).ExecuteDeleteAsync());
    Pass("Chốt sổ tháng: phát hiện số liệu bị sửa sau khi chốt (trang, báo cáo); chặn ghi tồn khi giờ máy chủ nằm trong tháng đã chốt");

    foreach (var reason in new[] { "", "   ", new string('x', 501) })
        Assert(!(await Closing(s => s.ReopenAsync(lastKey, reason, default))).Succeeded, "Mở lại sổ với lý do sai.");
    Assert((await a.PostAsync("/MonthCloses/Reopen/2026-13", new() { ["reason"] = "Thử" }, formPath: $"/MonthCloses/Details/{lastKey}")).StatusCode == HttpStatusCode.NotFound
        && (await Closing(s => s.ReopenAsync(MonthCloseService.Key(lastMonth.AddMonths(-2)), "Thử", default))).NotFound, "Mở lại tháng chưa chốt không báo không tìm thấy.");
    var longReason = new string('x', 501);
    var rejectedReopen = await a.PostAsync($"/MonthCloses/Reopen/{lastKey}", new() { ["reason"] = longReason }, formPath: $"/MonthCloses/Details/{lastKey}");
    var rejectedHtml = WebUtility.HtmlDecode(await rejectedReopen.Content.ReadAsStringAsync());
    Assert(rejectedReopen.StatusCode == HttpStatusCode.OK && rejectedHtml.Contains("Lý do tối đa 500 ký tự") && rejectedHtml.Contains(longReason + "</textarea>")
        && rejectedHtml.Contains("is-invalid") && rejectedHtml.Contains("aria-describedby=\"reopen-error\"") && await Query(db => db.ChotSoThangs.AnyAsync(row => row.Thang == lastMonth)),
        "Mở lại sổ bị từ chối không báo lỗi tại ô lý do hoặc làm mất chữ đã gõ.");
    Assert((await Closing(s => s.ReopenAsync(olderKey, "Kiểm thử chốt nhiều tháng", default))).Succeeded, "Không mở lại được tháng trước nữa.");
    Denied(await w.PostAsync($"/MonthCloses/Reopen/{lastKey}", new() { ["reason"] = "Thử" }, formPath: "/Account/ChangePassword"));
    Assert(Redirect(await a.PostAsync($"/MonthCloses/Reopen/{lastKey}", new() { ["reason"] = "Cần chốt lại" }, formPath: $"/MonthCloses/Details/{lastKey}")) && !await Query(db => db.ChotSoThangs.AnyAsync()), "Không mở lại được sổ.");
    var closeAudit = await Query(db => db.NhatKyHoatDongs.AsNoTracking().Where(row => row.LoaiDoiTuong == MonthCloseService.AuditType && row.KhoaDoiTuong == lastKey).OrderBy(row => row.Id).ToListAsync());
    Assert(closeAudit.Select(row => row.LoaiThaoTac).SequenceEqual(["Chốt sổ tháng", "Mở lại sổ tháng"]) && closeAudit.All(row => row.NguoiThucHienId == admin.Id) && System.Text.Json.JsonDocument.Parse(closeAudit[1].DuLieuThayDoi!).RootElement.GetProperty("LyDo").GetString() == "Cần chốt lại",
        "Nhật ký chốt/mở lại sổ sai.");
    Assert(WebUtility.HtmlDecode((await a.PageAsync("/")).Html).Contains(">Chốt sổ tháng</span>") && !WebUtility.HtmlDecode((await w.PageAsync("/")).Html).Contains(">Chốt sổ tháng</span>"), "Menu chốt sổ sai vai trò.");
    Pass("Chốt sổ tháng: mở lại cần lý do (≤ 500 ký tự), báo lỗi tại ô và giữ chữ đã gõ; chỉ Admin; nhật ký ghi chốt và mở lại; menu chỉ Admin thấy");

    // --- Trang tổng quan: việc cần làm, yêu cầu của nhân viên, nhãn dễ hiểu ---
    var homeRequest = await CreateRequest(employee.Id, AppRoles.NhanVien, (supplies[0].Id, 1));
    var homeCode = await Query(db => db.YeuCauCapPhats.Where(row => row.Id == homeRequest).Select(row => row.MaYeuCau).SingleAsync());
    var dashboardAdmin = (await a.PageAsync("/")).Html;
    var dashboardAdminText = WebUtility.HtmlDecode(dashboardAdmin);
    var waitingCount = await Query(db => db.YeuCauCapPhats.CountAsync(row => row.TrangThai == TrangThaiYeuCau.ChoDuyet));
    Assert(dashboardAdminText.Contains("Việc cần làm") && dashboardAdminText.Contains($"{waitingCount} yêu cầu cấp phát chờ bạn duyệt") && dashboardAdminText.Contains($"/SupplyRequests?status={(int)TrangThaiYeuCau.ChoDuyet}"),
        "Tổng quan của Admin thiếu việc chờ duyệt hoặc liên kết lọc.");
    var draftReceipts = await Query(db => db.PhieuNhaps.CountAsync(row => row.TrangThai == TrangThaiChungTu.Nhap));
    Assert(draftReceipts == 0 ? !dashboardAdminText.Contains("phiếu nhập nháp chưa xác nhận") : dashboardAdminText.Contains($"{draftReceipts} phiếu nhập nháp chưa xác nhận") && dashboardAdminText.Contains("/Receipts?status=0"),
        "Việc cần làm đếm sai phiếu nhập nháp.");
    Assert(dashboardAdminText.Contains($"/SupplyRequests/Details/{homeRequest}"), "Nhật ký trên tổng quan không dẫn tới yêu cầu vừa tạo.");
    foreach (var label in new[] { "Tải 6 chỉ số (.csv)", "Dưới mức tối thiểu", "Số liệu lúc" })
        Assert(dashboardAdminText.Contains(label), "Tổng quan thiếu nhãn: " + label);
    foreach (var label in new[] { "Min-Stock", "Dashboard Tổng quan", "Trung bình Nhập - Xuất", "Xuất Excel (.csv)" })
        Assert(!dashboardAdminText.Contains(label), "Tổng quan còn nhãn cũ: " + label);
    Assert(Regex.Matches(dashboardAdmin, "class=\"ov-order\"").Count == Regex.Matches(dashboardAdminText, @"/Receipts/Create\?productId=\d+").Count,
        "Nút Nhập hàng trên tổng quan không chọn sẵn sản phẩm.");
    var dashboardStaff = WebUtility.HtmlDecode((await e.PageAsync("/")).Html);
    Assert(dashboardStaff.Contains("Yêu cầu cấp phát của bạn") && dashboardStaff.Contains("/SupplyRequests/Create") && dashboardStaff.Contains($"/SupplyRequests/Details/{homeRequest}")
        && dashboardStaff.Contains($"title=\"{homeCode}\"") && dashboardStaff.Contains("Chờ duyệt") && !dashboardStaff.Contains("Việc cần làm"),
        "Tổng quan của Nhân viên thiếu yêu cầu của mình hoặc lộ việc của thủ kho.");
    var dashboardOther = WebUtility.HtmlDecode((await e2.PageAsync("/")).Html);
    Assert(!dashboardOther.Contains($"/SupplyRequests/Details/{homeRequest}"), "Nhân viên thấy yêu cầu của người khác trên tổng quan.");
    Assert(Redirect(await e.PostAsync($"/SupplyRequests/Cancel/{homeRequest}", new() { ["rowVersion"] = await RequestVersion(homeRequest) }, formPath: $"/SupplyRequests/Details/{homeRequest}")), "Không hủy được yêu cầu thử của trang tổng quan.");
    Pass("Tổng quan: việc cần làm dẫn tới danh sách đã lọc; nhân viên thấy yêu cầu của mình; nhật ký có liên kết; nhãn tiếng Việt dễ hiểu");

    await Db(async db =>
    {
        foreach (var stock in await db.TonKhos.AsNoTracking().ToListAsync())
        {
            var history = await db.LichSuKhos.AsNoTracking().Where(row => row.SanPhamId == stock.SanPhamId && row.ViTriKhoId == stock.ViTriKhoId).OrderBy(row => row.Id).ToListAsync();
            Assert(history.Sum(row => row.SoLuongBienDong) == stock.SoLuong && history.Last().GiaTriTonSau == stock.GiaTriTon, "Tồn không khớp lịch sử.");
            for (var i = 1; i < history.Count; i++) Assert(history[i - 1].SoLuongSau == history[i].SoLuongTruoc && history[i - 1].GiaTriTonSau == history[i].GiaTriTonTruoc, "Chuỗi lịch sử đứt đoạn.");
        }
        Assert(!await db.TonKhos.AnyAsync(row => row.SoLuong < 0), "Có tồn âm.");
    });
    Pass("Đối soát toàn bộ tồn và chuỗi số lượng/giá trị lịch sử");

    // --- Vai trò tự tạo: service đọc quyền của vai trò trong database ở mỗi thao tác. Phiên giả ghi vai trò Quản trị viên vẫn chỉ được quyền thật. ---
    async Task<T> RoleAdmin<T>(Func<RolePermissionService, Task<T>> action)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, AppRoles.Admin);
        return await action(scope.ServiceProvider.GetRequiredService<RolePermissionService>());
    }
    async Task SetClerkPermission(string roleId, string permission, bool on)
    {
        var editor = await RoleAdmin(s => s.EditorAsync(roleId, default)) ?? throw new AuthTestFailure("Không mở được vai trò tự tạo.");
        if (on) editor.Permissions.Add(permission); else editor.Permissions.Remove(permission);
        var saved = await RoleAdmin(s => s.SaveAsync(editor, default));
        Assert(saved.Succeeded, "Không lưu được quyền của vai trò tự tạo: " + string.Join("; ", saved.Errors));
    }
    var pqCategory = new DanhMuc { MaDanhMuc = "PQ", TenDanhMuc = "Phân quyền thử" };
    var pqItem = new SanPham { MaSanPham = "PQ-1", TenSanPham = "Vật tư phân quyền", DanhMuc = pqCategory, DonViTinhId = unit.Id };
    await Db(async db => { db.AddRange(pqCategory, pqItem); await db.SaveChangesAsync(); });
    var clerkRole = await RoleAdmin(s => s.SaveAsync(new RoleEditViewModel { Name = "Kế toán kho thử",
        Permissions = [AppPermissions.ViewProducts, AppPermissions.Receipts, AppPermissions.CancelConfirmed, AppPermissions.ApproveSupplies] }, default));
    Assert(clerkRole is { Succeeded: true, Id: not null }, "Không tạo được vai trò tự đặt: " + string.Join("; ", clerkRole.Errors));
    var clerkRoleId = clerkRole.Id!;
    var clerk = await Identity("Kế toán kho thử");
    var clerkReceipt = await Run(s => s.SaveAsync(Kind.Receipt, Draft(pqItem.Id, 4, 25), default), clerk.Id, AppRoles.Admin);
    Assert(clerkReceipt.Succeeded, "Vai trò có quyền nhập kho không lập được phiếu nhập: " + string.Join("; ", clerkReceipt.Errors));
    var clerkDraftVersion = await Version(Kind.Receipt, clerkReceipt.Id);
    Assert((await Run(s => s.ConfirmAsync(Kind.Receipt, clerkReceipt.Id, clerkDraftVersion, default), clerk.Id, AppRoles.Admin)).Succeeded && await Quantity(pqItem.Id) == 4,
        "Vai trò có quyền nhập kho không xác nhận được phiếu nhập.");
    // Thiếu quyền xuất kho: không lập phiếu xuất, không hủy phiếu xuất đã xác nhận dù có quyền hủy phiếu.
    await Forbidden(() => Run(s => s.SaveAsync(Kind.Issue, Draft(pqItem.Id, 1, 0, issue: true), default), clerk.Id, AppRoles.Admin));
    var confirmedIssue = await Query(db => db.PhieuXuats.Where(row => row.TrangThai == TrangThaiChungTu.DaXacNhan).OrderBy(row => row.Id).Select(row => row.Id).FirstAsync());
    var confirmedIssueVersion = await Version(Kind.Issue, confirmedIssue);
    await Forbidden(() => Run(s => s.CancelConfirmedAsync(Kind.Issue, confirmedIssue, confirmedIssueVersion, "Thử quyền", default), clerk.Id, AppRoles.Admin));
    Assert(await Version(Kind.Issue, confirmedIssue) == confirmedIssueVersion, "Hủy được phiếu xuất khi thiếu quyền xuất kho.");
    // Duyệt yêu cầu của nhân viên nhưng không tự gửi yêu cầu; việc chờ chỉ gồm phần việc của vai trò.
    var pqRequest = await CreateRequest(employee.Id, AppRoles.NhanVien, (pqItem.Id, 2));
    var clerkTasks = await Notify(s => s.WorkAsync(default), clerk.Id, AppRoles.Admin);
    Assert(clerkTasks.Any(task => task.Kind == NotificationTaskKind.ApproveRequests)
        && clerkTasks.All(task => task.Kind is not (NotificationTaskKind.IssueRequests or NotificationTaskKind.FinishRequests or NotificationTaskKind.ApproveCounts or NotificationTaskKind.ConfirmIssues)),
        "Việc chờ của vai trò tự tạo sai: " + string.Join(", ", clerkTasks.Select(task => task.Kind)));
    var clerkView = await Supply(s => s.DetailsAsync(pqRequest, default), clerk.Id, AppRoles.Admin);
    Assert(clerkView is { CanApprove: true, CanIssue: false, CanCancel: false }, "Vai trò có quyền duyệt không thấy đúng nút trên yêu cầu của nhân viên.");
    Assert((await ApproveAll(pqRequest, clerk.Id)).Succeeded && (await State(pqRequest)).Item1 == TrangThaiYeuCau.DaDuyet, "Vai trò tự tạo không duyệt được yêu cầu.");
    await Forbidden(() => Supply(s => s.CreateAsync(Request((pqItem.Id, 1)), default), clerk.Id, AppRoles.Admin));
    // Bỏ quyền hủy phiếu: lần bấm tiếp theo bị chặn ngay, không cần đăng nhập lại; trả quyền thì hủy được, tồn về như trước.
    Assert(await Run(s => s.DetailsAsync(Kind.Receipt, clerkReceipt.Id, default), clerk.Id, AppRoles.Admin) is { CanCancelConfirmed: true }, "Không hiện nút hủy phiếu đã xác nhận.");
    await SetClerkPermission(clerkRoleId, AppPermissions.CancelConfirmed, false);
    var clerkConfirmedVersion = await Version(Kind.Receipt, clerkReceipt.Id);
    Assert(await Run(s => s.DetailsAsync(Kind.Receipt, clerkReceipt.Id, default), clerk.Id, AppRoles.Admin) is { CanCancelConfirmed: false }, "Bỏ quyền mà vẫn hiện nút hủy phiếu.");
    await Forbidden(() => Run(s => s.CancelConfirmedAsync(Kind.Receipt, clerkReceipt.Id, clerkConfirmedVersion, "Nhập nhầm", default), clerk.Id, AppRoles.Admin));
    Assert(await Quantity(pqItem.Id) == 4, "Hủy được phiếu khi quyền đã bị bỏ.");
    await SetClerkPermission(clerkRoleId, AppPermissions.CancelConfirmed, true);
    var clerkCancel = await Run(s => s.CancelConfirmedAsync(Kind.Receipt, clerkReceipt.Id, clerkConfirmedVersion, "Nhập nhầm số lượng", default), clerk.Id, AppRoles.Admin);
    Assert(clerkCancel.Succeeded && await Quantity(pqItem.Id) == 0, "Trả quyền rồi mà không hủy được phiếu: " + string.Join("; ", clerkCancel.Errors));
    Assert(await Query(db => db.PhieuNhaps.AnyAsync(row => row.Id == clerkReceipt.Id && row.NguoiTaoId == clerk.Id && row.TrangThai == TrangThaiChungTu.DaHuySauXacNhan)), "Phiếu không ghi đúng người lập hoặc trạng thái hủy.");
    Pass("Vai trò tự tạo: service chỉ cho đúng quyền trong database (không tin vai trò ghi trong phiên); nhập kho và duyệt yêu cầu được, xuất kho và gửi yêu cầu bị chặn; bỏ hoặc trả quyền có hiệu lực ngay");

    // ----- Bắt đầu dùng thật: xóa dữ liệu thử, chỉ giữ tài khoản. Chạy cuối vì xóa toàn bộ dữ liệu của bộ kiểm thử. -----
    // Thư mục tạm đóng vai thư mục app trên máy chủ: App_Data có ảnh sản phẩm và trạng thái sao lưu.
    trialRoot = Path.Combine(Path.GetTempPath(), "qlk-xoa-du-lieu-thu-" + Guid.NewGuid().ToString("N"));
    var trialImages = Path.Combine(trialRoot, "App_Data", "ProductImages");
    var trialBackup = Path.Combine(trialRoot, "SaoLuu", "20261207-120000");
    var trialStatus = Path.Combine(trialRoot, "App_Data", "backup-status.json");
    Directory.CreateDirectory(trialImages); Directory.CreateDirectory(trialBackup);
    string[] storedImages = [Guid.NewGuid().ToString("N") + ".jpg", Guid.NewGuid().ToString("N") + ".webp"];
    string[] otherFiles = ["ghi-chu.txt", "khong-phai-anh.jpg"];
    foreach (var name in storedImages.Concat(otherFiles)) File.WriteAllText(Path.Combine(trialImages, name), "x");
    var mainName = database.Name;
    void TrialBackup(bool ok, DateTimeOffset? success, string backedUp, bool bak = true)
    {
        File.WriteAllText(trialStatus, System.Text.Json.JsonSerializer.Serialize(new { ok, lastAttempt = DateTimeOffset.Now.ToString("o"), lastSuccess = success?.ToString("o"), folder = trialBackup, message = ok ? "Sao lưu và khôi phục thử thành công." : "Không thấy ổ E:", warnings = Array.Empty<string>() }));
        File.WriteAllText(Path.Combine(trialBackup, "manifest.json"), System.Text.Json.JsonSerializer.Serialize(new { version = 1, database = backedUp }));
        if (bak) File.WriteAllText(Path.Combine(trialBackup, mainName + ".bak"), "bak"); else File.Delete(Path.Combine(trialBackup, mainName + ".bak"));
    }
    async Task<Dictionary<string, long>> TableCounts() => await Query(async db =>
    {
        var counts = new Dictionary<string, long>();
        foreach (var name in await db.Database.SqlQueryRaw<string>("SELECT name AS [Value] FROM sys.tables WHERE name <> N'__EFMigrationsHistory'").ToListAsync())
        {
            var sql = "SELECT COUNT_BIG(*) AS [Value] FROM dbo.[" + name + "]";
            counts[name] = await db.Database.SqlQueryRaw<long>(sql).SingleAsync();
        }
        return counts;
    });
    Task<string> AccountState() => Query(async db => string.Join("|",
        (await db.Users.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.UserName, row.PasswordHash, row.SecurityStamp, row.DangHoatDong }).ToListAsync())
            .Select(row => $"{row.Id};{row.UserName};{row.PasswordHash};{row.SecurityStamp};{row.DangHoatDong}")
            .Concat(await db.UserRoles.AsNoTracking().OrderBy(row => row.UserId).ThenBy(row => row.RoleId).Select(row => row.UserId + "/" + row.RoleId).ToListAsync())));
    // Web giữ kết nối trong pool sau khi trả trang: lệnh phải thấy web còn chạy.
    Assert((await a.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Web kiểm thử không chạy.");
    var trialBefore = await TableCounts();
    var trialAccounts = await AccountState();
    var linkedAccounts = await Query(db => db.Users.CountAsync(row => row.BoPhanId != null));
    Assert(new[] { "SanPham", "PhieuNhap", "PhieuXuat", "PhieuChuyenKho", "ChiTietPhieuChuyen", "KiemKe", "YeuCauCapPhat", "LichSuKho", "TonKho", "NhatKyHoatDong", "BoPhan", "ViTriKho" }.All(name => trialBefore[name] > 0) && linkedAccounts > 0,
        "Bộ kiểm thử chưa có đủ dữ liệu để thử xóa.");
    // Chuỗi kết nối như của web (tài khoản SQL riêng): lệnh bỏ tài khoản này, dùng tài khoản Windows, không in mật khẩu.
    var webStyleMain = database.ConnectionString + ";User ID=qlk_khong_ton_tai;Password=MatKhauGia_123";
    var reset = await DatabaseTool(webStyleMain, "--trial-data-summary", contentRoot: trialRoot);
    Assert(reset.ExitCode == 0 && reset.Output.Contains("Chưa xóa gì (chỉ xem).") && reset.Output.Contains("Sản phẩm") && reset.Output.Contains(admin.Login)
        && reset.Output.Contains($"Bỏ gán bộ phận của {linkedAccounts} tài khoản") && reset.Output.Contains("2 tệp trong") && !reset.Output.Contains("MatKhauGia"), "Xem trước dữ liệu thử sai: " + reset.Output);
    foreach (var (confirm, prepare, expected) in new (string?, Action, string)[]
    {
        (null, () => { }, "Phải ghi đúng chữ xác nhận"),
        ("xoa du lieu thu", () => { }, "Phải ghi đúng chữ xác nhận"),
        ("XOA DU LIEU THU", () => File.Delete(trialStatus), "Chưa có bản sao lưu nào"),
        ("XOA DU LIEU THU", () => TrialBackup(false, DateTimeOffset.Now, mainName), "Lần sao lưu gần nhất bị lỗi"),
        ("XOA DU LIEU THU", () => TrialBackup(true, DateTimeOffset.Now.AddHours(-2), mainName), "không nằm trong 1 giờ qua"),
        ("XOA DU LIEU THU", () => TrialBackup(true, DateTimeOffset.Now, "QuanLyKhoKCN"), "không phải " + mainName),
        ("XOA DU LIEU THU", () => TrialBackup(true, DateTimeOffset.Now, mainName, bak: false), "thiếu tệp"),
        ("XOA DU LIEU THU", () => TrialBackup(true, DateTimeOffset.Now, mainName), "kết nối khác")
    })
    {
        prepare();
        reset = await DatabaseTool(webStyleMain, "--clear-trial-data", confirm, trialRoot);
        Assert(reset.ExitCode == 1 && reset.Output.Contains(expected) && reset.Output.Contains("Không có thay đổi nào") && !reset.Output.Contains("MatKhauGia"), "Lệnh xóa không từ chối (" + expected + "): " + reset.Output);
    }
    var unchanged = await TableCounts();
    Assert(unchanged.Count == trialBefore.Count && unchanged.All(pair => trialBefore[pair.Key] == pair.Value) && await AccountState() == trialAccounts
        && storedImages.Concat(otherFiles).All(name => File.Exists(Path.Combine(trialImages, name))), "Lệnh bị từ chối vẫn thay đổi dữ liệu hoặc ảnh.");

    // Dừng web như Clear-TrialData.ps1 rồi xóa.
    await server.DisposeAsync(); server = null;
    Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
    reset = await DatabaseTool(webStyleMain, "--clear-trial-data", "XOA DU LIEU THU", trialRoot);
    Assert(reset.ExitCode == 0 && reset.Output.Contains("ĐÃ XÓA") && !reset.Output.Contains("MatKhauGia"), "Xóa dữ liệu thử thất bại: " + reset.Output);
    var trialAfter = await TableCounts();
    Assert(trialAfter.All(pair => pair.Key.StartsWith("AspNet", StringComparison.Ordinal) ? pair.Value == trialBefore[pair.Key] : pair.Value == (pair.Key == "NhatKyHoatDong" ? 1 : 0)),
        "Còn dữ liệu thử hoặc mất dữ liệu tài khoản: " + string.Join(", ", trialAfter.Where(pair => pair.Value > 0).Select(pair => pair.Key + "=" + pair.Value)));
    Assert(await AccountState() == trialAccounts && await Query(db => db.Users.CountAsync(row => row.BoPhanId != null)) == 0, "Tài khoản, mật khẩu hoặc vai trò bị đổi; hoặc còn gắn bộ phận đã xóa.");
    Assert(await Query(db => db.RoleClaims.CountAsync(row => row.RoleId == clerkRoleId && row.ClaimType == AppPermissions.ClaimType)) == 4, "Xóa dữ liệu thử làm mất quyền của vai trò tự tạo.");
    var resetLog = await Query(db => db.NhatKyHoatDongs.AsNoTracking().SingleAsync());
    using (var resetData = System.Text.Json.JsonDocument.Parse(resetLog.DuLieuThayDoi!))
        Assert(resetLog.LoaiThaoTac == AuditCatalog.ClearTrialData && resetLog.LoaiDoiTuong == AuditCatalog.Maintenance && resetLog.NguoiThucHienId is null && resetLog.ThanhCong
            && resetData.RootElement.GetProperty("TongSoDong").GetInt64() == trialBefore.Where(pair => !pair.Key.StartsWith("AspNet", StringComparison.Ordinal)).Sum(pair => pair.Value)
            && resetData.RootElement.GetProperty("BoGanBoPhan").GetInt32() == linkedAccounts && resetData.RootElement.GetProperty("AnhSanPham").GetInt32() == storedImages.Length
            && resetData.RootElement.GetProperty("BanSaoLuu").GetString() == trialBackup, "Nhật ký lần xóa dữ liệu thử sai: " + resetLog.DuLieuThayDoi);
    Assert(storedImages.All(name => !File.Exists(Path.Combine(trialImages, name))) && otherFiles.All(name => File.Exists(Path.Combine(trialImages, name))), "Xóa sai ảnh sản phẩm.");
    // Chạy lại: vẫn được, cảnh báo đã xóa một lần (dữ liệu sau đó có thể là dữ liệu thật).
    TrialBackup(true, DateTimeOffset.Now, mainName);
    // Các truy vấn kiểm tra ở trên để lại kết nối rảnh trong pool của bộ kiểm thử; lệnh coi đó là kết nối khác.
    Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
    reset = await DatabaseTool(webStyleMain, "--clear-trial-data", "XOA DU LIEU THU", trialRoot);
    Assert(reset.ExitCode == 0 && reset.Output.Contains("CẢNH BÁO: dữ liệu thử đã được xóa một lần") && await Query(db => db.NhatKyHoatDongs.CountAsync()) == 1, "Chạy lại lệnh xóa sai: " + reset.Output);

    // Bật lại web: tài khoản cũ đăng nhập được, các trang chính mở được, nhật ký hiện lần xóa, tạo lại được mã cũ.
    server = await AppServer.StartAsync(root, database.ConnectionString);
    using var adminAfter = new HttpSession(server.Address); using var employeeAfter = new HttpSession(server.Address);
    Assert(Redirect(await adminAfter.LoginAsync(admin.Login, admin.Password)) && Redirect(await employeeAfter.LoginAsync(employee.Login, employee.Password)), "Không đăng nhập được bằng tài khoản giữ lại.");
    foreach (var path in new[] { "/", "/Products", "/Stocks", "/Receipts", "/Issues", "/SupplyRequests", "/Catalogs", "/DataImports", "/Users", "/Reports" })
        Assert((await adminAfter.GetAsync(path)).StatusCode == HttpStatusCode.OK, "Trang lỗi sau khi xóa dữ liệu thử: " + path);
    Assert((await employeeAfter.GetAsync("/SupplyRequests")).StatusCode == HttpStatusCode.OK, "Nhân viên không mở được trang yêu cầu sau khi xóa.");
    var clearedLogPage = WebUtility.HtmlDecode((await adminAfter.PageAsync("/AuditLogs?type=" + AuditCatalog.Maintenance)).Html);
    Assert(clearedLogPage.Contains("Xóa dữ liệu thử") && clearedLogPage.Contains("Hệ thống"), "Nhật ký không hiện lần xóa dữ liệu thử.");
    await Db(async db => { db.Khos.Add(new Kho { MaKho = kho.MaKho, TenKho = "Kho thật" }); db.BoPhans.Add(new BoPhan { MaBoPhan = department.MaBoPhan, TenBoPhan = "Bộ phận thật" }); await db.SaveChangesAsync(); });
    // Chỉ còn tài khoản: báo không cần xóa (mã 3), không đòi sao lưu.
    await Db(db => db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.NhatKyHoatDong; DELETE FROM dbo.Kho; DELETE FROM dbo.BoPhan;"));
    File.Delete(trialStatus);
    reset = await DatabaseTool(webStyleMain, "--clear-trial-data", "XOA DU LIEU THU", trialRoot);
    Assert(reset.ExitCode == 3 && reset.Output.Contains("Không còn dữ liệu nào ngoài tài khoản đăng nhập"), "Database trống vẫn đòi xóa: " + reset.Output);
    Pass("Bắt đầu dùng thật: xem trước không ghi; thiếu xác nhận, sao lưu lỗi/cũ/sai database/thiếu .bak hoặc web còn chạy thì từ chối; xóa hết dữ liệu và ảnh sản phẩm, giữ tài khoản, mật khẩu, vai trò và quyền của vai trò; ghi nhật ký; web chạy lại bình thường");
    Console.WriteLine($"PASS {passed} nhóm kiểm thử nhập/xuất/tồn/cấp phát/kiểm kê/thẻ kho/báo cáo/quét mã/in tem/nhật ký/sao lưu/nhập Excel/xóa dữ liệu thử.");
}
catch (Exception ex)
{
    failed = true; Console.Error.WriteLine($"FAIL sau {passed} nhóm: {ex.GetType().Name}");
    if (ex is AuthTestFailure or InvalidOperationException) Console.Error.WriteLine(ex.Message);
    for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException) Console.Error.WriteLine("INNER " + inner.GetType().Name + (inner is Microsoft.Data.SqlClient.SqlException sql ? " SQL=" + sql.Number : ""));
    Console.Error.WriteLine(string.Join(Environment.NewLine, (ex.StackTrace ?? "").Split('\n').Take(12)));
}
finally
{
    if (server is not null) await server.DisposeAsync();
    if (host is not null) await host.DisposeAsync();
    if (trialRoot is not null && Directory.Exists(trialRoot)) { try { Directory.Delete(trialRoot, true); } catch (IOException) { Console.Error.WriteLine("Không xóa được thư mục tạm " + trialRoot); } }
    if (legacyDatabase is not null) { try { await legacyDatabase.DropAsync(); } catch { failed = true; Console.Error.WriteLine("FAIL Dọn database: " + legacyDatabase.Name); } }
    if (database is not null) { try { await database.DropAsync(); Console.WriteLine("PASS Đã dọn đúng database tạm."); } catch { failed = true; Console.Error.WriteLine("FAIL Dọn database: " + database.Name); } }
}
return failed ? 1 : 0;

void Assert(bool value, string message) { if (!value) throw new AuthTestFailure(message); }
void Pass(string message) { passed++; Console.WriteLine("PASS " + message); }
bool Redirect(HttpResponseMessage r) => r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther;
void Denied(HttpResponseMessage r) => Assert(r.StatusCode == HttpStatusCode.Forbidden || (Redirect(r) && r.Headers.Location?.OriginalString.Contains("AccessDenied") == true), "Quyền không bị từ chối.");
async Task Db(Func<ApplicationDbContext, Task> action) { await using var scope = host!.Services.CreateAsyncScope(); await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = host!.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Run<T>(Func<InventoryDocumentService, Task<T>> action, string? userId = null, string role = AppRoles.Admin)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? actor, role);
    return await action(scope.ServiceProvider.GetRequiredService<InventoryDocumentService>());
}
async Task<T> Barcode<T>(Func<BarcodeService, Task<T>> action, string? userId = null, string role = AppRoles.Admin)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? actor, role);
    return await action(scope.ServiceProvider.GetRequiredService<BarcodeService>());
}
static DefaultHttpContext Context(string id, string role) => new() { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "InventoryTest")) };
async Task<(string Id, string Login, string Password)> Identity(string role)
{
    await using var scope = host!.Services.CreateAsyncScope(); var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roles.RoleExistsAsync(role)) Assert((await roles.CreateAsync(new IdentityRole(role))).Succeeded, "Không tạo role.");
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var login = "inventory_" + Guid.NewGuid().ToString("N"); var password = "A!" + Guid.NewGuid().ToString("N") + "z9";
    var user = new ApplicationUser { UserName = login, Email = login + "@example.test", HoTen = role, LockoutEnabled = true };
    Assert((await users.CreateAsync(user, password)).Succeeded && (await users.AddToRoleAsync(user, role)).Succeeded, "Không tạo Identity fixture."); return (user.Id, login, password);
}
WarehouseDocumentEdit Draft(int product, decimal quantity, decimal price, bool issue = false) => new() { WarehouseId = kho.Id, PartnerId = issue ? department.Id : supplier.Id, Lines = [new() { ProductId = product, LocationId = location.Id, Quantity = quantity, Price = price }] };
Dictionary<string, string> Fields(int product, decimal quantity, decimal price) => new() { ["WarehouseId"] = kho.Id.ToString(), ["PartnerId"] = supplier.Id.ToString(), ["Lines[0].ProductId"] = product.ToString(), ["Lines[0].LocationId"] = location.Id.ToString(), ["Lines[0].Quantity"] = quantity.ToString(System.Globalization.CultureInfo.InvariantCulture), ["Lines[0].Price"] = price.ToString(System.Globalization.CultureInfo.InvariantCulture) };
async Task<int> Save(Kind kind, WarehouseDocumentEdit model) { var r = await Run(s => s.SaveAsync(kind, model, default)); Assert(r.Succeeded, "Không lưu nháp: " + string.Join("; ", r.Errors)); return r.Id; }
async Task<string> Version(Kind kind, int id) => Convert.ToBase64String(await Query(db => kind == Kind.Receipt ? db.PhieuNhaps.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync() : db.PhieuXuats.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync()));
async Task Confirm(Kind kind, int id) { var token = await Version(kind, id); var r = await Run(s => s.ConfirmAsync(kind, id, token, default)); Assert(r.Succeeded, "Không xác nhận: " + string.Join("; ", r.Errors)); }
Task<decimal> Quantity(int product) => Query(db => db.TonKhos.Where(row => row.SanPhamId == product).SumAsync(row => row.SoLuong));
async Task<T> Supply<T>(Func<SupplyRequestService, Task<T>> action, string userId, string role)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId, role);
    return await action(scope.ServiceProvider.GetRequiredService<SupplyRequestService>());
}
async Task Forbidden(Func<Task> action) { var blocked = false; try { await action(); } catch (UnauthorizedAccessException) { blocked = true; } Assert(blocked, "Service tin vai trò giả."); }
SupplyRequestCreate Request(params (int Product, decimal Quantity)[] lines) => new() { WarehouseId = kho.Id, DepartmentId = department.Id, Reason = "Kiểm thử", Lines = lines.Select(line => new SupplyLineInput { ProductId = line.Product, Quantity = line.Quantity }).ToList() };
SupplyApproval Approval(string? version, params (int Line, decimal Quantity)[] lines) => new() { RowVersion = version, Lines = lines.Select(line => new SupplyApprovalLine { LineId = line.Line, Quantity = line.Quantity }).ToList() };
async Task<int> CreateRequest(string userId, string role, params (int Product, decimal Quantity)[] lines) { var r = await Supply(s => s.CreateAsync(Request(lines), default), userId, role); Assert(r.Succeeded, "Không tạo yêu cầu: " + string.Join("; ", r.Errors)); return r.Id; }
async Task<string> RequestVersion(int id) => Convert.ToBase64String(await Query(db => db.YeuCauCapPhats.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync()));
async Task<CatalogResult> ApproveAll(int id, string userId)
{
    var lines = await Query(db => db.ChiTietYeuCaus.Where(row => row.YeuCauCapPhatId == id).Select(row => new { row.Id, row.SoLuongDeNghi }).ToListAsync());
    var model = Approval(await RequestVersion(id), lines.Select(line => (line.Id, line.SoLuongDeNghi)).ToArray());
    return await Supply(s => s.ApproveAsync(id, model, default), userId, AppRoles.Admin);
}
async Task<int> ApprovedRequest(int product, decimal quantity)
{
    var owner = await Query(db => db.Users.Where(row => row.BoPhanId == department.Id).Select(row => row.Id).FirstAsync());
    var id = await CreateRequest(owner, AppRoles.NhanVien, (product, quantity)); Assert((await ApproveAll(id, actor)).Succeeded, "Không duyệt được fixture."); return id;
}
async Task Receive(int product, decimal quantity, int? at = null) { var draft = Draft(product, quantity, 100); if (at.HasValue) draft.Lines[0].LocationId = at.Value; await Confirm(Kind.Receipt, await Save(Kind.Receipt, draft)); }
async Task<CatalogResult> SaveLinked(int request, int product, decimal quantity, int? at = null, int? partner = null, string? actorId = null, string role = AppRoles.ThuKho)
{
    var draft = Draft(product, quantity, 0, issue: true); draft.RequestId = request; draft.Lines[0].LocationId = at ?? location.Id; draft.PartnerId = partner ?? department.Id;
    return await Run(s => s.SaveAsync(Kind.Issue, draft, default), actorId ?? keeperId, role);
}
async Task<CatalogResult> ConfirmLinked(int id) { var version = await Version(Kind.Issue, id); return await Run(s => s.ConfirmAsync(Kind.Issue, id, version, default), keeperId, AppRoles.ThuKho); }
async Task<CatalogResult> DeactivateDepartment(int id)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, AppRoles.Admin);
    var catalogs = scope.ServiceProvider.GetRequiredService<MasterCatalogService>();
    var model = await catalogs.EditorAsync(CatalogKind.Departments, id, default) ?? throw new AuthTestFailure("Không mở được bộ phận.");
    model.Active = false;
    return await catalogs.SaveAsync(CatalogKind.Departments, model, default);
}
async Task<CatalogResult> SetProductActive(int id, bool active)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, AppRoles.Admin);
    var version = Convert.ToBase64String(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SanPhams.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync());
    return await scope.ServiceProvider.GetRequiredService<ProductCatalogService>().SetActiveAsync(id, active, version, default);
}
// Chạy lệnh database của bản web đã build (--pending-migrations, --update-database, --trial-data-summary, --clear-trial-data), như script gọi.
// contentRoot là thư mục chạy lệnh, giống thư mục app trên máy chủ: lệnh xóa dữ liệu thử đọc trạng thái sao lưu và ảnh trong App_Data của nó.
async Task<(int ExitCode, string Output)> DatabaseTool(string connection, string command, string? argument = null, string? contentRoot = null)
{
    var dll = Path.Combine(root, "bin", "Release", "net10.0", "QuanLyKhoKCN.dll");
    var start = new System.Diagnostics.ProcessStartInfo("dotnet")
    {
        WorkingDirectory = contentRoot ?? Path.GetDirectoryName(dll)!, UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8
    };
    start.ArgumentList.Add(dll); start.ArgumentList.Add(command);
    if (argument is not null) start.ArgumentList.Add(argument);
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment.Remove("Backup__StatusFile");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production"; start.Environment["DOTNET_ENVIRONMENT"] = "Production";
    using var process = System.Diagnostics.Process.Start(start) ?? throw new AuthTestFailure("Không chạy được lệnh cập nhật database.");
    var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    try { await process.WaitForExitAsync(timeout.Token); }
    catch (OperationCanceledException) { process.Kill(true); throw new AuthTestFailure("Lệnh cập nhật database chạy quá 2 phút."); }
    return (process.ExitCode, await output + await error);
}
async Task<(TrangThaiYeuCau, decimal)> State(int id) => (await Query(db => db.YeuCauCapPhats.Where(row => row.Id == id).Select(row => row.TrangThai).SingleAsync()), await Query(db => db.ChiTietYeuCaus.Where(row => row.YeuCauCapPhatId == id).SumAsync(row => row.SoLuongDaCap)));
async Task<T> Count<T>(Func<StockCountService, Task<T>> action, string userId, string role)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId, role);
    return await action(scope.ServiceProvider.GetRequiredService<StockCountService>());
}
StockCountCreate NewCount(int? warehouse = null, int[]? locations = null, string reason = "Kiểm kê thử")
    => new() { WarehouseId = warehouse ?? countKhoId.Value, LocationIds = [.. locations ?? []], Reason = reason };
async Task<string> CountVersion(int id) => Convert.ToBase64String(await Query(db => db.KiemKes.Where(row => row.Id == id).Select(row => row.RowVersion).SingleAsync()));
Task<int> CountLine(int id, int product) => Query(db => db.ChiTietKiemKes.Where(row => row.KiemKeId == id && row.SanPhamId == product).Select(row => row.Id).SingleAsync());
async Task<CatalogResult> Update(int id, StockCountCommand command, (int Line, decimal? Quantity)[]? lines = null, string? explanation = null, int? product = null, int? at = null, string? version = null)
{
    var input = new StockCountInput { RowVersion = version ?? await CountVersion(id), Explanation = explanation, ProductId = product, LocationId = at,
        Lines = (lines ?? []).Select(line => new StockCountLineInput { LineId = line.Line, Quantity = line.Quantity }).ToList() };
    return await Count(s => s.UpdateAsync(id, input, command, default), keeperId, AppRoles.ThuKho);
}
async Task<CatalogResult> ApproveCount(int id, string? userId = null, params (int Line, decimal? Price, string? Reason)[] prices)
{
    var input = new StockCountApproval { RowVersion = await CountVersion(id), Prices = prices.Select(row => new StockCountPrice { LineId = row.Line, Price = row.Price, Reason = row.Reason }).ToList() };
    return await Count(s => s.ApproveAsync(id, input, default), userId ?? actor, AppRoles.Admin);
}
async Task<CatalogResult> CancelCount(int id, string? userId = null, string role = AppRoles.Admin) { var version = await CountVersion(id); return await Count(s => s.CancelAsync(id, version, default), userId ?? actor, role); }
async Task<int> StartCount(int shelf) { var r = await Count(s => s.CreateAsync(NewCount(locations: [shelf]), default), keeperId, AppRoles.ThuKho); Assert(r.Succeeded, "Không tạo phiếu kiểm kê: " + string.Join("; ", r.Errors)); return r.Id; }
// Phiếu chờ duyệt: các dòng khác đếm khớp, riêng một sản phẩm đếm được "counted".
async Task<int> ReadyCount(int product, int shelf, decimal counted, string? explanation = "Kiểm thử", bool add = false)
{
    var id = await StartCount(shelf);
    if (add) Assert((await Update(id, StockCountCommand.AddLine, product: product, at: shelf)).Succeeded, "Không thêm được dòng fixture.");
    var lines = await Query(db => db.ChiTietKiemKes.Where(row => row.KiemKeId == id).Select(row => new { row.Id, row.SanPhamId, row.SoLuongSoSach }).ToListAsync());
    var r = await Update(id, StockCountCommand.Submit, lines.Select(row => (row.Id, (decimal?)(row.SanPhamId == product ? counted : row.SoLuongSoSach))).ToArray(), explanation);
    Assert(r.Succeeded, "Không gửi duyệt fixture: " + string.Join("; ", r.Errors)); return id;
}
async Task Stock(Kind kind, int product, int shelf, decimal quantity, decimal price)
{ var draft = Draft(product, quantity, price, issue: kind == Kind.Issue); draft.WarehouseId = countKhoId.Value; draft.Lines[0].LocationId = shelf; await Confirm(kind, await Save(kind, draft)); }
async Task<CatalogResult> PausedIssue(int id, string version, PauseFirstSave pause)
{
    await using var scope = host!.Services.CreateAsyncScope();
    var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>(); accessor.HttpContext = Context(actor, AppRoles.Admin);
    await using var pausedDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(database!.ConnectionString).AddInterceptors(pause).Options);
    var ops = new CatalogOperations(pausedDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, new UserAccessService(pausedDb, TimeProvider.System, accessor, scope.ServiceProvider.GetRequiredService<ILogger<UserAccessService>>()), scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
    return await new InventoryDocumentService(pausedDb, ops, TimeProvider.System).ConfirmAsync(Kind.Issue, id, version, default);
}
async Task<(decimal, decimal, decimal)> StockState(int product) { var row = await Query(db => db.TonKhos.AsNoTracking().SingleAsync(stock => stock.SanPhamId == product)); return (row.SoLuong, row.DonGiaBinhQuan, row.GiaTriTon); }
async Task<T> Card<T>(Func<StockCardService, Task<T>> action, string? userId = null, string role = AppRoles.Admin)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? actor, role);
    return await action(scope.ServiceProvider.GetRequiredService<StockCardService>());
}
async Task<StockReport> Report(StockReportFilter filter, string? userId = null)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? actor, AppRoles.Admin);
    return await scope.ServiceProvider.GetRequiredService<StockReportService>().GetAsync(filter, default);
}
async Task<T> Log<T>(Func<AuditLogService, Task<T>> action, string? userId = null)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(userId ?? actor, AppRoles.Admin);
    return await action(scope.ServiceProvider.GetRequiredService<AuditLogService>());
}
internal sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
internal sealed class MovingClock(DateTimeOffset now) : TimeProvider { public DateTimeOffset Now { get; set; } = now; public override DateTimeOffset GetUtcNow() => Now; }
internal sealed class FailEverySave : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => throw new InjectedFailure();
}
internal sealed class InjectedFailure : Exception;
internal sealed class FailSecondSave : SaveChangesInterceptor
{
    private int calls;
    public bool FirstSaved { get; private set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { if (++calls == 2) throw new InjectedFailure(); return ValueTask.FromResult(result); }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    { FirstSaved = true; return ValueTask.FromResult(result); }
}
internal sealed class PauseFirstSave : SaveChangesInterceptor
{
    private int calls;
    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref calls) == 1) { Reached.SetResult(); await Release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken); }
        return result;
    }
}
