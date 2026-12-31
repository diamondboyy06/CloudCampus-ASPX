# escape=`
# CloudCampus — ASP.NET Web Forms (.NET Framework 4.8.1) Windows IIS Container
# Lưu ý: Yêu cầu Docker Desktop chuyển sang chế độ "Switch to Windows containers".

FROM mcr.microsoft.com/dotnet/framework/aspnet:4.8-windowsservercore-ltsc2022

SHELL ["powershell", "-Command", "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue';"]

WORKDIR C:\inetpub\wwwroot

# Dọn thư mục mặc định IIS
RUN Remove-Item -Recurse -Force C:\inetpub\wwwroot\*

# Sao chép toàn bộ mã nguồn Web Site Project
COPY . C:\inetpub\wwwroot\

# Image production: tắt debug trong Web.config của image (repo giữ
# debug="true" cho dev/IIS Express, không đổi hành vi dev).
RUN (Get-Content C:\inetpub\wwwroot\Web.config -Raw -Encoding UTF8) -replace 'debug="true"', 'debug="false"' | Set-Content C:\inetpub\wwwroot\Web.config -Encoding UTF8

# Đảm bảo thư mục Uploads tồn tại, IIS_IUSRS có quyền ghi ảnh hỗ trợ và khóa Uploads\Web.config chỉ đọc
RUN if (!(Test-Path C:\inetpub\wwwroot\Uploads)) { New-Item -ItemType Directory -Path C:\inetpub\wwwroot\Uploads | Out-Null }; `
    icacls C:\inetpub\wwwroot\Uploads /grant "IIS_IUSRS:(OI)(CI)M" | Out-Null; `
    if (Test-Path C:\inetpub\wwwroot\Uploads\Web.config) { `
        icacls C:\inetpub\wwwroot\Uploads\Web.config /inheritance:r /grant:r "Administrators:(F)" "SYSTEM:(F)" "IIS_IUSRS:(R)" | Out-Null `
    }

# Biên dịch trước (precompile check) để phát hiện lỗi ngay lúc build image
RUN & "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\aspnet_compiler.exe" -v / -p C:\inetpub\wwwroot

EXPOSE 80

# Kiểm tra sức khỏe container qua trang Status công khai
HEALTHCHECK --interval=30s --timeout=10s --start-period=20s --retries=3 `
    CMD powershell -Command "try { $r = Invoke-WebRequest -Uri http://localhost/Status.aspx -UseBasicParsing -TimeoutSec 5; if ($r.StatusCode -eq 200) { exit 0 } else { exit 1 } } catch { exit 1 }"
