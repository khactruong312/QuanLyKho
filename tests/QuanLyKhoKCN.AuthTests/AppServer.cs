using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

internal sealed class AppServer : IAsyncDisposable
{
    private readonly Process process;
    private readonly string? sqlLogin;
    private readonly string adminConnection;
    internal Uri Address { get; }

    private AppServer(Process process, Uri address, string adminConnection, string? sqlLogin)
    { this.process = process; Address = address; this.adminConnection = adminConnection; this.sqlLogin = sqlLogin; }

    internal static async Task<AppServer> StartAsync(string root, string connection)
    {
        var adminConnection = connection;
        string? sqlLogin = null;
        // QLK_TEST_WEB_SQL_LOGIN=1: web kiểm thử dùng tài khoản SQL ít quyền như bản chạy thật; fixture vẫn dùng quyền quản trị.
        if (WebSqlLogin.Enabled) (connection, sqlLogin) = await WebSqlLogin.CreateAsync(root, adminConnection);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var address = new Uri($"http://127.0.0.1:{port}");
        var dll = Path.Combine(root, "bin", "Release", "net10.0", "QuanLyKhoKCN.dll");
        if (!File.Exists(dll)) throw new AuthTestFailure("Cần build web project cấu hình Release trước khi chạy HTTP test.");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(dll);
        start.ArgumentList.Add("--environment");
        start.ArgumentList.Add("Development");
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add(address.ToString());
        start.Environment["ConnectionStrings__DefaultConnection"] = connection;
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        // Credentials and connection remain in process memory, never command line/output.
        start.Environment.Remove("BootstrapAdmin__Password");
        Process process;
        try { process = Process.Start(start) ?? throw new AuthTestFailure("Không khởi động được tiến trình ứng dụng kiểm thử."); }
        catch { if (sqlLogin is not null) await WebSqlLogin.DropAsync(adminConnection, sqlLogin); throw; }
        // Chỉ giữ dòng loại lỗi để chẩn đoán; không in form, SQL parameter hoặc cấu hình.
        process.OutputDataReceived += (_, output) =>
        {
            if (output.Data?.Contains("Exception", StringComparison.OrdinalIgnoreCase) == true)
                Console.Error.WriteLine("APP " + output.Data.Trim());
        };
        process.ErrorDataReceived += (_, output) =>
        {
            if (output.Data?.Contains("Exception", StringComparison.OrdinalIgnoreCase) == true)
                Console.Error.WriteLine("APP " + output.Data.Trim());
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        var server = new AppServer(process, address, adminConnection, sqlLogin);
        try
        {
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(1) };
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (process.HasExited) throw new AuthTestFailure("Web server kiểm thử kết thúc trước khi sẵn sàng.");
                try
                {
                    using var response = await client.GetAsync(new Uri(address, "/Account/Login"));
                    if (response.StatusCode == HttpStatusCode.OK) return server;
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                await Task.Delay(150);
            }
            throw new AuthTestFailure("Web server kiểm thử không sẵn sàng trong thời gian cho phép.");
        }
        catch { await server.DisposeAsync(); throw; }
    }

    public async ValueTask DisposeAsync()
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
        }
        process.Dispose();
        if (sqlLogin is not null) await WebSqlLogin.DropAsync(adminConnection, sqlLogin);
    }
}

/// <summary>
/// Tạo tài khoản SQL tạm cho web kiểm thử, cấp quyền từ scripts/sql/QuyenTaiKhoanWeb.sql (cùng tệp với bản chạy thật),
/// rồi thử các việc bị cấm. Cần SQL Server bật đăng nhập bằng tài khoản SQL (Mixed Mode).
/// </summary>
internal static class WebSqlLogin
{
    internal static bool Enabled => Environment.GetEnvironmentVariable("QLK_TEST_WEB_SQL_LOGIN") == "1";
    private static bool reported;

    internal static async Task<(string Connection, string Login)> CreateAsync(string root, string adminConnection)
    {
        var admin = new SqlConnectionStringBuilder(adminConnection);
        if (!admin.IntegratedSecurity || !Regex.IsMatch(admin.InitialCatalog, "^QuanLyKhoKCN_[A-Za-z]+Tests_[a-fA-F0-9]{32}$"))
            throw new AuthTestFailure("Chỉ tạo tài khoản SQL tạm cho database kiểm thử riêng.");
        var login = "QLK_Test_" + Guid.NewGuid().ToString("N");
        var password = "Qk7-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "x";
        await using (var master = new SqlConnection(new SqlConnectionStringBuilder(adminConnection) { InitialCatalog = "master" }.ConnectionString))
        {
            await master.OpenAsync();
            if (Convert.ToInt32(await ScalarAsync(master, "SELECT CAST(SERVERPROPERTY('IsIntegratedSecurityOnly') AS int);")) == 1)
                throw new AuthTestFailure("SQL Server chưa bật đăng nhập bằng tài khoản SQL (Mixed Mode); chạy scripts/sql/Set-WebSqlLogin.ps1 trước.");
            await ExecAsync(master, $"CREATE LOGIN [{login}] WITH PASSWORD = N'{password}', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = [{admin.InitialCatalog}];");
        }
        try
        {
            var permissions = (await File.ReadAllTextAsync(Path.Combine(root, "scripts", "sql", "QuyenTaiKhoanWeb.sql"))).Replace("{{USER}}", login).Replace("{{LOGIN}}", login);
            await using (var database = new SqlConnection(adminConnection)) { await database.OpenAsync(); await ExecAsync(database, permissions); }
            var web = new SqlConnectionStringBuilder(adminConnection) { IntegratedSecurity = false, UserID = login, Password = password }.ConnectionString;
            await VerifyAsync(web);
            return (web, login);
        }
        catch { await DropAsync(adminConnection, login); throw; }
    }

    private static async Task VerifyAsync(string connection)
    {
        await using var web = new SqlConnection(connection);
        await web.OpenAsync();
        if (Convert.ToInt32(await ScalarAsync(web, "SELECT IS_SRVROLEMEMBER('sysadmin') + IS_MEMBER('db_owner') + IS_MEMBER('db_ddladmin') + IS_MEMBER('db_securityadmin');")) != 0)
            throw new AuthTestFailure("Tài khoản SQL của web có quyền quản trị.");
        await ScalarAsync(web, "SELECT COUNT(*) FROM dbo.TonKho;");
        await ScalarAsync(web, "BEGIN TRANSACTION; DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource = N'qlk-test', @LockMode = 'Exclusive', @LockOwner = 'Transaction'; ROLLBACK; SELECT @r;");
        string[] forbidden =
        [
            "DELETE FROM dbo.NhatKyHoatDong WHERE 1 = 0;",
            "UPDATE dbo.NhatKyHoatDong SET ThongDiep = ThongDiep WHERE 1 = 0;",
            "TRUNCATE TABLE dbo.NhatKyHoatDong;",
            "DELETE FROM dbo.LichSuKho WHERE 1 = 0;",
            "UPDATE dbo.LichSuKho SET LyDo = LyDo WHERE 1 = 0;",
            "INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion) VALUES (N'qlk-test', N'0');",
            "CREATE TABLE dbo.QLK_KhongDuocTao (Id int);",
            "ALTER TABLE dbo.TonKho ADD QLK_KhongDuocThem int NULL;",
            "GRANT SELECT ON dbo.TonKho TO public;",
            "SELECT COUNT(*) FROM [QuanLyKhoKCN].dbo.TonKho;"
        ];
        foreach (var sql in forbidden)
        {
            try { await ExecAsync(web, "BEGIN TRANSACTION; " + sql + " IF @@TRANCOUNT > 0 ROLLBACK;"); }
            catch (SqlException) { if (Convert.ToInt32(await ScalarAsync(web, "SELECT @@TRANCOUNT;")) > 0) await ExecAsync(web, "ROLLBACK;"); continue; }
            throw new AuthTestFailure("Tài khoản SQL của web làm được việc bị cấm: " + sql);
        }
        if (!reported)
        {
            reported = true;
            Console.WriteLine("PASS Web kiểm thử dùng tài khoản SQL ít quyền (scripts/sql/QuyenTaiKhoanWeb.sql): không sửa/xóa lịch sử kho và nhật ký, không đổi cấu trúc/quyền, không đọc database khác");
        }
    }

    internal static async Task DropAsync(string adminConnection, string login)
    {
        if (!Regex.IsMatch(login, "^QLK_Test_[a-f0-9]{32}$")) throw new AuthTestFailure("Tên tài khoản SQL tạm không hợp lệ.");
        SqlConnection.ClearAllPools();
        await using var master = new SqlConnection(new SqlConnectionStringBuilder(adminConnection) { InitialCatalog = "master" }.ConnectionString);
        await master.OpenAsync();
        await ExecAsync(master, $"DECLARE @kill nvarchar(max) = N''; SELECT @kill += N'KILL ' + CAST(session_id AS nvarchar(10)) + N';' FROM sys.dm_exec_sessions WHERE login_name = N'{login}'; EXEC (@kill); IF SUSER_ID(N'{login}') IS NOT NULL DROP LOGIN [{login}];");
    }

    private static async Task ExecAsync(SqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(SqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }
}
