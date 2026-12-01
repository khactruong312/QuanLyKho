using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

internal sealed class AppServer : IAsyncDisposable
{
    private readonly Process process;
    internal Uri Address { get; }

    private AppServer(Process process, Uri address) { this.process = process; Address = address; }

    internal static async Task<AppServer> StartAsync(string root, string connection)
    {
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
        var process = Process.Start(start) ?? throw new AuthTestFailure("Không khởi động được tiến trình ứng dụng kiểm thử.");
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
        var server = new AppServer(process, address);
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
    }
}
