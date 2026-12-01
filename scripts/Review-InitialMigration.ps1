param(
    [string]$SqlPath = (Join-Path $PSScriptRoot '..\Data\Sql\InitialWarehouseSchema.sql')
)

$ErrorActionPreference = 'Stop'
$sqlText = Get-Content -LiteralPath $SqlPath -Raw -Encoding UTF8
$tables = @([regex]::Matches($sqlText, 'CREATE TABLE \[([^\]]+)\]') | ForEach-Object { $_.Groups[1].Value })
$checkCount = [regex]::Matches($sqlText, 'CHECK \(').Count
$foreignKeyCount = [regex]::Matches($sqlText, 'FOREIGN KEY').Count
$versionCount = [regex]::Matches($sqlText, '\[RowVersion\] rowversion').Count

if ($tables.Count -ne 26 -or @($tables | Select-Object -Unique).Count -ne 26) {
    throw 'SQL ban đầu phải tạo 18 bảng nghiệp vụ, 7 bảng Identity và 1 bảng migration history.'
}
if ($sqlText -match '(?im)^\s*(DROP\s|TRUNCATE\s|DELETE\s|UPDATE\s|ALTER\s+TABLE)') {
    throw 'Có thao tác ngoài phạm vi tạo schema ban đầu. Cần rà soát thủ công.'
}
if ($sqlText -match 'nvarchar\(450\)|Discriminator|\[\w+Id[12]\]') {
    throw 'Cần kiểm tra độ dài khóa, bảng kế thừa hoặc shadow FK ngoài ý muốn.'
}
if ($versionCount -ne 16) { throw 'Phải có rowversion trên 16 bảng nghiệp vụ có thể cập nhật.' }
if ($sqlText -notmatch 'BEGIN TRANSACTION' -or $sqlText -notmatch 'COMMIT;' -or $sqlText -notmatch 'IF NOT EXISTS') {
    throw 'Thiếu transaction hoặc điều kiện idempotent.'
}
Write-Output ('PASS SQL review: {0} tables, {1} foreign keys, {2} CHECK constraints, {3} rowversion columns.' -f $tables.Count, $foreignKeyCount, $checkCount, $versionCount)
Write-Output 'PASS Không có thao tác xóa/sửa dữ liệu, cột kế thừa hoặc shadow FK ngoài ý muốn.'
$tables | ForEach-Object { Write-Output ('  ' + $_) }
Get-FileHash -LiteralPath $SqlPath -Algorithm SHA256 | Format-List
