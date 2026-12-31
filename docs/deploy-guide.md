# Hướng dẫn Docker, CI/CD & Deploy — CloudCampus

## 1. Chạy bằng Docker (Windows Containers)

Vì CloudCampus chạy trên **ASP.NET Web Forms (.NET Framework 4.8.1)**, cần chuyển Docker Desktop sang chế độ **Windows Containers** (*Switch to Windows containers*).

### 1.1. Chuẩn bị SQL Server trên host

Container **không dùng được Integrated Security** của máy host (identity
trong container khác tài khoản Windows trên host), nên phải dùng **SQL
authentication** với một login riêng và trỏ về host qua
`host.docker.internal`:

1. SQL Server Configuration Manager → bật **TCP/IP** cho instance,
   đặt cổng tĩnh **1433**, khởi động lại dịch vụ SQL Server.
2. SSMS → Server Properties → Security → chọn **SQL Server and Windows
   Authentication mode**, khởi động lại dịch vụ.
3. Tạo login ứng dụng quyền tối thiểu (chạy bằng tài khoản quản trị SQL,
   thay `<mat-khau-that>` bằng mật khẩu mạnh, không commit mật khẩu thật):

   ```sql
   CREATE LOGIN cloudcampus_app WITH PASSWORD = '<mat-khau-that>';
   USE CloudCampus;
   CREATE USER cloudcampus_app FOR LOGIN cloudcampus_app;
   ALTER ROLE db_datareader ADD MEMBER cloudcampus_app;
   ALTER ROLE db_datawriter ADD MEMBER cloudcampus_app;
   ```

   Database `CloudCampus` phải tồn tại trước (chạy `Database/CloudCampus.sql`
   trong SSMS, bảng đối chiếu đủ 16 dòng `OK`).
4. Mở Windows Firewall cổng TCP 1433 cho mạng Docker/private nếu container
   không kết nối được.

### 1.2. Cấu hình `.env` và chạy

`App_Code/DataAccess.cs` ưu tiên biến môi trường
**`CLOUDCAMPUS_DB_CONNECTION`** hơn `Web.config`; `docker-compose.yml`
truyền biến này vào container. Dev/IIS Express không đặt biến thì vẫn
dùng `Web.config` như cũ.

```powershell
# 1. Tạo file .env từ mẫu rồi sửa mật khẩu thật trong .env (không commit)
Copy-Item .env.example .env
#    CLOUDCAMPUS_DB_CONNECTION=Data Source=host.docker.internal,1433;Initial Catalog=CloudCampus;User ID=cloudcampus_app;Password=<mat-khau-that>;TrustServerCertificate=True
#    Lưu ý: mật khẩu chứa ký tự $ phải viết $$ trong .env.

# 2. Build & khởi chạy container IIS + .NET 4.8
docker compose up -d --build

# 3. Truy cập
# http://localhost:8080/
```

Container tự động chạy `aspnet_compiler.exe` khi build, đặt
`compilation debug="false"` trong `Web.config` của image (repo giữ
`debug="true"` cho dev) và tích hợp `HEALTHCHECK` kiểm tra
`/Status.aspx` mỗi 30 giây. Nếu trang lỗi kết nối DB, kiểm tra theo thứ
tự: `.env` đã có chuỗi thật chưa (không còn `CHANGE_ME`), SQL Server đã
bật TCP/IP 1433 + Mixed Mode chưa, login `cloudcampus_app` đăng nhập
được trong SSMS chưa, firewall đã mở chưa.

## 2. CI/CD tự động với GitHub Actions

File workflow nằm tại `.github/workflows/ci-cd.yml`:

- **CI (`build-and-verify`)** — chạy tự động trên mọi `push` và `pull_request` vào `main`:
  1. Biên dịch toàn bộ Web Site bằng `aspnet_compiler.exe` (.NET 4.8).
  2. Chạy `Database/CloudCampus.sql` **2 lần liên tiếp** trên SQL Server
     LocalDB; sau **mỗi lần** CI đếm dòng `OK` trong bảng đối chiếu cuối
     script và **fail nếu không đúng 16 dòng hoặc còn dòng `THIẾU`**
     (không chỉ dựa vào exit code của sqlcmd).
  3. Đóng gói hai artifact riêng:
     - `CloudCampus-release.zip` — deploy trực tiếp lên IIS: chỉ mã chạy
       web, **loại** `Database/`, `Dockerfile`, `docker-compose.yml`,
       `README.md`, `.env.example`, `docs/`, dữ liệu `Uploads/`.
     - `CloudCampus-submission.zip` — bản nộp bài: source +
       `Database/CloudCampus.sql` + báo cáo/slide trong `docs/`, loại
       `.git`/`.github`/`.vs`/dữ liệu `Uploads/`/`.env`.
- **CD (`deploy-azure`)** — chạy khi push tag `v*` (vd: `git tag v1.0.0 && git push origin v1.0.0`) hoặc bấm tay **Run workflow**:
  - Tự động deploy `CloudCampus-release.zip` lên Azure App Service (Windows) nếu đã cấu hình secret `AZURE_WEBAPP_PUBLISH_PROFILE`.

## 3. Deploy 1 chạm lên Windows Server IIS

Mở PowerShell với quyền **Administrator** trên máy chủ Windows:

```powershell
.\Scripts\deploy-iis.ps1 -SqlServer ".\SQLEXPRESS" -SiteName "CloudCampus" -Port 8080
```

Script tự động:

1. Biên dịch kiểm chứng bằng `aspnet_compiler.exe`.
2. Chạy `Database\CloudCampus.sql` (idempotent) và assert đủ **16 dòng
   `OK`**, thiếu là dừng deploy.
3. Đồng bộ mã nguồn vào `C:\inetpub\CloudCampus` (không kèm
   `Database/`, Docker/compose/README/.env.example), phân quyền ghi `Uploads`.
4. Cập nhật **`Web.config` đích**: connection string `CloudCampusDb`
   theo `-SqlServer`/`-SqlDatabase` (mặc định Integrated Security; truyền
   `-SqlUser`/`-SqlPassword` nếu dùng SQL authentication) và đặt
   `compilation debug="false"` cho bản deploy — `Web.config` trong repo
   giữ nguyên cho dev.
5. Tạo AppPool .NET 4.0 + IIS Website; khi dùng Integrated Security,
   tạo login/user SQL cho AppPool identity `IIS APPPOOL\<SiteName>` và
   cấp `db_datareader`/`db_datawriter` (tài khoản chạy script cần quyền
   quản trị SQL để tạo login).
6. Kiểm tra `http://localhost:<Port>/Status.aspx` trả HTTP 200 (thử lại
   tối đa 6 lần), không đạt thì báo lỗi rõ thay vì báo thành công.

Tham số tùy chọn: `-SqlDatabase` (mặc định `CloudCampus`), `-SqlUser` /
`-SqlPassword` (SQL authentication thay Integrated Security),
`-TargetPath` (mặc định `C:\inetpub\CloudCampus`).
