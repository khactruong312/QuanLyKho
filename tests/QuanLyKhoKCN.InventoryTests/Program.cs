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
WebApplication? host = null;
AppServer? server = null;
var passed = 0; var failed = false;
string actor = ""; string keeperId = "";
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
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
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
    { var page = await a.PageAsync(path); Assert(page.Response.StatusCode == HttpStatusCode.OK, "Không render được " + path); }
    var notePage = await a.PageAsync($"/Receipts/Details/{noteId}"); Assert(!notePage.Html.Contains("<script>alert") && notePage.Html.Contains("&lt;script&gt;"), "Ghi chú không HTML encode.");
    Assert((await a.GetAsync("/Receipts?from=2026-11-12&to=2026-11-11")).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc ngày đảo vẫn hợp lệ.");
    Denied(await e.GetAsync($"/Receipts/Print/{receiptId}"));
    Pass("Trang chi tiết/bản in/tồn/bộ lọc render đúng, ngày hợp lệ và HTML encoding");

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
        var ops = new CatalogOperations(faultDb, scope.ServiceProvider.GetRequiredService<IAuthorizationService>(), accessor, scope.ServiceProvider.GetRequiredService<ILogger<CatalogOperations>>());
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

    await Db(async db =>
    {
        foreach (var line in await db.ChiTietYeuCaus.AsNoTracking().ToListAsync())
        {
            var issued = await db.ChiTietPhieuXuats.Where(row => row.ChiTietYeuCauId == line.Id && row.PhieuXuat.TrangThai == TrangThaiChungTu.DaXacNhan).SumAsync(row => row.SoLuong);
            Assert(issued == line.SoLuongDaCap && issued <= line.SoLuongDuyet, "Số đã cấp không khớp các phiếu xuất đã xác nhận.");
        }
    });
    Pass("Cấp phát: đối soát số đã cấp với mọi phiếu xuất đã xác nhận");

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
    Console.WriteLine($"PASS {passed} nhóm kiểm thử nhập/xuất/tồn/cấp phát.");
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
async Task<(TrangThaiYeuCau, decimal)> State(int id) => (await Query(db => db.YeuCauCapPhats.Where(row => row.Id == id).Select(row => row.TrangThai).SingleAsync()), await Query(db => db.ChiTietYeuCaus.Where(row => row.YeuCauCapPhatId == id).SumAsync(row => row.SoLuongDaCap)));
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
