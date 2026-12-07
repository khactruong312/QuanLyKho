using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Security;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

const string checkDatabaseArgument = "--check-database";
const string initializeIdentityArgument = "--initialize-identity";
const string resetPasswordArgument = "--reset-password";
const string pendingMigrationsArgument = "--pending-migrations";
const string updateDatabaseArgument = "--update-database";
const string trialDataSummaryArgument = "--trial-data-summary";
const string clearTrialDataArgument = "--clear-trial-data";
string[] commandArguments = [checkDatabaseArgument, initializeIdentityArgument, resetPasswordArgument, pendingMigrationsArgument, updateDatabaseArgument,
    trialDataSummaryArgument, clearTrialDataArgument];
var checkDatabase = args.Contains(checkDatabaseArgument, StringComparer.OrdinalIgnoreCase);
var initializeIdentity = args.Contains(initializeIdentityArgument, StringComparer.OrdinalIgnoreCase);
var resetPassword = args.Contains(resetPasswordArgument, StringComparer.OrdinalIgnoreCase);
var pendingMigrations = args.Contains(pendingMigrationsArgument, StringComparer.OrdinalIgnoreCase);
var updateDatabase = args.Contains(updateDatabaseArgument, StringComparer.OrdinalIgnoreCase);
var trialDataSummary = args.Contains(trialDataSummaryArgument, StringComparer.OrdinalIgnoreCase);
// Chữ xác nhận đứng ngay sau --clear-trial-data và không được chuyển vào cấu hình của web.
var clearTrialDataAt = Array.FindIndex(args, argument => string.Equals(argument, clearTrialDataArgument, StringComparison.OrdinalIgnoreCase));
var confirmationAt = clearTrialDataAt >= 0 && clearTrialDataAt + 1 < args.Length ? clearTrialDataAt + 1 : -1;
DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
var builder = WebApplication.CreateBuilder(args.Where((argument, index) => index != confirmationAt && !commandArguments.Contains(argument, StringComparer.OrdinalIgnoreCase)).ToArray());

if (initializeIdentity || resetPassword)
{
    // Lệnh quản trị chạy trong cửa sổ PowerShell: tiếng Việt hiển thị đúng, không in log SQL lẫn vào phần nhập liệu.
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
}

if (checkDatabase)
{
    Environment.ExitCode = await SqlServerConnectionCheck.RunAsync(builder.Configuration, Console.Out);
    return;
}

if (pendingMigrations || updateDatabase)
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    Environment.ExitCode = await DatabaseUpdateTool.RunAsync(builder.Configuration, apply: updateDatabase, Console.Out);
    return;
}

if (trialDataSummary || clearTrialDataAt >= 0)
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    Environment.ExitCode = await TrialDataResetTool.RunAsync(builder.Configuration, builder.Environment.ContentRootPath, apply: clearTrialDataAt >= 0,
        confirmationAt >= 0 ? args[confirmationAt] : null, Console.Out);
    return;
}

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
    options.Filters.Add(new FriendlyBadRequestFilter());
});
builder.Services.AddWarehouseData(builder.Configuration);
builder.Services.AddWarehouseIdentity(builder.Configuration, builder.Environment);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
var app = builder.Build();

if (initializeIdentity)
{
    Environment.ExitCode = await IdentityBootstrapper.RunAsync(app.Services, builder.Configuration);
    return;
}

if (resetPassword)
{
    Environment.ExitCode = await PasswordResetTool.RunAsync(app.Services, builder.Configuration);
    return;
}

var culture = CultureInfo.GetCultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ClientDisconnectMiddleware>();
// Lỗi 4xx không có nội dung (ví dụ 404) hiện trang thông báo cùng giao diện.
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");
app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
