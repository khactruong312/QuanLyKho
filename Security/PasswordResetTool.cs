using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Security;

/// <summary>
/// Lệnh --reset-password: đặt lại mật khẩu khi không còn ai đăng nhập được (ví dụ quên mật khẩu Admin duy nhất).
/// Chỉ chạy được trên máy chủ bởi người có tệp cấu hình và quyền vào database; không có đường nào qua web.
/// Giống "Đặt lại mật khẩu" của Admin trên web: kiểm tra quy tắc mật khẩu, bỏ khóa, đăng xuất mọi phiên cũ, ghi nhật ký.
/// Không mở lại tài khoản đã bị ngừng hoạt động và không đổi vai trò.
/// </summary>
public static class PasswordResetTool
{
    public static async Task<int> RunAsync(IServiceProvider services, IConfiguration configuration)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
            {
                Console.Error.WriteLine("Database chưa được cập nhật theo migration. Hãy cập nhật trước khi đặt lại mật khẩu.");
                return 1;
            }

            var userName = configuration["ResetPassword:UserName"];
            if (string.IsNullOrWhiteSpace(userName))
            {
                if (Console.IsInputRedirected)
                {
                    Console.Error.WriteLine("Hãy chạy lệnh trong cửa sổ PowerShell để nhập tên đăng nhập và mật khẩu mới.");
                    return 1;
                }
                await PrintAccountsAsync(db);
                Console.Write("Tên đăng nhập cần đặt lại mật khẩu: ");
                userName = Console.ReadLine()?.Trim();
            }
            var user = string.IsNullOrWhiteSpace(userName) ? null : await users.FindByNameAsync(userName.Trim());
            if (user is null)
            {
                Console.Error.WriteLine("Không có tài khoản với tên đăng nhập này. Không có gì thay đổi.");
                return 1;
            }

            var password = configuration["ResetPassword:Password"];
            if (string.IsNullOrEmpty(password))
            {
                if (Console.IsInputRedirected)
                {
                    Console.Error.WriteLine("Hãy chạy lệnh trong cửa sổ PowerShell để nhập mật khẩu mới (không truyền mật khẩu trên dòng lệnh).");
                    return 1;
                }
                Console.WriteLine("Mật khẩu mới cần 12–128 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt. Mỗi ký tự hiện dấu *.");
                try
                {
                    Console.Write("Mật khẩu mới: ");
                    password = IdentityBootstrapper.ReadPassword();
                    Console.Write("Nhập lại mật khẩu mới: ");
                    if (password != IdentityBootstrapper.ReadPassword())
                    {
                        Console.Error.WriteLine("Mật khẩu nhập lại không khớp. Không có gì thay đổi.");
                        return 1;
                    }
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException)
                {
                    Console.Error.WriteLine("Không đọc được bàn phím. Hãy chạy lệnh trong PowerShell hoặc Windows Terminal.");
                    return 1;
                }
            }

            // Cùng khóa và thứ tự với thao tác quản trị tài khoản trên web để không chạy chồng lên nhau.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await db.Database.SqlQueryRaw<string>("SELECT [Id] AS [Value] FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) ORDER BY [Id]").ToListAsync();
            db.ChangeTracker.Clear();
            user = await users.FindByIdAsync(user.Id);
            if (user is null)
            {
                Console.Error.WriteLine("Tài khoản vừa bị xóa. Không có gì thay đổi.");
                return 1;
            }
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var reset = await users.ResetPasswordAsync(user, token, password);
            if (!reset.Succeeded)
            {
                foreach (var error in reset.Errors) Console.Error.WriteLine(error.Description);
                Console.Error.WriteLine("Không có gì thay đổi.");
                return 1;
            }
            if (!(await users.ResetAccessFailedCountAsync(user)).Succeeded || !(await users.SetLockoutEndDateAsync(user, null)).Succeeded
                || !(await users.UpdateSecurityStampAsync(user)).Succeeded)
            {
                Console.Error.WriteLine("Không bỏ khóa được tài khoản. Không có gì thay đổi.");
                return 1;
            }
            db.NhatKyHoatDongs.Add(new NhatKyHoatDong
            {
                NguoiThucHienId = null, LoaiThaoTac = "DatLaiMatKhau", LoaiDoiTuong = "TaiKhoan", KhoaDoiTuong = user.Id, ThanhCong = true,
                ThongDiep = "Đặt lại mật khẩu trên máy chủ bằng lệnh --reset-password.",
                DuLieuThayDoi = JsonSerializer.Serialize(new { user.UserName, PasswordReset = true, SessionsRevoked = true, TaiKhoanWindows = Environment.UserDomainName + "\\" + Environment.UserName, May = Environment.MachineName })
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            var roles = await users.GetRolesAsync(user);
            Console.WriteLine($"Đã đặt lại mật khẩu cho '{user.UserName}' ({string.Join(", ", roles.Select(UserRoleLabels.Get))}). Mọi phiên đăng nhập cũ của tài khoản này đã bị đăng xuất.");
            if (!user.DangHoatDong) Console.WriteLine("Lưu ý: tài khoản này đang NGỪNG HOẠT ĐỘNG nên vẫn chưa đăng nhập được; Admin khác cần mở lại trên web.");
            Console.WriteLine("Nếu web báo tạm chặn do nhập sai nhiều lần, chờ 15 phút hoặc khởi động lại web.");
            return 0;
        }
        catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException or DbUpdateException or InvalidOperationException)
        {
            Console.Error.WriteLine("Không đặt lại được mật khẩu. Kiểm tra kết nối database; giao dịch chưa hoàn tất đã được rollback. Không có mật khẩu nào được ghi ra log.");
            return 1;
        }
    }

    private static async Task PrintAccountsAsync(ApplicationDbContext db)
    {
        var accounts = await (from user in db.Users.AsNoTracking()
            orderby user.UserName
            select new
            {
                user.UserName, user.HoTen, user.DangHoatDong,
                Roles = (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id where membership.UserId == user.Id select role.Name).ToList()
            }).ToListAsync();
        Console.WriteLine("Các tài khoản hiện có:");
        foreach (var account in accounts)
            Console.WriteLine($"  {account.UserName,-24} {string.Join(", ", account.Roles.Select(role => UserRoleLabels.Get(role ?? ""))),-12} {account.HoTen}{(account.DangHoatDong ? "" : "  (ngừng hoạt động)")}");
    }
}
