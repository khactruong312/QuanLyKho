<#
.SYNOPSIS
Cho web QuanLyKhoKCN đang chạy (C:\QuanLyKhoKCN) dùng tài khoản SQL riêng, ít quyền, thay cho tài khoản Windows quản trị SQL.

.DESCRIPTION
 1. Nếu SQL Server chỉ cho đăng nhập bằng Windows: bật thêm đăng nhập bằng tài khoản SQL (Mixed Mode) và khởi động lại
    dịch vụ SQL Server (cần "Run as administrator"; web mất kết nối vài giây). Tài khoản 'sa' vẫn bị tắt.
 2. Tạo (hoặc đổi mật khẩu) tài khoản SQL QuanLyKhoKCN_Web với mật khẩu ngẫu nhiên dài, không ai cần nhớ.
 3. Cấp quyền theo scripts\sql\QuyenTaiKhoanWeb.sql: chỉ đọc/ghi dữ liệu database QuanLyKhoKCN; không sửa/xóa lịch sử kho
    và nhật ký hoạt động; không đổi cấu trúc database; không đọc database khác.
 4. Thử đăng nhập bằng tài khoản mới và thử các việc bị cấm.
 5. Ghi chuỗi kết nối mới vào C:\QuanLyKhoKCN\app\appsettings.Production.json (giữ bản cũ để quay lại),
    khởi động lại web và kiểm tra. Nếu web không chạy được, tự quay lại cấu hình cũ.
Mật khẩu chỉ nằm trong appsettings.Production.json (thư mục chỉ quản trị, SYSTEM và tài khoản chạy web đọc được); không in ra màn hình.
Chạy lại script để đổi mật khẩu. -Rollback: quay lại dùng tài khoản Windows và tắt tài khoản SQL của web.
#>
[CmdletBinding()]
param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'QuanLyKhoKCN',
    [string]$Login = 'QuanLyKhoKCN_Web',
    [string]$InstallRoot = 'C:\QuanLyKhoKCN',
    [string]$TaskName = 'QuanLyKhoKCN - Web',
    [int]$Port = 0,
    [switch]$Rollback
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\backup\SaoLuuChung.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '..\lan\LanChung.psm1') -Force
Assert-SafeName $Database 'Tên database'
Assert-SafeName $Login 'Tên tài khoản SQL'
$settingsFile = Join-Path $InstallRoot 'app\appsettings.Production.json'
$previousFile = "$settingsFile.truoc-tai-khoan-sql"
if (-not (Test-Path -LiteralPath $settingsFile)) { throw "Không thấy $settingsFile. Hãy cài web bằng scripts\lan\Install-LanHosting.ps1 trước." }

function Read-Settings { Get-Content -LiteralPath $settingsFile -Raw -Encoding UTF8 | ConvertFrom-Json }
function Save-Settings($settings) { [IO.File]::WriteAllText($settingsFile, ($settings | ConvertTo-Json -Depth 10), [Text.UTF8Encoding]::new($false)) }
function Get-WebPort {
    if ($Port -gt 0) { return $Port }
    $url = (Read-Settings).Kestrel.Endpoints.Https.Url
    if ($url -match ':(\d+)/?$') { return [int]$Matches[1] }
    throw 'Không đọc được cổng web từ appsettings.Production.json; truyền -Port.'
}
function Restart-Web {
    Stop-QuanLyKhoWeb -InstallRoot $InstallRoot -TaskName $TaskName
    Start-ScheduledTask -TaskName $TaskName
    Wait-WebReady -Url "https://localhost:$(Get-WebPort)/Account/Login"
}
function Test-WebDatabase {
    # Web tự kiểm tra kết nối bằng đúng cấu hình đang dùng (không in chuỗi kết nối).
    $saved = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    Push-Location (Join-Path $InstallRoot 'app')
    try {
        $env:ASPNETCORE_ENVIRONMENT = 'Production'
        $output = & dotnet QuanLyKhoKCN.dll --check-database 2>&1
        return @{ Ok = ($LASTEXITCODE -eq 0); Output = ($output | Out-String).Trim() }
    }
    finally { Pop-Location; $ErrorActionPreference = $saved }
}

if ($Rollback) {
    if (-not (Test-Path -LiteralPath $previousFile)) { throw "Không có bản cấu hình cũ $previousFile để quay lại." }
    Copy-Item -LiteralPath $previousFile -Destination $settingsFile -Force
    $failure = Restart-Web
    if ($failure) { throw "Đã trả cấu hình cũ nhưng web chưa chạy: $failure" }
    $master = Open-Sql $Server
    try { Invoke-Sql $master "IF SUSER_ID(N'$Login') IS NOT NULL ALTER LOGIN [$Login] DISABLE;" }
    finally { $master.Dispose() }
    Write-Host "Đã quay lại dùng tài khoản Windows; tài khoản SQL $Login đã bị tắt. Đăng nhập bằng tài khoản SQL (Mixed Mode) vẫn bật."
    return
}

$master = Open-Sql $Server
try {
    if ((Invoke-Sql $master "SELECT IS_SRVROLEMEMBER('sysadmin')" -Scalar) -ne 1) { throw 'Tài khoản Windows đang dùng không phải quản trị SQL Server.' }
    Write-Host '== 1. Chế độ đăng nhập SQL Server'
    if ((Invoke-Sql $master "SELECT CAST(SERVERPROPERTY('IsIntegratedSecurityOnly') AS int)" -Scalar) -eq 1) {
        $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
        if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
            throw 'Cần bật đăng nhập bằng tài khoản SQL và khởi động lại SQL Server: mở PowerShell bằng "Run as administrator" rồi chạy lại.'
        }
        Invoke-Sql $master "EXEC master.dbo.xp_instance_regwrite N'HKEY_LOCAL_MACHINE', N'Software\Microsoft\MSSQLServer\MSSQLServer', N'LoginMode', REG_DWORD, 2;"
        $master.Dispose()
        $instance = if ($Server -match '\\(.+)$') { $Matches[1] } else { 'MSSQLSERVER' }
        $service = if ($instance -eq 'MSSQLSERVER') { 'MSSQLSERVER' } else { "MSSQL`$$instance" }
        Write-Host "Khởi động lại dịch vụ $service..."
        Restart-Service -Name $service -Force
        $deadline = (Get-Date).AddSeconds(60)
        while ($true) {
            try { $master = Open-Sql $Server; break }
            catch { if ((Get-Date) -gt $deadline) { throw 'SQL Server không chạy lại sau 60 giây.' }; Start-Sleep -Seconds 2 }
        }
        if ((Invoke-Sql $master "SELECT CAST(SERVERPROPERTY('IsIntegratedSecurityOnly') AS int)" -Scalar) -ne 0) { throw 'Chưa bật được đăng nhập bằng tài khoản SQL.' }
        Write-Host 'Đã bật đăng nhập bằng tài khoản SQL (Mixed Mode).'
    }
    else { Write-Host 'Đã bật sẵn đăng nhập bằng tài khoản SQL.' }
    $sa = Invoke-Sql $master "SELECT is_disabled FROM sys.server_principals WHERE sid = 0x01" -Scalar
    if ($sa -ne $true) { Write-Warning "Tài khoản 'sa' đang BẬT. Nên tắt: ALTER LOGIN [sa] DISABLE;" }

    Write-Host "== 2. Tài khoản SQL $Login"
    # Mật khẩu ngẫu nhiên 40 ký tự chữ/số (không có ký tự đặc biệt để không phá chuỗi kết nối); không in ra.
    $chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] 40
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $password = 'Qk7' + (-join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] }))
    $exists = (Invoke-Sql $master "SELECT COUNT(*) FROM sys.server_principals WHERE name = @login" @{ '@login' = $Login } -Scalar) -gt 0
    $verb = if ($exists) { 'ALTER' } else { 'CREATE' }
    Invoke-Sql $master "$verb LOGIN [$Login] WITH PASSWORD = N'$password', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = [$Database];"
    Invoke-Sql $master "ALTER LOGIN [$Login] ENABLE;"
    $roles = Invoke-Sql $master "SELECT r.name FROM sys.server_role_members m JOIN sys.server_principals r ON r.principal_id = m.role_principal_id JOIN sys.server_principals p ON p.principal_id = m.member_principal_id WHERE p.name = @login" @{ '@login' = $Login } -Rows
    if ($roles.Rows.Count -gt 0) { throw "Tài khoản $Login đang thuộc nhóm quyền máy chủ ($(@($roles.Rows | ForEach-Object name) -join ', ')); hãy gỡ trước." }
    Write-Host $(if ($exists) { 'Đã đổi mật khẩu tài khoản có sẵn.' } else { 'Đã tạo tài khoản.' })

    Write-Host '== 3. Quyền trong database'
    $db = Open-Sql $Server $Database
    try {
        $sql = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'QuyenTaiKhoanWeb.sql')).Replace('{{USER}}', $Login).Replace('{{LOGIN}}', $Login)
        Invoke-Sql $db $sql
        # Database khôi phục từ máy khác có thể có user cùng tên nhưng không gắn với tài khoản này.
        Invoke-Sql $db "ALTER USER [$Login] WITH LOGIN = [$Login];"
    }
    finally { $db.Dispose() }
}
finally { if ($master) { $master.Dispose() } }

Write-Host '== 4. Thử tài khoản mới'
$old = (Read-Settings).ConnectionStrings.DefaultConnection
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder $old
$builder['Integrated Security'] = $false
$builder['User ID'] = $Login
$builder['Password'] = $password
$builder['Initial Catalog'] = $Database
$webConnection = $builder.ConnectionString
$probe = New-Object System.Data.SqlClient.SqlConnection $webConnection
$probe.Open()
try {
    $checks = Invoke-Sql $probe "SELECT IS_SRVROLEMEMBER('sysadmin') AS sa, IS_MEMBER('db_owner') AS owner, IS_MEMBER('db_ddladmin') AS ddl, (SELECT COUNT(*) FROM dbo.AspNetUsers) AS users" -Rows
    $row = $checks.Rows[0]
    if ($row.sa -ne 0 -or $row.owner -ne 0 -or $row.ddl -ne 0) { throw 'Tài khoản SQL của web có quyền quản trị; dừng lại.' }
    $forbidden = @(
        'DELETE FROM dbo.NhatKyHoatDong WHERE 1 = 0;',
        'UPDATE dbo.NhatKyHoatDong SET ThongDiep = ThongDiep WHERE 1 = 0;',
        'DELETE FROM dbo.LichSuKho WHERE 1 = 0;',
        'UPDATE dbo.LichSuKho SET LyDo = LyDo WHERE 1 = 0;',
        'CREATE TABLE dbo.QLK_KhongDuocTao (Id int);',
        'ALTER TABLE dbo.TonKho ADD QLK_KhongDuocThem int NULL;',
        'TRUNCATE TABLE dbo.NhatKyHoatDong;',
        'EXEC sys.xp_cmdshell ''whoami'';'
    )
    foreach ($sql in $forbidden) {
        $allowed = $true
        try { Invoke-Sql $probe "BEGIN TRANSACTION; $sql ROLLBACK;" } catch { $allowed = $false }
        if ($allowed) { throw "Tài khoản SQL của web làm được việc bị cấm: $sql" }
    }
    Write-Host "Đăng nhập được, đọc được dữ liệu ($($row.users) tài khoản web). Không sửa/xóa được lịch sử kho và nhật ký, không đổi được cấu trúc, không có quyền quản trị."
}
finally { $probe.Dispose() }

Write-Host '== 5. Chuyển web sang tài khoản mới'
if (-not (Test-Path -LiteralPath $previousFile)) { Copy-Item -LiteralPath $settingsFile -Destination $previousFile }
$backupCurrent = Get-Content -LiteralPath $settingsFile -Raw -Encoding UTF8
$settings = Read-Settings
$settings.ConnectionStrings.DefaultConnection = $webConnection
Save-Settings $settings
$check = Test-WebDatabase
$failure = if ($check.Ok) { Restart-Web } else { "kiểm tra kết nối thất bại: $($check.Output)" }
if ($failure) {
    [IO.File]::WriteAllText($settingsFile, $backupCurrent, [Text.UTF8Encoding]::new($false))
    $again = Restart-Web
    throw "Web không chạy được bằng tài khoản mới ($failure). Đã trả lại cấu hình trước đó$(if ($again) { ", nhưng web vẫn lỗi: $again" } else { '; web chạy như cũ.' })"
}
Write-Host ''
Write-Host "XONG. Web đang dùng tài khoản SQL $Login (ít quyền)." -ForegroundColor Green
Write-Host "Cấu hình cũ lưu ở $previousFile. Quay lại: chạy script này với -Rollback."
Write-Host 'Cập nhật cấu trúc database (migration) vẫn phải chạy bằng tài khoản quản trị, không bằng tài khoản của web.'
