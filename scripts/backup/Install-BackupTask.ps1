<#
.SYNOPSIS
Cài lịch sao lưu hằng ngày bằng Task Scheduler cho tài khoản Windows đang dùng.

.DESCRIPTION
Chép các script vào %LOCALAPPDATA%\QuanLyKhoKCN\SaoLuu (để lịch vẫn chạy khi đổi nhánh Git trong dự án),
rồi tạo tác vụ chạy hằng ngày. Tác vụ chạy khi tài khoản này đang đăng nhập Windows (không cần lưu mật khẩu);
nếu máy tắt hoặc chưa đăng nhập đúng giờ, tác vụ chạy bù khi có thể.
Không cần quyền quản trị Windows. Chạy lại script này để đổi giờ hoặc thư mục; -Remove để gỡ.
#>
[CmdletBinding()]
param(
    [string]$Destination,
    [string]$ContentRoot,
    [string]$Time = '22:00',
    [string]$TaskName = 'QuanLyKhoKCN - Sao luu hang ngay',
    [string]$InstallFolder,
    [switch]$RunNow,
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1 để $PSScriptRoot trống khi dùng làm giá trị mặc định của tham số, nên tính ở đây.
# Nếu web đã được cài chạy trong mạng nội bộ (scripts/lan), ảnh và khóa của bản đang chạy nằm ở C:\QuanLyKhoKCN\app.
if (-not $ContentRoot -and (Test-Path -LiteralPath 'C:\QuanLyKhoKCN\app\QuanLyKhoKCN.dll')) { $ContentRoot = 'C:\QuanLyKhoKCN\app' }
if (-not $ContentRoot) { $ContentRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
if (-not $InstallFolder) { $InstallFolder = Join-Path $env:LOCALAPPDATA 'QuanLyKhoKCN\SaoLuu' }
if ($Remove) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
    Write-Host "Đã gỡ lịch $TaskName. Các bản sao lưu đã có vẫn giữ nguyên."
    return
}
if (-not $Destination) { throw 'Thiếu -Destination, ví dụ -Destination E:\QuanLyKhoKCN-SaoLuu' }
$root = [IO.Path]::GetPathRoot([IO.Path]::GetFullPath($Destination))
if (-not (Test-Path -LiteralPath $root)) { throw "Không thấy ổ $root. Hãy cắm ổ sao lưu rồi chạy lại." }
if (-not (Test-Path -LiteralPath (Join-Path $ContentRoot 'App_Data'))) { throw "Không thấy App_Data trong $ContentRoot." }
$at = [datetime]::ParseExact($Time, 'HH:mm', [Globalization.CultureInfo]::InvariantCulture)

New-Item -ItemType Directory -Force -Path $InstallFolder, $Destination | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot '*.ps*1') -Destination $InstallFolder -Force
$script = Join-Path $InstallFolder 'Backup-QuanLyKhoKCN.ps1'
$arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$script`" -Destination `"$Destination`" -ContentRoot `"$ContentRoot`""
$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments -WorkingDirectory $InstallFolder
$trigger = New-ScheduledTaskTrigger -Daily -At $at
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit (New-TimeSpan -Hours 2) -MultipleInstances IgnoreNew
$principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal `
    -Description 'Sao lưu database QuanLyKhoKCN và App_Data, khôi phục thử, giữ 14 bản hằng ngày và 12 bản hằng tháng.' -Force | Out-Null
Write-Host "Đã cài lịch '$TaskName' lúc $Time hằng ngày: sao lưu database và $ContentRoot\App_Data vào $Destination."
Write-Host "Script được chép vào $InstallFolder. Nếu sửa script trong dự án, hãy chạy lại Install-BackupTask.ps1."
if ($RunNow) {
    Start-ScheduledTask -TaskName $TaskName
    Write-Host 'Đã bắt đầu một lần sao lưu ngay. Xem kết quả trong thư mục logs của thư mục sao lưu.'
}
