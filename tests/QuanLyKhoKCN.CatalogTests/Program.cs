using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

if (!args.Contains("--isolated-database"))
{
    Console.Error.WriteLine("Chạy với --isolated-database; bộ thử tạo/xóa đúng database tạm riêng, không ghi vào database ứng dụng.");
    return 1;
}
var directory = new DirectoryInfo(AppContext.BaseDirectory);
while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuanLyKhoKCN.csproj"))) directory = directory.Parent;
var root = directory?.FullName ?? throw new AuthTestFailure("Không tìm thấy thư mục dự án.");
var configuration = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
var connection = configuration.GetConnectionString("DefaultConnection") ?? throw new AuthTestFailure("Thiếu cấu hình kết nối.");
IsolatedDatabase? database = null;
WebApplication? host = null;
AppServer? server = null;
var passed = 0;
var failed = false;
try
{
    database = new IsolatedDatabase(connection);
    await database.CreateAsync();
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = root, EnvironmentName = "Development", ApplicationName = typeof(ApplicationDbContext).Assembly.GetName().Name });
    builder.Logging.ClearProviders();
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = database.ConnectionString });
    builder.Services.AddWarehouseData(builder.Configuration);
    builder.Services.AddWarehouseIdentity(builder.Configuration, builder.Environment);
    host = builder.Build();
    await Db(async db =>
    {
        await db.Database.MigrateAsync();
        Assert(!db.Database.HasPendingModelChanges(), "Giai đoạn 4 không được làm lệch schema đã có.");
    });
    Pass("Schema giai đoạn 2 được dùng nguyên trạng");
    var admin = await Identity("Admin");
    var warehouse = await Identity("ThuKho");
    var employee = await Identity("NhanVien");
    server = await AppServer.StartAsync(root, database.ConnectionString);
    using var anonymous = new HttpSession(server.Address);
    using var a = new HttpSession(server.Address);
    using var w = new HttpSession(server.Address);
    using var e = new HttpSession(server.Address);
    Assert(IsRedirect(await anonymous.GetAsync("/Products")), "Anonymous phải đăng nhập trước khi xem sản phẩm.");
    foreach (var pair in new[] { (Session: a, User: admin), (Session: w, User: warehouse), (Session: e, User: employee) })
        Assert(IsRedirect(await pair.Session.LoginAsync(pair.User.Login, pair.User.Password)), "Không đăng nhập được fixture.");
    Assert((await e.GetAsync("/Products")).StatusCode == HttpStatusCode.OK, "Nhân viên được xem sản phẩm.");
    Denied(await e.GetAsync("/Products/Create")); Denied(await e.GetAsync("/Suppliers")); Denied(await e.GetAsync("/Catalogs"));
    Denied(await w.GetAsync("/Catalogs/Create?kind=Categories"));
    Assert((await w.GetAsync("/Catalogs")).StatusCode == HttpStatusCode.OK, "Thủ kho được tra cứu danh mục.");
    Pass("Phân quyền URL: Nhân viên chỉ xem sản phẩm, Thủ kho không sửa danh mục chung");

    await using (var scope = host.Services.CreateAsyncScope())
    {
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(admin.Id, "Admin");
        Assert(await scope.ServiceProvider.GetRequiredService<MasterCatalogService>().EditorAsync(CatalogKind.Categories, 0, default) is not null, "Không tạo được model danh mục.");
    }

    var category = await Catalog(a, CatalogKind.Categories, "DM-01");
    var unit = await Catalog(a, CatalogKind.Units, "DVT-01");
    var unit2 = await Catalog(a, CatalogKind.Units, "DVT-02");
    var kho = await Catalog(a, CatalogKind.Warehouses, "K-01");
    var kho2 = await Catalog(a, CatalogKind.Warehouses, "K-02");
    var location = await Catalog(a, CatalogKind.Locations, "A-01", kho);
    var location2 = await Catalog(a, CatalogKind.Locations, "A-01", kho2);
    var department = await Catalog(a, CatalogKind.Departments, "BP-01");
    Pass("Tạo được danh mục, đơn vị, kho, vị trí và bộ phận; mã vị trí được trùng giữa hai kho");
    var duplicateCategory = await a.PostAsync("/Catalogs/Create?kind=Categories", CatalogFields(CatalogKind.Categories, "dm-01"));
    Assert(duplicateCategory.StatusCode == HttpStatusCode.OK && (await Text(duplicateCategory)).Contains("đã được sử dụng"), "Mã danh mục trùng phải bị từ chối.");
    var duplicateLocation = await a.PostAsync("/Catalogs/Create?kind=Locations", CatalogFields(CatalogKind.Locations, "a-01", kho));
    Assert(duplicateLocation.StatusCode == HttpStatusCode.OK, "Mã vị trí trùng trong cùng kho phải bị từ chối.");
    var missingWarehouse = await a.PostAsync("/Catalogs/Create?kind=Locations", CatalogFields(CatalogKind.Locations, "NO-KHO", int.MaxValue));
    Assert(missingWarehouse.StatusCode == HttpStatusCode.OK && (await Text(missingWarehouse)).Contains("kho đang hoạt động"), "Kho không tồn tại không được lưu.");
    Pass("Kiểm tra mã trùng và kho liên quan tại server");

    var supplierFields = new Dictionary<string, string> { ["Code"] = "NCC-01", ["Name"] = "Nhà cung cấp kiểm thử", ["Address"] = "Địa chỉ thử", ["Phone"] = "0901234567", ["Email"] = "supply@example.test", ["Contact"] = "Liên hệ thử", ["Active"] = "true" };
    Assert(IsRedirect(await w.PostAsync("/Suppliers/Create", new(supplierFields))), "Thủ kho không tạo được nhà cung cấp.");
    var supplier = await Query(db => db.NhaCungCaps.Where(row => row.MaNhaCungCap == "NCC-01").Select(row => row.Id).SingleAsync());
    var invalidSupplier = new Dictionary<string, string>(supplierFields) { ["Code"] = "NCC-BAD", ["Email"] = "not-an-email" };
    Assert((await w.PostAsync("/Suppliers/Create", invalidSupplier)).StatusCode == HttpStatusCode.OK, "Email sai phải trả lại form.");
    Assert(!await Query(db => db.NhaCungCaps.AnyAsync(row => row.MaNhaCungCap == "NCC-BAD")), "Email sai đã được lưu.");
    Assert((await a.PostAsync("/Suppliers/Create", new(supplierFields))).StatusCode == HttpStatusCode.OK, "Mã nhà cung cấp trùng phải bị từ chối.");
    Pass("Thêm nhà cung cấp; email sai và mã trùng không được lưu");

    var productFields = ProductFields("SP-01", category, unit, supplier);
    productFields["Price"] = "1234.5678"; productFields["Minimum"] = "3,125";
    productFields["Quantity"] = "999"; productFields["SoLuong"] = "999";
    Assert(IsRedirect(await w.PostAsync("/Products/Create", new(productFields))), "Thủ kho không thêm được sản phẩm.");
    var product = await Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.MaSanPham == "SP-01"));
    Assert(product.GiaNhap == 1234.5678m && product.TonKhoToiThieu == 3.125m, "Dấu chấm/phẩy đã làm sai giá trị decimal.");
    Assert(!await Query(db => db.TonKhos.AnyAsync()), "Form sản phẩm đã tạo tồn trực tiếp.");
    Pass("Sản phẩm lưu đúng decimal chấm/phẩy và bỏ qua trường tồn giả mạo");
    var metadata = new Dictionary<string, string>(productFields)
    {
        ["Code"] = "SP-META", ["Manufacturer"] = "Hãng thử", ["ManufacturerModel"] = "MOD-01",
        ["Specification"] = "Thép 304", ["Description"] = "Vật tư kiểm thử",
        ["DefaultWarehouseId"] = kho.ToString(), ["DefaultLocationId"] = location.ToString(),
        ["Maximum"] = "25,5", ["ReorderPoint"] = "8", ["Barcode"] = "BC-META-01",
        ["TrackLot"] = "true", ["TrackExpiry"] = "true", ["TrackSerial"] = "true"
    };
    Assert(IsRedirect(await w.PostAsync("/Products/Create", metadata)), "Không lưu được metadata sản phẩm mới.");
    var meta = await Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.MaSanPham == "SP-META"));
    Assert(meta.HangSanXuat == "Hãng thử" && meta.ModelNhaSanXuat == "MOD-01" && meta.QuyCach == "Thép 304"
        && meta.KhoMacDinhId == kho && meta.ViTriMacDinhId == location && meta.TonKhoToiDa == 25.5m
        && meta.DiemDatHangLai == 8m && meta.Barcode == "BC-META-01" && !meta.TheoDoiLo && !meta.TheoDoiHanSuDung
        && !meta.TheoDoiSerial && meta.MaQuet != Guid.Empty, "Metadata lưu sai hoặc form vẫn đặt được theo dõi lô/hạn dùng/serial.");
    // Phiếu chưa ghi lô/hạn dùng/serial nên form không hiện ba ô này; sửa sản phẩm giữ nguyên giá trị cũ trong database.
    var metaPages = new[] { (await w.PageAsync("/Products/Edit/" + meta.Id)).Html, (await w.PageAsync("/Products/Details/" + meta.Id)).Html };
    Assert(metaPages.All(html => !html.Contains("TrackLot") && !html.Contains("TrackExpiry") && !html.Contains("TrackSerial")
        && !WebUtility.HtmlDecode(html).Contains("Theo dõi số lô") && !WebUtility.HtmlDecode(html).Contains("Theo dõi khi nhập kho")),
        "Trang sửa/chi tiết sản phẩm vẫn hiện ô theo dõi lô/hạn dùng/serial.");
    await Db(db => db.SanPhams.Where(row => row.Id == meta.Id).ExecuteUpdateAsync(update => update.SetProperty(row => row.TheoDoiHanSuDung, true)));
    var metaEdit = await Form(w, "/Products/Edit/" + meta.Id);
    metaEdit["TrackLot"] = "true"; metaEdit["TrackExpiry"] = "false";
    Assert(IsRedirect(await w.PostAsync("/Products/Edit/" + meta.Id, metaEdit, antiforgery: false)), "Không sửa được sản phẩm có cấu hình theo dõi cũ.");
    Assert(await Query(db => db.SanPhams.AnyAsync(row => row.Id == meta.Id && row.TheoDoiHanSuDung && !row.TheoDoiLo)),
        "Sửa sản phẩm đã ghi đè cấu hình theo dõi cũ.");
    var qr = await w.GetAsync("/Products/QrCode/" + meta.Id);
    Assert(qr.StatusCode == HttpStatusCode.OK && qr.Content.Headers.ContentType?.MediaType == "image/svg+xml"
        && (await qr.Content.ReadAsStringAsync()).Contains("<svg"), "Mã QR tra cứu không được tạo sau khi lưu.");
    var duplicateBarcode = new Dictionary<string, string>(productFields) { ["Code"] = "SP-DUP-BC", ["Barcode"] = "bc-meta-01" };
    Assert((await w.PostAsync("/Products/Create", duplicateBarcode)).StatusCode == HttpStatusCode.OK
        && !await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-DUP-BC")), "Barcode trùng không bị chặn.");
    foreach (var invalid in new[]
    {
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-META", ["DefaultWarehouseId"] = kho2.ToString(), ["DefaultLocationId"] = location.ToString() },
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-META", ["Maximum"] = "1" },
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-META", ["ReorderPoint"] = "-1" },
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-META", ["Barcode"] = "mã có khoảng trắng" }
    }) Assert((await w.PostAsync("/Products/Create", invalid)).StatusCode == HttpStatusCode.OK, "Metadata không hợp lệ không được lưu.");
    Assert(!await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD-META")), "Metadata sai đã được lưu.");
    Pass("Metadata, mã QR, barcode duy nhất và định mức được kiểm tra khi tạo sản phẩm; ô theo dõi lô/hạn dùng/serial đã ẩn, giá trị cũ giữ nguyên");
    var imageFields = new Dictionary<string, string>(productFields) { ["Code"] = "SP-IMAGE" };
    var (_, createHtml) = await w.PageAsync("/Products/Create");
    using (var multipart = new MultipartFormDataContent())
    {
        foreach (var field in imageFields) multipart.Add(new StringContent(field.Value), field.Key);
        multipart.Add(new StringContent(HttpSession.Token(createHtml)), "__RequestVerificationToken");
        var png = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lKsAAAAASUVORK5CYII="));
        png.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        multipart.Add(png, "ImageUpload", "sample.png");
        Assert(IsRedirect(await w.Client.PostAsync("/Products/Create", multipart)), "Không tải được ảnh PNG hợp lệ.");
    }
    var imageProduct = await Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.MaSanPham == "SP-IMAGE"));
    var imagePath = Path.Combine(root, "App_Data", "ProductImages", imageProduct.TenTepAnh!);
    Assert(imageProduct.TenTepAnh is not null && File.Exists(imagePath) && !imagePath.Contains("wwwroot"), "Ảnh không được lưu an toàn ngoài wwwroot.");
    var servedImage = await w.GetAsync("/Products/Image/" + imageProduct.Id);
    Assert(servedImage.StatusCode == HttpStatusCode.OK && servedImage.Content.Headers.ContentType?.MediaType == "image/png", "Không xem được ảnh sản phẩm qua endpoint có quyền.");
    await DeleteImage(imagePath);
    var invalidImageFields = new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-IMAGE" };
    using (var multipart = new MultipartFormDataContent())
    {
        foreach (var field in invalidImageFields) multipart.Add(new StringContent(field.Value), field.Key);
        multipart.Add(new StringContent(HttpSession.Token(createHtml)), "__RequestVerificationToken");
        var bad = new ByteArrayContent("not an image"u8.ToArray());
        bad.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        multipart.Add(bad, "ImageUpload", "bad.png");
        Assert((await w.Client.PostAsync("/Products/Create", multipart)).StatusCode == HttpStatusCode.OK, "Ảnh giả PNG phải trả lại form.");
    }
    Assert(!await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD-IMAGE")), "Ảnh sai định dạng vẫn được lưu.");
    Pass("Tải ảnh hợp lệ, chặn ảnh giả và chỉ phục vụ ảnh qua endpoint có quyền");
    var duplicateProduct = new Dictionary<string, string>(productFields) { ["Code"] = "sp-01" };
    Assert((await w.PostAsync("/Products/Create", duplicateProduct)).StatusCode == HttpStatusCode.OK, "Mã sản phẩm trùng phải trả lỗi.");
    foreach (var bad in new[] { "-1", "1.23456", "1.000,5", "999999999999999", "0.12340000000000000000000000000000001", "1.00000", "1.500", "25.000", "0.500", "1.000.000" })
    {
        var fields = new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD", ["Price"] = bad };
        Assert((await a.PostAsync("/Products/Create", fields)).StatusCode == HttpStatusCode.OK, "Giá sai phải trả lại form.");
        Assert(!await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD")), "Giá sai đã được lưu.");
    }
    var precision = new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD", ["Minimum"] = "0.0001" };
    Assert((await a.PostAsync("/Products/Create", precision)).StatusCode == HttpStatusCode.OK
        && !await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD")), "Mức tồn quá precision không được lưu.");
    // Số kiểu "1.500" không rõ là 1500 hay 1,5: báo đúng hai cách hiểu ngay dưới ô, không lưu.
    var ambiguousPrice = await a.PostAsync("/Products/Create", new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD", ["Price"] = "25.000", ["Minimum"] = "1.500" });
    var ambiguousHtml = WebUtility.HtmlDecode(await ambiguousPrice.Content.ReadAsStringAsync());
    Assert(ambiguousPrice.StatusCode == HttpStatusCode.OK && ambiguousHtml.Contains("Không rõ “25.000” là 25000 hay 25.")
        && ambiguousHtml.Contains("Không rõ “1.500” là 1500 hay 1,5.") && ambiguousHtml.Contains("value=\"25.000\"")
        && !await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD")), "Số kiểu 1.500 không báo rõ hai cách hiểu hoặc đã được lưu.");
    Assert(DecimalInputBinder.AmbiguousMessage("0.500")!.Contains("là 500 hay 0,5.") && DecimalInputBinder.AmbiguousMessage("12.340")!.Contains("là 12340 hay 12,34.")
        && new[] { "1500", "1,500", "1.5", "1.25", "1.2345", "1234,567", "", null }.All(text => DecimalInputBinder.AmbiguousMessage(text) is null),
        "Nhận diện số kiểu 1.500 sai.");
    var commaThree = new Dictionary<string, string>(productFields) { ["Code"] = "SP-COMMA", ["Price"] = "1,5", ["Minimum"] = "1,255" };
    Assert(IsRedirect(await a.PostAsync("/Products/Create", commaThree))
        && await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-COMMA" && row.GiaNhap == 1.5m && row.TonKhoToiThieu == 1.255m)),
        "Số lẻ dấu phẩy (1,255) phải được nhận.");
    Pass("Mã sản phẩm trùng, giá âm/quá lớn/quá precision và số mơ hồ (1.500, 25.000) bị từ chối, báo rõ hai cách hiểu; 1,255 vẫn nhận");

    var inactiveCategory = await Catalog(a, CatalogKind.Categories, "DM-OFF", active: false);
    var inactiveUnit = await Catalog(a, CatalogKind.Units, "DVT-OFF", active: false);
    foreach (var fields in new[]
    {
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-REF", ["CategoryId"] = inactiveCategory.ToString() },
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-REF", ["UnitId"] = inactiveUnit.ToString() },
        new Dictionary<string, string>(productFields) { ["Code"] = "SP-BAD-REF", ["SupplierId"] = int.MaxValue.ToString() }
    }) Assert((await a.PostAsync("/Products/Create", fields)).StatusCode == HttpStatusCode.OK, "Không được dùng liên kết sai/ngừng hoạt động.");
    Assert(!await Query(db => db.SanPhams.AnyAsync(row => row.MaSanPham == "SP-BAD-REF")), "Liên kết sai được lưu.");
    Pass("Sản phẩm từ chối danh mục/đơn vị ngừng hoạt động và nhà cung cấp giả");

    Assert((await a.PostAsync("/Products/Create", new(productFields), antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF sản phẩm phải bị từ chối.");
    Assert((await a.PostAsync("/Suppliers/Create", new(supplierFields), antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF NCC phải bị từ chối.");
    Assert((await a.PostAsync("/Catalogs/Create?kind=Categories", CatalogFields(CatalogKind.Categories, "X"), antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF danh mục phải bị từ chối.");
    Denied(await e.PostAsync("/Products/Create", new(productFields), formPath: "/Products"));
    Pass("Các thao tác ghi yêu cầu CSRF và quyền phù hợp");

    int receiptId = 0;
    await Db(async db =>
    {
        db.TonKhos.AddRange(new TonKho { SanPhamId = product.Id, ViTriKhoId = location, SoLuong = 7.5m, DonGiaBinhQuan = 100m },
            new TonKho { SanPhamId = product.Id, ViTriKhoId = location2, SoLuong = 2.5m, DonGiaBinhQuan = 100m });
        var receipt = new PhieuNhap { MaPhieuNhap = "PN-CONFIRMED", KhoId = kho, NhaCungCapId = supplier, NguoiTaoId = admin.Id, NguoiXacNhanId = admin.Id, NgayXacNhan = DateTimeOffset.UtcNow, TrangThai = TrangThaiChungTu.DaXacNhan };
        db.PhieuNhaps.Add(receipt);
        db.PhieuNhaps.Add(new PhieuNhap { MaPhieuNhap = "PN-DRAFT", KhoId = kho, NhaCungCapId = supplier, NguoiTaoId = admin.Id });
        var assigned = await db.Users.SingleAsync(row => row.Id == employee.Id); assigned.BoPhanId = department;
        await db.SaveChangesAsync();
        receiptId = receipt.Id;
        db.ChiTietPhieuNhaps.Add(new ChiTietPhieuNhap { PhieuNhapId = receipt.Id, KhoId = kho, SanPhamId = product.Id, ViTriKhoId = location, SoLuong = 2.5m, DonGia = 1234.5678m });
        await db.SaveChangesAsync();
    });
    var details = await e.PageAsync("/Products/Details/" + product.Id);
    Assert(details.Response.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(details.Html).Contains(">10<") && !WebUtility.HtmlDecode(details.Html).Contains("10,000") && details.Html.Contains("A-01"), "Chi tiết không lấy tổng tồn/vị trí từ SQL.");
    var employeeList = await e.PageAsync("/Products");
    Assert(!employeeList.Html.Contains("href=\"/Products/Create", StringComparison.OrdinalIgnoreCase), "Nhân viên vẫn có link tạo sản phẩm.");
    Pass("Nhân viên xem được tổng tồn thực và hai vị trí; không có điều khiển quản trị");

    var edit = await Form(w, "/Products/Edit/" + product.Id);
    edit["Price"] = "1500,4321"; edit["Minimum"] = "4,125"; edit["Quantity"] = "500"; edit["SoLuong"] = "500";
    Assert(IsRedirect(await w.PostAsync("/Products/Edit/" + product.Id, edit, antiforgery: false)), "Không sửa được sản phẩm hợp lệ.");
    var updated = await Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.Id == product.Id));
    Assert(updated.GiaNhap == 1500.4321m && updated.TonKhoToiThieu == 4.125m && updated.MaQuet == product.MaQuet, "Sửa metadata làm sai giá/mã quét.");
    Assert(await Query(db => db.TonKhos.SumAsync(row => row.SoLuong)) == 10m
        && await Query(db => db.TonKhos.SumAsync(row => row.GiaTriTon)) == 1000m, "Sửa sản phẩm đã đổi tồn hoặc giá vốn.");
    Pass("Sửa giá tham khảo không đổi tồn/giá vốn và GUID quét");

    edit = await Form(a, "/Products/Edit/" + product.Id); edit["UnitId"] = unit2.ToString();
    Assert((await a.PostAsync("/Products/Edit/" + product.Id, edit, antiforgery: false)).StatusCode == HttpStatusCode.OK, "Đổi đơn vị có phát sinh phải trả lỗi.");
    Assert(await Query(db => db.SanPhams.Where(row => row.Id == product.Id).Select(row => row.DonViTinhId).SingleAsync()) == unit, "Đơn vị đã bị đổi khi có phát sinh.");
    edit = await Form(a, "/Products/Edit/" + product.Id); edit["Active"] = "false";
    Assert((await a.PostAsync("/Products/Edit/" + product.Id, edit, antiforgery: false)).StatusCode == HttpStatusCode.OK, "Ngừng sản phẩm còn tồn phải trả lỗi.");
    Assert(await Query(db => db.SanPhams.Where(row => row.Id == product.Id).Select(row => row.DangHoatDong).SingleAsync()), "Sản phẩm còn tồn đã bị ngừng.");
    Pass("Chặn đổi đơn vị sau phát sinh và ngừng sản phẩm còn tồn");

    foreach (var item in new[] { (Kind: CatalogKind.Categories, Id: category), (Kind: CatalogKind.Units, Id: unit), (Kind: CatalogKind.Warehouses, Id: kho), (Kind: CatalogKind.Locations, Id: location), (Kind: CatalogKind.Departments, Id: department) })
    {
        var path = $"/Catalogs/Edit/{item.Id}?kind={item.Kind}";
        var fields = await Form(a, path); fields["Active"] = "false";
        Assert((await a.PostAsync(path, fields, antiforgery: false)).StatusCode == HttpStatusCode.OK, "Danh mục đang sử dụng không được ngừng.");
    }
    var movePath = $"/Catalogs/Edit/{location}?kind=Locations";
    var move = await Form(a, movePath); move["WarehouseId"] = kho2.ToString();
    Assert((await a.PostAsync(movePath, move, antiforgery: false)).StatusCode == HttpStatusCode.OK, "Chuyển kho của vị trí đã tạo phải bị từ chối.");
    Assert(await Query(db => db.ViTriKhos.Where(row => row.Id == location).Select(row => row.KhoId).SingleAsync()) == kho, "Kho của vị trí đã bị chuyển.");
    Pass("Chặn ngừng dữ liệu đang dùng và chuyển vị trí sang kho khác");

    var supplierEdit = await Form(w, "/Suppliers/Edit/" + supplier); supplierEdit["Active"] = "false";
    Assert((await w.PostAsync("/Suppliers/Edit/" + supplier, supplierEdit, antiforgery: false)).StatusCode == HttpStatusCode.OK, "NCC còn phiếu nháp không được ngừng.");
    var history = await w.PageAsync("/Suppliers/History/" + supplier);
    Assert(history.Response.StatusCode == HttpStatusCode.OK && history.Html.Contains("PN-CONFIRMED") && !history.Html.Contains("PN-DRAFT"), "Lịch sử phải chỉ lấy phiếu xác nhận.");
    var receiptPage = await w.PageAsync("/Suppliers/Receipt/" + receiptId);
    Assert(receiptPage.Response.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(receiptPage.Html).Contains("3.086,4195"), "Chi tiết lịch sử/tổng tiền không khớp SQL.");
    Denied(await e.GetAsync("/Suppliers/Receipt/" + receiptId));
    Pass("Lịch sử NCC lấy phiếu xác nhận và tổng tiền thực, đúng quyền");

    var stale = await Form(a, "/Products/Edit/" + product.Id);
    var fresh = new Dictionary<string, string>(stale) { ["Name"] = "Tên sản phẩm mới" };
    Assert(IsRedirect(await a.PostAsync("/Products/Edit/" + product.Id, fresh, antiforgery: false)), "Không sửa được form hiện tại.");
    stale["Name"] = "Tên từ form cũ";
    Assert((await a.PostAsync("/Products/Edit/" + product.Id, stale, antiforgery: false)).StatusCode == HttpStatusCode.Conflict, "Form cũ phải báo conflict.");
    Assert(await Query(db => db.SanPhams.Where(row => row.Id == product.Id).Select(row => row.TenSanPham).SingleAsync()) == "Tên sản phẩm mới", "Form cũ đã ghi đè dữ liệu mới.");
    var tampered = await Form(a, "/Products/Edit/" + product.Id); tampered["Id"] = int.MaxValue.ToString();
    Assert((await a.PostAsync("/Products/Edit/" + product.Id, tampered, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest, "Id form/route không khớp phải bị từ chối.");
    var wrongKind = CatalogFields(CatalogKind.Categories, "WRONG-KIND");
    Assert((await a.PostAsync("/Catalogs/Create?kind=Units", wrongKind)).StatusCode == HttpStatusCode.BadRequest, "Kind form/URL không khớp phải bị từ chối.");
    Pass("Rowversion chặn ghi đè; route id và loại danh mục giả mạo bị từ chối");

    var unused = ProductFields("SP-STOP", category, unit, supplier);
    Assert(IsRedirect(await a.PostAsync("/Products/Create", unused)), "Không tạo được sản phẩm chưa phát sinh.");
    var unusedId = await Query(db => db.SanPhams.Where(row => row.MaSanPham == "SP-STOP").Select(row => row.Id).SingleAsync());
    var stop = await Form(a, "/Products/Edit/" + unusedId); stop["Active"] = "false";
    Assert(IsRedirect(await a.PostAsync("/Products/Edit/" + unusedId, stop, antiforgery: false)), "Không ngừng được sản phẩm chưa phát sinh.");
    Assert(await Query(db => db.SanPhams.AnyAsync(row => row.Id == unusedId && !row.DangHoatDong)), "Ngừng sử dụng đã xóa hoặc không lưu trạng thái.");
    Assert((await e.PageAsync("/Products?active=false")).Html.Contains("SP-STOP"), "Bộ lọc ngừng sử dụng không có kết quả.");
    Pass("Ngừng sử dụng giữ bản ghi và tra cứu được bằng bộ lọc");

    await Db(async db =>
    {
        for (var index = 0; index < 22; index++) db.SanPhams.Add(new SanPham { MaSanPham = $"PAGE-{index:00}", TenSanPham = "Phân trang " + index, DanhMucId = category, DonViTinhId = unit, TonKhoToiThieu = 1m });
        db.SanPhams.Add(new SanPham { MaSanPham = "HTML-TEST", TenSanPham = "<script>alert(1)</script>", DanhMucId = category, DonViTinhId = unit });
        await db.SaveChangesAsync();
    });
    var page1 = await e.PageAsync("/Products?search=PAGE-&page=1&categoryId=" + category);
    var page2 = await e.PageAsync("/Products?search=PAGE-&page=2&categoryId=" + category);
    Assert(page1.Response.StatusCode == HttpStatusCode.OK && !page1.Html.Contains("PAGE-20"), "Trang đầu phải giới hạn 20 dòng.");
    Assert(page2.Html.Contains("PAGE-20") && page2.Html.Contains("PAGE-21") && !page2.Html.Contains("PAGE-00"), "Trang hai không giữ lọc hoặc phân trang sai.");
    var low = await e.PageAsync("/Products?search=PAGE-&lowOnly=true");
    Assert(low.Html.Contains("PAGE-00"), "Lọc tồn dưới mức tối thiểu không đúng.");
    var html = await e.PageAsync("/Products?search=HTML-TEST");
    Assert(!html.Html.Contains("<script>alert(1)</script>") && WebUtility.HtmlDecode(html.Html).Contains("<script>alert(1)</script>"), "Tên sản phẩm không được HTML encode.");
    Pass("Tìm kiếm, lọc tồn, phân trang 20 dòng và HTML encoding hoạt động");

    await using (var scope = host.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = Context(employee.Id, "Admin");
        var service = scope.ServiceProvider.GetRequiredService<ProductCatalogService>();
        try { await service.SaveAsync(new ProductEditViewModel { Code = "FORGED", Name = "Không được lưu", CategoryId = category, UnitId = unit }, default); throw new AuthTestFailure("Service đã tin claim Admin giả."); }
        catch (UnauthorizedAccessException) { }
    }
    Pass("Service kiểm tra vai trò thật trong SQL, không chỉ tin claim Admin giả");

    var countWarehouse = await Catalog(a, CatalogKind.Warehouses, "K-COUNT");
    var requestWarehouse = await Catalog(a, CatalogKind.Warehouses, "K-REQUEST");
    await Db(async db =>
    {
        db.KiemKes.Add(new KiemKe { MaKiemKe = "KK-OPEN", KhoId = countWarehouse, NguoiTaoId = admin.Id, LyDo = "Kiểm thử bảo vệ kho" });
        db.YeuCauCapPhats.Add(new YeuCauCapPhat { MaYeuCau = "YC-OPEN", KhoId = requestWarehouse, BoPhanId = department, NguoiYeuCauId = employee.Id, LyDoSuDung = "Kiểm thử bảo vệ kho" });
        await db.SaveChangesAsync();
    });
    foreach (var guardedWarehouse in new[] { countWarehouse, requestWarehouse })
    {
        var path = $"/Catalogs/Edit/{guardedWarehouse}?kind=Warehouses";
        var fields = await Form(a, path); fields["Active"] = "false";
        Assert((await a.PostAsync(path, fields, antiforgery: false)).StatusCode == HttpStatusCode.OK
            && await Query(db => db.Khos.AnyAsync(row => row.Id == guardedWarehouse && row.DangHoatDong)), "Kho có kiểm kê/yêu cầu đang mở không được ngừng.");
    }
    var archivedWarehouse = await Catalog(a, CatalogKind.Warehouses, "K-ARCHIVED");
    var archivedLocation = await Catalog(a, CatalogKind.Locations, "ARCHIVED", archivedWarehouse, active: false);
    var archivePath = $"/Catalogs/Edit/{archivedWarehouse}?kind=Warehouses";
    var archive = await Form(a, archivePath); archive["Active"] = "false";
    Assert(IsRedirect(await a.PostAsync(archivePath, archive, antiforgery: false)), "Kho trống không ngừng được.");
    var locationPath = $"/Catalogs/Edit/{archivedLocation}?kind=Locations";
    var rename = await Form(a, locationPath); rename["Name"] = "Vị trí đã lưu trữ";
    Assert(IsRedirect(await a.PostAsync(locationPath, rename, antiforgery: false)), "Không sửa được metadata vị trí đã ngừng dưới kho đã ngừng.");
    rename = await Form(a, locationPath); rename["Active"] = "true";
    Assert((await a.PostAsync(locationPath, rename, antiforgery: false)).StatusCode == HttpStatusCode.OK, "Không được kích hoạt vị trí khi kho đã ngừng.");
    Pass("Bảo vệ kho có kiểm kê/yêu cầu mở; sửa metadata lịch sử không kích hoạt vị trí trong kho đã ngừng");

    // --- Hồi quy: nhật ký sản phẩm dài ---
    var longFields = ProductFields("SP-LONG", category, unit, supplier);
    longFields["Specification"] = new string('Ệ', 2000);
    longFields["Description"] = new string('"', 3999) + "A";
    Assert(IsRedirect(await w.PostAsync("/Products/Create", longFields)), "Không tạo được sản phẩm có quy cách/mô tả dài tối đa.");
    var longId = await Query(db => db.SanPhams.Where(row => row.MaSanPham == "SP-LONG").Select(row => row.Id).SingleAsync());
    var longEdit = await Form(w, "/Products/Edit/" + longId);
    longEdit["Specification"] = longFields["Specification"]; longEdit["Description"] = new string('"', 3999) + "B";
    Assert(IsRedirect(await w.PostAsync("/Products/Edit/" + longId, longEdit, antiforgery: false)), "Không sửa được sản phẩm có mô tả dài.");
    Assert(await Query(db => db.SanPhams.Where(row => row.Id == longId).Select(row => row.MoTa).SingleAsync()) == longEdit["Description"], "Mô tả sản phẩm đã bị cắt.");
    var longKey = longId.ToString();
    var longAudits = await Query(db => db.NhatKyHoatDongs.AsNoTracking().Where(row => row.LoaiDoiTuong == "SanPham" && row.KhoaDoiTuong == longKey)
        .OrderBy(row => row.Id).Select(row => row.DuLieuThayDoi!).ToListAsync());
    Assert(longAudits.Count == 2 && longAudits.All(json => json.Length <= 4000), "Nhật ký sản phẩm dài bị thiếu hoặc vượt giới hạn cột.");
    using (var json = System.Text.Json.JsonDocument.Parse(longAudits[1]))
        Assert(json.RootElement.GetProperty("Before").GetProperty("MoTa").GetString() != json.RootElement.GetProperty("After").GetProperty("MoTa").GetString()
            && json.RootElement.GetProperty("After").GetProperty("MaSanPham").GetString() == "SP-LONG", "Nhật ký rút gọn không còn nhận biết được thay đổi.");
    Pass("Sản phẩm có mô tả dài tối đa vẫn lưu đủ; nhật ký JSON hợp lệ, không vượt 4.000 ký tự và thể hiện thay đổi");

    // --- Hồi quy: tìm theo barcode ---
    foreach (var path in new[] { "/Products", "/Stocks" })
    {
        var found = await w.PageAsync(path + "?search=BC-META-01");
        Assert(found.Response.StatusCode == HttpStatusCode.OK && found.Html.Contains("SP-META") && !found.Html.Contains("SP-LONG"), "Không tìm được đúng sản phẩm theo barcode tại " + path);
    }
    await Db(async db =>
    {
        db.SanPhams.Add(new SanPham { MaSanPham = "A-PARTIAL", TenSanPham = "Barcode gần giống", Barcode = "BC-META-011", DanhMucId = category, DonViTinhId = unit });
        await db.SaveChangesAsync();
    });
    await using (var scope = host.Services.CreateAsyncScope())
    {
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(warehouse.Id, "ThuKho");
        var products = await scope.ServiceProvider.GetRequiredService<ProductCatalogService>().ListAsync("BC-META-01", null, null, null, false, 1, default);
        var stocks = await scope.ServiceProvider.GetRequiredService<StockQueryService>().ListAsync("BC-META-01", null, null, false, 1, default);
        Assert(products.Results.Items.Select(row => row.Code).SequenceEqual(["SP-META", "A-PARTIAL"])
            && stocks.Results.Items.Select(row => row.Code).SequenceEqual(["SP-META", "A-PARTIAL"]), "Barcode khớp chính xác phải đứng đầu.");
    }
    Pass("Tìm theo barcode ở sản phẩm và tồn kho; kết quả khớp chính xác đứng đầu");

    // --- Hồi quy: quyền xem giá ---
    foreach (var path in new[] { "/Products?search=SP-01", "/Products/Details/" + product.Id })
    {
        var managerHtml = WebUtility.HtmlDecode((await w.PageAsync(path)).Html);
        var employeeHtml = WebUtility.HtmlDecode((await e.PageAsync(path)).Html);
        Assert(managerHtml.Contains("1.500,4321") && managerHtml.Contains("Giá nhập tham khảo"), "Thủ kho phải xem được giá tại " + path);
        Assert(employeeHtml.Contains("SP-01") && !employeeHtml.Contains("1.500,4321") && !employeeHtml.Contains("Giá nhập tham khảo")
            && !employeeHtml.Contains("Giá trị tồn kho") && !employeeHtml.Contains("Định giá tồn kho"), "Nhân viên vẫn xem được giá tại " + path);
    }
    foreach (var viewer in new[] { (User: employee, Role: "NhanVien", Visible: false), (User: warehouse, Role: "ThuKho", Visible: true), (User: admin, Role: "Admin", Visible: true) })
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(viewer.User.Id, viewer.Role);
        var service = scope.ServiceProvider.GetRequiredService<ProductCatalogService>();
        var list = await service.ListAsync("SP-01", null, null, null, false, 1, default);
        var detail = await service.DetailsAsync(product.Id, default);
        Assert(viewer.Visible
            ? list.StockValue == 1000m && list.Results.Items.All(row => row.Price is not null) && detail!.Product.Price == 1500.4321m
            : list.StockValue is null && list.Results.Items.All(row => row.Price is null) && detail!.Product.Price is null, "Service trả sai dữ liệu giá cho " + viewer.Role);
    }
    Pass("Nhân viên không nhận được giá nhập/giá trị tồn từ service và giao diện; Admin/Thủ kho vẫn xem được");

    // --- Hồi quy: thay ảnh ---
    var imageStore = Path.Combine(root, "App_Data", "ProductImages");
    var createdImages = new HashSet<string>();
    var imagesBefore = Directory.GetFiles(imageStore).ToHashSet();
    try
    {
        async Task<string> CurrentImage()
        {
            var file = Path.Combine(imageStore, (await Query(db => db.SanPhams.Where(row => row.Id == longId).Select(row => row.TenTepAnh).SingleAsync()))!);
            createdImages.Add(file);
            return file;
        }
        Assert(IsRedirect(await UploadImage(w, longId, await Form(w, "/Products/Edit/" + longId))), "Không thêm được ảnh đầu tiên.");
        var firstImage = await CurrentImage();
        Assert((await w.GetAsync("/Products/Image/" + longId)).StatusCode == HttpStatusCode.OK, "Không xem được ảnh đầu tiên.");
        var staleImageForm = await Form(w, "/Products/Edit/" + longId);
        Assert(IsRedirect(await UploadImage(w, longId, await Form(w, "/Products/Edit/" + longId))), "Không thay được ảnh.");
        var secondImage = await CurrentImage();
        Assert(firstImage != secondImage && !File.Exists(firstImage) && File.Exists(secondImage), "Ảnh cũ không được dọn hoặc ảnh mới bị mất.");
        Assert((await UploadImage(w, longId, staleImageForm)).StatusCode == HttpStatusCode.Conflict && await CurrentImage() == secondImage && File.Exists(secondImage), "Lưu thất bại đã làm mất ảnh hiện tại.");
        Assert(IsRedirect(await w.PostAsync("/Products/Edit/" + longId, await Form(w, "/Products/Edit/" + longId), antiforgery: false)) && File.Exists(secondImage), "Sửa không kèm ảnh đã xóa ảnh hiện tại.");
        Assert(Directory.GetFiles(imageStore).Except(imagesBefore).SequenceEqual([secondImage]), "Còn tệp ảnh thừa sau khi thay hoặc lưu lỗi.");
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ProductImageStore>();
            using (new FileStream(secondImage, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert(!await store.TryDeleteAsync(Path.GetFileName(secondImage)), "Tệp đang bị khóa phải trả về false, không ném lỗi.");
        }
    }
    finally
    {
        foreach (var file in createdImages) await DeleteImage(file);
    }
    Pass("Thay ảnh thành công mới xóa ảnh cũ; lưu lỗi/không đổi ảnh giữ ảnh hiện tại; tệp bị khóa không gây lỗi");

    // --- Hồi quy: tổng quan ---
    await Db(async db =>
    {
        // Các mốc giờ Việt Nam sát ranh giới tháng, gồm cả tháng sau tháng Hai.
        foreach (var (at, price) in new[] { ("2031-03-01T00:00:00+07:00", 1m), ("2031-03-31T23:30:00+07:00", 10m), ("2031-04-01T00:00:00+07:00", 100m),
            ("2031-10-31T23:30:00+07:00", 1000m), ("2031-11-01T00:00:00+07:00", 10000m) })
        {
            var time = DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture);
            var receipt = new PhieuNhap { MaPhieuNhap = "PN-" + at[..16], KhoId = kho, NhaCungCapId = supplier, NguoiTaoId = admin.Id, NgayTao = time,
                NguoiXacNhanId = admin.Id, NgayXacNhan = time, TrangThai = TrangThaiChungTu.DaXacNhan };
            var line = new ChiTietPhieuNhap { KhoId = kho, SanPhamId = product.Id, ViTriKhoId = location, SoLuong = 1m, DonGia = price };
            receipt.ChiTiets.Add(line);
            db.PhieuNhaps.Add(receipt);
            // Giá trị trên tổng quan lấy từ lịch sử kho, như báo cáo nhập–xuất–tồn.
            db.LichSuKhos.Add(new LichSuKho { SanPhamId = product.Id, ViTriKhoId = location, LoaiBienDong = LoaiBienDongKho.NhapKho, ChiTietPhieuNhap = line,
                SoLuongTruoc = 0m, SoLuongBienDong = 1m, SoLuongSau = 1m, GiaTriTonTruoc = 0m, GiaTriTonSau = price, LyDo = "Kiểm thử tổng quan", NguoiThucHienId = admin.Id, NgayTao = time });
        }
        await db.SaveChangesAsync();
    });
    var april = await Dashboard(admin.Id, "Admin", "2031-04-10T08:00:00+07:00");
    var november = await Dashboard(admin.Id, "Admin", "2031-11-30T23:00:00+07:00");
    Assert(Month(april, "T3/2031") == 11m && Month(april, "T4/2031") == 100m, "Biểu đồ bỏ sót hoặc tính sai phiếu cuối tháng 3.");
    Assert(Month(november, "T10/2031") == 1000m && Month(november, "T11/2031") == 10000m && november.MonthlyTurnovers.Count == 6, "Biểu đồ bỏ sót hoặc tính sai phiếu ngày 31/10.");
    Assert(november.StockedProductCount == 1, "Số mã hàng còn tồn không đúng.");
    await Db(async db =>
    {
        // Hủy phiếu 31/03 vào tháng 5: tháng 3 giữ nguyên, tháng 5 bị trừ, giống báo cáo nhập–xuất–tồn.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var march = await db.ChiTietPhieuNhaps.SingleAsync(row => row.PhieuNhap.MaPhieuNhap == "PN-2031-03-31T23:30");
        db.LichSuKhos.Add(new LichSuKho { SanPhamId = product.Id, ViTriKhoId = location, LoaiBienDong = LoaiBienDongKho.HuyNhapKho, ChiTietPhieuNhapId = march.Id,
            SoLuongTruoc = 1m, SoLuongBienDong = -1m, SoLuongSau = 0m, GiaTriTonTruoc = 10m, GiaTriTonSau = 0m, LyDo = "Kiểm thử hủy", NguoiThucHienId = admin.Id,
            NgayTao = DateTimeOffset.Parse("2031-05-02T09:00:00+07:00", System.Globalization.CultureInfo.InvariantCulture) });
        await db.SaveChangesAsync();
        var may = await DashboardWith(db, admin.Id, "Admin", "2031-05-10T08:00:00+07:00");
        Assert(Month(may, "T3/2031") == 11m && Month(may, "T5/2031") == -10m, "Hủy phiếu phải trừ ở tháng hủy, không sửa tháng cũ.");
        await transaction.RollbackAsync();
    });
    Pass("Biểu đồ tính đủ phiếu cuối tháng theo giờ Việt Nam; tổng quan đếm đúng số mã hàng còn tồn");

    using (var again = new HttpSession(server.Address))
        Assert(IsRedirect(await again.LoginAsync(employee.Login, employee.Password)), "Không đăng nhập lại được để tạo nhật ký.");
    await Db(async db =>
    {
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong { NguoiThucHienId = admin.Id, LoaiThaoTac = "Xác nhận phiếu", LoaiDoiTuong = "PhieuNhap", KhoaDoiTuong = receiptId.ToString(), ThanhCong = true });
        await db.SaveChangesAsync();
    });
    var adminActivities = (await Dashboard(admin.Id, "Admin")).RecentActivities;
    var warehouseActivities = (await Dashboard(warehouse.Id, "ThuKho")).RecentActivities;
    Assert(adminActivities.Any(row => row.ActivityType == "Tài khoản" && row.DocumentCode == employee.Login && row.Description == "Đăng nhập thành công."), "Đăng nhập chưa được phân loại là tài khoản.");
    foreach (var rows in new[] { adminActivities, warehouseActivities })
    {
        Assert(rows.Any(row => row.ActivityType == "Nhập kho" && row.DocumentCode == "PN-CONFIRMED" && row.ActorName == "Kiểm thử danh mục"), "Nhật ký phiếu nhập sai loại, mã hoặc người thực hiện.");
        Assert(rows.Any(row => row.ActivityType == "Sản phẩm" && row.DocumentCode == "SP-LONG" && row.Description == "Cập nhật"), "Nhật ký sản phẩm sai loại, mã hoặc thao tác.");
        Assert(rows.All(row => row.ActivityType != "Điều chỉnh tồn kho" && !Guid.TryParse(row.ActorName, out _)), "Nhật ký còn nhãn sai hoặc ID nội bộ.");
    }
    Assert(warehouseActivities.All(row => row.ActivityType != "Tài khoản"), "Thủ kho không được xem nhật ký tài khoản.");
    Assert((await Dashboard(employee.Id, "NhanVien")).RecentActivities.Count == 0, "Nhân viên không được nhận nhật ký từ service.");
    foreach (var session in new[] { a, w, e })
        Assert((await session.PageAsync("/")).Response.StatusCode == HttpStatusCode.OK, "Không hiển thị được trang tổng quan.");
    await Db(async db =>
    {
        // Khi ít nhật ký, danh sách bổ sung từ chứng từ; transaction được rollback.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.NhatKyHoatDongs.ExecuteDeleteAsync();
        await db.PhieuNhaps.Where(row => row.MaPhieuNhap == "PN-DRAFT")
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.TrangThai, TrangThaiChungTu.DaHuy)
                .SetProperty(row => row.NgayTao, DateTimeOffset.Parse("2032-01-01T00:00:00+07:00", System.Globalization.CultureInfo.InvariantCulture)));
        var fallback = (await DashboardWith(db, admin.Id, "Admin")).RecentActivities;
        Assert(fallback.Any(row => row.DocumentCode == "PN-DRAFT" && row.Status == "Đã hủy" && row.ActorName == "Kiểm thử danh mục"), "Chứng từ bổ sung sai trạng thái hoặc người thực hiện.");
        await transaction.RollbackAsync();
    });
    Pass("Nhật ký tổng quan đúng loại, mã, người thực hiện và quyền xem theo vai trò");
    await Db(async db =>
    {
        // SP-01 thiếu 990 nhưng còn 1%; SP-LONG chỉ thiếu 1 nhưng đã hết. Các mã khác có mức tối thiểu 0.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SanPhams.ExecuteUpdateAsync(update => update.SetProperty(row => row.TonKhoToiThieu, 0m));
        await db.SanPhams.Where(row => row.Id == product.Id).ExecuteUpdateAsync(update => update.SetProperty(row => row.TonKhoToiThieu, 1000m));
        await db.SanPhams.Where(row => row.Id == longId).ExecuteUpdateAsync(update => update.SetProperty(row => row.TonKhoToiThieu, 1m));
        var shortage = await DashboardWith(db, warehouse.Id, "ThuKho");
        Assert(shortage.DetailedLowStockItems.Select(row => row.Code).SequenceEqual(["SP-LONG", "SP-01"])
            && shortage.LowStockCount == 2 && shortage.OutOfStockCount == 1, "Kệ thiếu hàng sai thứ tự hoặc sai số mã đã hết.");
        Assert((await DashboardWith(db, employee.Id, "NhanVien")) is { OutOfStockCount: 0, DetailedLowStockItems.Count: 0 }, "Nhân viên nhận được số liệu thiếu hàng từ trang tổng quan.");
        await transaction.RollbackAsync();
    });
    Pass("Kệ thiếu hàng xếp theo tỷ lệ so với mức tối thiểu và đếm đúng mã đã hết");

    const string firstOfApril = "2031-04-01T12:00:00+07:00";
    foreach (var (period, from, to, count, value) in new (DashboardPeriod, DateOnly?, DateOnly?, int, decimal)[]
    {
        (DashboardPeriod.Today, null, null, 1, 100m), (DashboardPeriod.Week, null, null, 2, 110m), (DashboardPeriod.Month, null, null, 1, 100m),
        (DashboardPeriod.Custom, new(2031, 3, 1), new(2031, 3, 31), 2, 11m)
    })
    {
        var model = await Dashboard(admin.Id, "Admin", firstOfApril, period, from, to);
        Assert(model.ReceiptCount == count && model.ReceiptValue == value && model.Period == period, "Bộ lọc tổng quan tính sai kỳ " + period);
    }
    var whole = await Dashboard(warehouse.Id, "ThuKho", null, DashboardPeriod.Custom, new(2000, 1, 1), new(2100, 12, 31));
    Assert(whole.ReceiptCount == 6 && whole.ReceiptDraftCount == 1 && whole.IssueCount == 0 && whole.IssueDraftCount == 0, "Đếm sai phiếu đã xác nhận hoặc phiếu nháp.");
    Assert(whole.Occupancy is { UsedLocations: 2, TotalLocations: 2, Percentage: 100m } && whole.Occupancy.Zones.Count == 3, "Tỷ lệ vị trí kho đang sử dụng không đúng.");
    Assert(whole.StockedByWarehouse.Count == 2 && whole.StockedByWarehouse.All(row => row.Products == 1)
        && whole.TotalProductCount == await Query(db => db.SanPhams.CountAsync()) && whole.TotalProductCount > whole.ProductCount, "Số mã theo kho hoặc tổng số mã không đúng.");
    Assert(await Dashboard(employee.Id, "NhanVien", null, DashboardPeriod.Custom, new(2000, 1, 1), new(2100, 12, 31))
        is { ReceiptCount: 0, ReceiptDraftCount: 0, ReceiptValue: 0m, Occupancy.TotalLocations: 0, StockedByWarehouse.Count: 0 }, "Nhân viên nhận được số liệu phiếu hoặc vị trí kho.");
    foreach (var bad in new[] { "/?period=Custom", "/?period=99", "/?period=Custom&from=2026-02-02&to=2026-02-01", "/?period=Custom&from=abc&to=2026-02-01", "/?period=Custom&from=0001-01-01&to=9999-12-31" })
        Assert((await w.GetAsync(bad)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc sai phải bị từ chối: " + bad);
    foreach (var good in new[] { "/?period=Week", "/?period=Month", "/?period=Custom&from=2026-02-01&to=2026-02-28" })
        Assert((await w.GetAsync(good)).StatusCode == HttpStatusCode.OK, "Bộ lọc hợp lệ không mở được: " + good);
    Pass("Bộ lọc kỳ tính đúng ngày Việt Nam, chặn ngày sai; vị trí kho và số liệu phiếu đúng quyền");

    // --- Danh sách, xuất Excel, tem và ngừng/dùng lại sản phẩm ---
    await Db(async db =>
    {
        db.SanPhams.Add(new SanPham { MaSanPham = "STOCK-HIGH", TenSanPham = "=1+1", QuyCach = "Quy cách riêng ZX-77", DanhMucId = category, DonViTinhId = unit, TonKhoToiDa = 1m, GiaNhap = 777.5m,
            TonKhos = [new TonKho { ViTriKhoId = location2, SoLuong = 2m, DonGiaBinhQuan = 10m }] });
        await db.SaveChangesAsync();
    });
    var highProduct = await Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.MaSanPham == "STOCK-HIGH"));
    async Task<string[]> Codes(string? search = null, int? warehouseId = null, ProductStockFilter? stock = null, int pageSize = 100, bool lowOnly = false)
    {
        await using var scope = host!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(warehouse.Id, "ThuKho");
        var list = await scope.ServiceProvider.GetRequiredService<ProductCatalogService>().ListAsync(search, null, null, null, lowOnly, 1, default, warehouseId, stock, pageSize);
        return list.Results.Items.Select(row => row.Code).ToArray();
    }
    Assert((await Codes(stock: ProductStockFilter.High)).SequenceEqual(["STOCK-HIGH"]) && (await Codes(stock: ProductStockFilter.Safe)).SequenceEqual(["SP-01"]), "Lọc tồn an toàn/vượt mức sai.");
    Assert((await Codes(warehouseId: kho)).SequenceEqual(["SP-01"]) && (await Codes(warehouseId: kho2)).SequenceEqual(["SP-01", "STOCK-HIGH"]), "Lọc kho phải chỉ lấy sản phẩm đang có hàng.");
    var outCodes = await Codes(stock: ProductStockFilter.Out);
    var legacyLow = await Codes(lowOnly: true);
    Assert(legacyLow.Length > 0 && outCodes.Contains("SP-META") && !outCodes.Contains("SP-01") && (await Codes(stock: ProductStockFilter.Low)).SequenceEqual(legacyLow), "Lọc hết hàng hoặc liên kết lowOnly cũ sai.");
    Assert((await Codes("ZX-77")).SequenceEqual(["STOCK-HIGH"]) && (await Codes(highProduct.MaQuet.ToString("N").ToUpperInvariant())).SequenceEqual(["STOCK-HIGH"]), "Không tìm được theo quy cách hoặc nội dung QR trên tem.");
    Assert((await Codes(pageSize: 10)).Length == 10 && (await Codes(pageSize: 7)).Length == 20, "Số dòng mỗi trang không đúng.");
    foreach (var bad in new[] { "/Products?stock=99", "/Products/Export?stock=99", "/Products?warehouseId=abc" })
        Assert((await w.GetAsync(bad)).StatusCode == HttpStatusCode.BadRequest, "Bộ lọc sai phải bị từ chối: " + bad);
    Pass("Lọc theo kho/trạng thái tồn, tìm quy cách và mã QR trên tem, đổi số dòng mỗi trang");

    Assert(IsRedirect(await anonymous.GetAsync("/Products/Export")) && IsRedirect(await anonymous.GetAsync("/Products/Labels?ids=" + highProduct.Id)), "Khách không được xuất dữ liệu hoặc in tem.");
    foreach (var (session, hasPrice) in new[] { (w, true), (e, false) })
    {
        var file = await session.GetAsync("/Products/Export?search=ZX-77");
        Assert(file.StatusCode == HttpStatusCode.OK && file.Content.Headers.ContentType?.MediaType == SimpleXlsx.ContentType, "Không xuất được tệp Excel.");
        using var workbook = new System.IO.Compression.ZipArchive(await file.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
        var values = sheet.Descendants().Where(node => node.Name.LocalName is "t" or "v").Select(node => node.Value).ToArray();
        Assert(values.Contains("=1+1") && !sheet.Descendants().Any(node => node.Name.LocalName == "f"), "Nội dung giống công thức phải được ghi là văn bản.");
        Assert(sheet.Descendants().Count(node => node.Name.LocalName == "row") == 2, "Tệp Excel không theo bộ lọc.");
        Assert(values.Any(value => value.StartsWith("Giá nhập")) == hasPrice && values.Any(value => value.StartsWith("777.5")) == hasPrice, "Tệp Excel sai quyền xem giá.");
    }
    Pass("Xuất Excel theo bộ lọc, không tạo công thức và không lộ giá cho Nhân viên");

    foreach (var session in new[] { w, e })
    {
        var labelPage = await session.PageAsync($"/Products/Labels?ids={highProduct.Id}&ids={product.Id}&copies=2");
        Assert(labelPage.Response.StatusCode == HttpStatusCode.OK && labelPage.Html.Split("<section class=\"label\">").Length == 5, "Số tem in ra không đúng.");
        Assert(!labelPage.Html.Contains("777,5") && !labelPage.Html.Contains("1.500,4321"), "Tem không được chứa giá nhập.");
    }
    foreach (var bad in new[] { "", "?ids=1&copies=51", "?ids=1&copies=0", "?ids=1&size=9", "?ids=abc", "?copies=50&" + string.Join('&', Enumerable.Range(1, 11).Select(id => "ids=" + id)), "?" + string.Join('&', Enumerable.Range(1, 101).Select(id => "ids=" + id)) })
        Assert((await w.GetAsync("/Products/Labels" + bad)).StatusCode == HttpStatusCode.BadRequest, "Yêu cầu in tem sai phải bị từ chối: " + bad);
    Assert((await w.GetAsync("/Products/Labels?ids=" + int.MaxValue)).StatusCode == HttpStatusCode.NotFound, "Sản phẩm không tồn tại phải trả 404.");
    Assert((await e.GetAsync("/Products/Barcode/" + highProduct.Id)).Content.Headers.ContentType?.MediaType == "image/svg+xml"
        && (await e.GetAsync($"/Products/QrCode/{highProduct.Id}?label=true")).StatusCode == HttpStatusCode.OK
        && (await w.GetAsync("/Products/Barcode/" + int.MaxValue)).StatusCode == HttpStatusCode.NotFound, "Không tạo được mã cho tem.");
    Assert(LabelCodes.Barcode("Mã-Việt") is null && LabelCodes.BarcodeFits("SP-01", LabelSize.Small, LabelCode.Both)
        && !LabelCodes.BarcodeFits(new string('A', 30), LabelSize.Large, LabelCode.Barcode), "Giới hạn nội dung hoặc độ dài barcode không đúng.");
    Pass("In tem đúng số lượng, giới hạn số tem, không in giá và chặn barcode không quét được");

    async Task<HttpResponseMessage> Toggle(HttpSession session, SanPham item, bool? active, string returnUrl = "/Products?stock=Out", bool antiforgery = true)
    {
        var fields = new Dictionary<string, string> { ["rowVersion"] = Convert.ToBase64String(item.RowVersion), ["returnUrl"] = returnUrl };
        if (active.HasValue) fields["active"] = active.Value ? "true" : "false";
        return await session.PostAsync("/Products/SetActive/" + item.Id, fields, antiforgery, "/Products");
    }
    Task<SanPham> Load(int id) => Query(db => db.SanPhams.AsNoTracking().SingleAsync(row => row.Id == id));
    var toggled = await Load(longId);
    Denied(await Toggle(e, toggled, false));
    Assert((await Toggle(w, toggled, false, antiforgery: false)).StatusCode == HttpStatusCode.BadRequest && (await Toggle(w, toggled, null)).StatusCode == HttpStatusCode.BadRequest, "Thiếu CSRF hoặc trạng thái phải bị từ chối.");
    Assert((await Load(longId)).DangHoatDong, "Yêu cầu không hợp lệ đã đổi trạng thái sản phẩm.");
    var stopped = await Toggle(w, toggled, false);
    Assert(IsRedirect(stopped) && stopped.Headers.Location?.OriginalString == "/Products?stock=Out" && !(await Load(longId)).DangHoatDong, "Không ngừng được sản phẩm hoặc mất bộ lọc.");
    await Toggle(w, toggled, true);
    Assert(!(await Load(longId)).DangHoatDong, "Phiên bản cũ không được đổi trạng thái.");
    var restarted = await Toggle(w, await Load(longId), true, "https://example.test/");
    Assert(IsRedirect(restarted) && restarted.Headers.Location?.OriginalString == "/Products" && (await Load(longId)).DangHoatDong, "Không dùng lại được sản phẩm hoặc chuyển hướng ra ngoài.");
    await Toggle(w, await Load(product.Id), false);
    Assert((await Load(product.Id)).DangHoatDong, "Sản phẩm còn tồn đã bị ngừng.");
    Assert(await Query(db => db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == "SanPham" && row.KhoaDoiTuong == longKey && row.LoaiThaoTac == "CapNhat")) >= 3, "Đổi trạng thái chưa ghi nhật ký.");
    Pass("Ngừng/dùng lại sản phẩm đúng quyền, CSRF, phiên bản, tồn kho, nhật ký và địa chỉ quay lại");

    var attempts = await Task.WhenAll(ConcurrentCreate(admin.Id, "Admin", category, unit), ConcurrentCreate(warehouse.Id, "ThuKho", category, unit));
    Assert(attempts.Count(result => result.Succeeded) == 1, "Tạo đồng thời cùng mã phải có đúng một thao tác thành công.");
    Assert(await Query(db => db.SanPhams.CountAsync(row => row.MaSanPham == "CONCURRENT")) == 1, "Tạo đồng thời đã tạo mã trùng.");
    Assert(await Query(db => db.NhatKyHoatDongs.AnyAsync(row => row.LoaiDoiTuong == "SanPham" && row.ThanhCong)), "Thiếu audit giao dịch sản phẩm.");
    Pass("Tạo đồng thời không trùng mã; thay đổi hợp lệ có audit");
    Console.WriteLine($"PASS {passed} nhóm kiểm thử danh mục/sản phẩm/nhà cung cấp.");
}
catch (Exception exception)
{
    failed = true;
    Console.Error.WriteLine($"FAIL sau {passed} nhóm: {exception.GetType().Name}");
    if (exception is AuthTestFailure or InvalidOperationException or ArgumentException) Console.Error.WriteLine(exception.Message);
    if (exception is Microsoft.Data.SqlClient.SqlException sql) Console.Error.WriteLine("SQL error: " + sql.Number);
    if (exception is not AuthTestFailure)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
            Console.Error.WriteLine("INNER " + inner.GetType().Name + (inner is Microsoft.Data.SqlClient.SqlException nested ? " SQL=" + nested.Number : ""));
        Console.Error.WriteLine(string.Join(Environment.NewLine, (exception.StackTrace ?? "").Split('\n').Take(14)));
    }
}
finally
{
    if (server is not null) await server.DisposeAsync();
    if (host is not null) await host.DisposeAsync();
    if (database is not null)
    {
        try { await database.DropAsync(); Console.WriteLine("PASS Đã dọn đúng database tạm, không ghi fixture vào QuanLyKhoKCN."); }
        catch { failed = true; Console.Error.WriteLine("FAIL Dọn database tạm: " + database.Name); }
    }
}
return failed ? 1 : 0;

void Assert(bool value, string message) { if (!value) throw new AuthTestFailure(message); }
void Pass(string message) { passed++; Console.WriteLine("PASS " + message); }
bool IsRedirect(HttpResponseMessage response) => response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther;
void Denied(HttpResponseMessage response)
{
    var url = response.Headers.Location;
    var path = url?.IsAbsoluteUri == true ? url.AbsolutePath : url?.OriginalString;
    Assert(response.StatusCode == HttpStatusCode.Forbidden || (IsRedirect(response) && path?.StartsWith("/Account/AccessDenied") == true), "Quyền truy cập không bị từ chối.");
}
static async Task<string> Text(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
static async Task<Dictionary<string, string>> Form(HttpSession session, string path)
{
    var page = await session.PageAsync(path);
    if (page.Response.StatusCode != HttpStatusCode.OK)
    {
        var detail = System.Text.RegularExpressions.Regex.Match(page.Html, "class=\"titleerror\"[^>]*>(.*?)</", System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value;
        if (string.IsNullOrEmpty(detail) && page.Response.Content.Headers.ContentType?.MediaType == "text/plain") detail = page.Html.Split('\n')[0];
        await Task.Delay(500);
        throw new AuthTestFailure($"Không đọc được form {path}: {(int)page.Response.StatusCode}, {page.Response.Content.Headers.ContentType}, body={page.Html.Length}. {WebUtility.HtmlDecode(detail)}");
    }
    return HttpSession.Form(page.Html);
}
async Task Db(Func<ApplicationDbContext, Task> operation)
{
    await using var scope = host!.Services.CreateAsyncScope();
    await operation(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}
async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> query)
{
    await using var scope = host!.Services.CreateAsyncScope();
    return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}
async Task<(string Id, string Login, string Password)> Identity(string role)
{
    await using var scope = host!.Services.CreateAsyncScope();
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roles.RoleExistsAsync(role)) Assert((await roles.CreateAsync(new IdentityRole(role))).Succeeded, "Không tạo được role.");
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var name = "catalog_" + Guid.NewGuid().ToString("N");
    var password = "A!" + Guid.NewGuid().ToString("N") + "a9";
    var user = new ApplicationUser { UserName = name, Email = name + "@example.test", HoTen = "Kiểm thử danh mục", LockoutEnabled = true };
    Assert((await users.CreateAsync(user, password)).Succeeded && (await users.AddToRoleAsync(user, role)).Succeeded, "Không tạo được fixture Identity.");
    return (user.Id, name, password);
}
static Dictionary<string, string> CatalogFields(CatalogKind kind, string code, int? warehouse = null, bool active = true) => new()
{
    ["Kind"] = kind.ToString(), ["Code"] = code, ["Name"] = "Kiểm thử " + code, ["Active"] = active ? "true" : "false",
    ["WarehouseId"] = warehouse?.ToString() ?? "", ["Id"] = "0"
};
async Task<int> Catalog(HttpSession session, CatalogKind kind, string code, int? warehouse = null, bool active = true)
{
    var response = await session.PostAsync("/Catalogs/Create?kind=" + kind, CatalogFields(kind, code, warehouse, active));
    Assert(IsRedirect(response), "Không tạo được " + kind + ": " + (await Text(response)).Replace("\n", " ")[..Math.Min(200, (await Text(response)).Length)]);
    return await Query(db => kind switch
    {
        CatalogKind.Categories => db.DanhMucs.Where(row => row.MaDanhMuc == code).Select(row => row.Id).SingleAsync(),
        CatalogKind.Units => db.DonViTinhs.Where(row => row.MaDonViTinh == code).Select(row => row.Id).SingleAsync(),
        CatalogKind.Warehouses => db.Khos.Where(row => row.MaKho == code).Select(row => row.Id).SingleAsync(),
        CatalogKind.Locations => db.ViTriKhos.Where(row => row.MaViTri == code && row.KhoId == warehouse).Select(row => row.Id).SingleAsync(),
        _ => db.BoPhans.Where(row => row.MaBoPhan == code).Select(row => row.Id).SingleAsync()
    });
}
static Dictionary<string, string> ProductFields(string code, int category, int unit, int supplier) => new()
{
    ["Code"] = code, ["Name"] = "Vật tư " + code, ["CategoryId"] = category.ToString(), ["UnitId"] = unit.ToString(),
    ["SupplierId"] = supplier.ToString(), ["Price"] = "0", ["Minimum"] = "0", ["Active"] = "true", ["Id"] = "0"
};
static DefaultHttpContext Context(string id, string role) => new()
{
    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "CatalogTest"))
};
async Task<CatalogResult> ConcurrentCreate(string actor, string role, int category, int unit)
{
    await using var scope = host!.Services.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context(actor, role);
    return await scope.ServiceProvider.GetRequiredService<ProductCatalogService>()
        .SaveAsync(new ProductEditViewModel { Code = "CONCURRENT", Name = "Đồng thời", CategoryId = category, UnitId = unit }, default);
}
// Windows khóa tệp tới khi máy chủ gửi xong ảnh; thử lại ngắn thay vì coi là lỗi nghiệp vụ.
static async Task DeleteImage(string path)
{
    for (var attempt = 1; ; attempt++)
    {
        try { File.Delete(path); return; }
        catch (IOException) when (attempt < 20) { await Task.Delay(100); }
    }
}
static async Task<HttpResponseMessage> UploadImage(HttpSession session, int id, Dictionary<string, string> fields)
{
    using var multipart = new MultipartFormDataContent();
    foreach (var field in fields.Where(field => field.Key != "ImageUpload")) multipart.Add(new StringContent(field.Value), field.Key);
    var png = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lKsAAAAASUVORK5CYII="));
    png.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
    multipart.Add(png, "ImageUpload", "sample.png");
    return await session.Client.PostAsync("/Products/Edit/" + id, multipart);
}
static decimal Month(DashboardViewModel model, string label) => model.MonthlyTurnovers.Single(row => row.MonthLabel == label).ImportValue;
async Task<DashboardViewModel> Dashboard(string userId, string role, string? now = null,
    DashboardPeriod period = DashboardPeriod.Today, DateOnly? from = null, DateOnly? to = null)
{
    await using var scope = host!.Services.CreateAsyncScope();
    return await DashboardWith(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), userId, role, now, period, from, to);
}
async Task<DashboardViewModel> DashboardWith(ApplicationDbContext db, string userId, string role, string? now = null,
    DashboardPeriod period = DashboardPeriod.Today, DateOnly? from = null, DateOnly? to = null)
{
    var clock = now is null ? TimeProvider.System : new FixedClock(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));
    // Quyền đọc từ database bằng chính DbContext của phép thử (giống trong web: cùng một DbContext theo request).
    var access = new UserAccessService(db, clock, new HttpContextAccessor(), host!.Services.GetRequiredService<ILogger<UserAccessService>>());
    return await new DashboardService(db, access, clock).GetAsync(Context(userId, role).User, default, period, from, to);
}
internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
}
