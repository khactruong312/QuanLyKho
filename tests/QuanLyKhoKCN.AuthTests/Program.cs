using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

if (!args.Contains("--isolated-database", StringComparer.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Chạy với --isolated-database để kiểm thử HTTP trên database tạm riêng; không tác động database ứng dụng.");
    return 1;
}
var root = FindRoot();
var config = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>(optional: true).AddEnvironmentVariables().Build();
var connection = config.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("Thiếu cấu hình SQL Server cục bộ trong User Secrets hoặc môi trường.");
    return 1;
}

IsolatedDatabase? database = null;
AppServer? server = null;
WebApplication? identityHost = null;
var passed = 0;
var failed = false;
try
{
    database = new IsolatedDatabase(connection);
    await database.CreateAsync();
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        EnvironmentName = "Development", ContentRootPath = root,
        ApplicationName = typeof(ApplicationDbContext).Assembly.GetName().Name
    });
    builder.Logging.ClearProviders();
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:DefaultConnection"] = database.ConnectionString
    });
    builder.Services.AddWarehouseData(builder.Configuration);
    builder.Services.AddWarehouseIdentity(builder.Configuration, builder.Environment);
    identityHost = builder.Build();
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();
        Assert(!pending.Any(), "Database tạm chưa có đủ migration.");
        Assert(!db.Database.HasPendingModelChanges(), "Cấu hình Identity tạo thay đổi schema ngoài migration đã có.");
    }
    Pass("Migration và Identity model giữ nguyên schema đã rà soát");

    var adminLogin = "bootstrap_" + Guid.NewGuid().ToString("N");
    var adminPassword = RandomPassword();
    var bootstrap = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["BootstrapAdmin:UserName"] = adminLogin,
        ["BootstrapAdmin:Email"] = adminLogin + "@example.test",
        ["BootstrapAdmin:FullName"] = "Quản trị viên khởi tạo kiểm thử",
        ["BootstrapAdmin:Password"] = adminPassword
    }).Build();
    Assert(await IdentityBootstrapper.RunAsync(identityHost.Services, bootstrap) == 0, "Khởi tạo Admin đầu tiên không thành công.");
    var bootstrapUser = await LookupUser(adminLogin) ?? throw new AuthTestFailure("Khởi tạo không lưu Admin đầu tiên.");
    var admin = new TestIdentity(bootstrapUser.Id, adminLogin, adminPassword);
    var ignoredPassword = RandomPassword();
    bootstrap["BootstrapAdmin:Password"] = ignoredPassword;
    Assert(await IdentityBootstrapper.RunAsync(identityHost.Services, bootstrap) == 0, "Chạy lại khởi tạo phải thành công idempotent.");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = (await users.FindByIdAsync(admin.Id))!;
        Assert(await users.IsInRoleAsync(user, "Admin") && await users.CheckPasswordAsync(user, adminPassword)
            && !await users.CheckPasswordAsync(user, ignoredPassword), "Chạy lại initializer đã thay mật khẩu hoặc vai trò hiện có.");
        Assert(await db.Users.CountAsync() == 1 && await db.Roles.CountAsync() == 3, "Khởi tạo lặp tạo trùng tài khoản hoặc vai trò.");
    }
    Pass("Khởi tạo ba vai trò/Admin an toàn, chạy lại không đổi mật khẩu hoặc tạo trùng");

    // Lệnh --reset-password trên máy chủ (khi quên mật khẩu Admin duy nhất).
    var resetTarget = await CreateUser("NhanVien");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(resetTarget.Id))!;
        CheckIdentity(await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1)));
        CheckIdentity(await users.AccessFailedAsync(user));
    }
    IConfiguration ResetConfig(string userName, string password) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ResetPassword:UserName"] = userName, ["ResetPassword:Password"] = password }).Build();
    var stampBeforeReset = (await LookupUser(resetTarget.Login))!.SecurityStamp;
    var cliPassword = RandomPassword();
    Assert(await PasswordResetTool.RunAsync(identityHost.Services, ResetConfig(resetTarget.Login, "yeu")) == 1
        && await PasswordResetTool.RunAsync(identityHost.Services, ResetConfig("khong_co_" + Guid.NewGuid().ToString("N"), cliPassword)) == 1,
        "Đặt lại bằng mật khẩu yếu hoặc tài khoản không có phải bị từ chối.");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(resetTarget.Id))!;
        Assert(await users.CheckPasswordAsync(user, resetTarget.Password) && user.SecurityStamp == stampBeforeReset && user.LockoutEnd is not null,
            "Lần đặt lại bị từ chối vẫn làm thay đổi tài khoản.");
    }
    Assert(await PasswordResetTool.RunAsync(identityHost.Services, ResetConfig(resetTarget.Login, cliPassword)) == 0, "Không đặt lại được mật khẩu.");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = (await users.FindByIdAsync(resetTarget.Id))!;
        Assert(await users.CheckPasswordAsync(user, cliPassword) && !await users.CheckPasswordAsync(user, resetTarget.Password),
            "Mật khẩu mới chưa thay mật khẩu cũ.");
        Assert(user.SecurityStamp != stampBeforeReset && user.LockoutEnd is null && user.AccessFailedCount == 0, "Chưa đăng xuất phiên cũ hoặc chưa bỏ khóa.");
        Assert(await users.IsInRoleAsync(user, "NhanVien") && !await users.IsInRoleAsync(user, "Admin"), "Đặt lại mật khẩu làm đổi vai trò.");
        var resetLogs = await db.NhatKyHoatDongs.AsNoTracking().Where(row => row.KhoaDoiTuong == resetTarget.Id && row.LoaiThaoTac == "DatLaiMatKhau").ToListAsync();
        Assert(resetLogs.Count == 1 && resetLogs[0].NguoiThucHienId is null && resetLogs[0].ThanhCong
            && !(resetLogs[0].DuLieuThayDoi ?? "").Contains(cliPassword, StringComparison.Ordinal), "Nhật ký đặt lại mật khẩu không đúng hoặc lộ mật khẩu.");
    }
    resetTarget = resetTarget with { Password = cliPassword };
    Pass("Lệnh --reset-password: đúng quy tắc mật khẩu, bỏ khóa, đăng xuất phiên cũ, giữ vai trò, ghi nhật ký không lộ mật khẩu; tài khoản lạ hoặc mật khẩu yếu không đổi gì");
    var warehouse = await CreateUser("ThuKho");
    var employee = await CreateUser("NhanVien");
    var disabled = await CreateUser("NhanVien", active: false);
    var locked = await CreateUser("NhanVien");
    var multiple = await CreateUser("NhanVien");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        CheckIdentity(await users.AddToRoleAsync((await users.FindByIdAsync(multiple.Id))!, "Admin"));
    }
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        try
        {
            var service = scope.ServiceProvider.GetRequiredService<IUserAdministrationService>();
            foreach (var probe in new[] { (Id: employee.Id, Role: "NhanVien"), (Id: employee.Id, Role: "Admin"), (Id: multiple.Id, Role: "Admin") })
            {
                accessor.HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, probe.Id), new Claim(ClaimTypes.Role, probe.Role)
                    }, "AuthTest"))
                };
                var rejected = false;
                try { await service.GetCreateAsync(); }
                catch (UnauthorizedAccessException) { rejected = true; }
                Assert(rejected, "Service quản trị phải từ chối nhân viên/claim Admin giả hoặc tài khoản có nhiều vai trò.");
            }
        }
        finally { accessor.HttpContext = previous; }
    }
    Pass("Service tự kiểm tra quyền và vai trò trong database, không chỉ tin controller/role claim");
    server = await AppServer.StartAsync(root, database.ConnectionString);
    using var anonymous = new HttpSession(server.Address);
    using var adminSession = new HttpSession(server.Address);
    using var warehouseSession = new HttpSession(server.Address);
    using var employeeSession = new HttpSession(server.Address);

    var response = await anonymous.GetAsync("/");
    AssertRedirect(response, "/Account/Login", "Người chưa đăng nhập không được xem trang chính.");
    response = await anonymous.GetAsync("/Users");
    AssertRedirect(response, "/Account/Login", "Người chưa đăng nhập không được xem người dùng.");
    Pass("Anonymous được chuyển tới đăng nhập cho các trang được bảo vệ");

    var (loginPage, loginHtml) = await anonymous.PageAsync("/Account/Login");
    Assert(loginPage.StatusCode == HttpStatusCode.OK && loginHtml.Contains("lang=\"vi\"", StringComparison.OrdinalIgnoreCase), "Trang đăng nhập phải có tiếng Việt.");
    Assert(!string.IsNullOrWhiteSpace(HttpSession.Token(loginHtml)), "Thiếu CSRF token trên form đăng nhập.");
    Pass("Form đăng nhập tiếng Việt và có anti-forgery token");
    Assert((await anonymous.GetAsync("/lib/bootstrap/dist/css/bootstrap.min.css")).StatusCode == HttpStatusCode.OK,
        "Tài nguyên CSS cần được tải khi chưa đăng nhập.");
    Pass("CSS Bootstrap công khai cho trang đăng nhập");

    response = await anonymous.PostAsync("/Account/Login", new() { ["Login"] = admin.Login, ["Password"] = admin.Password }, antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.BadRequest, "Login POST thiếu anti-forgery token phải bị từ chối.");
    Pass("CSRF: từ chối đăng nhập POST thiếu token");

    const string genericLoginError = "Tên đăng nhập hoặc mật khẩu không đúng, hoặc tài khoản hiện chưa được phép đăng nhập.";
    response = await anonymous.LoginAsync("missing_" + Guid.NewGuid().ToString("N"), RandomPassword());
    Assert(response.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).Contains(genericLoginError, StringComparison.Ordinal), "Đăng nhập tài khoản không tồn tại phải trả form lỗi chung.");
    response = await anonymous.LoginAsync(employee.Login, RandomPassword());
    Assert(response.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).Contains(genericLoginError, StringComparison.Ordinal), "Sai mật khẩu phải trả cùng thông báo lỗi chung.");
    Pass("Đăng nhập tài khoản không tồn tại/sai mật khẩu thất bại");

    await SuccessfulLogin(adminSession, admin);
    await SuccessfulLogin(warehouseSession, warehouse);
    await SuccessfulLogin(employeeSession, employee);
    Pass("Cả ba vai trò đăng nhập được bằng mật khẩu được Identity băm");

    Assert((await adminSession.GetAsync("/Users")).StatusCode == HttpStatusCode.OK, "Admin phải mở được quản lý người dùng.");
    AssertDenied(await warehouseSession.GetAsync("/Users"));
    AssertDenied(await employeeSession.GetAsync("/Users"));
    AssertDenied(await employeeSession.GetAsync("/Users/Create"));
    Pass("Chỉ Admin truy cập được quản lý/tạo người dùng qua URL trực tiếp");

    // Web phải dùng được trong mạng nội bộ không có Internet: trang không tải gì từ nơi khác; font chữ, biểu tượng và CSS là tệp
    // của website, khách tải được (trang đăng nhập cần chúng). CSP cũng chỉ cho phép tệp của website.
    {
        var sheets = new HashSet<string>();
        var assets = new HashSet<string>();
        foreach (var (session, path) in new[] { (anonymous, "/Account/Login"), (adminSession, "/"), (warehouseSession, "/"), (employeeSession, "/") })
        {
            var (page, html) = await session.PageAsync(path);
            var policy = page.Headers.TryGetValues("Content-Security-Policy", out var values) ? string.Join(";", values) : "";
            Assert(page.StatusCode == HttpStatusCode.OK && policy.Contains("font-src 'self'") && !policy.Contains("http", StringComparison.OrdinalIgnoreCase),
                $"Trang {path}: HTTP {(int)page.StatusCode}, CSP còn cho tải từ nơi khác: {policy}");
            foreach (Match reference in Regex.Matches(html, "\\b(?:href|src)\\s*=\\s*\"(?<url>[^\"]*)\"", RegexOptions.IgnoreCase))
            {
                var url = WebUtility.HtmlDecode(reference.Groups["url"].Value).Trim();
                Assert(!External(url), $"Trang {path} tải hoặc dẫn ra ngoài website: {url}");
            }
            foreach (Match link in Regex.Matches(html, "<link\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                if (!Regex.IsMatch(link.Value, "\\brel\\s*=\\s*\"stylesheet\"", RegexOptions.IgnoreCase)) continue;
                var sheet = new Uri(new Uri(server.Address, path), WebUtility.HtmlDecode(Regex.Match(link.Value, "\\bhref\\s*=\\s*\"(?<url>[^\"]*)\"").Groups["url"].Value));
                if (!sheets.Add(sheet.AbsolutePath)) continue;
                var css = await anonymous.GetAsync(sheet.PathAndQuery);
                Assert(css.StatusCode == HttpStatusCode.OK && css.Content.Headers.ContentType?.MediaType == "text/css",
                    $"Khách không tải được CSS {sheet.AbsolutePath}: HTTP {(int)css.StatusCode}.");
                foreach (Match asset in Regex.Matches(await css.Content.ReadAsStringAsync(), "(?:url\\(\\s*|@import\\s+)[\"']?(?<url>[^\"')\\s;]+)"))
                {
                    var url = asset.Groups["url"].Value;
                    if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
                    Assert(!External(url), $"{sheet.AbsolutePath} tải {url} từ ngoài website.");
                    var file = new Uri(sheet, url);
                    if (!assets.Add(file.AbsolutePath)) continue;
                    var download = await anonymous.GetAsync(file.PathAndQuery);
                    var bytes = await download.Content.ReadAsByteArrayAsync();
                    Assert(download.StatusCode == HttpStatusCode.OK, $"Khách không tải được {file.AbsolutePath} (dùng trong {sheet.AbsolutePath}): HTTP {(int)download.StatusCode}.");
                    if (file.AbsolutePath.EndsWith(".woff2", StringComparison.Ordinal))
                        Assert(download.Content.Headers.ContentType?.MediaType == "font/woff2" && bytes.AsSpan().StartsWith("wOF2"u8),
                            $"Tệp font {file.AbsolutePath} sai kiểu nội dung: {download.Content.Headers.ContentType}.");
                }
            }
        }
        Assert(assets.Contains("/lib/fonts/material-symbols/material-symbols-outlined.woff2") && assets.Any(file => file.StartsWith("/lib/fonts/inter/", StringComparison.Ordinal))
            && assets.Any(file => file.StartsWith("/lib/fonts/jetbrains-mono/", StringComparison.Ordinal)),
            "Trang chưa dùng font chữ và biểu tượng lưu trong website: " + string.Join(", ", assets));
    }
    Pass("Không tải gì từ Internet: font chữ, biểu tượng và CSS là tệp của website, khách tải được; CSP chỉ cho phép website");

    // Menu: đúng một mục sáng (class active + aria-current="page") cho trang đang xem, kể cả trang con; trang không có trong menu
    // (đổi mật khẩu, bảo mật thông tin) thì không mục nào sáng. Trên điện thoại, nút menu mở ngăn kéo qua Bootstrap và báo trạng thái;
    // site.js thêm lớp is-scrolled vào thanh trên cùng khi cuộn để CSS đổ bóng.
    {
        foreach (var (session, path, expected) in new (HttpSession Session, string Path, string? Expected)[]
        {
            (adminSession, "/", "/"), (adminSession, "/Receipts/Create", "/Receipts"), (adminSession, "/Catalogs", "/Catalogs"),
            (adminSession, "/Users", "/Users"), (warehouseSession, "/StockCards", "/StockCards"), (employeeSession, "/SupplyRequests", "/SupplyRequests"),
            (adminSession, "/Account/ChangePassword", null), (employeeSession, "/Home/Privacy", null), (anonymous, "/Home/Privacy", null),
            (employeeSession, "/Guide", "/Guide"), (adminSession, "/Guide?role=ThuKho", "/Guide"),
        })
        {
            var (page, html) = await session.PageAsync(path);
            var menu = Regex.Match(html, "<aside\\b[^>]*\\bid=\"appSidebar\"[^>]*>.*?</aside>", RegexOptions.Singleline).Value;
            Assert(page.StatusCode == HttpStatusCode.OK && menu.Length > 0, $"Trang {path}: HTTP {(int)page.StatusCode}, không thấy menu.");
            var links = Regex.Matches(menu, "<a\\b[^>]*>").Select(link => link.Value).ToList();
            var current = links.Where(link => link.Contains("aria-current=\"page\"", StringComparison.Ordinal)).ToList();
            var lit = links.Where(link => Regex.IsMatch(link, "\\bclass=\"[^\"]*\\bactive\\b")).ToList();
            Assert(current.Count == (expected is null ? 0 : 1) && lit.SequenceEqual(current)
                && (expected is null || current[0].Contains($"href=\"{expected}\"", StringComparison.Ordinal)),
                $"Trang {path}: mục sáng phải là {expected ?? "(không có)"}, đang là: {string.Join(" | ", current.Concat(lit).Distinct())}");
            var toggle = Regex.Match(html, "<button\\b[^>]*\\bid=\"sidebarToggleBtn\"[^>]*>").Value;
            Assert(new[] { "data-bs-toggle=\"offcanvas\"", "data-bs-target=\"#appSidebar\"", "aria-controls=\"appSidebar\"", "aria-expanded=\"false\"" }.All(toggle.Contains)
                && menu.Contains("data-bs-dismiss=\"offcanvas\"", StringComparison.Ordinal) && Regex.IsMatch(html, "<header\\b[^>]*\\bid=\"enterpriseHeader\""),
                $"Trang {path}: nút menu điện thoại, nút đóng ngăn kéo hoặc thanh trên cùng thiếu thuộc tính: {toggle}");
        }
        var (_, privacyHtml) = await anonymous.PageAsync("/Home/Privacy");
        Assert(privacyHtml.Contains("href=\"/Account/Login\"", StringComparison.Ordinal) && !privacyHtml.Contains("nav-group-label", StringComparison.Ordinal),
            "Khách xem trang công khai: menu chỉ có liên kết đăng nhập, không có nhóm chức năng rỗng.");
        var script = await (await anonymous.GetAsync("/js/site.js")).Content.ReadAsStringAsync();
        var theme = await (await anonymous.GetAsync("/css/enterprise-theme.css")).Content.ReadAsStringAsync();
        Assert(script.Contains("\"is-scrolled\"", StringComparison.Ordinal) && theme.Contains(".enterprise-header.is-scrolled", StringComparison.Ordinal)
            && script.Contains("aria-expanded", StringComparison.Ordinal),
            "site.js và enterprise-theme.css phải cùng dùng lớp is-scrolled (bóng khi cuộn) và site.js phải báo aria-expanded của nút menu.");

        // Menu chia nhóm, không đánh số; mục con nằm trong mục cha và mở sẵn khi đang xem trang con; ô tìm chức năng,
        // nút thu gọn (nhớ bằng cookie, máy chủ đặt lớp ngay khi trả trang), hàng tài khoản có đổi mật khẩu và đăng xuất.
        static string Menu(string html) => WebUtility.HtmlDecode(Regex.Match(html, "<aside\\b[^>]*\\bid=\"appSidebar\"[^>]*>.*?</aside>", RegexOptions.Singleline).Value);
        var adminMenu = Menu((await adminSession.PageAsync("/")).Html);
        foreach (var part in new[] { ">Nghiệp vụ kho<", ">Báo cáo & đối tác<", ">Quản trị & hệ thống<", "id=\"sidebarFilter\"", "placeholder=\"Tìm kiếm chức năng...\"", "id=\"sidebarCollapseBtn\"",
            ">Chốt sổ tháng<", ">Nhập dữ liệu từ Excel<", "href=\"/Account/ChangePassword\"", "aria-label=\"Đăng xuất\"", "aria-label=\"Mục con của Tồn kho\"" })
            Assert(adminMenu.Contains(part, StringComparison.Ordinal), "Menu của Admin thiếu: " + part);
        Assert(!Regex.IsMatch(adminMenu, ">\\d+(\\.\\d+)?\\. "), "Menu còn số thứ tự.");
        Assert(adminMenu.Contains("aria-expanded=\"false\" aria-controls=\"nav-children-Stocks\"", StringComparison.Ordinal)
            && adminMenu.Contains("<ul class=\"nav-children\" id=\"nav-children-Stocks\" hidden", StringComparison.Ordinal), "Ở trang không thuộc Tồn kho, mục con của Tồn kho phải đóng.");
        var cardMenu = Menu((await warehouseSession.PageAsync("/StockCards")).Html);
        Assert(cardMenu.Contains("aria-expanded=\"true\" aria-controls=\"nav-children-Stocks\"", StringComparison.Ordinal)
            && cardMenu.Contains("<ul class=\"nav-children\" id=\"nav-children-Stocks\">", StringComparison.Ordinal)
            && !cardMenu.Contains(">Chốt sổ tháng<", StringComparison.Ordinal) && cardMenu.Contains(">Danh mục, đơn vị & kho<", StringComparison.Ordinal),
            "Đang xem Thẻ kho thì mục con của Tồn kho phải mở; Thủ kho thấy Danh mục nhưng không thấy Chốt sổ tháng.");
        var staffMenu = Menu((await employeeSession.PageAsync("/")).Html);
        var staffLinks = Regex.Matches(staffMenu, "<span class=\"nav-item-text\">([^<]+)</span>").Select(match => match.Groups[1].Value).ToList();
        Assert(staffLinks.SequenceEqual(["Tổng quan", "Quản lý sản phẩm", "Yêu cầu cấp phát", "Hướng dẫn sử dụng"]) && !staffMenu.Contains("nav-expand", StringComparison.Ordinal)
            && !staffMenu.Contains("id=\"sidebarFilter\"", StringComparison.Ordinal) && staffMenu.Contains("aria-label=\"Đăng xuất\"", StringComparison.Ordinal),
            "Menu của Nhân viên sai mục, còn ô tìm chức năng hoặc thiếu nút đăng xuất: " + string.Join(", ", staffLinks));
        Assert(!Regex.IsMatch((await adminSession.PageAsync("/")).Html, "<body [^>]*sidebar-collapsed"), "Menu phải mở rộng khi chưa chọn thu gọn.");
        adminSession.Handler.CookieContainer.Add(server.Address, new Cookie("qlk_sidebar", "collapsed"));
        var collapsedHtml = (await adminSession.PageAsync("/Receipts")).Html;
        Assert(Regex.IsMatch(collapsedHtml, "<body class=\"[^\"]*\\bsidebar-collapsed\\b") && WebUtility.HtmlDecode(collapsedHtml).Contains("aria-expanded=\"false\" aria-label=\"Mở rộng menu\"", StringComparison.Ordinal),
            "Cookie thu gọn menu không được máy chủ áp dụng.");
        adminSession.Handler.CookieContainer.Add(server.Address, new Cookie("qlk_sidebar", "expanded"));
        Assert(script.Contains("qlk_sidebar=", StringComparison.Ordinal) && script.Contains("sidebarFilter", StringComparison.Ordinal) && script.Contains(".nav-expand", StringComparison.Ordinal)
            && theme.Contains("body.sidebar-collapsed", StringComparison.Ordinal), "site.js/enterprise-theme.css thiếu phần thu gọn, mục con hoặc lọc menu.");
    }
    Pass("Menu: đúng một mục sáng cho trang đang xem (cả trang con), nút menu điện thoại mở ngăn kéo và báo trạng thái, thanh trên cùng đổ bóng khi cuộn");
    Pass("Menu mới: ba nhóm không đánh số, mục con mở sẵn khi đang xem, ô tìm chức năng, nút thu gọn nhớ qua cookie, hàng tài khoản; Nhân viên chỉ thấy mục của mình");

    // Chuyển động (motion.css): cả trang đăng nhập và trang làm việc nạp tệp; có chuyển trang, tắt khi giảm chuyển động và khi in;
    // chỉ dùng translate/scale/opacity (không đè transform sẵn có); nút "Lên đầu trang" và ba lớp parallax ở trang đăng nhập có trong trang,
    // site.js điều khiển chúng (CSP chặn script viết trong trang).
    {
        var (motionLoginPage, motionLoginHtml) = await anonymous.PageAsync("/Account/Login");
        var (motionHomePage, motionHomeHtml) = await adminSession.PageAsync("/");
        Assert(motionLoginPage.StatusCode == HttpStatusCode.OK && motionHomePage.StatusCode == HttpStatusCode.OK
            && Regex.IsMatch(motionLoginHtml, "<link rel=\"stylesheet\" href=\"/css/motion\\.css\\?v=") && Regex.IsMatch(motionHomeHtml, "<link rel=\"stylesheet\" href=\"/css/motion\\.css\\?v="),
            "Trang đăng nhập và trang làm việc phải nạp /css/motion.css.");
        var motion = await (await anonymous.GetAsync("/css/motion.css")).Content.ReadAsStringAsync();
        var motionRules = Regex.Replace(motion, "/\\*.*?\\*/", "", RegexOptions.Singleline);
        Assert(motionRules.Contains("@view-transition { navigation: auto; }", StringComparison.Ordinal)
            && Regex.IsMatch(motionRules, "@media \\(prefers-reduced-motion: reduce\\) \\{\\s*@view-transition \\{ navigation: none; \\}")
            && Regex.IsMatch(motionRules, "@media print \\{\\s*@view-transition \\{ navigation: none; \\}")
            && !Regex.IsMatch(motionRules, "(?<![-\\w])transform\\s*:") && motionRules.Contains("view-transition-name: app-header", StringComparison.Ordinal),
            "motion.css thiếu chuyển trang, chưa tắt khi giảm chuyển động/khi in, hoặc dùng transform (đè transform của menu thả xuống).");
        // _Layout có CSS riêng (_Layout.cshtml.css) nên Razor chèn thêm thuộc tính b-xxxx vào mọi thẻ: chỉ so phần sau.
        Assert(Regex.IsMatch(motionHomeHtml, "<button\\b[^>]*\\btype=\"button\" class=\"back-to-top\" id=\"backToTopBtn\" aria-label=\"Lên đầu trang\"")
            && !motionLoginHtml.Contains("backToTopBtn", StringComparison.Ordinal)
            && new[] { "class=\"login-art-back\"", "class=\"login-art-mid\"", "class=\"login-art-front\"" }.All(layer => Regex.Matches(motionLoginHtml, Regex.Escape(layer)).Count == 1),
            "Thiếu nút Lên đầu trang ở trang làm việc hoặc ba lớp parallax ở trang đăng nhập.");
        var siteScript = await (await anonymous.GetAsync("/js/site.js")).Content.ReadAsStringAsync();
        Assert(siteScript.Contains("backToTopBtn", StringComparison.Ordinal) && siteScript.Contains("\"is-visible\"", StringComparison.Ordinal)
            && siteScript.Contains("\"--px\"", StringComparison.Ordinal) && siteScript.Contains("prefers-reduced-motion: reduce", StringComparison.Ordinal),
            "site.js phải bật/tắt nút Lên đầu trang, đặt --px/--py cho parallax và tôn trọng giảm chuyển động.");
    }
    Pass("Chuyển động: chuyển trang, hiện dần, nút Lên đầu trang, parallax trang đăng nhập; tắt khi giảm chuyển động và khi in");

    // Trang Đổi mật khẩu (giao diện hai cột): form và tên trường giữ nguyên, cả ba ô có nút Hiện/Ẩn, có thanh độ mạnh 5 đoạn
    // và danh sách điều kiện; account-password.js (tệp riêng vì CSP) dùng đúng quy tắc 12 ký tự như máy chủ.
    {
        var (passwordPage, passwordHtml) = await adminSession.PageAsync("/Account/ChangePassword");
        Assert(passwordPage.StatusCode == HttpStatusCode.OK
            && Regex.IsMatch(passwordHtml, "<form\\b(?=[^>]*\\baction=\"/Account/ChangePassword\")(?=[^>]*\\bmethod=\"post\")")
            && new[] { "CurrentPassword", "NewPassword", "ConfirmPassword" }.All(field =>
                passwordHtml.Contains($"name=\"{field}\"", StringComparison.Ordinal) && passwordHtml.Contains($"data-password-toggle=\"{field}\"", StringComparison.Ordinal))
            && Regex.IsMatch(passwordHtml, "<div class=\"pw-meter\" id=\"pw-meter\" data-level=\"0\" aria-hidden=\"true\">\\s*(<span></span>){5}")
            && passwordHtml.Contains("id=\"pw-strength-text\" aria-live=\"polite\"", StringComparison.Ordinal)
            && passwordHtml.Contains("data-rule=\"length\"", StringComparison.Ordinal) && passwordHtml.Contains("data-rule=\"classes\"", StringComparison.Ordinal)
            && Regex.IsMatch(passwordHtml, "href=\"/css/account-password\\.css\\?v=") && Regex.IsMatch(passwordHtml, "src=\"/js/account-password\\.js\\?v="),
            "Trang Đổi mật khẩu thiếu form, nút Hiện/Ẩn, thanh độ mạnh, danh sách điều kiện hoặc tệp CSS/JS riêng.");
        var passwordScript = await (await anonymous.GetAsync("/js/account-password.js")).Content.ReadAsStringAsync();
        Assert(passwordScript.Contains("value.length >= 12", StringComparison.Ordinal) && passwordScript.Contains("\"Rất mạnh\"", StringComparison.Ordinal),
            "account-password.js phải dùng quy tắc tối thiểu 12 ký tự như máy chủ.");
    }
    Pass("Đổi mật khẩu: bố cục hai cột, Hiện/Ẩn cả ba ô, thanh độ mạnh 5 đoạn, điều kiện đạt sáng lên; form và tên trường không đổi");

    // Hướng dẫn sử dụng: mỗi vai trò mở bản của mình; Thủ kho và Admin chọn được bản của vai trò thấp hơn, không ai mở được bản của
    // vai trò cao hơn. Trong mỗi bản: mục lục khớp đúng tiêu đề và neo, id không trùng, dòng "Trên menu" có chữ giống hệt mục trên menu
    // của chính người xem, mọi liên kết trong trang mở được (HTTP 200) với người đó; nút In dùng guide.js vì CSP chặn script trong trang.
    {
        AssertRedirect(await anonymous.GetAsync("/Guide"), "/Account/Login", "Khách chưa đăng nhập không được xem hướng dẫn.");
        var heading = new Dictionary<string, string> { ["NhanVien"] = "Nhân viên", ["ThuKho"] = "Thủ kho", ["Admin"] = "Quản trị viên" };
        // Mỗi bản có một mục mà hai bản kia không có: dùng để nhận ra bản đang hiện.
        var marker = new Dictionary<string, string> { ["NhanVien"] = "gui-yeu-cau", ["ThuKho"] = "nhap-kho", ["Admin"] = "nguoi-dung" };
        string[] all = ["NhanVien", "ThuKho", "Admin"], lower = ["NhanVien", "ThuKho"];
        var opened = new HashSet<(HttpSession, string)>();
        foreach (var (session, query, audience, tabs) in new (HttpSession Session, string Query, string Audience, string[] Tabs)[]
        {
            (employeeSession, "", "NhanVien", []), (employeeSession, "?role=ThuKho", "NhanVien", []), (employeeSession, "?role=Admin", "NhanVien", []),
            (warehouseSession, "", "ThuKho", lower), (warehouseSession, "?role=NhanVien", "NhanVien", lower), (warehouseSession, "?role=Admin", "ThuKho", lower),
            (adminSession, "", "Admin", all), (adminSession, "?role=NhanVien", "NhanVien", all), (adminSession, "?role=ThuKho", "ThuKho", all),
        })
        {
            var path = "/Guide" + query;
            var (page, raw) = await session.PageAsync(path);
            var html = WebUtility.HtmlDecode(raw);
            Assert(page.StatusCode == HttpStatusCode.OK && html.Contains($"<h1>Hướng dẫn cho {heading[audience]}</h1>", StringComparison.Ordinal)
                && marker.All(item => html.Contains($"id=\"{item.Value}\"", StringComparison.Ordinal) == (item.Key == audience)),
                $"{path}: HTTP {(int)page.StatusCode}, phải mở bản {audience}.");
            var roleLinks = Regex.Matches(html, "<a\\b[^>]*\\bhref=\"/Guide\\?role=(?<role>\\w+)\"[^>]*>").ToList();
            Assert(roleLinks.Select(link => link.Groups["role"].Value).SequenceEqual(tabs)
                && roleLinks.Where(link => link.Value.Contains("aria-current=\"page\"", StringComparison.Ordinal)).Select(link => link.Groups["role"].Value)
                    .SequenceEqual(tabs.Length == 0 ? [] : [audience]),
                $"{path}: nút chọn bản phải là [{string.Join(", ", tabs)}] và bản {audience} đang chọn.");

            var headings = Regex.Matches(html, "<(?:section class=\"guide-section\"|article class=\"guide-topic\") id=\"(?<id>[^\"]+)\"[^>]*>\\s*<h[23] id=\"\\k<id>-title\">(?<title>[^<]+)</h[23]>")
                .Select(match => (match.Groups["id"].Value, match.Groups["title"].Value)).ToList();
            var contents = Regex.Matches(html, "<a (?:class=\"guide-toc-section\" )?href=\"#(?<id>[^\"]+)\">(?<title>[^<]+)</a>")
                .Select(match => (match.Groups["id"].Value, match.Groups["title"].Value)).ToList();
            Assert(headings.Count > 0 && contents.SequenceEqual(headings.Concat(headings)),
                $"{path}: mục lục (màn hình rộng và điện thoại) phải liệt kê đủ, đúng chữ, đúng thứ tự {headings.Count} mục của trang.");
            var duplicates = Regex.Matches(html, "(?<![\\w-])id=\"(?<id>[^\"]+)\"").GroupBy(match => match.Groups["id"].Value)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToList();
            Assert(duplicates.Count == 0, $"{path}: id bị trùng: {string.Join(", ", duplicates)}.");

            var menu = Regex.Match(html, "<aside\\b[^>]*\\bid=\"appSidebar\"[^>]*>.*?</aside>", RegexOptions.Singleline).Value;
            var menuText = Regex.Matches(menu, "<a\\b[^>]*\\bhref=\"(?<href>[^\"]*)\"[^>]*>\\s*(?:<span class=\"material-symbols-outlined nav-icon\"[^>]*>[^<]*</span>)?<span class=\"nav-item-text\">(?<text>[^<]*)</span>")
                .ToDictionary(match => match.Groups["href"].Value, match => match.Groups["text"].Value);
            // Mục con ghi kèm mục cha: "Trên menu: Tồn kho › Thẻ kho".
            var where = Regex.Matches(html, "<p class=\"guide-where\">Trên menu: (?:[^<]+ › )?<a href=\"(?<href>[^\"]+)\">(?<text>[^<]+)</a></p>").ToList();
            Assert(where.Count > 0, $"{path}: không thấy dòng \"Trên menu\" nào.");
            foreach (var item in where)
                Assert(menuText.TryGetValue(item.Groups["href"].Value, out var label) && label == item.Groups["text"].Value,
                    $"{path}: \"Trên menu: {item.Groups["text"].Value}\" ({item.Groups["href"].Value}) không khớp mục trên menu của người xem ({label ?? "không có mục này"}).");

            var start = html.IndexOf("<div class=\"guide-page\">", StringComparison.Ordinal);
            var end = start < 0 ? -1 : html.IndexOf("<footer", start, StringComparison.Ordinal);
            Assert(end > start, $"{path}: không tách được phần nội dung hướng dẫn.");
            var links = Regex.Matches(html[start..end], "href=\"(?<href>/[^\"]*)\"").Select(match => match.Groups["href"].Value).Distinct().ToList();
            Assert(links.Count >= where.Count, $"{path}: thiếu liên kết trong nội dung.");
            foreach (var link in links.Where(link => opened.Add((session, link))))
            {
                var target = await session.GetAsync(link);
                Assert(target.StatusCode == HttpStatusCode.OK, $"{path}: liên kết {link} trả HTTP {(int)target.StatusCode} với người đang xem.");
            }
            Assert(html.Contains("id=\"print-guide\"", StringComparison.Ordinal) && Regex.IsMatch(html, "<script src=\"/js/guide\\.js\\?v=[^\"]+\"></script>")
                && Regex.IsMatch(html, "<ul class=\"dropdown-menu[^\"]*\\buser-dropdown-menu\\b[^\"]*\"[^>]*>.*?href=\"/Guide\".*?</ul>", RegexOptions.Singleline),
                $"{path}: thiếu nút In (guide.js) hoặc liên kết Hướng dẫn sử dụng trong menu tài khoản.");
        }
        var printScript = await (await anonymous.GetAsync("/js/guide.js")).Content.ReadAsStringAsync();
        Assert(printScript.Contains("getElementById(\"print-guide\")", StringComparison.Ordinal) && printScript.Contains("window.print()", StringComparison.Ordinal),
            "guide.js phải gắn nút In hướng dẫn (id print-guide) với window.print().");
    }
    Pass("Hướng dẫn sử dụng: mỗi vai trò mở đúng bản (không xem được bản vai trò cao hơn), mục lục khớp tiêu đề, tên mục \"Trên menu\" khớp menu thật, mọi liên kết trong trang mở được");

    var managedLogin = "managed_" + Guid.NewGuid().ToString("N");
    var managedPassword = RandomPassword();
    var createFields = new Dictionary<string, string>
    {
        ["UserName"] = managedLogin, ["HoTen"] = "Nhân viên kiểm thử quản trị",
        ["Email"] = managedLogin + "@example.test", ["Role"] = "NhanVien",
        ["Password"] = managedPassword, ["ConfirmPassword"] = managedPassword, ["BoPhanId"] = ""
    };
    response = await adminSession.PostAsync("/Users/Create", new(createFields), antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.BadRequest, "Tạo tài khoản thiếu token phải bị từ chối.");
    response = await employeeSession.PostAsync("/Users/Create", new(createFields), formPath: "/");
    AssertDenied(response);
    Assert(await LookupUser(managedLogin) is null, "Request không có quyền đã tạo tài khoản.");
    Pass("Tạo tài khoản yêu cầu quyền Admin và token hợp lệ");

    var invalidRole = new Dictionary<string, string>(createFields) { ["Role"] = "SuperAdmin" };
    response = await adminSession.PostAsync("/Users/Create", invalidRole);
    Assert(response.StatusCode == HttpStatusCode.OK && await LookupUser(managedLogin) is null, "Vai trò ngoài danh sách không được chấp nhận.");
    var weakPassword = new Dictionary<string, string>(createFields) { ["Password"] = "abc", ["ConfirmPassword"] = "abc" };
    response = await adminSession.PostAsync("/Users/Create", weakPassword);
    Assert(response.StatusCode == HttpStatusCode.OK && await LookupUser(managedLogin) is null, "Mật khẩu yếu không được tạo tài khoản.");
    Pass("Server từ chối vai trò không hợp lệ và mật khẩu yếu");

    response = await adminSession.PostAsync("/Users/Create", new(createFields));
    Assert(IsRedirect(response), "Admin không tạo được tài khoản hợp lệ.");
    var managed = await LookupUser(managedLogin) ?? throw new AuthTestFailure("Tài khoản mới chưa được lưu.");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = await manager.GetRolesAsync(managed);
        Assert(roles.Count == 1 && roles[0] == "NhanVien", "Tài khoản mới phải có đúng vai trò đã chọn.");
        Assert(await manager.CheckPasswordAsync(managed, managedPassword), "Mật khẩu mới không được băm đúng.");
    }
    Assert((await adminSession.PageAsync("/Users?search=" + Uri.EscapeDataString(managedLogin))).Html.Contains(managedLogin, StringComparison.Ordinal), "Tìm kiếm không trả tài khoản mới.");
    Pass("Admin tạo tài khoản, gán đúng một vai trò và tìm kiếm được");

    var duplicate = new Dictionary<string, string>(createFields) { ["UserName"] = "dup_" + Guid.NewGuid().ToString("N") };
    response = await adminSession.PostAsync("/Users/Create", duplicate);
    Assert(response.StatusCode == HttpStatusCode.OK && await LookupUser(duplicate["UserName"]) is null, "Email trùng phải bị từ chối.");
    Pass("Identity từ chối email tài khoản trùng");

    var (_, selfHtml) = await adminSession.PageAsync("/Users/Edit/" + admin.Id);
    var selfEdit = HttpSession.Form(selfHtml);
    selfEdit["DangHoatDong"] = "false";
    response = await adminSession.PostAsync("/Users/Edit/" + admin.Id, selfEdit, antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.OK && (await LookupUser(admin.Login))?.DangHoatDong == true, "Admin không được tự ngừng hoạt động.");
    (_, selfHtml) = await adminSession.PageAsync("/Users/Edit/" + admin.Id);
    selfEdit = HttpSession.Form(selfHtml);
    selfEdit["Role"] = "NhanVien";
    response = await adminSession.PostAsync("/Users/Edit/" + admin.Id, selfEdit, antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.OK, "Admin không được tự gỡ vai trò Admin.");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert(await manager.IsInRoleAsync((await manager.FindByIdAsync(admin.Id))!, "Admin"), "Tự đổi vai trò đã làm mất Admin.");
    }
    Pass("Admin không thể tự vô hiệu hóa hoặc tự gỡ quyền quản trị");

    using (var managedSession = new HttpSession(server.Address))
    {
        await SuccessfulLogin(managedSession, new TestIdentity(managed.Id, managedLogin, managedPassword));
        var (_, editHtml) = await adminSession.PageAsync("/Users/Edit/" + managed.Id);
        var edit = HttpSession.Form(editHtml);
        edit["Role"] = "ThuKho";
        response = await adminSession.PostAsync("/Users/Edit/" + managed.Id, edit, antiforgery: false);
        Assert(IsRedirect(response), "Admin không cập nhật được vai trò.");
        AssertRedirect(await managedSession.GetAsync("/"), "/Account/Login", "Đổi vai trò phải thu hồi cookie cũ.");
    }
    Pass("Đổi vai trò tài khoản thu hồi phiên cũ");

    var (_, staleHtml) = await adminSession.PageAsync("/Users/Edit/" + managed.Id);
    var staleEdit = HttpSession.Form(staleHtml);
    const string concurrentName = "Tên được cập nhật bởi phiên khác";
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var changed = (await manager.FindByIdAsync(managed.Id))!;
        changed.HoTen = concurrentName;
        CheckIdentity(await manager.UpdateAsync(changed));
    }
    staleEdit["HoTen"] = "Tên từ form cũ";
    response = await adminSession.PostAsync("/Users/Edit/" + managed.Id, staleEdit, antiforgery: false);
    Assert((response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Conflict)
        && (await LookupUser(managedLogin))?.HoTen == concurrentName, "Form concurrency stamp cũ không được ghi đè dữ liệu mới.");
    Pass("Form người dùng cũ bị chặn ghi đè cập nhật đồng thời");

    var resetPassword = RandomPassword();
    var (_, resetHtml) = await adminSession.PageAsync("/Users/ResetPassword/" + managed.Id);
    var reset = HttpSession.Form(resetHtml);
    reset["Password"] = resetPassword;
    reset["ConfirmPassword"] = resetPassword;
    response = await adminSession.PostAsync("/Users/ResetPassword/" + managed.Id, reset, antiforgery: false);
    Assert(IsRedirect(response), "Admin không đặt lại được mật khẩu.");
    using (var resetSession = new HttpSession(server.Address))
    {
        await SuccessfulLogin(resetSession, new TestIdentity(managed.Id, managedLogin, resetPassword));
        var (_, editHtml) = await adminSession.PageAsync("/Users/Edit/" + managed.Id);
        var edit = HttpSession.Form(editHtml);
        edit["DangHoatDong"] = "false";
        response = await adminSession.PostAsync("/Users/Edit/" + managed.Id, edit, antiforgery: false);
        Assert(IsRedirect(response), "Admin không ngừng hoạt động được tài khoản.");
        AssertRedirect(await resetSession.GetAsync("/"), "/Account/Login", "Ngừng hoạt động qua quản trị phải thu hồi cookie cũ.");
    }
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await manager.FindByIdAsync(managed.Id))!;
        Assert(!await manager.CheckPasswordAsync(user, managedPassword) && await manager.CheckPasswordAsync(user, resetPassword), "Reset phải vô hiệu mật khẩu cũ và băm mật khẩu mới.");
    }
    Pass("Admin reset mật khẩu và ngừng tài khoản, phiên cũ được thu hồi");

    using (var external = new HttpSession(server.Address))
    {
        response = await external.LoginAsync(employee.Login, employee.Password, "https://example.invalid/steal");
        Assert(IsRedirect(response) && response.Headers.Location is { } location && !location.IsAbsoluteUri
            && !location.OriginalString.StartsWith("//", StringComparison.Ordinal), "ReturnUrl ngoài website không được phép redirect.");
    }
    Pass("ReturnUrl ngoài website không tạo open redirect");

    response = await employeeSession.GetAsync("/Account/Logout");
    Assert(response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound,
        $"GET không được đăng xuất. HTTP {(int)response.StatusCode}; Location={response.Headers.Location?.OriginalString ?? "<none>"}.");
    Assert((await employeeSession.GetAsync("/")).StatusCode == HttpStatusCode.OK, "GET logout không được xóa phiên hiện tại.");
    response = await employeeSession.PostAsync("/Account/Logout", new(), antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.BadRequest, "Logout POST thiếu token phải bị từ chối.");
    Assert((await employeeSession.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Request logout sai không được xóa phiên.");
    Pass("Đăng xuất chỉ POST và yêu cầu CSRF token");

    using var previousEmployeeSession = new HttpSession(server.Address);
    await SuccessfulLogin(previousEmployeeSession, employee);
    response = await employeeSession.PostAsync("/Account/ChangePassword", new()
    {
        ["CurrentPassword"] = RandomPassword(), ["NewPassword"] = RandomPassword(), ["ConfirmPassword"] = RandomPassword()
    }, antiforgery: false);
    Assert(response.StatusCode == HttpStatusCode.BadRequest, "Đổi mật khẩu thiếu token phải bị từ chối.");
    var changedPassword = RandomPassword();
    response = await employeeSession.PostAsync("/Account/ChangePassword", new()
    {
        ["CurrentPassword"] = employee.Password, ["NewPassword"] = changedPassword, ["ConfirmPassword"] = changedPassword
    });
    Assert(IsRedirect(response), "Đổi mật khẩu đúng phải thành công.");
    AssertRedirect(await previousEmployeeSession.GetAsync("/"), "/Account/Login", "Đổi mật khẩu phải thu hồi phiên đăng nhập khác.");
    using (var oldPassword = new HttpSession(server.Address))
    {
        Assert((await oldPassword.LoginAsync(employee.Login, employee.Password)).StatusCode == HttpStatusCode.OK, "Mật khẩu cũ phải hết hiệu lực.");
    }
    using (var newPassword = new HttpSession(server.Address))
    {
        await SuccessfulLogin(newPassword, employee with { Password = changedPassword });
    }
    Pass("Đổi mật khẩu: CSRF, mật khẩu cũ hết hiệu lực, mật khẩu mới đăng nhập được");

    using (var disabledSession = new HttpSession(server.Address))
    {
        Assert((await disabledSession.LoginAsync(disabled.Login, disabled.Password)).StatusCode == HttpStatusCode.OK, "Tài khoản ngừng hoạt động không được đăng nhập.");
        AssertRedirect(await disabledSession.GetAsync("/"), "/Account/Login", "Tài khoản ngừng hoạt động không được tạo cookie.");
    }
    Pass("Tài khoản ngừng hoạt động không đăng nhập được");

    using (var multipleSession = new HttpSession(server.Address))
    {
        Assert((await multipleSession.LoginAsync(multiple.Login, multiple.Password)).StatusCode == HttpStatusCode.OK,
            "Tài khoản có nhiều vai trò ngoài quy tắc không được đăng nhập.");
        AssertRedirect(await multipleSession.GetAsync("/"), "/Account/Login", "Tài khoản nhiều vai trò không được cấp cookie.");
    }
    Pass("Tài khoản có nhiều vai trò không được đăng nhập");
    var (_, repairHtml) = await adminSession.PageAsync("/Users/Edit/" + multiple.Id);
    var repair = HttpSession.Form(repairHtml);
    repair["Role"] = "NhanVien";
    response = await adminSession.PostAsync("/Users/Edit/" + multiple.Id, repair, antiforgery: false);
    Assert(IsRedirect(response), "Admin hợp lệ phải có thể sửa tài khoản nhiều vai trò về một vai trò nhân viên.");
    using (var repairedSession = new HttpSession(server.Address))
        await SuccessfulLogin(repairedSession, multiple);
    Pass("Admin sửa được tài khoản nhiều vai trò về đúng một vai trò hợp lệ");

    using (var owner = new HttpSession(server.Address))
    using (var attacker = new HttpSession(server.Address))
    {
        // Chủ tài khoản đang làm việc thì người lạ nhập sai 5 lần.
        await SuccessfulLogin(owner, locked);
        for (var attempt = 0; attempt < 5; attempt++)
            Assert((await attacker.LoginAsync(locked.Login, RandomPassword())).StatusCode == HttpStatusCode.OK, "Sai mật khẩu không được đăng nhập.");
        var blockedLogin = await attacker.LoginAsync(locked.Login, locked.Password);
        Assert(blockedLogin.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await blockedLogin.Content.ReadAsStringAsync()).Contains(genericLoginError, StringComparison.Ordinal),
            "IP vừa dò mật khẩu vẫn đăng nhập được, hoặc thông báo khác thông báo chung.");
        Assert((await owner.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Người lạ nhập sai làm chủ tài khoản đang làm việc bị đăng xuất.");
        await using var scope = identityHost.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert(!await manager.IsLockedOutAsync((await manager.FindByIdAsync(locked.Id))!), "Nhập sai không được khóa tài khoản.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert(await db.NhatKyHoatDongs.CountAsync(row => row.KhoaDoiTuong == locked.Id && row.LoaiThaoTac == "DangNhap" && !row.ThanhCong && row.ThongDiep!.Contains("tạm chặn")) == 1,
            "Lần đăng nhập bị tạm chặn phải được ghi nhật ký.");
    }
    Pass("Nhập sai 5 lần: chặn tiếp tục dò từ IP đó nhưng không khóa tài khoản, không đẩy chủ tài khoản đang làm việc ra ngoài");

    // Bộ đếm với đồng hồ giả: kiểm tra các trường hợp không giả lập được bằng HTTP (khác IP, hết 15 phút).
    {
        var clock = new FakeClock(DateTimeOffset.Parse("2026-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var throttle = new LoginThrottle(clock);
        var fromA = LoginThrottle.LoginKeys("admin", "10.0.0.5"); var fromB = LoginThrottle.LoginKeys(" ADMIN ", "10.0.0.9");
        for (var i = 0; i < LoginThrottle.PerAccountAndIp; i++) throttle.Fail(fromA);
        Assert(throttle.IsBlocked(fromA) && !throttle.IsBlocked(fromB), "Chủ tài khoản ở máy khác cũng bị chặn, hoặc IP đang dò không bị chặn.");
        clock.Now += LoginThrottle.Window;
        Assert(!throttle.IsBlocked(fromA), "Chặn không tự hết sau 15 phút.");
        for (var i = 0; i < LoginThrottle.PerIp; i++) throttle.Fail(LoginThrottle.LoginKeys("user" + i, "10.0.0.7"));
        Assert(throttle.IsBlocked(LoginThrottle.LoginKeys("nguoi-khac", "10.0.0.7")) && !throttle.IsBlocked(LoginThrottle.LoginKeys("nguoi-khac", "10.0.0.8")), "Không chặn một IP thử nhiều tài khoản.");
        for (var i = 0; i < LoginThrottle.PerAccount; i++) throttle.Fail(LoginThrottle.LoginKeys("bi-tan-cong", "10.1.0." + i));
        Assert(throttle.IsBlocked(LoginThrottle.LoginKeys("bi-tan-cong", "10.2.0.1")), "Không chặn tài khoản bị thử từ rất nhiều IP.");
        for (var i = 0; i < 4; i++) throttle.Fail(fromA);
        throttle.Reset(fromA[0].Key); throttle.Fail(fromA);
        Assert(!throttle.IsBlocked(fromA), "Đăng nhập đúng không xóa bộ đếm sai của tài khoản trên IP đó.");
        var now = clock.Now; var lifetime = SessionLifetime.Create(true, now);
        Assert(lifetime.IsPersistent && SessionLifetime.IsValid(lifetime, now.AddHours(11.9)) && !SessionLifetime.IsValid(lifetime, now.AddHours(12))
            && !SessionLifetime.IsValid(new Microsoft.AspNetCore.Authentication.AuthenticationProperties(), now), "Thời hạn tuyệt đối 12 giờ sai.");
        var forged = SessionLifetime.Create(false, now.AddDays(30));
        Assert(!SessionLifetime.IsValid(forged, now), "Chấp nhận phiên có hạn dài hơn 12 giờ.");
    }
    Pass("Bộ đếm: chặn theo cặp tài khoản + IP, theo IP và theo tài khoản; tự hết sau 15 phút; phiên tối đa 12 giờ");

    // Đặt trước các nhóm ngừng tài khoản, đổi security stamp và đăng xuất mọi nơi để dùng ba phiên đăng nhập ban đầu:
    // web giới hạn 30 lần đăng nhập mỗi phút trên một IP, bộ kiểm thử đã gần chạm mức này.
    // Phân quyền: chỉ Admin mở được; tên và quyền được kiểm tra ở server; vai trò mới chọn được cho tài khoản; thêm, bỏ quyền có hiệu lực
    // ở lần bấm sau mà không phải đăng nhập lại; vai trò Quản trị viên không sửa được; chỉ xóa được vai trò tự tạo không còn ai dùng.
    {
        static List<string> MenuItems(string html) => Regex.Matches(WebUtility.HtmlDecode(Regex.Match(html, "<aside\\b[^>]*\\bid=\"appSidebar\"[^>]*>.*?</aside>", RegexOptions.Singleline).Value),
            "<span class=\"nav-item-text\">([^<]+)</span>").Select(match => match.Groups[1].Value).ToList();
        static Dictionary<string, string> RoleForm(string? name, IEnumerable<string> permissions, string? id = null, string? stamp = null)
        {
            var fields = new Dictionary<string, string>();
            if (id is not null) fields["Id"] = id;
            if (stamp is not null) fields["ConcurrencyStamp"] = stamp;
            if (name is not null) fields["Name"] = name;
            var index = 0;
            foreach (var code in permissions) fields[$"Permissions[{index++}]"] = code;
            return fields;
        }
        async Task<(string Id, string Stamp, string[] Permissions, bool Saved)> RoleState(string name)
        {
            await using var scope = identityHost!.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var role = await db.Roles.AsNoTracking().SingleAsync(row => row.Name == name);
            var claims = await db.RoleClaims.AsNoTracking().Where(claim => claim.RoleId == role.Id).Select(claim => new { claim.ClaimType, claim.ClaimValue }).ToListAsync();
            return (role.Id, role.ConcurrencyStamp!, claims.Where(claim => claim.ClaimType == AppPermissions.ClaimType).Select(claim => claim.ClaimValue!).Order(StringComparer.Ordinal).ToArray(),
                claims.Any(claim => claim.ClaimType == AppPermissions.SavedClaimType));
        }
        static async Task<string> Text(HttpResponseMessage page) => WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        static string[] Sorted(IEnumerable<string> codes) => codes.Order(StringComparer.Ordinal).ToArray();

        Assert(AppPermissions.Validate(AppPermissions.WarehouseDefaults.ToList()).Count == 0 && AppPermissions.Validate(AppPermissions.EmployeeDefaults.ToList()).Count == 0
            && AppPermissions.Validate(AppPermissions.AdminPermissions.ToList()).Count == 0, "Quyền sẵn có của ba vai trò phải hợp lệ theo chính quy tắc phân quyền.");
        AssertDenied(await warehouseSession.GetAsync("/Permissions"));
        AssertDenied(await employeeSession.GetAsync("/Permissions/Create"));
        AssertDenied(await warehouseSession.PostAsync("/Permissions/Create", RoleForm("Thủ kho tự tạo", [AppPermissions.ViewReports]), formPath: "/"));
        var (matrixPage, matrixHtml) = await adminSession.PageAsync("/Permissions");
        var matrixText = WebUtility.HtmlDecode(matrixHtml);
        Assert(matrixPage.StatusCode == HttpStatusCode.OK && MenuItems(matrixHtml).Contains("Phân quyền") && !MenuItems((await warehouseSession.PageAsync("/")).Html).Contains("Phân quyền")
            && AppPermissions.All.All(item => matrixText.Contains(item.Name, StringComparison.Ordinal))
            && new[] { "Quản trị viên", "Thủ kho", "Nhân viên" }.All(label => matrixText.Contains(label, StringComparison.Ordinal)),
            "Trang Phân quyền phải mở được cho Admin, có đủ quyền và ba vai trò; Thủ kho không thấy mục Phân quyền.");
        await using (var scope = identityHost.Services.CreateAsyncScope())
            Assert(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Roles.CountAsync() == 3, "Thủ kho tạo được vai trò.");
        Pass("Phân quyền: chỉ Admin mở được trang và tạo được vai trò; bảng có đủ quyền và ba vai trò có sẵn; quyền sẵn có của ba vai trò hợp lệ");

        const string accountantRole = "Kế toán kiểm thử";
        foreach (var (fields, expected) in new (Dictionary<string, string> Fields, string Expected)[]
        {
            (RoleForm("K", [AppPermissions.ViewReports]), "Tên vai trò dài từ 2 đến 50 ký tự."),
            (RoleForm("thủ KHO", [AppPermissions.ViewReports]), "Tên này trùng với vai trò có sẵn."),
            (RoleForm("admin", [AppPermissions.ViewReports]), "Tên này trùng với vai trò có sẵn."),
            (RoleForm(accountantRole, [AppPermissions.IssueSupplies]), "“Xuất hàng theo yêu cầu” cần có kèm quyền “Xuất kho”."),
            (RoleForm(accountantRole, [AppPermissions.Issues, AppPermissions.IssueSupplies, AppPermissions.ApproveSupplies]), "Không giao cùng lúc “Duyệt yêu cầu” và “Xuất hàng theo yêu cầu”"),
            (RoleForm(accountantRole, [AppPermissions.ViewProducts, AppPermissions.ViewStock, AppPermissions.CountStock, AppPermissions.ApproveCounts]), "Không giao cùng lúc “Kiểm kê (đếm hàng)” và “Duyệt kiểm kê”"),
            (RoleForm(accountantRole, ["QuyenLa"]), "Có quyền không hợp lệ."),
        })
        {
            var rejected = await adminSession.PostAsync("/Permissions/Create", fields, formPath: "/Permissions/Create");
            Assert(rejected.StatusCode == HttpStatusCode.OK && (await Text(rejected)).Contains(expected, StringComparison.Ordinal), "Phân quyền không báo lỗi: " + expected);
        }
        await using (var scope = identityHost.Services.CreateAsyncScope())
            Assert(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Roles.CountAsync() == 3, "Vai trò sai quy tắc vẫn được lưu.");
        Pass("Phân quyền: từ chối tên quá ngắn hoặc trùng vai trò có sẵn, quyền thiếu quyền đi kèm, giao cùng người việc làm và việc duyệt, mã quyền lạ");

        response = await adminSession.PostAsync("/Permissions/Create", RoleForm("  Kế   toán kiểm thử ", [AppPermissions.ViewReports, AppPermissions.ViewProducts]), formPath: "/Permissions/Create");
        AssertRedirect(response, "/Permissions", "Admin không thêm được vai trò.");
        var accountant = await RoleState(accountantRole);
        Assert(accountant.Saved && accountant.Permissions.SequenceEqual(Sorted([AppPermissions.ViewReports, AppPermissions.ViewProducts])), "Vai trò mới lưu sai quyền.");
        response = await adminSession.PostAsync("/Permissions/Create", RoleForm("KẾ TOÁN KIỂM THỬ", [AppPermissions.ViewReports]), formPath: "/Permissions/Create");
        Assert(response.StatusCode == HttpStatusCode.OK && (await Text(response)).Contains("Đã có vai trò tên này.", StringComparison.Ordinal), "Tên vai trò trùng (khác hoa thường) vẫn được tạo.");
        var (_, userFormHtml) = await adminSession.PageAsync("/Users/Create");
        Assert(Regex.IsMatch(WebUtility.HtmlDecode(userFormHtml), $"<option value=\"{accountantRole}\"[^>]*>{accountantRole}</option>"), "Trang tạo tài khoản chưa cho chọn vai trò mới.");
        var accountantLogin = "accountant_" + Guid.NewGuid().ToString("N");
        var accountantPassword = RandomPassword();
        response = await adminSession.PostAsync("/Users/Create", new()
        {
            ["UserName"] = accountantLogin, ["HoTen"] = "Người kiểm thử vai trò mới", ["Email"] = accountantLogin + "@example.test", ["Role"] = accountantRole,
            ["Password"] = accountantPassword, ["ConfirmPassword"] = accountantPassword, ["BoPhanId"] = ""
        });
        Assert(IsRedirect(response), "Không tạo được tài khoản có vai trò mới.");
        var accountantUser = await LookupUser(accountantLogin) ?? throw new AuthTestFailure("Tài khoản có vai trò mới chưa được lưu.");
        using var accountantSession = new HttpSession(server.Address);
        await SuccessfulLogin(accountantSession, new TestIdentity(accountantUser.Id, accountantLogin, accountantPassword));
        var (accountantHome, accountantHtml) = await accountantSession.PageAsync("/");
        var accountantMenu = MenuItems(accountantHtml);
        Assert(accountantHome.StatusCode == HttpStatusCode.OK && accountantMenu.SequenceEqual(["Tổng quan", "Quản lý sản phẩm", "Báo cáo & Thống kê", "Tiêu hao theo bộ phận", "Hướng dẫn sử dụng"])
            && WebUtility.HtmlDecode(accountantHtml).Contains(accountantRole, StringComparison.Ordinal),
            "Menu và tên vai trò của tài khoản vai trò mới phải theo đúng quyền đã tích: " + string.Join(", ", accountantMenu));
        Assert((await accountantSession.GetAsync("/Reports")).StatusCode == HttpStatusCode.OK && (await accountantSession.GetAsync("/Products")).StatusCode == HttpStatusCode.OK,
            "Vai trò mới không mở được trang đã có quyền.");
        foreach (var path in new[] { "/Receipts", "/Stocks", "/Users", "/Permissions", "/MonthCloses", "/SupplyRequests", "/AuditLogs" })
            AssertDenied(await accountantSession.GetAsync(path));

        response = await adminSession.PostAsync("/Permissions/Edit/" + accountant.Id,
            RoleForm(accountantRole, [AppPermissions.ViewReports, AppPermissions.ViewProducts, AppPermissions.Receipts], accountant.Id, accountant.Stamp), formPath: "/Permissions/Edit/" + accountant.Id);
        AssertRedirect(response, "/Permissions", "Admin không lưu được quyền mới.");
        Assert((await accountantSession.GetAsync("/Receipts")).StatusCode == HttpStatusCode.OK && MenuItems((await accountantSession.PageAsync("/")).Html).Contains("Nhập kho"),
            "Quyền vừa thêm phải dùng được ngay ở lần bấm sau, không cần đăng nhập lại.");
        var stale = accountant;
        accountant = await RoleState(accountantRole);
        Assert(accountant.Stamp != stale.Stamp, "Lưu quyền phải đổi phiên bản của vai trò.");
        response = await adminSession.PostAsync("/Permissions/Edit/" + accountant.Id, RoleForm(accountantRole, [AppPermissions.ViewReports], stale.Id, stale.Stamp), formPath: "/Permissions/Edit/" + accountant.Id);
        Assert(response.StatusCode == HttpStatusCode.OK && (await Text(response)).Contains("Vai trò vừa được sửa ở nơi khác.", StringComparison.Ordinal)
            && (await RoleState(accountantRole)).Permissions.Contains(AppPermissions.Receipts), "Form cũ không được ghi đè quyền vừa lưu.");
        response = await adminSession.PostAsync("/Permissions/Edit/" + accountant.Id, RoleForm(accountantRole, [AppPermissions.ViewProducts], accountant.Id, accountant.Stamp), formPath: "/Permissions/Edit/" + accountant.Id);
        AssertRedirect(response, "/Permissions", "Admin không bỏ được quyền.");
        AssertDenied(await accountantSession.GetAsync("/Receipts"));
        AssertDenied(await accountantSession.GetAsync("/Reports"));
        Assert((await accountantSession.GetAsync("/Products")).StatusCode == HttpStatusCode.OK, "Bỏ quyền làm mất cả quyền còn giữ.");
        Pass("Phân quyền: vai trò mới chọn được cho tài khoản; menu và trang theo đúng quyền; thêm, bỏ quyền có hiệu lực ở lần bấm sau, không cần đăng nhập lại; form cũ không ghi đè");

        var warehouseRole = await RoleState("ThuKho");
        Assert(!warehouseRole.Saved && (await warehouseSession.GetAsync("/Suppliers")).StatusCode == HttpStatusCode.OK, "Thủ kho phải giữ quyền như trước khi chưa được sửa.");
        var warehouseDefaults = AppPermissions.WarehouseDefaults.ToArray();
        response = await adminSession.PostAsync("/Permissions/Edit/" + warehouseRole.Id,
            RoleForm(null, warehouseDefaults.Where(code => code != AppPermissions.ManageProducts), warehouseRole.Id, warehouseRole.Stamp), formPath: "/Permissions/Edit/" + warehouseRole.Id);
        AssertRedirect(response, "/Permissions", "Không lưu được quyền của Thủ kho.");
        AssertDenied(await warehouseSession.GetAsync("/Suppliers"));
        Assert(!MenuItems((await warehouseSession.PageAsync("/")).Html).Contains("Nhà cung cấp") && (await warehouseSession.GetAsync("/Receipts")).StatusCode == HttpStatusCode.OK
            && (await RoleState("ThuKho")).Saved, "Bỏ quyền Quản lý sản phẩm của Thủ kho phải có hiệu lực ngay và giữ các quyền khác.");
        warehouseRole = await RoleState("ThuKho");
        response = await adminSession.PostAsync("/Permissions/Edit/" + warehouseRole.Id, RoleForm(null, warehouseDefaults, warehouseRole.Id, warehouseRole.Stamp), formPath: "/Permissions/Edit/" + warehouseRole.Id);
        AssertRedirect(response, "/Permissions", "Không trả lại quyền cho Thủ kho.");
        Assert((await RoleState("ThuKho")).Permissions.SequenceEqual(Sorted(warehouseDefaults)) && (await warehouseSession.GetAsync("/Suppliers")).StatusCode == HttpStatusCode.OK,
            "Trả lại quyền cho Thủ kho phải dùng được ngay.");
        Pass("Phân quyền: Thủ kho giữ quyền như trước cho đến khi được sửa; bỏ hay trả quyền cho vai trò có sẵn có hiệu lực ngay với phiên đang mở");

        var adminRole = await RoleState("Admin");
        var (adminRolePage, adminRoleHtml) = await adminSession.PageAsync("/Permissions/Edit/" + adminRole.Id);
        Assert(adminRolePage.StatusCode == HttpStatusCode.OK && !adminRoleHtml.Contains("name=\"Permissions\"", StringComparison.Ordinal), "Trang vai trò Quản trị viên không được có ô tích quyền.");
        response = await adminSession.PostAsync("/Permissions/Edit/" + adminRole.Id, RoleForm(null, [AppPermissions.ViewProducts], adminRole.Id, adminRole.Stamp), formPath: "/Permissions/Edit/" + adminRole.Id);
        Assert(response.StatusCode == HttpStatusCode.OK && (await Text(response)).Contains("Vai trò Quản trị viên luôn giữ đủ quyền quản trị", StringComparison.Ordinal)
            && !(await RoleState("Admin")).Saved && (await adminSession.GetAsync("/Users")).StatusCode == HttpStatusCode.OK, "Vai trò Quản trị viên không được sửa.");
        response = await adminSession.PostAsync("/Permissions/Delete/" + accountant.Id, new() { ["concurrencyStamp"] = (await RoleState(accountantRole)).Stamp }, formPath: "/Permissions/Edit/" + accountant.Id);
        Assert(response.StatusCode == HttpStatusCode.OK && (await Text(response)).Contains("Còn 1 tài khoản đang dùng vai trò này.", StringComparison.Ordinal), "Xóa được vai trò còn tài khoản dùng.");
        warehouseRole = await RoleState("ThuKho");
        response = await adminSession.PostAsync("/Permissions/Delete/" + warehouseRole.Id, new() { ["concurrencyStamp"] = warehouseRole.Stamp }, formPath: "/Permissions/Edit/" + warehouseRole.Id);
        Assert(response.StatusCode == HttpStatusCode.OK && (await Text(response)).Contains("Không xóa được vai trò có sẵn", StringComparison.Ordinal), "Xóa được vai trò có sẵn.");
        var (_, accountantEditHtml) = await adminSession.PageAsync("/Users/Edit/" + accountantUser.Id);
        var accountantEdit = HttpSession.Form(accountantEditHtml);
        Assert(accountantEdit.GetValueOrDefault("Role") == accountantRole, "Trang sửa tài khoản phải chọn sẵn vai trò mới của tài khoản.");
        accountantEdit["Role"] = "NhanVien";
        Assert(IsRedirect(await adminSession.PostAsync("/Users/Edit/" + accountantUser.Id, accountantEdit, antiforgery: false)), "Không chuyển được tài khoản sang vai trò khác.");
        response = await adminSession.PostAsync("/Permissions/Delete/" + accountant.Id, new() { ["concurrencyStamp"] = (await RoleState(accountantRole)).Stamp }, formPath: "/Permissions/Edit/" + accountant.Id);
        AssertRedirect(response, "/Permissions", "Không xóa được vai trò không còn ai dùng.");
        await using (var scope = identityHost.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert(!await db.Roles.AnyAsync(row => row.Id == accountant.Id) && !await db.RoleClaims.AnyAsync(row => row.RoleId == accountant.Id), "Xóa vai trò còn sót vai trò hoặc quyền.");
            var logs = await db.NhatKyHoatDongs.AsNoTracking().Where(row => row.LoaiDoiTuong == AuditCatalog.Role && row.KhoaDoiTuong == accountant.Id)
                .OrderBy(row => row.Id).Select(row => new { row.LoaiThaoTac, row.NguoiThucHienId, row.DuLieuThayDoi }).ToListAsync();
            Assert(logs.Select(row => row.LoaiThaoTac).SequenceEqual(["TaoVaiTro", "CapNhatQuyen", "CapNhatQuyen", "XoaVaiTro"]) && logs.All(row => row.NguoiThucHienId == admin.Id)
                && logs[1].DuLieuThayDoi!.Contains(AppPermissions.Receipts, StringComparison.Ordinal),
                "Nhật ký phân quyền thiếu hoặc sai: " + string.Join(", ", logs.Select(row => row.LoaiThaoTac)));
            Assert(await db.NhatKyHoatDongs.CountAsync(row => row.LoaiDoiTuong == AuditCatalog.Role && row.KhoaDoiTuong == warehouseRole.Id && row.LoaiThaoTac == "CapNhatQuyen") == 2
                && !await db.NhatKyHoatDongs.AnyAsync(row => row.LoaiDoiTuong == AuditCatalog.Role && row.KhoaDoiTuong == adminRole.Id), "Nhật ký sửa quyền vai trò có sẵn sai.");
        }
        var (auditPage, auditHtml) = await adminSession.PageAsync("/AuditLogs?type=" + AuditCatalog.Role);
        Assert(auditPage.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(auditHtml).Contains("Xóa vai trò", StringComparison.Ordinal), "Trang Nhật ký không lọc được theo vai trò.");
        Pass("Phân quyền: vai trò Quản trị viên không sửa được; vai trò có sẵn hoặc còn người dùng không xóa được; xóa vai trò bỏ cả quyền; mọi lần tạo, sửa, xóa đều ghi nhật ký");
    }

    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await manager.FindByIdAsync(warehouse.Id))!;
        user.DangHoatDong = false;
        CheckIdentity(await manager.UpdateAsync(user));
    }
    AssertRedirect(await warehouseSession.GetAsync("/"), "/Account/Login", "Cookie phải bị từ chối ngay khi tài khoản ngừng hoạt động.");
    Pass("Cookie đang đăng nhập bị thu hồi khi tài khoản ngừng hoạt động");

    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        CheckIdentity(await manager.UpdateSecurityStampAsync((await manager.FindByIdAsync(admin.Id))!));
    }
    AssertRedirect(await adminSession.GetAsync("/Users"), "/Account/Login", "Cookie với security stamp cũ phải bị thu hồi.");
    Pass("Security stamp thu hồi phiên cũ ngay ở request kế tiếp");

    using (var logout = new HttpSession(server.Address))
    {
        await SuccessfulLogin(logout, employee with { Password = changedPassword });
        response = await logout.PostAsync("/Account/Logout", new(), formPath: "/");
        Assert(IsRedirect(response), "Logout hợp lệ phải redirect.");
        AssertRedirect(await logout.GetAsync("/"), "/Account/Login", "Sau đăng xuất không còn truy cập được trang chính.");
    }
    Pass("Đăng xuất hợp lệ xóa phiên truy cập");

    {
        var everywhere = await CreateUser("NhanVien");
        using var first = new HttpSession(server.Address); using var second = new HttpSession(server.Address); using var copied = new HttpSession(server.Address);
        await SuccessfulLogin(first, everywhere); await SuccessfulLogin(second, everywhere);
        var stolen = first.Handler.CookieContainer.GetCookies(server.Address)["QuanLyKhoKCN.Auth"]!.Value;
        copied.Handler.CookieContainer.Add(server.Address, new Cookie("QuanLyKhoKCN.Auth", stolen));
        Assert((await copied.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Không giả lập được cookie bị sao chép.");
        Assert(IsRedirect(await first.PostAsync("/Account/Logout", new(), formPath: "/")), "Không đăng xuất được.");
        AssertRedirect(await copied.GetAsync("/"), "/Account/Login", "Cookie bị sao chép vẫn dùng được sau khi đăng xuất.");
        AssertRedirect(await second.GetAsync("/"), "/Account/Login", "Phiên trên thiết bị khác vẫn dùng được sau khi đăng xuất.");
        using var again = new HttpSession(server.Address);
        await SuccessfulLogin(again, everywhere);
    }
    Pass("Đăng xuất làm mọi phiên của tài khoản (kể cả cookie bị sao chép) hết hiệu lực; vẫn đăng nhập lại được");

    {
        var guarded = await CreateUser("NhanVien");
        using var session = new HttpSession(server.Address);
        await SuccessfulLogin(session, guarded);
        var newPassword = RandomPassword();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrong = await session.PostAsync("/Account/ChangePassword", new() { ["CurrentPassword"] = RandomPassword(), ["NewPassword"] = newPassword, ["ConfirmPassword"] = newPassword });
            Assert(wrong.StatusCode == HttpStatusCode.OK, "Sai mật khẩu hiện tại không được đổi mật khẩu.");
        }
        var blocked = await session.PostAsync("/Account/ChangePassword", new() { ["CurrentPassword"] = guarded.Password, ["NewPassword"] = newPassword, ["ConfirmPassword"] = newPassword });
        Assert(blocked.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await blocked.Content.ReadAsStringAsync()).Contains("nhập sai mật khẩu hiện tại nhiều lần"), "Đoán mật khẩu ở trang Đổi mật khẩu không bị giới hạn.");
        Assert((await session.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Bị chặn đổi mật khẩu làm mất phiên đang dùng.");
        await using var scope = identityHost.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert(await manager.CheckPasswordAsync((await manager.FindByIdAsync(guarded.Id))!, guarded.Password), "Mật khẩu bị đổi dù đang bị chặn.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert(await db.NhatKyHoatDongs.CountAsync(row => row.KhoaDoiTuong == guarded.Id && row.LoaiThaoTac == "DoiMatKhau" && !row.ThanhCong) == 5, "Không ghi nhật ký các lần nhập sai mật khẩu hiện tại.");
    }
    Pass("Đổi mật khẩu: sai mật khẩu hiện tại 5 lần thì tạm chặn, ghi nhật ký, không mất phiên");

    {
        // Phiên Admin ban đầu đã bị thu hồi ở nhóm kiểm thử security stamp, nên dùng một Admin mới.
        using var headerAdmin = new HttpSession(server.Address);
        var temporaryAdmin = await CreateUser("Admin");
        await SuccessfulLogin(headerAdmin, temporaryAdmin);
        using var anonymousPage = new HttpSession(server.Address);
        foreach (var (session, path) in new[] { (headerAdmin, "/"), (anonymousPage, "/Account/Login"), (anonymousPage, "/css/site.css"), (anonymousPage, "/khong-co-trang") })
        {
            var page = await session.GetAsync(path);
            string Header(string name) => page.Headers.TryGetValues(name, out var values) || page.Content.Headers.TryGetValues(name, out values) ? string.Join(";", values) : "";
            var policy = Header("Content-Security-Policy");
            Assert(policy.Contains("script-src 'self'") && !policy.Contains("script-src 'self' 'unsafe") && policy.Contains("frame-ancestors 'self'") && policy.Contains("object-src 'none'")
                && Header("X-Frame-Options") == "SAMEORIGIN" && Header("X-Content-Type-Options") == "nosniff" && Header("Referrer-Policy").Length > 0 && Header("Permissions-Policy").Contains("camera=()")
                && Header("Server").Length == 0, "Thiếu tiêu đề bảo vệ trình duyệt ở " + path);
        }
        var notFound = await anonymousPage.PageAsync("/khong-co-trang");
        Assert(IsRedirect(notFound.Response) && notFound.Response.Headers.Location!.OriginalString.Contains("/Account/Login"), $"Khách mở trang không tồn tại phải về trang đăng nhập (không lộ cấu trúc website): {(int)notFound.Response.StatusCode}.");
        var signedNotFound = await headerAdmin.PageAsync("/khong-co-trang");
        Assert(signedNotFound.Response.StatusCode == HttpStatusCode.NotFound && WebUtility.HtmlDecode(signedNotFound.Html).Contains("Không tìm thấy trang") && signedNotFound.Html.Contains("enterprise-sidebar"), $"Lỗi 404 chưa có trang thông báo: {(int)signedNotFound.Response.StatusCode}.");
        var missingProduct = await headerAdmin.PageAsync("/Products/Details/999999");
        Assert(missingProduct.Response.StatusCode == HttpStatusCode.NotFound && WebUtility.HtmlDecode(missingProduct.Html).Contains("Không tìm thấy trang"), "Dữ liệu không tồn tại chưa có trang 404.");
        var badCatalog = await headerAdmin.PageAsync("/Catalogs?kind=99");
        Assert(badCatalog.Response.StatusCode == HttpStatusCode.BadRequest && WebUtility.HtmlDecode(badCatalog.Html).Contains("Yêu cầu không hợp lệ") && WebUtility.HtmlDecode(badCatalog.Html).Contains("Bộ lọc không hợp lệ") && badCatalog.Html.Contains("enterprise-sidebar"), $"Lỗi 400 chưa có trang thông báo: {(int)badCatalog.Response.StatusCode} {WebUtility.HtmlDecode(badCatalog.Html)[..Math.Min(120, badCatalog.Html.Length)]}");
        AssertRedirect(await anonymousPage.GetAsync("/Home/CheckDatabaseStatus"), "/Account/Login", "Khách vẫn gọi được trang kiểm tra database.");
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 25; i++) codes.Add((await headerAdmin.GetAsync("/Home/CheckDatabaseStatus")).StatusCode);
        Assert(codes[0] == HttpStatusCode.OK && codes.Contains(HttpStatusCode.TooManyRequests), "Trang kiểm tra database không bị giới hạn số lần.");
        // Nhóm sau kiểm tra trường hợp chỉ còn hai Admin, nên cho Admin tạm này ngừng hoạt động.
        await using var scope = identityHost.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var temporary = (await manager.FindByIdAsync(temporaryAdmin.Id))!;
        temporary.DangHoatDong = false;
        CheckIdentity(await manager.UpdateAsync(temporary));
    }
    Pass("Tiêu đề bảo vệ trình duyệt trên mọi phản hồi; trang thông báo 404/400; kiểm tra database cần đăng nhập và có giới hạn");

    var firstAdmin = await CreateUser("Admin");
    var secondAdmin = await CreateUser("Admin");
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        CheckIdentity(await manager.RemoveFromRoleAsync((await manager.FindByIdAsync(admin.Id))!, "Admin"));
    }
    var ready = 0;
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    async Task<bool> DeactivateOther(string actorId, string targetId)
    {
        await using var scope = identityHost.Services.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        try
        {
            accessor.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, actorId), new Claim(ClaimTypes.Role, "Admin")
                }, "AuthTest"))
            };
            var service = scope.ServiceProvider.GetRequiredService<IUserAdministrationService>();
            var model = await service.GetEditAsync(targetId) ?? throw new AuthTestFailure("Thiếu Admin kiểm thử cạnh tranh.");
            model.DangHoatDong = false;
            if (Interlocked.Increment(ref ready) == 2) gate.TrySetResult();
            await gate.Task.WaitAsync(TimeSpan.FromSeconds(20));
            try { return (await service.EditAsync(model)).Succeeded; }
            catch (UnauthorizedAccessException) { return false; }
        }
        catch (Exception exception) { gate.TrySetException(exception); throw; }
        finally { accessor.HttpContext = previous; }
    }
    var concurrentResults = await Task.WhenAll(
        Task.Run(() => DeactivateOther(firstAdmin.Id, secondAdmin.Id)),
        Task.Run(() => DeactivateOther(secondAdmin.Id, firstAdmin.Id)));
    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTimeOffset.UtcNow;
        var availableAdmins = await (from user in db.Users
                                     join membership in db.UserRoles on user.Id equals membership.UserId
                                     join role in db.Roles on membership.RoleId equals role.Id
                                     where role.Name == "Admin" && user.DangHoatDong
                                         && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now)
                                     select user.Id).Distinct().CountAsync();
        Assert(concurrentResults.Count(result => result) == 1 && availableAdmins == 1,
            "Hai thao tác đồng thời không được làm mất Admin hoạt động cuối cùng.");
    }
    Pass("Hai Admin đồng thời vô hiệu hóa nhau vẫn giữ đúng một Admin hoạt động");

    await using (var scope = identityHost.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logs = await db.NhatKyHoatDongs.Select(entry => new { entry.DuLieuThayDoi, entry.ThongDiep }).ToListAsync();
        Assert(logs.Count > 0, "Các thao tác phải được ghi nhật ký.");
        foreach (var log in logs)
        {
            var text = (log.DuLieuThayDoi ?? "") + (log.ThongDiep ?? "");
            Assert(!new[] { adminPassword, employee.Password, warehouse.Password, managedPassword, resetPassword, changedPassword }
                .Any(password => text.Contains(password, StringComparison.Ordinal)), "Nhật ký đã ghi mật khẩu dạng thuần.");
            Assert(!text.Contains("PasswordHash", StringComparison.OrdinalIgnoreCase), "Không được ghi hash mật khẩu vào nhật ký.");
        }
    }
    Pass("Nhật ký có thao tác thực tế và không chứa mật khẩu/hash");
    Console.WriteLine($"PASS {passed} nhóm kiểm thử HTTP/Identity. Mật khẩu không được ghi ra tệp hoặc output.");
}
catch (Exception exception)
{
    failed = true;
    Console.Error.WriteLine($"FAIL sau {passed} nhóm: {exception.GetType().Name}");
    if (exception is AuthTestFailure) Console.Error.WriteLine(exception.Message);
}
finally
{
    if (server is not null) await server.DisposeAsync();
    if (identityHost is not null) await identityHost.DisposeAsync();
    if (database is not null)
    {
        try { await database.DropAsync(); Console.WriteLine("PASS Đã xóa đúng database kiểm thử riêng; database ứng dụng được giữ nguyên."); }
        catch (Exception exception) { failed = true; Console.Error.WriteLine($"FAIL dọn database kiểm thử {database.Name}: {exception.GetType().Name}"); }
    }
}
return failed ? 1 : 0;

void Assert(bool condition, string message) { if (!condition) throw new AuthTestFailure(message); }
void Pass(string name) { passed++; Console.WriteLine("PASS " + name); }
bool IsRedirect(HttpResponseMessage response) => response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther;
// Địa chỉ ở máy khác: có giao thức kèm "//" (http://, https://...) hoặc bắt đầu bằng "//". mailto:, data: và đường dẫn trong website thì không.
static bool External(string url) => url.StartsWith("//", StringComparison.Ordinal) || Regex.IsMatch(url, "^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase);
void AssertRedirect(HttpResponseMessage response, string path, string message)
{
    var location = response.Headers.Location;
    var matchesPath = location is not null && (location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString).StartsWith(path, StringComparison.OrdinalIgnoreCase);
    var sameOrigin = location is not { IsAbsoluteUri: true } || server is not null && location.GetLeftPart(UriPartial.Authority) == server.Address.GetLeftPart(UriPartial.Authority);
    Assert(IsRedirect(response) && matchesPath && sameOrigin,
        $"{message} HTTP {(int)response.StatusCode}, Location={location?.OriginalString ?? "<none>"}.");
}
void AssertDenied(HttpResponseMessage response)
{
    if (response.StatusCode == HttpStatusCode.Forbidden) return;
    AssertRedirect(response, "/Account/AccessDenied", "Vai trò không có quyền phải bị từ chối.");
}
void CheckIdentity(IdentityResult result) => Assert(result.Succeeded, "Identity từ chối dữ liệu kiểm thử: " + string.Join(", ", result.Errors.Select(error => error.Code)));
async Task SuccessfulLogin(HttpSession session, TestIdentity user)
{
    var response = await session.LoginAsync(user.Login, user.Password);
    Assert(IsRedirect(response), "Tài khoản hợp lệ không đăng nhập được.");
    Assert(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(cookie =>
        cookie.StartsWith("QuanLyKhoKCN.Auth=", StringComparison.Ordinal)
        && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
        && cookie.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase)), "Cookie xác thực cần HttpOnly và SameSite Lax.");
    Assert((await session.GetAsync("/")).StatusCode == HttpStatusCode.OK, "Cookie hợp lệ không truy cập được trang chính.");
}
async Task<TestIdentity> CreateUser(string role, bool active = true)
{
    await using var scope = identityHost!.Services.CreateAsyncScope();
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roles.RoleExistsAsync(role)) CheckIdentity(await roles.CreateAsync(new IdentityRole(role)));
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var name = "auth_" + Guid.NewGuid().ToString("N");
    var user = new ApplicationUser { UserName = name, Email = name + "@example.test", HoTen = "Người kiểm thử " + role, DangHoatDong = active, LockoutEnabled = true };
    var password = RandomPassword();
    CheckIdentity(await users.CreateAsync(user, password));
    CheckIdentity(await users.AddToRoleAsync(user, role));
    Assert(user.PasswordHash is not null && !user.PasswordHash.Contains(password, StringComparison.Ordinal), "Mật khẩu chưa được băm.");
    Assert(await users.CheckPasswordAsync(user, password), "Password hash không xác minh được.");
    return new TestIdentity(user.Id, name, password);
}
async Task<ApplicationUser?> LookupUser(string userName)
{
    await using var scope = identityHost!.Services.CreateAsyncScope();
    return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync(userName);
}
static string RandomPassword() => "T!" + Guid.NewGuid().ToString("N") + "a9Z";
static string FindRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuanLyKhoKCN.csproj"))) directory = directory.Parent;
    return directory?.FullName ?? throw new AuthTestFailure("Không tìm được thư mục web project.");
}
internal sealed record TestIdentity(string Id, string Login, string Password);
internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
