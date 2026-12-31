# Tạo hash PBKDF2 đúng định dạng PasswordHasher.cs: iterations.salt.hash
# Dùng khi cần đổi mật khẩu tài khoản mẫu trong database.
# Khuyến nghị (nhập ẩn, không lưu trên lịch sử lệnh): .\TaoHashMatKhau.ps1
param(
    [Parameter(Mandatory=$false)]
    [string]$Password
)

$plainPassword = $null
$bstr = [IntPtr]::Zero
$rng = $null
$pbkdf2 = $null

try {
    if ($PSBoundParameters.ContainsKey("Password")) {
        Write-Warning "Tham số -Password đã lỗi thời vì có thể lộ mật khẩu qua lịch sử lệnh/CLI. Nên chạy không truyền tham số để nhập qua Read-Host -AsSecureString."
        $plainPassword = $Password
    } else {
        $securePassword = Read-Host "Nhập mật khẩu cần băm" -AsSecureString
        if (-not $securePassword -or $securePassword.Length -eq 0) {
            throw "Mật khẩu không được để trống."
        }
        $bstr = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
        $plainPassword = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    }

    if ([string]::IsNullOrEmpty($plainPassword)) {
        throw "Mật khẩu không được để trống."
    }

    $iterations = 100000
    $salt = New-Object byte[] 16
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($salt)
    $pbkdf2 = New-Object System.Security.Cryptography.Rfc2898DeriveBytes(
        $plainPassword, $salt, $iterations,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256)
    $hash = $pbkdf2.GetBytes(32)
    Write-Output ("{0}.{1}.{2}" -f $iterations,
        [Convert]::ToBase64String($salt), [Convert]::ToBase64String($hash))
} finally {
    if ($bstr -ne [IntPtr]::Zero) {
        [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
    if ($null -ne $pbkdf2) {
        $pbkdf2.Dispose()
    }
    if ($null -ne $rng) {
        $rng.Dispose()
    }
    $plainPassword = $null
    $Password = $null
}
