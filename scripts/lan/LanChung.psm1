# Hàm dùng chung cho các script chạy web QuanLyKhoKCN trong mạng nội bộ. Chạy bằng Windows PowerShell 5.1.

$script:ServerSubject = 'CN=QuanLyKhoKCN-Web-LAN'
$script:CaSubjectPrefix = 'CN=QuanLyKhoKCN Goc Noi Bo'

function Get-LanServerSubject { $script:ServerSubject }
function Get-LanCaSubjectPrefix { $script:CaSubjectPrefix }

function Get-LanAddress {
    <# Kết nối mạng đang dùng (có gateway): IPv4, card mạng, địa chỉ MAC, loại mạng Public/Private. #>
    $configs = @(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' -and $_.IPv4Address })
    if ($configs.Count -eq 0) { throw 'Không thấy kết nối mạng nào đang hoạt động. Hãy kết nối Wi-Fi hoặc dây mạng rồi chạy lại.' }
    $config = $configs | Sort-Object { $_.IPv4DefaultGateway[0].RouteMetric + $_.NetIPv4Interface.InterfaceMetric } | Select-Object -First 1
    if ($configs.Count -gt 1) { Write-Warning "Máy có $($configs.Count) kết nối mạng; dùng '$($config.InterfaceAlias)'. Chỉ định -IpAddress nếu cần IP khác." }
    $address = @($config.IPv4Address | Where-Object { $_.IPAddress -notlike '169.254.*' })[0]
    if (-not $address) { throw "Kết nối '$($config.InterfaceAlias)' chưa có địa chỉ IPv4 hợp lệ." }
    [pscustomobject]@{
        InterfaceAlias  = $config.InterfaceAlias
        InterfaceIndex  = $config.InterfaceIndex
        IPAddress       = $address.IPAddress
        PrefixLength    = $address.PrefixLength
        Dhcp            = ([string]$address.PrefixOrigin -eq 'Dhcp')
        Gateway         = $config.IPv4DefaultGateway[0].NextHop
        MacAddress      = $config.NetAdapter.MacAddress
        NetworkName     = $config.NetProfile.Name
        NetworkCategory = [string]$config.NetProfile.NetworkCategory
    }
}

function Get-SubjectAltNames {
    <# Đọc DNS và IP trong phần mở rộng SubjectAltName (đọc ASN.1 trực tiếp, không phụ thuộc ngôn ngữ Windows). #>
    param([Parameter(Mandatory)][Security.Cryptography.X509Certificates.X509Certificate2]$Certificate)
    $result = [pscustomobject]@{ Dns = @(); IP = @() }
    $extension = $Certificate.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.17' } | Select-Object -First 1
    if (-not $extension) { return $result }
    $bytes = $extension.RawData
    function Read-Length([byte[]]$data, [ref]$position) {
        $first = $data[$position.Value]; $position.Value++
        if ($first -lt 0x80) { return [int]$first }
        $length = 0
        for ($i = 0; $i -lt ($first -band 0x7F); $i++) { $length = ($length -shl 8) -bor $data[$position.Value]; $position.Value++ }
        return $length
    }
    if ($bytes[0] -ne 0x30) { return $result }
    $position = 1
    $end = (Read-Length $bytes ([ref]$position)) + $position
    while ($position -lt $end) {
        $tag = $bytes[$position]; $position++
        $length = Read-Length $bytes ([ref]$position)
        $value = [byte[]]$bytes[$position..($position + $length - 1)]
        if ($tag -eq 0x82) { $result.Dns += [Text.Encoding]::ASCII.GetString($value) }
        elseif ($tag -eq 0x87) { $result.IP += ([Net.IPAddress]::new($value)).ToString() }
        $position += $length
    }
    $result
}

function Get-LanServerCertificate {
    param([string]$StoreLocation = 'CurrentUser', [string]$Subject = $script:ServerSubject)
    @(Get-ChildItem -Path "Cert:\$StoreLocation\My" | Where-Object { $_.Subject -eq $Subject } | Sort-Object NotAfter -Descending)
}

function Test-LanCertificate {
    <# Chứng chỉ còn dùng được: có khóa riêng, còn hạn ít nhất MinDays ngày, có đủ IP và tên máy cần dùng. #>
    param($Certificate, [string[]]$IPAddresses = @(), [string[]]$DnsNames = @(), [int]$MinDays = 60)
    if (-not $Certificate -or -not $Certificate.HasPrivateKey) { return $false }
    if ($Certificate.NotAfter -lt (Get-Date).AddDays($MinDays)) { return $false }
    $names = Get-SubjectAltNames -Certificate $Certificate
    foreach ($ip in $IPAddresses) { if ($names.IP -notcontains $ip) { return $false } }
    foreach ($dns in $DnsNames) { if (-not ($names.Dns | Where-Object { $_ -ieq $dns })) { return $false } }
    $true
}

function New-LanCertificate {
    <#
    Tạo chứng chỉ gốc nội bộ (CA) rồi dùng nó ký chứng chỉ HTTPS cho web. Sau khi ký, khóa riêng của CA bị xóa ngay:
    nếu máy bị xâm nhập, kẻ gian không thể dùng CA đã được các máy khác tin cậy để giả mạo website khác.
    Đổi lại, khi chứng chỉ web hết hạn hoặc đổi IP, phải tạo CA mới và cài lại trên các máy dùng web.
    #>
    param(
        [Parameter(Mandatory)][string[]]$IPAddresses,
        [Parameter(Mandatory)][string[]]$DnsNames,
        [Parameter(Mandatory)][string]$CaFile,
        [string]$StoreLocation = 'CurrentUser',
        [int]$Days = 800,
        [string]$Subject = $script:ServerSubject,
        [string]$CaSubjectPrefix = $script:CaSubjectPrefix
    )
    $now = Get-Date
    $store = "Cert:\$StoreLocation\My"
    $ca = New-SelfSignedCertificate -Subject "$CaSubjectPrefix $($now.ToString('yyyy-MM-dd HHmm')), O=QuanLyKhoKCN" `
        -FriendlyName 'QuanLyKhoKCN - chứng chỉ gốc nội bộ' -CertStoreLocation $store `
        -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable `
        -KeyUsage CertSign, CRLSign -TextExtension @('2.5.29.19={critical}{text}ca=1&pathlength=0') `
        -NotBefore $now.AddDays(-1) -NotAfter $now.AddDays($Days + 30)
    try {
        $san = (@($DnsNames | ForEach-Object { "DNS=$_" }) + @($IPAddresses | ForEach-Object { "IPAddress=$_" })) -join '&'
        # iOS chỉ tin chứng chỉ web có SubjectAltName, EKU serverAuth, SHA-256, RSA >= 2048 và thời hạn <= 825 ngày.
        $server = New-SelfSignedCertificate -Subject $Subject -FriendlyName 'QuanLyKhoKCN - web trong mạng nội bộ' `
            -Signer $ca -CertStoreLocation $store -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 `
            -KeyExportPolicy NonExportable -KeyUsage DigitalSignature, KeyEncipherment `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.1', "2.5.29.17={text}$san") `
            -NotBefore $now.AddDays(-1) -NotAfter $now.AddDays($Days)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $CaFile) | Out-Null
        Export-Certificate -Cert $ca -FilePath $CaFile -Type CERT | Out-Null
    }
    finally {
        Remove-Item -LiteralPath "$store\$($ca.Thumbprint)" -DeleteKey
    }
    [pscustomobject]@{ Server = $server; CaThumbprint = $ca.Thumbprint; CaSubject = $ca.Subject; CaFile = $CaFile }
}

function Test-LanCertificateChain {
    <# Chứng chỉ web có đúng được ký bởi CA trong tệp .cer hay không (không cần CA đã được tin cậy). #>
    param([Parameter(Mandatory)]$Certificate, [Parameter(Mandatory)][string]$CaFile)
    $ca = [Security.Cryptography.X509Certificates.X509Certificate2]::new($CaFile)
    $chain = [Security.Cryptography.X509Certificates.X509Chain]::new()
    $chain.ChainPolicy.RevocationMode = 'NoCheck'
    $chain.ChainPolicy.VerificationFlags = 'AllowUnknownCertificateAuthority'
    [void]$chain.ChainPolicy.ExtraStore.Add($ca)
    $built = $chain.Build($Certificate)
    $built -and $chain.ChainElements.Count -eq 2 -and $chain.ChainElements[1].Certificate.Thumbprint -eq $ca.Thumbprint
}

function Read-DotEnvValue {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Name)
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        $text = $line.Trim()
        if ($text.StartsWith('#') -or -not $text.Contains('=')) { continue }
        $key, $value = $text.Split('=', 2)
        if ($key.Trim() -eq $Name) { return $value.Trim().Trim('"') }
    }
    $null
}

function Write-WebSettings {
    <# Ghi appsettings.Production.json cho bản đang chạy: HTTPS, chứng chỉ trong kho Windows, tên máy hợp lệ, database. #>
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$ConnectionString,
        [Parameter(Mandatory)][string[]]$AllowedHosts,
        [Parameter(Mandatory)][int]$Port,
        [string]$Subject = $script:ServerSubject
    )
    $settings = [ordered]@{
        AllowedHosts      = ($AllowedHosts -join ';')
        ConnectionStrings = [ordered]@{ DefaultConnection = $ConnectionString }
        Kestrel           = [ordered]@{ Endpoints = [ordered]@{ Https = [ordered]@{
            Url = "https://*:$Port"
            # Kestrel tìm chứng chỉ theo tên trong kho của tài khoản chạy web; script luôn chỉ giữ một chứng chỉ mang tên này.
            Certificate = [ordered]@{ Subject = $Subject -replace '^CN=', ''; Store = 'My'; Location = 'CurrentUser'; AllowInvalid = $true }
        } } }
    }
    [IO.File]::WriteAllText($Path, ($settings | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
}

function Get-SqlTarget {
    <# Máy chủ và tên database trong chuỗi kết nối (không đọc tài khoản hay mật khẩu). #>
    param([Parameter(Mandatory)][string]$ConnectionString)
    $settings = New-Object System.Data.Common.DbConnectionStringBuilder
    $settings.set_ConnectionString($ConnectionString)
    $server = @('Server', 'Data Source', 'Address', 'Addr', 'Network Address') | Where-Object { $settings.ContainsKey($_) } | ForEach-Object { [string]$settings[$_] } | Select-Object -First 1
    $database = @('Database', 'Initial Catalog') | Where-Object { $settings.ContainsKey($_) } | ForEach-Object { [string]$settings[$_] } | Select-Object -First 1
    if (-not $server -or -not $database) { throw 'Chuỗi kết nối database thiếu tên máy chủ hoặc tên database.' }
    [pscustomobject]@{ Server = $server; Database = $database }
}

function Invoke-DatabaseTool {
    <#
    Chạy lệnh database của bản web trong Folder (QuanLyKhoKCN.dll --pending-migrations, --update-database, --trial-data-summary,
    --clear-trial-data ...) và trả về mã thoát. Lệnh tự đăng nhập SQL bằng tài khoản Windows đang chạy script,
    nên chuỗi kết nối của web chỉ dùng để biết máy chủ và database.
    #>
    param([Parameter(Mandatory)][string]$Folder, [Parameter(Mandatory)][string]$ConnectionString, [Parameter(Mandatory)][string[]]$Arguments)
    $saved = @{ Connection = $env:ConnectionStrings__DefaultConnection; Environment = $env:ASPNETCORE_ENVIRONMENT; Encoding = [Console]::OutputEncoding }
    $env:ConnectionStrings__DefaultConnection = $ConnectionString
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    [Console]::OutputEncoding = [Text.Encoding]::UTF8
    # PowerShell 5.1 coi mọi dòng stderr của chương trình ngoài là lỗi khi ErrorAction = Stop; chỉ xét mã thoát.
    # Biến này chỉ có hiệu lực trong hàm.
    $ErrorActionPreference = 'Continue'
    # Chạy trong thư mục của bản web để không đọc nhầm .env hay cấu hình của nơi khác.
    Push-Location -LiteralPath $Folder
    try {
        & dotnet (Join-Path $Folder 'QuanLyKhoKCN.dll') @Arguments | Out-Host
        return $LASTEXITCODE
    }
    finally {
        Pop-Location
        $env:ConnectionStrings__DefaultConnection = $saved.Connection
        $env:ASPNETCORE_ENVIRONMENT = $saved.Environment
        [Console]::OutputEncoding = $saved.Encoding
    }
}

function Stop-QuanLyKhoWeb {
    <# Dừng tác vụ, tiến trình khởi chạy và tiến trình web của bản cài trong InstallRoot. Không cần quyền quản trị. #>
    param([Parameter(Mandatory)][string]$InstallRoot, [string]$TaskName = 'QuanLyKhoKCN - Web')
    if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue }
    $launcher = Join-Path $InstallRoot 'Start-QuanLyKhoKCN.ps1'
    $dll = Join-Path $InstallRoot 'app\QuanLyKhoKCN.dll'
    function Find-Processes([string]$name, [string]$needle) {
        @(Get-CimInstance Win32_Process -Filter "Name='$name'" | Where-Object { $_.CommandLine -and $_.CommandLine.IndexOf($needle, [StringComparison]::OrdinalIgnoreCase) -ge 0 })
    }
    # Dừng tiến trình khởi chạy trước để nó không bật lại web.
    foreach ($process in @(Find-Processes 'powershell.exe' $launcher) + @(Find-Processes 'dotnet.exe' $dll)) {
        Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
    }
    $deadline = (Get-Date).AddSeconds(15)
    while (@(Find-Processes 'dotnet.exe' $dll).Count -gt 0 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    if (@(Find-Processes 'dotnet.exe' $dll).Count -gt 0) { throw 'Không dừng được web đang chạy.' }
}

function Wait-WebReady {
    <# Chờ trang đăng nhập trả về 200 qua HTTPS. Trả về $null nếu được, hoặc thông báo lỗi cuối cùng. #>
    param([Parameter(Mandatory)][string]$Url, [int]$Seconds = 60)
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $deadline = (Get-Date).AddSeconds($Seconds)
    $last = 'chưa có phản hồi'
    do {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 10 -MaximumRedirection 0
            if ($response.StatusCode -eq 200) { return $null }
            $last = "mã $($response.StatusCode)"
        }
        catch { $last = $_.Exception.Message }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $deadline)
    $last
}

Export-ModuleMember -Function *
