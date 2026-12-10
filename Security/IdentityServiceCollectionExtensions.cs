using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Security;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddWarehouseIdentity(this IServiceCollection services,
        IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        // Ngoài máy phát triển, khóa mã hóa cookie phải nằm ở thư mục cố định; nếu không, mỗi lần web khởi động lại
        // mọi người bị đăng xuất. Trên Windows, khóa được mã hóa bằng DPAPI của tài khoản Windows chạy web.
        if (!environment.IsDevelopment() || configuration["DataProtection:KeysFolder"] is { Length: > 0 })
        {
            var keysFolder = configuration["DataProtection:KeysFolder"] is { Length: > 0 } folder ? folder : Path.Combine(environment.ContentRootPath, "App_Data", "keys");
            var dataProtection = services.AddDataProtection().SetApplicationName("QuanLyKhoKCN").PersistKeysToFileSystem(new DirectoryInfo(keysFolder));
            if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi();
        }
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.Stores.MaxLengthForKeys = 128;
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version1;
            options.Password.RequiredLength = 12;
            options.Password.RequiredUniqueChars = 4;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;
            // Đăng nhập sai không khóa tài khoản (xem LoginThrottle). Giữ khóa cho trường hợp quản trị chủ động khóa.
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddSignInManager<ActiveUserSignInManager>()
        .AddClaimsPrincipalFactory<ApplicationClaimsPrincipalFactory>()
        .AddErrorDescriber<VietnameseIdentityErrorDescriber>()
        .AddPasswordValidator<BoundedPasswordValidator>()
        .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "QuanLyKhoKCN.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            var validateStamp = options.Events.OnValidatePrincipal;
            options.Events.OnValidatePrincipal = async context =>
            {
                var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
                if (!SessionLifetime.IsValid(context.Properties, now))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                    return;
                }
                await validateStamp(context);
            };
        });
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "QuanLyKhoKCN.Csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        services.AddAuthorization(options =>
        {
            var applicationPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(AppRoles.All).Build();
            options.FallbackPolicy = applicationPolicy;
            options.AddPolicy(AppPolicies.AccessApplication, applicationPolicy);
            options.AddPolicy(AppPolicies.ManageUsers, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.ManageWarehouse, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin, AppRoles.ThuKho));
            options.AddPolicy(AppPolicies.RequestSupplies, applicationPolicy);
            // Tách người duyệt và người xuất hàng: Admin duyệt, Thủ kho xuất.
            options.AddPolicy(AppPolicies.ApproveSupplies, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.IssueSupplies, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.ThuKho));
            // Kiểm kê cũng tách người đếm và người duyệt.
            options.AddPolicy(AppPolicies.CountStock, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.ThuKho));
            options.AddPolicy(AppPolicies.ApproveCounts, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.ViewAudit, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.ViewProducts, applicationPolicy);
            options.AddPolicy(AppPolicies.ManageCatalogs, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.CancelConfirmedDocuments, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
            options.AddPolicy(AppPolicies.CloseMonths, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));
        });
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // Trang kiểm tra kết nối database: mỗi người tối đa 20 lần/phút (giao diện chỉ gọi mỗi phút một lần).
            options.AddPolicy("status", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                var login = context.HttpContext.Request.Path.StartsWithSegments("/Account/Login");
                await context.HttpContext.Response.WriteAsync(login ? "Bạn đã thử đăng nhập quá nhiều lần. Vui lòng thử lại sau một phút."
                    : "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau một phút.", cancellationToken);
            };
        });
        services.AddSingleton<LoginThrottle>();
        services.AddScoped<AccountSecurityService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IUserAdministrationService, UserAdministrationService>();
        services.AddScoped<CatalogOperations>();
        services.AddScoped<MasterCatalogService>();
        services.AddScoped<ProductCatalogService>();
        services.AddScoped<BarcodeService>();
        services.AddScoped<ProductImageStore>();
        services.AddScoped<SupplierCatalogService>();
        services.AddScoped<InventoryDocumentService>();
        services.AddScoped<TransferService>();
        services.AddScoped<ReturnService>();
        services.AddScoped<ReorderService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<ConsumptionService>();
        services.AddScoped<MonthCloseService>();
        services.AddScoped<SupplyRequestService>();
        services.AddScoped<StockCountService>();
        services.AddScoped<StockCardService>();
        services.AddScoped<StockReportService>();
        services.AddScoped<AuditLogService>();
        services.AddSingleton<BackupStatusService>();
        services.AddScoped<StockQueryService>();
        services.AddSingleton<ImportUploadStore>();
        services.AddScoped<DataImportService>();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        return services;
    }
}
