# Hàm dùng chung cho các script sao lưu/khôi phục. Chạy được trên Windows PowerShell 5.1, không cần cài thêm gì.
Set-StrictMode -Version Latest

function Assert-SafeName([string]$Name, [string]$What) {
    # Tên database được ghép vào câu lệnh SQL nên chỉ nhận chữ không dấu, số và gạch dưới.
    if ($Name -notmatch '^[A-Za-z0-9_]{1,100}$') { throw "$What không hợp lệ: chỉ dùng chữ không dấu, số và dấu gạch dưới." }
}

function Open-Sql([string]$Server, [string]$Database = 'master') {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $Server
    $builder['Initial Catalog'] = $Database
    $builder['Integrated Security'] = $true
    $builder['TrustServerCertificate'] = $true
    $builder['Connect Timeout'] = 15
    $builder['Application Name'] = 'QuanLyKhoKCN-SaoLuu'
    $connection = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
    $connection.Open()
    return $connection
}

function Invoke-Sql($Connection, [string]$Sql, [hashtable]$Parameters = @{}, [switch]$Rows, [switch]$Scalar) {
    $command = $Connection.CreateCommand()
    $command.CommandText = $Sql
    $command.CommandTimeout = 0   # Sao lưu/khôi phục có thể lâu khi dữ liệu lớn.
    foreach ($key in $Parameters.Keys) { [void]$command.Parameters.AddWithValue($key, $Parameters[$key]) }
    try {
        if ($Scalar) { return $command.ExecuteScalar() }
        if (-not $Rows) { [void]$command.ExecuteNonQuery(); return }
        $table = New-Object System.Data.DataTable
        $reader = $command.ExecuteReader()
        try { $table.Load($reader) } finally { $reader.Dispose() }
        return , $table
    }
    finally { $command.Dispose() }
}

function Get-TableCounts($Connection) {
    $table = Invoke-Sql $Connection @"
SELECT s.name + '.' + t.name AS TenBang, SUM(p.rows) AS SoDong
FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
GROUP BY s.name, t.name ORDER BY 1
"@ -Rows
    $counts = [ordered]@{}
    foreach ($row in $table.Rows) {
        # Đếm chính xác bằng COUNT_BIG thay cho số ước lượng.
        $name = [string]$row.TenBang
        $parts = $name.Split('.')
        $counts[$name] = [long](Invoke-Sql $Connection "SELECT COUNT_BIG(*) FROM [$($parts[0])].[$($parts[1])]" -Scalar)
    }
    return $counts
}

function Get-Sha256([string]$Path) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }

function Grant-SqlServiceAccess([string]$Folder, [string]$ServiceAccount) {
    # SQL Server ghi/đọc tệp .bak bằng tài khoản dịch vụ, không phải tài khoản người dùng.
    # Ổ FAT32/exFAT không có phân quyền nên không cần cấp.
    $fileSystem = (Get-Volume -DriveLetter ([IO.Path]::GetPathRoot($Folder).Substring(0, 1)) -ErrorAction SilentlyContinue).FileSystem
    if ($fileSystem -ne 'NTFS' -and $fileSystem -ne 'ReFS') { return }
    $output = & icacls.exe $Folder /grant "$($ServiceAccount):(OI)(CI)M" /Q 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Không cấp được quyền ghi cho $ServiceAccount vào $Folder. $output" }
}

function Write-Log([string]$LogFile, [string]$Message) {
    $line = '{0} {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Host $line
    if ($LogFile) {
        try { Add-Content -LiteralPath $LogFile -Value $line -Encoding UTF8 } catch { Write-Host "(Không ghi được log: $($_.Exception.Message))" }
    }
}

Export-ModuleMember -Function Assert-SafeName, Open-Sql, Invoke-Sql, Get-TableCounts, Get-Sha256, Grant-SqlServiceAccess, Write-Log
