<#
.SYNOPSIS
Khôi phục một bản sao lưu do Backup-QuanLyKhoKCN.ps1 tạo.

.DESCRIPTION
Mặc định KHÔNG đụng tới database và App_Data đang dùng:
  - database được khôi phục thành database mới (-TargetDatabase, mặc định QuanLyKhoKCN_KhoiPhuc_<ngày giờ>);
  - App_Data được giải nén vào thư mục mới bên cạnh App_Data.
Chỉ khi có -ReplaceLive và gõ đúng câu xác nhận, script mới ghi đè database đang dùng. Trước khi ghi đè, script
sao lưu bản hiện tại và đổi tên App_Data hiện tại để có thể quay lại.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$BackupFolder,
    [Parameter(Mandatory)] [string]$ContentRoot,
    [string]$Server = '.\SQLEXPRESS',
    [string]$TargetDatabase,
    [switch]$ReplaceLive
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'SaoLuuChung.psm1') -Force
$stamp = (Get-Date).ToString('yyyyMMdd-HHmmss')

# 1. Kiểm tra bản sao lưu trước khi làm gì.
$manifestPath = Join-Path $BackupFolder 'manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "Không thấy manifest.json trong $BackupFolder. Đây không phải thư mục sao lưu hợp lệ." }
$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$live = [string]$manifest.database
Assert-SafeName $live 'Tên database trong manifest'
foreach ($file in $manifest.files) {
    $path = Join-Path $BackupFolder $file.name
    if (-not (Test-Path -LiteralPath $path) -or (Get-Sha256 $path) -ne $file.sha256) { throw "Tệp $($file.name) bị thiếu hoặc đã thay đổi (SHA256 không khớp). Không khôi phục." }
}
Write-Host "Bản sao lưu $($manifest.createdAt): các tệp nguyên vẹn."

if ($ReplaceLive) { $TargetDatabase = $live }
elseif (-not $TargetDatabase) { $TargetDatabase = "${live}_KhoiPhuc_" + $stamp.Replace('-', '_') }
Assert-SafeName $TargetDatabase 'Tên database đích'
if (-not $ReplaceLive -and $TargetDatabase -eq $live) { throw "Muốn ghi đè database đang dùng thì phải thêm -ReplaceLive." }

$master = Open-Sql $Server
try {
    $exists = Invoke-Sql $master 'SELECT COUNT(*) FROM sys.databases WHERE name = @name' @{ '@name' = $TargetDatabase } -Scalar
    if ($exists -and -not $ReplaceLive) { throw "Database $TargetDatabase đã tồn tại. Hãy chọn tên khác." }
    $bak = Join-Path $BackupFolder "$live.bak"
    $appData = Join-Path $ContentRoot 'App_Data'

    if ($ReplaceLive) {
        Write-Warning "Bạn sắp GHI ĐÈ database $live và thư mục App_Data đang dùng bằng bản sao lưu $($manifest.createdAt)."
        Write-Warning 'Hãy tắt web trước. Mọi dữ liệu nhập sau thời điểm sao lưu sẽ mất khỏi database đang dùng (vẫn còn trong bản sao lưu an toàn).'
        if ((Read-Host 'Gõ chính xác KHOI PHUC để tiếp tục') -cne 'KHOI PHUC') { throw 'Đã hủy. Không thay đổi gì.' }
        $safety = Join-Path (Split-Path $BackupFolder -Parent) "truoc-khoi-phuc-$stamp"
        New-Item -ItemType Directory -Force -Path $safety | Out-Null
        $service = [string](Invoke-Sql $master "SELECT TOP 1 service_account FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server (%'" -Scalar)
        Grant-SqlServiceAccess $safety $service
        Invoke-Sql $master "BACKUP DATABASE [$live] TO DISK = @file WITH COPY_ONLY, CHECKSUM, INIT, FORMAT" @{ '@file' = (Join-Path $safety "$live.bak") }
        Write-Host "Đã sao lưu an toàn bản hiện tại vào $safety"
        Invoke-Sql $master "ALTER DATABASE [$live] SET SINGLE_USER WITH ROLLBACK IMMEDIATE"
        try { Invoke-Sql $master "RESTORE DATABASE [$live] FROM DISK = @file WITH CHECKSUM, REPLACE, RECOVERY" @{ '@file' = $bak } }
        finally { Invoke-Sql $master "IF DB_ID(@name) IS NOT NULL ALTER DATABASE [$live] SET MULTI_USER" @{ '@name' = $live } }
        if (Test-Path -LiteralPath $appData) { Rename-Item -LiteralPath $appData -NewName "App_Data.truoc-khoi-phuc-$stamp" }
        Expand-Archive -LiteralPath (Join-Path $BackupFolder 'App_Data.zip') -DestinationPath $appData
        Write-Host "Đã khôi phục database $live và App_Data. App_Data cũ đổi tên thành App_Data.truoc-khoi-phuc-$stamp."
    }
    else {
        $dataPath = [string](Invoke-Sql $master "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))" -Scalar)
        $files = Invoke-Sql $master 'RESTORE FILELISTONLY FROM DISK = @file' @{ '@file' = $bak } -Rows
        $moves = @(); $parameters = @{ '@file' = $bak }; $index = 0
        foreach ($file in $files.Rows) {
            $extension = if ($file.Type -eq 'L') { '_log.ldf' } else { "_$index.mdf" }
            $parameters["@logical$index"] = [string]$file.LogicalName
            $parameters["@physical$index"] = Join-Path $dataPath ($TargetDatabase + $extension)
            $moves += "MOVE @logical$index TO @physical$index"
            $index++
        }
        Invoke-Sql $master ("RESTORE DATABASE [$TargetDatabase] FROM DISK = @file WITH CHECKSUM, RECOVERY, " + ($moves -join ', ')) $parameters
        $target = Join-Path $ContentRoot "App_Data.khoi-phuc-$stamp"
        Expand-Archive -LiteralPath (Join-Path $BackupFolder 'App_Data.zip') -DestinationPath $target
        Write-Host "Đã khôi phục vào database MỚI $TargetDatabase và thư mục $target."
        Write-Host 'Database và App_Data đang dùng không thay đổi. Hãy kiểm tra dữ liệu rồi xóa bản khôi phục khi không cần nữa.'
    }
}
finally { $master.Dispose() }
