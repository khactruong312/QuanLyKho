<#
.SYNOPSIS
Sao lưu database và thư mục App_Data (ảnh sản phẩm) ra thư mục sao lưu, khôi phục thử rồi mới coi là thành công.

.DESCRIPTION
Mỗi lần chạy tạo một thư mục yyyyMMdd-HHmmss trong -Destination, gồm:
  QuanLyKhoKCN.bak  bản sao lưu database (có CHECKSUM)
  App_Data.zip      thư mục App_Data, trừ log và tệp trạng thái
  manifest.json     kích thước, SHA256, số dòng từng bảng, kết quả kiểm tra
Bản sao lưu chỉ được giữ lại khi: VERIFYONLY đạt, khôi phục thử vào database tạm đạt, DBCC CHECKDB không lỗi,
tệp zip mở được và SHA256 khớp. Sau đó xóa bản cũ: giữ -KeepDaily bản mới nhất và bản đầu tiên của -KeepMonthly tháng gần nhất.
Kết quả được ghi vào App_Data\backup-status.json để trang Tổng quan cảnh báo khi sao lưu lỗi hoặc quá hạn.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Destination,
    [Parameter(Mandatory)] [string]$ContentRoot,
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'QuanLyKhoKCN',
    [ValidateRange(1, 365)] [int]$KeepDaily = 14,
    [ValidateRange(0, 120)] [int]$KeepMonthly = 12
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'SaoLuuChung.psm1') -Force
Assert-SafeName $Database 'Tên database'

$started = Get-Date
$stamp = $started.ToString('yyyyMMdd-HHmmss')
$statusFile = Join-Path $ContentRoot 'App_Data\backup-status.json'
$logFile = $null
$workFolder = $null
$testDatabase = $null
$master = $null
$result = [ordered]@{ ok = $false; lastAttempt = $started.ToString('o'); lastSuccess = $null; folder = $null; message = $null; warnings = @() }

# Giữ mốc thành công gần nhất khi lần này lỗi, để trang Tổng quan biết đã bao lâu chưa sao lưu được.
if (Test-Path -LiteralPath $statusFile) {
    try { $result.lastSuccess = (Get-Content -LiteralPath $statusFile -Raw -Encoding UTF8 | ConvertFrom-Json).lastSuccess } catch { }
}

# Không cho hai lần sao lưu chạy cùng lúc.
$mutex = New-Object System.Threading.Mutex($false, 'Local\QuanLyKhoKCN-SaoLuu')
if (-not $mutex.WaitOne(0)) { Write-Host 'Đang có một lần sao lưu khác chạy. Bỏ qua lần này.'; exit 2 }
try {
    if (-not (Test-Path -LiteralPath (Join-Path $ContentRoot 'App_Data'))) { throw "Không thấy thư mục App_Data trong $ContentRoot." }
    $root = [IO.Path]::GetPathRoot([IO.Path]::GetFullPath($Destination))
    if (-not (Test-Path -LiteralPath $root)) { throw "Không thấy ổ $root. Hãy cắm ổ sao lưu rồi chạy lại." }
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    $logFolder = Join-Path $Destination 'logs'
    New-Item -ItemType Directory -Force -Path $logFolder | Out-Null
    $logFile = Join-Path $logFolder ('sao-luu-{0}.log' -f $started.ToString('yyyyMM'))
    Write-Log $logFile "=== Bắt đầu sao lưu $Database vào $Destination"

    $master = Open-Sql $Server
    if (-not (Invoke-Sql $master 'SELECT COUNT(*) FROM sys.databases WHERE name = @name' @{ '@name' = $Database } -Scalar)) { throw "Không có database $Database." }
    $service = [string](Invoke-Sql $master "SELECT TOP 1 service_account FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server (%'" -Scalar)
    $dataPath = [string](Invoke-Sql $master "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))" -Scalar)
    $sizeBytes = [long](Invoke-Sql $master 'SELECT SUM(CAST(size AS bigint)) * 8192 FROM sys.master_files WHERE database_id = DB_ID(@name)' @{ '@name' = $Database } -Scalar)

    # Cần chỗ cho bản mới; bản cũ chỉ bị xóa sau khi bản mới đạt.
    $free = (Get-PSDrive -Name $root.Substring(0, 1)).Free
    $appDataBytes = (Get-ChildItem -LiteralPath (Join-Path $ContentRoot 'App_Data') -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
    if ($free -lt 2 * ($sizeBytes + [long]$appDataBytes) + 200MB) { throw ('Ổ sao lưu còn {0:N0} MB, không đủ chỗ.' -f ($free / 1MB)) }

    $workFolder = Join-Path $Destination "$stamp.dang-tao"
    New-Item -ItemType Directory -Force -Path $workFolder | Out-Null
    Grant-SqlServiceAccess $workFolder $service
    $bak = Join-Path $workFolder "$Database.bak"

    # 1. Sao lưu. Đếm số dòng ngay trước để so với bản khôi phục thử.
    $live = Open-Sql $Server $Database
    try { $before = Get-TableCounts $live } finally { $live.Dispose() }
    Write-Log $logFile 'Đang sao lưu database...'
    Invoke-Sql $master "BACKUP DATABASE [$Database] TO DISK = @file WITH COPY_ONLY, CHECKSUM, INIT, FORMAT, NAME = @label" @{ '@file' = $bak; '@label' = "QuanLyKhoKCN tu dong $stamp" }
    Invoke-Sql $master 'RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM' @{ '@file' = $bak }

    # 2. Khôi phục thử vào database tạm và kiểm tra.
    $testDatabase = 'QuanLyKhoKCN_KiemTraSaoLuu_' + [guid]::NewGuid().ToString('N')
    $files = Invoke-Sql $master 'RESTORE FILELISTONLY FROM DISK = @file' @{ '@file' = $bak } -Rows
    $moves = @(); $parameters = @{ '@file' = $bak }; $index = 0
    foreach ($file in $files.Rows) {
        $extension = if ($file.Type -eq 'L') { '_log.ldf' } else { "_$index.mdf" }
        $parameters["@logical$index"] = [string]$file.LogicalName
        $parameters["@physical$index"] = Join-Path $dataPath ($testDatabase + $extension)
        $moves += "MOVE @logical$index TO @physical$index"
        $index++
    }
    Write-Log $logFile 'Đang khôi phục thử vào database tạm...'
    Invoke-Sql $master ("RESTORE DATABASE [$testDatabase] FROM DISK = @file WITH CHECKSUM, RECOVERY, " + ($moves -join ', ')) $parameters
    $test = Open-Sql $Server $testDatabase
    try {
        Invoke-Sql $test 'DBCC CHECKDB WITH NO_INFOMSGS, ALL_ERRORMSGS'
        $after = Get-TableCounts $test
    }
    finally { $test.Dispose() }
    if ($after.Count -ne $before.Count) { throw "Bản khôi phục thử có $($after.Count) bảng, database đang dùng có $($before.Count) bảng." }
    foreach ($name in $before.Keys) {
        # Có người thao tác trong lúc sao lưu thì số dòng có thể lệch; chỉ cảnh báo.
        if ($after[$name] -ne $before[$name]) { $result.warnings += "Bảng $name khác số dòng ($($before[$name]) trước khi sao lưu, $($after[$name]) trong bản sao lưu): có thể có người thao tác lúc sao lưu." }
    }

    # 3. App_Data (ảnh sản phẩm...). Bỏ log và tệp trạng thái của chính script này.
    Write-Log $logFile 'Đang nén App_Data...'
    $zip = Join-Path $workFolder 'App_Data.zip'
    $appData = Join-Path $ContentRoot 'App_Data'
    $sources = @(Get-ChildItem -LiteralPath $appData -Force | Where-Object { $_.Name -ne 'backup-status.json' -and $_.Extension -ne '.log' })
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    $sourceCount = 0
    try {
        foreach ($item in $sources) {
            $children = if ($item.PSIsContainer) { @(Get-ChildItem -LiteralPath $item.FullName -Recurse -File -Force) } else { @($item) }
            foreach ($child in $children) {
                $relative = $child.FullName.Substring($appData.Length).TrimStart('\').Replace('\', '/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $child.FullName, $relative, 'Optimal')
                $sourceCount++
            }
        }
    }
    finally { $archive.Dispose() }
    $check = [IO.Compression.ZipFile]::OpenRead($zip)
    try { $zipCount = @($check.Entries | Where-Object { $_.Name }).Count } finally { $check.Dispose() }
    if ($zipCount -ne $sourceCount) { throw "Tệp zip có $zipCount tệp, App_Data có $sourceCount tệp." }

    # 4. Ghi manifest, đổi tên thư mục khi mọi bước đã đạt.
    $manifest = [ordered]@{
        version = 1; createdAt = $started.ToString('o'); server = $Server; database = $Database
        files = @(foreach ($path in @($bak, $zip)) { [ordered]@{ name = Split-Path $path -Leaf; size = (Get-Item -LiteralPath $path).Length; sha256 = Get-Sha256 $path } })
        appDataFiles = $sourceCount; rowCounts = $after; restoreTest = 'Khôi phục thử và DBCC CHECKDB đạt'; warnings = $result.warnings
    }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $workFolder 'manifest.json') -Encoding UTF8
    $final = Join-Path $Destination $stamp
    Rename-Item -LiteralPath $workFolder -NewName $stamp
    $workFolder = $null

    # 5. Xóa bản cũ. Chỉ xóa thư mục đúng mẫu tên và có manifest (do script này tạo).
    $kept = @(Get-ChildItem -LiteralPath $Destination -Directory | Where-Object { $_.Name -match '^\d{8}-\d{6}$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'manifest.json')) } | Sort-Object Name -Descending)
    $keep = @{}
    $kept | Select-Object -First $KeepDaily | ForEach-Object { $keep[$_.Name] = $true }
    $kept | Group-Object { $_.Name.Substring(0, 6) } | Sort-Object Name -Descending | Select-Object -First $KeepMonthly |
        ForEach-Object { $keep[($_.Group | Sort-Object Name | Select-Object -First 1).Name] = $true }
    foreach ($old in $kept | Where-Object { -not $keep[$_.Name] }) {
        Remove-Item -LiteralPath $old.FullName -Recurse -Force
        Write-Log $logFile "Đã xóa bản cũ $($old.Name)"
    }
    # Thư mục dở dang từ lần chạy bị ngắt trước đó.
    Get-ChildItem -LiteralPath $Destination -Directory -Filter '*.dang-tao' | Where-Object { $_.CreationTime -lt (Get-Date).AddDays(-1) } | Remove-Item -Recurse -Force

    $result.ok = $true
    $result.lastSuccess = (Get-Date).ToString('o')
    $result.folder = $final
    $result.message = 'Sao lưu và khôi phục thử thành công.'
    Write-Log $logFile ('Thành công: {0} ({1:N1} MB), giữ {2} bản. {3} cảnh báo.' -f $final, ((Get-Item -LiteralPath (Join-Path $final "$Database.bak")).Length / 1MB), $keep.Count, @($result.warnings).Count)
    foreach ($warning in $result.warnings) { Write-Log $logFile "Cảnh báo: $warning" }
    $exitCode = 0
}
catch {
    $result.message = $_.Exception.Message
    Write-Log $logFile "LỖI: $($result.message)"
    $exitCode = 1
}
finally {
    if ($testDatabase -and $master) {
        try {
            $exists = Invoke-Sql $master 'SELECT COUNT(*) FROM sys.databases WHERE name = @name' @{ '@name' = $testDatabase } -Scalar
            if ($exists) { Invoke-Sql $master "ALTER DATABASE [$testDatabase] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$testDatabase];" }
        }
        catch { Write-Log $logFile "Không xóa được database kiểm tra $testDatabase. Hãy xóa thủ công. $($_.Exception.Message)" }
    }
    if ($master) { $master.Dispose() }
    if ($workFolder -and (Test-Path -LiteralPath $workFolder)) { Remove-Item -LiteralPath $workFolder -Recurse -Force -ErrorAction SilentlyContinue }
    try { $result | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $statusFile -Encoding UTF8 } catch { Write-Log $logFile "Không ghi được tệp trạng thái: $($_.Exception.Message)" }
    $mutex.ReleaseMutex(); $mutex.Dispose()
}
exit $exitCode
