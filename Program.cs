using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Infrastructure;
using QuanLyKhoKCN.Security;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

const string checkDatabaseArgument = "--check-database";
const string initializeIdentityArgument = "--initialize-identity";
var checkDatabase = args.Contains(checkDatabaseArgument, StringComparer.OrdinalIgnoreCase);
var initializeIdentity = args.Contains(initializeIdentityArgument, StringComparer.OrdinalIgnoreCase);
DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
var builder = WebApplication.CreateBuilder(
    args.Where(argument => !string.Equals(argument, checkDatabaseArgument, StringComparison.OrdinalIgnoreCase)
        && !string.Equals(argument, initializeIdentityArgument, StringComparison.OrdinalIgnoreCase)).ToArray());

if (checkDatabase)
{
    Environment.ExitCode = await SqlServerConnectionCheck.RunAsync(builder.Configuration, Console.Out);
    return;
}

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
});
builder.Services.AddWarehouseData(builder.Configuration);
builder.Services.AddWarehouseIdentity(builder.Configuration, builder.Environment);

var app = builder.Build();

if (initializeIdentity)
{
    Environment.ExitCode = await IdentityBootstrapper.RunAsync(app.Services, builder.Configuration);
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
