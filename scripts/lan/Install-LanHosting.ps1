<#
.SYNOPSIS
Cài (hoặc cập nhật) web QuanLyKhoKCN chạy trên máy này cho các máy trong cùng mạng nội bộ, qua HTTPS.

.DESCRIPTION
Phải chạy trong PowerShell "Run as administrator" bằng chính tài khoản Windows sẽ chạy web. Các bước:
 1. Đóng gói web từ mã nguồn hiện tại vào <InstallRoot>\app (chế độ Production). App_Data (ảnh, khóa) không bị thay.
    Lần cài đầu, ảnh sản phẩm trong App_Data của dự án được CHÉP sang (không xóa bản trong dự án).
    Nếu bản mới cần cập nhật cấu trúc database (migration): sao lưu database trước (như lịch sao lưu hằng ngày,
    có khôi phục thử), rồi mới cập nhật, trước khi thay bản web. Sao lưu hoặc cập nhật lỗi thì dừng, web cũ vẫn chạy.
    Thư mục sao lưu lấy từ lịch sao lưu đã cài, hoặc truyền -BackupDestination.
 2. Tạo chứng chỉ HTTPS cho IP và tên máy (nếu chưa có hoặc sắp hết hạn), tin cậy trên máy này,
    và xuất chứng chỉ gốc ra <InstallRoot>\chung-chi\QuanLyKhoKCN-CA.cer để cài trên các máy khác.
 3. Ghi appsettings.Production.json: cổng HTTPS, AllowedHosts, chuỗi kết nối database (lấy từ .env của dự án).
 4. Mở tường lửa cho một cổng TCP, chỉ cho máy cùng mạng con và chỉ khi mạng là Private.
 5. Đổi mạng đang dùng sang Private (bỏ bằng -KeepNetworkProfile).
 6. Khi cắm sạc: không ngủ, không ngủ đông, gập màn hình không làm gì (bỏ bằng -SkipPowerSettings).
 7. Tạo tác vụ "QuanLyKhoKCN - Web" chạy web khi tài khoản này đăng nhập Windows, rồi bật web và kiểm tra.
Chạy lại script để cập nhật phiên bản web. -Remove gỡ tác vụ, quy tắc tường lửa và chứng chỉ (giữ thư mục dữ liệu).
Mọi bước được ghi vào <InstallRoot>\logs\cai-dat-*.log.
#>
[CmdletBinding()]
param(
    [int]$Port = 8443,
    [string]$IpAddress,
    [string]$HostName = $env:COMPUTERNAME,
    [string]$InstallRoot = 'C:\QuanLyKhoKCN',
    [string]$SourceRoot,
    [string]$ConnectionString,
    [string]$TaskName = 'QuanLyKhoKCN - Web',
    [string]$BackupDestination,
    [string]$BackupTaskName = 'QuanLyKhoKCN - Sao luu hang ngay',
    [switch]$RenewCertificate,
    [switch]$KeepNetworkProfile,
    [switch]$SkipPowerSettings,
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
if (-not $SourceRoot) { $SourceRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
Import-Module (Join-Path $PSScriptRoot 'LanChung.psm1') -Force
# PowerShell 5.1 coi mọi dòng stderr của chương trình ngoài là lỗi khi ErrorAction = Stop; chỉ xét mã thoát.
# Khối lệnh chạy trong phạm vi của hàm này: trong khối lệnh, $Command và $saved là biến của Invoke-Native, không phải của nơi gọi.
function Invoke-Native([scriptblock]$Command) {
    $saved = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { & $Command } finally { $ErrorActionPreference = $saved }
}
# Chạy lệnh kiểm tra/cập nhật cấu trúc database của bản web mới (QuanLyKhoKCN.dll --pending-migrations | --update-database).
# Lệnh tự đăng nhập SQL bằng tài khoản Windows này, nên chuỗi kết nối của web chỉ dùng để biết máy chủ và database.
function Invoke-DatabaseTool([string]$Folder, [string]$ConnectionString, [string]$Argument) {
    $saved = @{ Connection = $env:ConnectionStrings__DefaultConnection; Environment = $env:ASPNETCORE_ENVIRONMENT; Encoding = [Console]::OutputEncoding }
    $env:ConnectionStrings__DefaultConnection = $ConnectionString
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    [Console]::OutputEncoding = [Text.Encoding]::UTF8
    # Như Invoke-Native nhưng gọi trực tiếp: biến này chỉ có hiệu lực trong hàm.
    $ErrorActionPreference = 'Continue'
    # Chạy trong thư mục bản mới để không đọc nhầm .env hay cấu hình của nơi khác.
    Push-Location -LiteralPath $Folder
    try {
        & dotnet (Join-Path $Folder 'QuanLyKhoKCN.dll') $Argument | Out-Host
        return $LASTEXITCODE
    }
    finally {
        Pop-Location
        $env:ConnectionStrings__DefaultConnection = $saved.Connection
        $env:ASPNETCORE_ENVIRONMENT = $saved.Environment
        [Console]::OutputEncoding = $saved.Encoding
    }
}
function Get-SqlTarget([string]$ConnectionString) {
    $settings = New-Object System.Data.Common.DbConnectionStringBuilder
    $settings.set_ConnectionString($ConnectionString)
    $server = @('Server', 'Data Source', 'Address', 'Addr', 'Network Address') | Where-Object { $settings.ContainsKey($_) } | ForEach-Object { [string]$settings[$_] } | Select-Object -First 1
    $database = @('Database', 'Initial Catalog') | Where-Object { $settings.ContainsKey($_) } | ForEach-Object { [string]$settings[$_] } | Select-Object -First 1
    if (-not $server -or -not $database) { throw 'Chuỗi kết nối database thiếu tên máy chủ hoặc tên database.' }
    return [pscustomobject]@{ Server = $server; Database = $database }
}
# Nhánh, commit và số tệp chưa commit của mã nguồn. dotnet publish đóng gói tệp đang có trong thư mục, kể cả thay đổi
# chưa commit, nên phien-ban.txt ghi rõ số tệp đó. --no-optional-locks: chỉ đọc, git status không ghi lại index của dự án.
function Get-SourceVersion([string]$Root) {
    # Như Invoke-Native: biến này chỉ có hiệu lực trong hàm.
    $ErrorActionPreference = 'Continue'
    $branch = & git -C $Root rev-parse --abbrev-ref HEAD 2>$null
    $commit = & git -C $Root rev-parse --short HEAD 2>$null
    $changes = @(& git -C $Root --no-optional-locks status --porcelain --untracked-files=all 2>$null).Count
    $version = if ($changes -gt 0) { "commit $commit (kèm $changes tệp thay đổi chưa commit)" } else { "commit $commit" }
    return [pscustomobject]@{ Branch = $branch; Commit = $commit; Changes = $changes; Version = $version }
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Cần quyền quản trị: mở PowerShell bằng "Run as administrator" rồi chạy lại.'
}
if ($Port -lt 1024 -or $Port -gt 65535) { throw 'Cổng phải từ 1024 đến 65535.' }
$firewallGroup = 'QuanLyKhoKCN'

if ($Remove) {
    if (Test-Path -LiteralPath $InstallRoot) { Stop-QuanLyKhoWeb -InstallRoot $InstallRoot -TaskName $TaskName }
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
    Get-NetFirewallRule -Group $firewallGroup -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    Get-LanServerCertificate | ForEach-Object { Remove-Item -LiteralPath $_.PSPath -DeleteKey }
    Get-ChildItem Cert:\LocalMachine\Root | Where-Object { $_.Subject -like "$(Get-LanCaSubjectPrefix)*" } | Remove-Item
    Write-Host "Đã gỡ tác vụ, quy tắc tường lửa và chứng chỉ. Thư mục $InstallRoot (có App_Data: ảnh, khóa) được giữ nguyên."
    Write-Host 'Cài đặt nguồn điện và loại mạng (Private) không bị đổi lại.'
    return
}

$app = Join-Path $InstallRoot 'app'
$logs = Join-Path $InstallRoot 'logs'
$staging = Join-Path $InstallRoot 'ban-moi'
$caFile = Join-Path $InstallRoot 'chung-chi\QuanLyKhoKCN-CA.cer'
$user = $identity.Name
New-Item -ItemType Directory -Force -Path $InstallRoot, $logs | Out-Null
Start-Transcript -Path (Join-Path $logs ("cai-dat-{0}.log" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))) | Out-Null
try {
    # Chỉ quản trị, SYSTEM và tài khoản chạy web được ghi vào thư mục cài đặt (mặc định ở C:\ mọi người dùng đều sửa được).
    & icacls.exe $InstallRoot /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' "${user}:(OI)(CI)M" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Không đặt được quyền cho $InstallRoot." }

    Write-Host '== 1. Mạng'
    $lan = Get-LanAddress
    if ($IpAddress) { $lan.IPAddress = $IpAddress }
    Write-Host "Kết nối '$($lan.InterfaceAlias)' ($($lan.NetworkName)), IP $($lan.IPAddress), MAC $($lan.MacAddress), loại mạng $($lan.NetworkCategory)."
    # Cập nhật web: giữ chuỗi kết nối đang dùng (ví dụ tài khoản SQL riêng do scripts\sql\Set-WebSqlLogin.ps1 tạo).
    $currentSettings = Join-Path $app 'appsettings.Production.json'
    if (-not $ConnectionString -and (Test-Path -LiteralPath $currentSettings)) {
        $ConnectionString = (Get-Content -LiteralPath $currentSettings -Raw -Encoding UTF8 | ConvertFrom-Json).ConnectionStrings.DefaultConnection
        if ($ConnectionString) { Write-Host 'Giữ chuỗi kết nối database đang dùng của bản đã cài.' }
    }
    if (-not $ConnectionString) { $ConnectionString = Read-DotEnvValue -Path (Join-Path $SourceRoot '.env') -Name 'ConnectionStrings__DefaultConnection' }
    if (-not $ConnectionString) { throw 'Không có chuỗi kết nối database: thêm vào .env của dự án hoặc truyền -ConnectionString.' }
    $busy = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Where-Object { (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName -ne 'dotnet' }
    if ($busy) { throw "Cổng $Port đang được chương trình khác dùng (PID $($busy[0].OwningProcess)). Chọn cổng khác bằng -Port." }

    Write-Host '== 2. Đóng gói web'
    $source = Get-SourceVersion $SourceRoot
    Write-Host "Mã nguồn: $SourceRoot, nhánh $($source.Branch), $($source.Version)."
    if ($source.Changes -gt 0) {
        Write-Host "Chú ý: bản cài gồm cả $($source.Changes) tệp đã sửa hoặc thêm mà chưa commit (ghi trong phien-ban.txt). Nên commit trước khi cài." -ForegroundColor Yellow
    }
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    Invoke-Native { & dotnet publish (Join-Path $SourceRoot 'QuanLyKhoKCN.csproj') -c Release -o $staging --nologo 2>&1 | Out-Host }
    if ($LASTEXITCODE -ne 0) { throw 'Đóng gói web thất bại; web đang chạy không bị thay đổi.' }

    Write-Host '== 3. Cấu trúc database'
    $check = Invoke-DatabaseTool -Folder $staging -ConnectionString $ConnectionString -Argument '--pending-migrations'
    if ($check -eq 2) {
        # Cập nhật trước khi thay web: các thay đổi chỉ thêm cột/ràng buộc nên web cũ vẫn chạy được trên cấu trúc mới.
        $backupTask = Get-ScheduledTask -TaskName $BackupTaskName -ErrorAction SilentlyContinue
        $backupArguments = if ($backupTask) { [string]$backupTask.Actions[0].Arguments } else { '' }
        if (-not $BackupDestination -and $backupArguments -match '-Destination\s+"([^"]+)"') { $BackupDestination = $Matches[1] }
        if (-not $BackupDestination) {
            throw "Bản mới cần cập nhật cấu trúc database và phải sao lưu trước, nhưng chưa có lịch sao lưu '$BackupTaskName'. Chạy lại với -BackupDestination <thư mục sao lưu>. Web đang chạy không bị thay đổi."
        }
        $contentRoot = if ($backupArguments -match '-ContentRoot\s+"([^"]+)"') { $Matches[1] } elseif (Test-Path -LiteralPath (Join-Path $app 'App_Data')) { $app } else { $SourceRoot }
        $target = Get-SqlTarget $ConnectionString
        Write-Host "Sao lưu database $($target.Database) và $contentRoot\App_Data vào $BackupDestination trước khi cập nhật..."
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $SourceRoot 'scripts\backup\Backup-QuanLyKhoKCN.ps1') `
            -Destination $BackupDestination -ContentRoot $contentRoot -Server $target.Server -Database $target.Database
        if ($LASTEXITCODE -ne 0) {
            throw "Sao lưu thất bại (mã $LASTEXITCODE) nên chưa cập nhật cấu trúc database. Web đang chạy không bị thay đổi. Xem log trong $BackupDestination\logs."
        }
        Write-Host 'Sao lưu xong. Cập nhật cấu trúc database...'
        $check = Invoke-DatabaseTool -Folder $staging -ConnectionString $ConnectionString -Argument '--update-database'
        if ($check -ne 0) {
            throw "Cập nhật cấu trúc database thất bại. Web đang chạy không bị thay đổi. Bản sao lưu vừa tạo nằm trong $BackupDestination."
        }
    }
    elseif ($check -ne 0) { throw 'Không kiểm tra được cấu trúc database (xem dòng LỖI ở trên). Web đang chạy không bị thay đổi.' }

    Write-Host '== 4. Thay bản web'
    Stop-QuanLyKhoWeb -InstallRoot $InstallRoot -TaskName $TaskName
    New-Item -ItemType Directory -Force -Path $app | Out-Null
    # /XD App_Data: không xóa ảnh, khóa, trạng thái sao lưu. appsettings.Production.json được ghi lại ở bước 6.
    & robocopy.exe $staging $app /MIR /XD App_Data /XF appsettings.Production.json /R:3 /W:2 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Chép bản web thất bại (robocopy $LASTEXITCODE)." }
    Remove-Item -LiteralPath $staging -Recurse -Force
    "Nhánh $($source.Branch), $($source.Version), cài lúc $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" | Set-Content -LiteralPath (Join-Path $app 'phien-ban.txt') -Encoding UTF8
    $images = Join-Path $app 'App_Data\ProductImages'
    $sourceImages = Join-Path $SourceRoot 'App_Data\ProductImages'
    if (-not (Test-Path -LiteralPath $images) -and (Test-Path -LiteralPath $sourceImages)) {
        New-Item -ItemType Directory -Force -Path $images | Out-Null
        Copy-Item -Path (Join-Path $sourceImages '*') -Destination $images -Recurse
        Write-Host "Lần cài đầu: đã chép $(@(Get-ChildItem -LiteralPath $images -Recurse -File).Count) ảnh sản phẩm sang $images (bản trong dự án vẫn giữ)."
    }
    Copy-Item -Path (Join-Path $PSScriptRoot 'LanChung.psm1'), (Join-Path $PSScriptRoot 'Start-QuanLyKhoKCN.ps1'), (Join-Path $PSScriptRoot 'Stop-QuanLyKhoKCN.ps1') -Destination $InstallRoot -Force

    Write-Host '== 5. Chứng chỉ HTTPS'
    $ips = @($lan.IPAddress, '127.0.0.1')
    $names = @($HostName, 'localhost')
    $current = Get-LanServerCertificate | Select-Object -First 1
    $trusted = $current -and (Test-Path -LiteralPath $caFile) -and (Test-LanCertificateChain -Certificate $current -CaFile $caFile)
    if ($RenewCertificate -or -not $trusted -or -not (Test-LanCertificate -Certificate $current -IPAddresses $ips -DnsNames $names)) {
        Get-LanServerCertificate | ForEach-Object { Remove-Item -LiteralPath $_.PSPath -DeleteKey }
        Get-ChildItem Cert:\LocalMachine\Root | Where-Object { $_.Subject -like "$(Get-LanCaSubjectPrefix)*" } | Remove-Item
        $created = New-LanCertificate -IPAddresses $ips -DnsNames $names -CaFile $caFile
        Import-Certificate -FilePath $caFile -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
        Write-Host "Đã tạo chứng chỉ mới, hạn đến $($created.Server.NotAfter.ToString('dd/MM/yyyy'))."
        Write-Host "PHẢI cài $caFile lên mọi máy/điện thoại dùng web (cài lại nếu trước đó đã cài bản cũ)." -ForegroundColor Yellow
    }
    else { Write-Host "Giữ chứng chỉ hiện có, hạn đến $($current.NotAfter.ToString('dd/MM/yyyy')). Các máy đã cài chứng chỉ gốc không cần cài lại." }

    Write-Host '== 6. Cấu hình web'
    $hosts = @($lan.IPAddress, $HostName, 'localhost', '127.0.0.1') | Select-Object -Unique
    Write-WebSettings -Path (Join-Path $app 'appsettings.Production.json') -ConnectionString $ConnectionString -AllowedHosts $hosts -Port $Port

    Write-Host '== 7. Tường lửa và mạng'
    Get-NetFirewallRule -Group $firewallGroup -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -DisplayName "QuanLyKhoKCN HTTPS $Port (mạng nội bộ)" -Group $firewallGroup -Direction Inbound -Action Allow `
        -Protocol TCP -LocalPort $Port -RemoteAddress LocalSubnet -Profile Private -Program (Get-Command dotnet.exe).Source | Out-Null
    Write-Host "Đã mở cổng TCP $Port cho máy cùng mạng con, chỉ khi mạng là Private."
    if (-not $KeepNetworkProfile -and $lan.NetworkCategory -ne 'Private') {
        Set-NetConnectionProfile -InterfaceIndex $lan.InterfaceIndex -NetworkCategory Private
        Write-Host "Đã đổi mạng '$($lan.NetworkName)' sang Private. Chỉ làm vậy với mạng tin cậy (văn phòng/kho), không làm với Wi-Fi quán cà phê."
    }
    if (-not $SkipPowerSettings) {
        Invoke-Native {
            & powercfg.exe /change standby-timeout-ac 0
            & powercfg.exe /change hibernate-timeout-ac 0
            & powercfg.exe /setacvalueindex SCHEME_CURRENT SUB_BUTTONS LIDACTION 0
            & powercfg.exe /setactive SCHEME_CURRENT
        }
        Write-Host 'Khi cắm sạc: không ngủ, không ngủ đông, gập màn hình không làm gì. Khi chạy pin: giữ nguyên.'
    }

    Write-Host '== 8. Tự chạy web khi đăng nhập Windows'
    $launcher = Join-Path $InstallRoot 'Start-QuanLyKhoKCN.ps1'
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' -WorkingDirectory $InstallRoot `
        -Argument "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$launcher`""
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable `
        -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal `
        -Description "Chạy web QuanLyKhoKCN (HTTPS cổng $Port) khi $user đăng nhập Windows." -Force | Out-Null
    Start-ScheduledTask -TaskName $TaskName

    $failure = Wait-WebReady -Url "https://localhost:$Port/Account/Login"
    if ($failure) { throw "Web chưa chạy được: $failure. Xem log trong $logs." }
    $failure = Wait-WebReady -Url "https://$($lan.IPAddress):$Port/Account/Login" -Seconds 20
    if ($failure) { throw "Web chạy trên máy này nhưng không mở được qua IP $($lan.IPAddress): $failure" }

    Write-Host ''
    Write-Host "XONG. Địa chỉ web: https://$($lan.IPAddress):$Port" -ForegroundColor Green
    Write-Host "Chứng chỉ gốc để cài trên các máy khác: $caFile"
    if ($lan.Dhcp) {
        Write-Host "IP $($lan.IPAddress) do router tự cấp và có thể đổi. Vào trang quản lý router ($($lan.Gateway)), mục DHCP/Address Reservation," -ForegroundColor Yellow
        Write-Host "giữ cố định IP $($lan.IPAddress) cho địa chỉ MAC $($lan.MacAddress). Nếu IP vẫn đổi, chạy lại script này rồi cài lại chứng chỉ trên các máy." -ForegroundColor Yellow
    }
    Write-Host "Khi cài lịch sao lưu, dùng -ContentRoot $app (ảnh và khóa của bản đang chạy nằm ở đó)."
}
finally {
    Stop-Transcript | Out-Null
}
