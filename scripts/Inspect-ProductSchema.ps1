param([string]$EnvironmentName = 'Development')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$connectionString = $null
$source = $null
foreach ($name in @('appsettings.json', "appsettings.$EnvironmentName.json")) {
    $path = Join-Path $projectRoot $name
    if (Test-Path -LiteralPath $path) {
        $settings = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($settings.ConnectionStrings.DefaultConnection) { $connectionString = $settings.ConnectionStrings.DefaultConnection; $source = $name }
    }
}
if ($EnvironmentName -eq 'Development') {
    [xml]$project = Get-Content -LiteralPath (Join-Path $projectRoot 'QuanLyKhoKCN.csproj') -Raw
    $secretId = $project.Project.PropertyGroup.UserSecretsId | Where-Object { $_ } | Select-Object -First 1
    $secretPath = Join-Path $env:APPDATA "Microsoft\UserSecrets\$secretId\secrets.json"
    if (Test-Path -LiteralPath $secretPath) {
        $secrets = Get-Content -LiteralPath $secretPath -Raw -Encoding UTF8 | ConvertFrom-Json
        $secretConnection = $secrets.'ConnectionStrings:DefaultConnection'
        if (!$secretConnection) { $secretConnection = $secrets.ConnectionStrings.DefaultConnection }
        if ($secretConnection) { $connectionString = $secretConnection; $source = 'Development User Secrets' }
    }
}
if ($env:ConnectionStrings__DefaultConnection) { $connectionString = $env:ConnectionStrings__DefaultConnection; $source = 'Environment variable' }
if (!$connectionString) { throw 'No DefaultConnection configured.' }
$connection = New-Object System.Data.SqlClient.SqlConnection $connectionString
try {
    $connection.Open()
    function Read-Query([string]$sql) {
        $command = $connection.CreateCommand()
        $command.CommandText = $sql
        $command.CommandTimeout = 15
        $table = New-Object System.Data.DataTable
        $reader = $command.ExecuteReader()
        try { $table.Load($reader) } finally { $reader.Dispose(); $command.Dispose() }
        foreach ($row in $table.Rows) {
            $record = [ordered]@{}
            foreach ($column in $table.Columns) { $record[$column.ColumnName] = if ($row[$column] -is [DBNull]) { $null } else { $row[$column] } }
            [pscustomobject]$record
        }
    }
    $report = [ordered]@{
        ConfigurationSource = $source
        Environment = $EnvironmentName
        Target = @(Read-Query 'SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName;')
        Columns = @(Read-Query "SELECT c.name, t.name AS type, c.max_length, c.precision, c.scale, c.is_nullable, d.definition AS default_definition FROM sys.columns c JOIN sys.types t ON c.user_type_id=t.user_type_id LEFT JOIN sys.default_constraints d ON c.default_object_id=d.object_id WHERE c.object_id=OBJECT_ID(N'dbo.SanPham') ORDER BY c.column_id;")
        History = @(Read-Query 'SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;')
        Keys = @(Read-Query "SELECT OBJECT_NAME(k.parent_object_id) AS table_name,k.name AS key_name,k.type_desc FROM sys.key_constraints k WHERE k.parent_object_id IN (OBJECT_ID(N'dbo.Kho'),OBJECT_ID(N'dbo.ViTriKho'));")
        ForeignKeys = @(Read-Query "SELECT f.name,OBJECT_NAME(f.parent_object_id) AS source_table,OBJECT_NAME(f.referenced_object_id) AS target_table,f.delete_referential_action_desc FROM sys.foreign_keys f WHERE f.parent_object_id IN (OBJECT_ID(N'dbo.SanPham'),OBJECT_ID(N'dbo.ViTriKho'));")
        Counts = @(Read-Query 'SELECT (SELECT COUNT_BIG(*) FROM dbo.SanPham) AS Products,(SELECT COUNT_BIG(*) FROM dbo.Kho) AS Warehouses,(SELECT COUNT_BIG(*) FROM dbo.ViTriKho) AS Locations,(SELECT COUNT_BIG(*) FROM dbo.PhieuNhap) AS Receipts,(SELECT COUNT_BIG(*) FROM dbo.PhieuXuat) AS Issues,(SELECT COUNT_BIG(*) FROM dbo.TonKho) AS StockRows;')
    }
    try { $report.Backups = @(Read-Query "SELECT TOP (3) b.backup_finish_date,b.type,b.is_copy_only,b.has_backup_checksums,m.physical_device_name FROM msdb.dbo.backupset b JOIN msdb.dbo.backupmediafamily m ON b.media_set_id=m.media_set_id WHERE b.database_name=DB_NAME() AND b.type='D' ORDER BY b.backup_finish_date DESC;") }
    catch { $report.BackupStatus = 'Cannot read backup history; backup must be confirmed separately.' }
    $expected = @('Barcode','DiemDatHangLai','HangSanXuat','KhoMacDinhId','MoTa','ModelNhaSanXuat','QuyCach','TenTepAnh','TheoDoiHanSuDung','TheoDoiLo','TheoDoiSerial','TonKhoToiDa','ViTriMacDinhId')
    $report.MissingMetadataColumns = @($expected | Where-Object { $_ -notin $report.Columns.name })
    $report | ConvertTo-Json -Depth 6
} finally { $connection.Dispose() }
