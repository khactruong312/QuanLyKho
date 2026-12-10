<#
.SYNOPSIS
Bắt đầu dùng thật: xóa toàn bộ dữ liệu dùng thử của web QuanLyKhoKCN đã cài, chỉ giữ tài khoản đăng nhập.

.DESCRIPTION
Chạy trong PowerShell "Run as administrator" trên máy chạy web, bằng tài khoản Windows đã cài web. Các bước:
 1. Xem trước: số dòng sẽ bị xóa và các tài khoản được giữ lại. Chưa xóa gì.
 2. Hỏi xác nhận: phải gõ đúng XOA DU LIEU THU; gõ khác hoặc chỉ nhấn Enter thì dừng, không có thay đổi nào.
 3. Dừng web.
 4. Sao lưu database và App_Data (như lịch sao lưu hằng ngày, có khôi phục thử). Sao lưu lỗi thì không xóa gì.
 5. Xóa trong một transaction: phiếu nhập/xuất/kiểm kê, yêu cầu cấp phát, tồn kho, lịch sử kho, nhật ký, sản phẩm (cả ảnh),
    kho, vị trí kho, nhà cung cấp, danh mục, đơn vị tính, bộ phận. Giữ tài khoản: tên đăng nhập, mật khẩu, vai trò.
 6. Bật lại web và kiểm tra.
Thư mục sao lưu lấy từ lịch sao lưu đã cài, hoặc truyền -BackupDestination. Mọi bước được ghi vào <InstallRoot>\logs\xoa-du-lieu-thu-*.log.
Lấy lại dữ liệu cũ: scripts\backup\Restore-QuanLyKhoKCN.ps1 với bản sao lưu tạo ở bước 4.
#>
[CmdletBinding()]
param(
    [string]$InstallRoot = 'C:\QuanLyKhoKCN',
    [string]$BackupDestination,
    [string]$TaskName = 'QuanLyKhoKCN - Web',
    [string]$BackupTaskName = 'QuanLyKhoKCN - Sao luu hang ngay'
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'LanChung.psm1') -Force
$confirmation = 'XOA DU LIEU THU'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Cần quyền quản trị: mở PowerShell bằng "Run as administrator" rồi chạy lại.'
}
$app = Join-Path $InstallRoot 'app'
$dll = Join-Path $app 'QuanLyKhoKCN.dll'
$settingsFile = Join-Path $app 'appsettings.Production.json'
if (-not (Test-Path -LiteralPath $dll) -or -not (Test-Path -LiteralPath $settingsFile)) {
    throw "Không thấy web đã cài trong $app. Hãy cài bằng scripts\lan\Install-LanHosting.ps1 trước."
}
# Bản web cũ không có lệnh này: gọi nó với tham số lạ sẽ bật thêm một web thay vì xóa dữ liệu.
if (-not [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll)).Contains('TrialDataResetTool')) {
    throw "Bản web đang cài trong $app chưa có lệnh xóa dữ liệu thử. Hãy cài bản mới bằng scripts\lan\Install-LanHosting.ps1 rồi chạy lại."
}
$settings = Get-Content -LiteralPath $settingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
$connectionString = [string]$settings.ConnectionStrings.DefaultConnection
if (-not $connectionString) { throw "Không có chuỗi kết nối database trong $settingsFile." }
$target = Get-SqlTarget $connectionString
$port = if ([string]$settings.Kestrel.Endpoints.Https.Url -match ':(\d+)/?$') { $Matches[1] } else { '8443' }
if (-not $BackupDestination) {
    $backupTask = Get-ScheduledTask -TaskName $BackupTaskName -ErrorAction SilentlyContinue
    if ($backupTask -and [string]$backupTask.Actions[0].Arguments -match '-Destination\s+"([^"]+)"') { $BackupDestination = $Matches[1] }
}
if (-not $BackupDestination) {
    throw "Chưa có lịch sao lưu '$BackupTaskName' để biết thư mục sao lưu. Chạy lại với -BackupDestination <thư mục sao lưu>. Không có thay đổi nào."
}

$logs = Join-Path $InstallRoot 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
Start-Transcript -Path (Join-Path $logs ("xoa-du-lieu-thu-{0}.log" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))) | Out-Null
$stopped = $false
$cleared = $false
$problem = $null
try {
    Write-Host "== 1. Xem trước (chưa xóa gì)"
    $code = Invoke-DatabaseTool -Folder $app -ConnectionString $connectionString -Arguments '--trial-data-summary'
    if ($code -eq 3) { Write-Host 'Không cần xóa gì.' -ForegroundColor Green; return }
    if ($code -ne 0) { throw 'Không xem được dữ liệu (xem dòng LỖI ở trên). Không có thay đổi nào.' }

    Write-Host ''
    Write-Host 'Bạn sắp XÓA VĨNH VIỄN toàn bộ dữ liệu liệt kê ở trên, chỉ giữ tài khoản đăng nhập.' -ForegroundColor Yellow
    Write-Host "Web sẽ dừng vài phút để sao lưu vào $BackupDestination rồi xóa. Hãy báo mọi người ngừng dùng web." -ForegroundColor Yellow
    if ((Read-Host "Gõ chính xác $confirmation để tiếp tục (chỉ nhấn Enter để hủy)") -cne $confirmation) {
        Write-Host 'Đã hủy. Không có thay đổi nào.'
        return
    }

    Write-Host '== 2. Dừng web'
    $stopped = $true
    Stop-QuanLyKhoWeb -InstallRoot $InstallRoot -TaskName $TaskName

    Write-Host "== 3. Sao lưu database $($target.Database) và $app\App_Data vào $BackupDestination"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot '..\backup\Backup-QuanLyKhoKCN.ps1') `
        -Destination $BackupDestination -ContentRoot $app -Server $target.Server -Database $target.Database
    if ($LASTEXITCODE -ne 0) { throw "Sao lưu thất bại (mã $LASTEXITCODE) nên chưa xóa gì. Xem log trong $BackupDestination\logs." }

    Write-Host '== 4. Xóa dữ liệu dùng thử'
    $code = Invoke-DatabaseTool -Folder $app -ConnectionString $connectionString -Arguments '--clear-trial-data', $confirmation
    if ($code -ne 0) { throw 'Xóa dữ liệu dùng thử thất bại (xem dòng LỖI ở trên).' }
    $cleared = $true
}
catch { $problem = $_.Exception.Message }
finally {
    if ($stopped) {
        Write-Host '== 5. Bật lại web'
        if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
            Start-ScheduledTask -TaskName $TaskName
            $failure = Wait-WebReady -Url "https://localhost:$port/Account/Login"
            if ($failure) { Write-Host "Web chưa chạy lại được: $failure. Xem log trong $logs." -ForegroundColor Red }
            else { Write-Host 'Web đã chạy lại.' }
        }
        else { Write-Host "Không thấy tác vụ '$TaskName'. Chạy lại scripts\lan\Install-LanHosting.ps1 để bật web." -ForegroundColor Red }
    }
    if ($problem) { Write-Host "LỖI: $problem" -ForegroundColor Red }
    elseif ($cleared) {
        Write-Host ''
        Write-Host 'XONG. Database chỉ còn tài khoản đăng nhập. Việc tiếp theo trên web, đăng nhập bằng tài khoản Admin:' -ForegroundColor Green
        Write-Host ' 1. Mục "Danh mục, đơn vị & kho": tạo Kho, Vị trí kho và Bộ phận thật.'
        Write-Host ' 2. Mục "11. Quản lý người dùng": gán bộ phận cho tài khoản cần (ví dụ Nhân viên lập yêu cầu cấp phát).'
        Write-Host ' 3. Mục "Nhập dữ liệu từ Excel": tải tệp mẫu, điền sản phẩm và tồn đầu kỳ thật, bấm Kiểm tra rồi Xác nhận.'
    }
    Stop-Transcript | Out-Null
}
if ($problem) { exit 1 }
