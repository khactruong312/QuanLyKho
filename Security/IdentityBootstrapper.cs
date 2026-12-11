using System.Data;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Security;

public static class IdentityBootstrapper
{
    public static async Task<int> RunAsync(IServiceProvider services, IConfiguration configuration)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
            {
                Console.Error.WriteLine("Database chưa được cập nhật theo migration đã rà soát. Hãy hoàn tất cập nhật trước khi khởi tạo tài khoản.");
                return 1;
            }

            // Đọc mật khẩu trước transaction để không giữ khóa trong lúc chờ người vận hành nhập.
            var hasAdmin = await (from membership in db.UserRoles
                join role in db.Roles on membership.RoleId equals role.Id
                where role.Name == AppRoles.Admin select membership.UserId).AnyAsync();
            string? userName = null, email = null, fullName = null, password = null;
            if (!hasAdmin)
            {
                userName = ReadSetting(configuration, "UserName", "Tên đăng nhập Admin: ");
                email = ReadSetting(configuration, "Email", "Email Admin: ");
                fullName = ReadSetting(configuration, "FullName", "Họ và tên: ");
                password = configuration["BootstrapAdmin:Password"];
                if (string.IsNullOrEmpty(password))
                {
                    if (Console.IsInputRedirected)
                    {
                        Console.Error.WriteLine("Cửa sổ hiện tại không nhận nhập bàn phím. Hãy mở tab Terminal (PowerShell), không dùng Output/Debug Console, rồi chạy lại lệnh khởi tạo. Nếu chạy tự động, cung cấp BootstrapAdmin:Password qua User Secrets hoặc biến môi trường.");
                        return 1;
                    }
                    Console.WriteLine("Mật khẩu cần 12–128 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.");
                    Console.WriteLine("Mỗi ký tự sẽ hiện dấu *. Nhấn Enter để xác nhận, Backspace để sửa.");
                    try
                    {
                        Console.Write("Mật khẩu: ");
                        password = ReadPassword();
                        Console.Write("Nhập lại mật khẩu: ");
                        if (password != ReadPassword())
                        {
                            Console.Error.WriteLine("Mật khẩu xác nhận không khớp.");
                            return 1;
                        }
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or IOException)
                    {
                        Console.Error.WriteLine("Không đọc được bàn phím trong cửa sổ hiện tại. Hãy chạy lệnh ở tab Terminal (PowerShell) hoặc Windows Terminal.");
                        return 1;
                    }
                }
                if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(email)
                    || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrEmpty(password))
                {
                    Console.Error.WriteLine("Chưa đủ thông tin Admin. Chạy lệnh này trong terminal tương tác để nhập mật khẩu ẩn, hoặc cung cấp BootstrapAdmin:UserName, Email, FullName, Password qua User Secrets/biến môi trường. Không truyền mật khẩu trên dòng lệnh.");
                    return 1;
                }
                if (userName.Length > 256 || email.Length > 254 || fullName.Length > 200)
                {
                    Console.Error.WriteLine("Tên đăng nhập, email hoặc họ tên vượt quá độ dài được phép.");
                    return 1;
                }
            }

            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await db.Database.SqlQueryRaw<string>("SELECT [Id] AS [Value] FROM [AspNetUsers] WITH (UPDLOCK,HOLDLOCK) ORDER BY [Id]").ToListAsync();
            foreach (var name in AppRoles.BuiltIn)
            {
                if (await roles.RoleExistsAsync(name)) continue;
                var roleResult = await roles.CreateAsync(new IdentityRole(name));
                if (!roleResult.Succeeded) return PrintErrors(roleResult);
            }
            // Kiểm tra lại dưới khóa để hai lệnh khởi tạo không cùng tạo Admin đầu tiên.
            hasAdmin = await (from membership in db.UserRoles
                join role in db.Roles on membership.RoleId equals role.Id
                where role.Name == AppRoles.Admin select membership.UserId).AnyAsync();
            if (hasAdmin)
            {
                await transaction.CommitAsync();
                Console.WriteLine("Ba vai trò đã sẵn sàng. Hệ thống đã có tài khoản Admin; thông tin đăng nhập hiện có được giữ nguyên.");
                return 0;
            }
            if (userName is null || email is null || fullName is null || password is null)
            {
                Console.Error.WriteLine("Trạng thái Admin vừa thay đổi. Hãy chạy lại lệnh để nhập thông tin khởi tạo.");
                return 1;
            }
            var user = new ApplicationUser
            {
                UserName = userName!.Trim(), Email = email!.Trim(), HoTen = fullName!.Trim(),
                DangHoatDong = true, LockoutEnabled = true
            };
            var create = await users.CreateAsync(user, password!);
            if (!create.Succeeded) return PrintErrors(create);
            var assignment = await users.AddToRoleAsync(user, AppRoles.Admin);
            if (!assignment.Succeeded) return PrintErrors(assignment);
            db.NhatKyHoatDongs.Add(new NhatKyHoatDong
            {
                NguoiThucHienId = user.Id, LoaiThaoTac = "KhoiTaoAdmin", LoaiDoiTuong = "TaiKhoan",
                KhoaDoiTuong = user.Id, ThanhCong = true, ThongDiep = "Người vận hành khởi tạo tài khoản Admin đầu tiên."
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            Console.WriteLine("Đã tạo ba vai trò và tài khoản Admin đầu tiên. Bạn có thể đăng nhập bằng thông tin vừa nhập.");
            return 0;
        }
        catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException or DbUpdateException or InvalidOperationException)
        {
            Console.Error.WriteLine("Không thể khởi tạo Identity. Kiểm tra kết nối, schema và thông tin tài khoản; giao dịch chưa hoàn tất đã được rollback. Không có mật khẩu nào được ghi ra log.");
            return 1;
        }
    }

    private static string? ReadSetting(IConfiguration configuration, string name, string prompt)
    {
        var value = configuration[$"BootstrapAdmin:{name}"];
        if (!string.IsNullOrWhiteSpace(value) || Console.IsInputRedirected) return value;
        Console.Write(prompt);
        return Console.ReadLine()?.Trim();
    }

    internal static string ReadPassword()
    {
        var buffer = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return buffer.ToString(); }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                    Console.Write("\b \b");
                }
                continue;
            }
            if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
                Console.Write('*');
            }
        }
    }

    private static int PrintErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) Console.Error.WriteLine(error.Description);
        return 1;
    }
}
