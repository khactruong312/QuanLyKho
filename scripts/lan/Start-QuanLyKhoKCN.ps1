<#
.SYNOPSIS
Chạy web QuanLyKhoKCN (bản đã cài trong thư mục chứa script này) và tự bật lại nếu web bị tắt bất thường.

.DESCRIPTION
Được tác vụ "QuanLyKhoKCN - Web" gọi khi tài khoản Windows đăng nhập. Log nằm trong thư mục logs, giữ 30 ngày.
Nếu web dừng 5 lần trong 10 phút, script ngừng bật lại và ghi lý do vào log để tránh lặp vô hạn.
Dừng web bằng Stop-QuanLyKhoKCN.ps1.
#>
[CmdletBinding()]
param([string]$InstallRoot)
$ErrorActionPreference = 'Stop'
if (-not $InstallRoot) { $InstallRoot = $PSScriptRoot }
$app = Join-Path $InstallRoot 'app'
$logs = Join-Path $InstallRoot 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$mainLog = Join-Path $logs ("khoi-chay-{0}.log" -f (Get-Date -Format 'yyyyMM'))
function Write-Log([string]$text) {
    [IO.File]::AppendAllText($mainLog, ("{0:yyyy-MM-dd HH:mm:ss} {1}`r`n" -f (Get-Date), $text), [Text.UTF8Encoding]::new($false))
}

$mutex = [Threading.Mutex]::new($false, 'Local\QuanLyKhoKCN-Web')
if (-not $mutex.WaitOne(0)) { Write-Log 'Web đã đang chạy; bỏ qua lần khởi chạy này.'; exit 2 }

Get-ChildItem -LiteralPath $logs -Filter 'web-*.log' | Where-Object LastWriteTime -lt (Get-Date).AddDays(-30) | Remove-Item -Force

# Luôn chạy chế độ Production, cổng và chứng chỉ lấy từ appsettings.Production.json, không lấy từ biến môi trường cũ.
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:DOTNET_ENVIRONMENT = 'Production'
foreach ($name in 'ASPNETCORE_URLS', 'ASPNETCORE_HTTP_PORTS', 'ASPNETCORE_HTTPS_PORTS', 'ConnectionStrings__DefaultConnection') {
    Remove-Item -Path "Env:\$name" -ErrorAction SilentlyContinue
}
$dotnet = (Get-Command dotnet.exe).Source
$dll = Join-Path $app 'QuanLyKhoKCN.dll'
$failures = New-Object System.Collections.Generic.List[datetime]
while ($true) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    Write-Log "Bắt đầu web ($dll)."
    $process = Start-Process -FilePath $dotnet -ArgumentList "`"$dll`"" -WorkingDirectory $app -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logs "web-$stamp.log") -RedirectStandardError (Join-Path $logs "web-$stamp.loi.log")
    $null = $process.Handle  # PowerShell 5.1 cần giữ handle thì mới đọc được ExitCode.
    $process.WaitForExit()
    Write-Log "Web đã dừng, mã thoát $($process.ExitCode). Xem web-$stamp.log."
    $failures.Add((Get-Date))
    $recent = @($failures | Where-Object { $_ -gt (Get-Date).AddMinutes(-10) })
    if ($recent.Count -ge 5) {
        Write-Log 'Web dừng 5 lần trong 10 phút; ngừng tự bật lại. Sửa lỗi trong log rồi đăng xuất/đăng nhập Windows hoặc chạy lại tác vụ.'
        exit 1
    }
    Start-Sleep -Seconds 10
}
