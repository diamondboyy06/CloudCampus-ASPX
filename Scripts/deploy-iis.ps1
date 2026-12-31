<#
.SYNOPSIS
    Script triển khai CloudCampus lên Windows Server IIS một chạm.
.DESCRIPTION
    1. Biên dịch kiểm chứng bằng aspnet_compiler.exe.
    2. Chạy Database\CloudCampus.sql (idempotent) lên SQL Server và
       assert bảng đối chiếu cuối script đủ 18 dòng OK.
    3. Copy mã nguồn vào thư mục IIS (mặc định C:\inetpub\CloudCampus),
       cập nhật Web.config đích: connection string theo -SqlServer /
       -SqlDatabase (Integrated Security, hoặc SQL authentication nếu
       truyền -SqlUser/-SqlPassword) và compilation debug="false".
    4. Tạo Application Pool (.NET CLR v4.0) + IIS Website, cấp quyền SQL
       cho AppPool identity (IIS APPPOOL\<SiteName>) khi dùng Integrated
       Security, rồi kiểm tra Status.aspx trả HTTP 200.
.EXAMPLE
    .\Scripts\deploy-iis.ps1 -SqlServer ".\SQLEXPRESS" -SiteName "CloudCampus" -Port 8080
.EXAMPLE
    .\Scripts\deploy-iis.ps1 -SqlServer "db01,1433" -SqlUser "cloudcampus_app" -SqlPassword "<mat-khau>"
#>
[CmdletBinding()]
param(
    [string]$SqlServer = ".\SQLEXPRESS",
    [string]$SqlDatabase = "CloudCampus",
    [string]$SqlUser = "",
    [string]$SqlPassword = "",
    [string]$SiteName = "CloudCampus",
    [int]$Port = 8080,
    [string]$TargetPath = "C:\inetpub\CloudCampus"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")

if ($SiteName -notmatch '^[A-Za-z0-9._-]+$') {
    throw "SiteName không hợp lệ (chỉ cho phép A-Z, a-z, 0-9, ., _, -): $SiteName"
}
if ($SqlDatabase -notmatch '^[A-Za-z0-9._-]+$') {
    throw "SqlDatabase không hợp lệ (chỉ cho phép A-Z, a-z, 0-9, ., _, -): $SqlDatabase"
}

function Invoke-SqlCmdChecked {
    param([string[]]$Arguments, [string]$What, [string]$SqlAuthPassword = "")
    $prevSqlPwd = $env:SQLCMDPASSWORD
    try {
        if ($SqlAuthPassword) {
            $env:SQLCMDPASSWORD = $SqlAuthPassword
        }
        $output = & sqlcmd @Arguments 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            Write-Host $output
            throw "$What thất bại (sqlcmd exit $LASTEXITCODE)."
        }
        return $output
    } finally {
        if ($null -eq $prevSqlPwd) {
            Remove-Item Env:\SQLCMDPASSWORD -ErrorAction SilentlyContinue
        } else {
            $env:SQLCMDPASSWORD = $prevSqlPwd
        }
    }
}

# Tham số xác thực cho sqlcmd: SQL auth nếu có -SqlUser (truyền mật khẩu qua $env:SQLCMDPASSWORD), ngược lại Windows auth.
$sqlAuthArgs = @("-E")
if ($SqlUser) {
    if (-not $SqlPassword) { throw "Đã truyền -SqlUser nhưng thiếu -SqlPassword." }
    $sqlAuthArgs = @("-U", $SqlUser)
}

Write-Host "=== [1/5] Biên dịch kiểm chứng ASP.NET Web Forms ===" -ForegroundColor Cyan
$compiler = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\aspnet_compiler.exe"
& $compiler -v / -p $RepoRoot
if ($LASTEXITCODE -ne 0) { throw "Biên dịch thất bại (exit $LASTEXITCODE)." }

Write-Host "=== [2/5] Khởi tạo / Nâng cấp Database (Idempotent) ===" -ForegroundColor Cyan
$sqlFile = Join-Path $RepoRoot "Database\CloudCampus.sql"
$sqlOutput = Invoke-SqlCmdChecked -What "Chạy CloudCampus.sql" -SqlAuthPassword $SqlPassword -Arguments (@("-S", $SqlServer) + $sqlAuthArgs + @("-f", "65001", "-i", $sqlFile, "-b", "-W"))
$okCount = [regex]::Matches($sqlOutput, "(?m)^\s*\w+\s+OK\s*$").Count
if ($sqlOutput -match "THIẾU" -or $okCount -ne 18) {
    Write-Host $sqlOutput
    throw "Đối chiếu database không đạt: $okCount/18 dòng OK (cần đúng 18, không dòng THIẾU)."
}
Write-Host "Database OK: 18/18 bảng."

Write-Host "=== [3/5] Đồng bộ mã nguồn tới $TargetPath ===" -ForegroundColor Cyan
New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
# Giữ lại Uploads (tránh mất file người dùng khi re-deploy) và loại bỏ *.ps1 (nhưng giữ Scripts\cloudcampus-ui.js)
robocopy $RepoRoot $TargetPath /MIR /XD .git .github .vs .playwright-mcp docs Database Uploads /XF *.log .env .env.example .gitignore .dockerignore Dockerfile docker-compose.yml *.md *.ps1 | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Robocopy thất bại (exit $LASTEXITCODE)." }
$uploadsDir = Join-Path $TargetPath "Uploads"
New-Item -ItemType Directory -Path $uploadsDir -Force | Out-Null
$srcUploadsCfg = Join-Path $RepoRoot "Uploads\Web.config"
$dstUploadsCfg = Join-Path $uploadsDir "Web.config"
if (Test-Path $srcUploadsCfg) {
    Copy-Item -Path $srcUploadsCfg -Destination $dstUploadsCfg -Force
}
icacls $uploadsDir /grant "IIS_IUSRS:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Cấp quyền thư mục Uploads thất bại (icacls exit $LASTEXITCODE)." }
if (Test-Path $dstUploadsCfg) {
    icacls $dstUploadsCfg /inheritance:r /grant:r "Administrators:(F)" "SYSTEM:(F)" "IIS_IUSRS:(R)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Khóa quyền Uploads\Web.config thất bại (icacls exit $LASTEXITCODE)." }
}

# Cập nhật Web.config ĐÍCH (không sửa Web.config trong repo/dev):
# connection string theo -SqlServer và tắt debug cho production.
$targetWebConfig = Join-Path $TargetPath "Web.config"
[xml]$webConfig = Get-Content $targetWebConfig -Raw -Encoding UTF8
$csb = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$csb["Data Source"] = $SqlServer
$csb["Initial Catalog"] = $SqlDatabase
$csb["TrustServerCertificate"] = $true
if ($SqlUser) {
    $csb["User ID"] = $SqlUser
    $csb["Password"] = $SqlPassword
} else {
    $csb["Integrated Security"] = $true
}
$connectionString = $csb.ConnectionString
$addNode = $webConfig.configuration.connectionStrings.add | Where-Object { $_.name -eq "CloudCampusDb" }
if (-not $addNode) { throw "Web.config đích thiếu connectionStrings/CloudCampusDb." }
$addNode.connectionString = $connectionString
$compilationNode = $webConfig.configuration.'system.web'.compilation
if ($compilationNode) { $compilationNode.debug = "false" }
$webConfig.Save($targetWebConfig)
Write-Host "Đã cập nhật Web.config đích: Data Source=$SqlServer; Initial Catalog=$SqlDatabase; debug=false."

Write-Host "=== [4/5] Cấu hình IIS Website ($SiteName : $Port) ===" -ForegroundColor Cyan
Import-Module WebAdministration
if (!(Test-Path "IIS:\AppPools\$SiteName")) {
    New-WebAppPool -Name $SiteName | Out-Null
}
Set-ItemProperty "IIS:\AppPools\$SiteName" -Name managedRuntimeVersion -Value "v4.0"

if (!(Test-Path "IIS:\Sites\$SiteName")) {
    New-Website -Name $SiteName -Port $Port -PhysicalPath $TargetPath -ApplicationPool $SiteName | Out-Null
} else {
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name physicalPath -Value $TargetPath
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name applicationPool -Value $SiteName
}

# Cấp quyền SQL cho AppPool identity khi dùng Integrated Security.
# Identity mặc định của AppPool là "IIS APPPOOL\<SiteName>"; tài khoản chạy
# script cần quyền sysadmin/securityadmin trên SQL Server để tạo login.
if (-not $SqlUser) {
    $appPoolIdentity = "IIS APPPOOL\$SiteName"
    $sqlIdentityLit = $appPoolIdentity.Replace("'", "''")
    $sqlIdentityId = $appPoolIdentity.Replace("]", "]]")
    $sqlDatabaseId = $SqlDatabase.Replace("]", "]]")
    $grantSql = @"
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'$sqlIdentityLit')
    CREATE LOGIN [$sqlIdentityId] FROM WINDOWS;
USE [$sqlDatabaseId];
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$sqlIdentityLit')
    CREATE USER [$sqlIdentityId] FOR LOGIN [$sqlIdentityId];
ALTER ROLE db_datareader ADD MEMBER [$sqlIdentityId];
ALTER ROLE db_datawriter ADD MEMBER [$sqlIdentityId];
"@
    $grantFile = Join-Path $env:TEMP ("cloudcampus-grant-apppool-{0}.sql" -f ([guid]::NewGuid().ToString("N")))
    Set-Content -Path $grantFile -Value $grantSql -Encoding UTF8
    try {
        Invoke-SqlCmdChecked -What "Cấp quyền SQL cho $appPoolIdentity" -Arguments (@("-S", $SqlServer) + $sqlAuthArgs + @("-f", "65001", "-b", "-i", $grantFile)) | Out-Null
        Write-Host "Đã cấp quyền db_datareader/db_datawriter cho $appPoolIdentity trên $SqlDatabase."
    } finally {
        Remove-Item $grantFile -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "=== [5/5] Kiểm tra Status.aspx ===" -ForegroundColor Cyan
Start-Website -Name $SiteName
$statusUrl = "http://localhost:$Port/Status.aspx"
$res = $null
for ($attempt = 1; $attempt -le 6; $attempt++) {
    try {
        $res = Invoke-WebRequest -Uri $statusUrl -UseBasicParsing -TimeoutSec 15
        if ($res.StatusCode -eq 200) { break }
    } catch {
        if ($attempt -eq 6) { throw "Kiểm tra $statusUrl thất bại sau 6 lần thử: $($_.Exception.Message)" }
        Start-Sleep -Seconds 2
    }
}
if (-not $res -or $res.StatusCode -ne 200) {
    throw "Status.aspx không trả HTTP 200 (nhận: $($res.StatusCode))."
}
Write-Host "Triển khai thành công! http://localhost:$Port/ (Status.aspx HTTP $($res.StatusCode))" -ForegroundColor Green
