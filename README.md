<p align="center">
  <img src="Content/images/readme-banner.jpg" alt="CloudCampus — Hạ tầng GPU Cloud & VPS cho sinh viên" width="100%" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/ASP.NET-Web%20Forms%204.8.1-3D60BF?style=flat-square&logo=dotnet&logoColor=white" alt="ASP.NET Web Forms 4.8.1" />
  <img src="https://img.shields.io/badge/Database-SQL%20Server%20(18%20Tables)-FF751F?style=flat-square&logo=microsoftsqlserver&logoColor=white" alt="SQL Server" />
  <img src="https://img.shields.io/badge/Security-PBKDF2%20%7C%20SqlParameter%20%7C%20RBAC-0EA5E9?style=flat-square" alt="Security" />
  <img src="https://img.shields.io/badge/Architecture-Soft--Delete%20%7C%20Idempotent%20TX-10B981?style=flat-square" alt="Soft-Delete & Atomic TX" />
  <img src="https://img.shields.io/badge/UI-Light%20%26%20Dark%20Mode-334155?style=flat-square" alt="Light & Dark Mode" />
</p>

<p align="center">
  <strong>Nền tảng mô phỏng bán & thuê VPS, GPU Cloud, Lưu trữ và API cho sinh viên</strong><br />
  Thanh toán qua ví nội bộ, không cần thẻ ngân hàng — kiểm tra tài nguyên Node thời gian thực trong SQL Server.
</p>

<p align="center">
  <a href="#-tổng-quan">Tổng quan</a> •
  <a href="#-tính-năng-nổi-bật">Tính năng</a> •
  <a href="#-kiến-trúc-dự-án">Kiến trúc</a> •
  <a href="#-hướng-dẫn-cài-đặt">Cài đặt</a> •
  <a href="#-tài-khoản-demo">Tài khoản Demo</a> •
  <a href="#-bảo-mật--nghiệp-vụ">Bảo mật</a> •
  <a href="#-tài-liệu">Tài liệu</a>
</p>

---

## 📌 Tổng quan

**CloudCampus** là đồ án **ASP.NET Web Forms (.NET Framework 4.8.1) + SQL Server** xây dựng hệ sinh thái quản lý hạ tầng cloud hoàn chỉnh dành cho sinh viên học tập, làm đồ án và huấn luyện AI. Giao diện được thiết kế tối giản, hiện đại theo bộ nhận diện **Cloud** (`#3D60BF`) & **Campus** (`#FF751F`), hỗ trợ chuyển đổi **Sáng/Tối**, thanh điều hướng thu gọn và xuất/in báo cáo trực tiếp.

| Quy mô hệ thống | Số lượng | Ghi chú |
| :--- | :---: | :--- |
| **Trang giao diện (`.aspx`)** | `52` | Public, Account, Customer, Technician, Admin |
| **Lớp dịch vụ (`App_Code/*.cs`)** | `13` | Bảo mật, ví, giỏ hàng, cấp phát, phân công chat, CSV |
| **Bảng cơ sở dữ liệu (SQL Server)** | `18` | Có khóa ngoại, ràng buộc `CHECK`, 13 index tối ưu |
| **Vai trò phân quyền (RBAC)** | `3` | `Customer` · `Technician` · `Admin` |

---

## ✨ Tính năng nổi bật

### 🎓 Khách hàng (`Customer`)
- **Kho gói dịch vụ & Giỏ hàng:** Chia rõ gói **Tháng / Năm**, hiển thị giá gốc & **Sale (%)**, 4 trạng thái gói (*Đang bán, Sắp bán, Hết hàng, Ngừng bán*), nút *Thuê ngay* gọn gàng kết hợp **Giỏ hàng** trên header.
- **Máy của tôi & Chi tiết máy:** Danh sách dạng thẻ có thể nhấn xem chi tiết; hiển thị icon thông số, thanh tải CPU/RAM và biểu đồ đường SVG trực quan.
- **Hạ tầng mô phỏng phong phú:**
  - **Docker GPU theo giờ:** PyTorch, TensorFlow, JupyterLab, Ollama (1–72 giờ, transaction nguyên tử).
  - **Console**, **Snapshot** (tối đa 10/máy), **Firewall** (TCP/UDP, IPv4/CIDR, tối đa 50 quy tắc/máy), **Marketplace một chạm**.
- **Tài chính & Tiện ích:** Ví nội bộ, Hóa đơn có cột mã đơn (`DH-`), Báo cáo cá nhân xuất CSV, **API Key** (`cc_live_…`), Mã giới thiệu (`?ref=`), Ticket & **Chat hỗ trợ trực tuyến**, trang Cài đặt & Dark/Light Mode.

### 🛠️ Kỹ thuật viên (`Technician`)
- **Trung tâm vận hành bên sidebar trái:** Kiểm tra tình trạng **Node**, **Gói dịch vụ**, **Người dùng** và **Đơn hàng** (hỗ trợ xử lý trả hàng / hoàn tiền nguyên tử).
- **Quản lý Ticket & Chat hỗ trợ (trên header):** Nhận và trả lời tin nhắn khách hàng theo thời gian thực. Người tiếp nhận được phân bổ tự động bằng thuật toán **cân bằng tải tối ưu**.
- **Trang Hồ sơ & Cài đặt riêng** tách biệt khỏi giao diện đổi mật khẩu.

### 🛡️ Quản trị viên (`Admin`)
- **Tổng quan & Giám sát (`Monitoring`):** Bổ sung 3 sơ đồ SVG/CSS trực quan (**Gauge** công suất cụm, **Donut** trạng thái VM, **Biểu đồ cột** tải từng Node) và cảnh báo tài nguyên vượt ngưỡng 85%.
- **Quản lý quy mô lớn (sẵn sàng 10.000 người dùng):**
  - Tìm kiếm, lọc, phân trang phía server; theo dõi trạng thái **Online / Offline** (`LastSeenAt`).
  - Xem chi tiết toàn bộ máy ảo, hóa đơn, giao dịch, lượt sử dụng của từng khách hàng (`UserDetail`).
- **Quản lý Gói & Node chuyên nghiệp:** Tách riêng trang *Thêm mới* và *Chi tiết* (cấu hình Sale % bên trong chi tiết gói); chế độ **Chỉnh sửa hàng loạt** (nút *Lưu tất cả / Hủy thay đổi* chỉ hiện khi bật chỉnh sửa).
- **Báo cáo doanh thu & Nhật ký kiểu CMD:**
  - Chọn kỳ **Theo tháng / Theo năm**, xem dạng **Biểu đồ** hoặc **Bảng Excel**, hỗ trợ **In báo cáo** (`@media print` có logo & ngày in).
  - **Nhật ký hệ thống (`AuditLogs`)** hiển thị theo phong cách cửa sổ dòng lệnh CMD.
- **Lọc & Xuất dữ liệu toàn hệ thống:** Mọi bảng dữ liệu đều tích hợp **lọc nhanh theo từng cột**, **Xuất CSV** (UTF-8 BOM, chống CSV Injection) và **Xuất báo cáo (In/PDF)**.

---

## 🏗️ Kiến trúc dự án

```mermaid
flowchart LR
    U["Người dùng\n(Customer / Tech / Admin)"] --> P["ASP.NET Web Forms\n52 trang .aspx + Site.Master"]
    P --> UI["cloudcampus-ui.js + site.css\nFilter · Export CSV · Print · Dark Mode"]
    P --> SVC["App_Code Services (13 lớp)\nAuth · Wallet · Provisioning · Chat · Cart · EntityCode"]
    SVC --> DA["DataAccess.cs\n100% SqlParameter + Transaction"]
    DA --> DB[("SQL Server\nCloudCampus (18 bảng + 13 index)")]
```

<details>
<summary><strong>Xem cây thư mục chi tiết</strong></summary>

```text
CloudCampus-ASPX/
├── App_Code/
│   ├── AuthHelper.cs            Session, RBAC server-side, theo dõi Online/Offline, AuditLog
│   ├── CartService.cs           Giỏ hàng theo Session (giá & coupon kiểm chứng lại khi checkout)
│   ├── ChatAssignmentService.cs Phân công chat hỗ trợ: Weighted Least-Load + Online + Round-Robin
│   ├── CsvExport.cs             Xuất CSV UTF-8 BOM + chống CSV Injection
│   ├── DataAccess.cs            Truy cập SQL Server, 100% SqlParameter (ưu tiên CLOUDCAMPUS_DB_CONNECTION)
│   ├── EntityCode.cs            Mã định danh chuẩn mod-97 (KH, GOI, ND, KM, TK, VM, DH, GD)
│   ├── PasswordHasher.cs        PBKDF2-SHA256 (100.000 vòng) + salt + so sánh hằng thời gian
│   ├── PlanPricing.cs           Kiểm tra slot Node còn trống, tính giá kỳ dài & Sale (%)
│   ├── ProvisioningService.cs   Cấp máy, gia hạn, hủy & hoàn tiền nguyên tử theo kỳ hóa đơn
│   ├── ReferralCode.cs          Mã giới thiệu suy ra từ UserId + số kiểm tra
│   ├── RequestToken.cs          Idempotency token chống bấm đúp / F5
│   ├── SystemSettings.cs        Cấu hình bảo trì, giảm kỳ, thưởng giới thiệu (fail-safe)
│   └── WalletService.cs         Ví nội bộ & biến động giao dịch có khóa dòng
├── Account/        Login, Register (?ref=), ForgotPassword, ChangePassword
├── Customer/       Plans, Cart, MyMachines, MachineDetail, Console, Snapshots, Firewall,
│                   DockerGpu, Marketplace, Wallet, Invoices, Reports, ApiKeys, Referral,
│                   Notifications, Support, Chat, Profile, Settings
├── Tech/           Nodes, Orders (hoàn tiền), Plans, Users, Tickets, Chat, Profile, Settings, TechNav.ascx
├── Admin/          Dashboard, Monitoring, Plans, PlanAdd, PlanDetail, Nodes, NodeAdd,
│                   Coupons, Users, UserDetail, Reports, ExportCsv, AuditLogs,
│                   SystemSettings, Profile, AdminNav.ascx
├── Content/
│   ├── site.css                 Hệ thống thiết kế Cloud (#3D60BF) & Campus (#FF751F), Light/Dark, @media print
│   └── images/                  logo-full.png, logo-icon.png, readme-banner.jpg
├── Database/
│   └── CloudCampus.sql          Script idempotent duy nhất: 18 bảng, seed & index tối ưu
├── Scripts/
│   ├── cloudcampus-ui.js        Sidebar thu gọn, lọc theo cột, xuất CSV & in báo cáo
│   ├── TaoHashMatKhau.ps1       Sinh hash PBKDF2 đổi mật khẩu
│   └── deploy-iis.ps1           Triển khai IIS 1 chạm (SQL, Web.config đích, quyền AppPool, kiểm tra Status.aspx)
├── docs/                        deploy-guide.md, báo cáo, kịch bản 10.000 user, quy trình chuẩn học phần, slide
├── .github/workflows/ci-cd.yml  CI biên dịch, kiểm tra SQL idempotent, đóng gói release/submission zip
├── Default.aspx, Status.aspx, Compare.aspx, Guide.aspx, Help.aspx, Error.aspx
├── Site.Master + Web.config     Chuỗi kết nối CloudCampusDb (dev; production ghi đè bằng CLOUDCAMPUS_DB_CONNECTION)
└── Dockerfile + docker-compose.yml + .env.example (Windows IIS container)
```

</details>

**18 bảng SQL Server:** `Roles`, `Users`, `ApiKeys`, `Plans`, `Nodes`, `Wallets`, `VirtualMachines`, `Snapshots`, `FirewallRules`, `Settings`, `Transactions`, `Invoices`, `Coupons`, `UsageLogs`, `SupportTickets`, `AuditLogs`, `ChatThreads`, `ChatMessages`.

---

## ⚙️ Cơ chế nghiệp vụ & Thuật toán

- **Transaction nguyên tử & Chống race condition:** Khóa gói / ví / node / coupon (`SqlTransaction` + `UPDLOCK`) khi thuê máy, gia hạn, hoàn tiền và Docker GPU. Thiếu tiền hoặc hết slot sẽ rollback hoàn toàn, không tiêu lượt coupon.
- **Chống bấm đúp (Idempotency):** Form nhạy cảm mang token lưu trong `ViewState` và ràng buộc unique `Transactions.IdempotencyKey` theo người dùng — bấm đúp hay nhấn F5 không trừ/cộng tiền hai lần.
- **Hoàn tiền chính xác theo từng kỳ:** Tính theo `PeriodStart`/`PeriodEnd` từng hóa đơn; hủy nhiều lần không hoàn trùng; gia hạn sớm khi ví thiếu tiền không làm máy đang còn hạn bị `Suspended`.
- **Thuật toán phân công Chat hỗ trợ tối ưu (`ChatAssignmentService`):**
  ```text
  Score = (ActiveChats × 10) + (OpenTickets × 2) − (IsOnline ? 100 : 0)
  ```
  Ưu tiên **Technician** đang online có điểm tải thấp nhất; nếu hòa điểm thì chọn người được phân công lâu nhất (*Round-Robin tie-break*), fallback sang Admin nếu chưa có KTV khả dụng.
- **Soft-Delete & Mã định danh chuẩn hóa:** Toàn bộ hệ thống chỉ cập nhật trạng thái (`IsActive` / `PlanStatus`), **không xóa cứng** dữ liệu lịch sử. Mã nghiệp vụ (`KH-`, `GOI-`, `ND-`, `KM-`, `TK-`, `VM-`, `DH-`, `GD-`) kèm checksum `mod-97` chống gõ nhầm.

---

## 🐳 Triển khai (Docker / IIS / CI)

Chi tiết đầy đủ: [`docs/deploy-guide.md`](docs/deploy-guide.md). Tóm tắt:

- **Docker (Windows Containers):** sao chép [`.env.example`](.env.example) thành `.env`, điền `CLOUDCAMPUS_DB_CONNECTION` bằng SQL authentication trỏ `host.docker.internal,1433` (container không dùng Integrated Security của host; `DataAccess` ưu tiên biến môi trường này hơn `Web.config`), rồi chạy `docker compose up -d --build`.
- **IIS:** chạy PowerShell Administrator `.\Scripts\deploy-iis.ps1 -SqlServer ".\SQLEXPRESS" -Port 8080` — script chạy SQL + kiểm tra kết quả `OK`, cập nhật `Web.config` đích theo `-SqlServer`, cấp quyền SQL cho AppPool identity, đặt `debug="false"` ở bản deploy và kiểm tra `Status.aspx` HTTP 200.
- **CI:** GitHub Actions biên dịch ASP.NET, chạy `CloudCampus.sql` hai lần trên LocalDB để kiểm tra tính idempotent, đóng gói `CloudCampus-release.zip` (deploy trực tiếp, không kèm Database/Docker/compose/README/.env.example) và `CloudCampus-submission.zip` (nộp bài: source + SQL + báo cáo/slide).

---

## 🔐 Bảo mật & Nghiệp vụ

| Hạng mục | Cơ chế bảo vệ |
| :--- | :--- |
| **SQL Injection** | 100% truy vấn qua `DataAccess` với `SqlParameter`, không nối chuỗi input |
| **Mật khẩu** | PBKDF2-SHA256 (100.000 vòng) + salt ngẫu nhiên 16 byte, so sánh hằng thời gian, khóa 15 phút sau 5 lần sai |
| **XSS** | `HtmlEncode` toàn bộ dữ liệu do người dùng nhập khi render |
| **Phân quyền (RBAC)** | `AuthHelper.RequireRole` kiểm tra phía server trên từng trang (ẩn menu chỉ là UI) |
| **API Key** | CSPRNG `cc_live_…` hiển thị đúng 1 lần, DB chỉ lưu hash **SHA-256** + prefix |
| **Upload file** | Whitelist `jpg/png`, tối đa 2 MB, đổi tên ngẫu nhiên bằng `GUID` |
| **CSV Injection** | Tiền tố `'` cho ô bắt đầu bằng `=`, `+`, `-`, `@` |
| **Audit Log** | Ghi nhận đăng nhập, thuê/gia hạn/hủy, nạp/hoàn tiền và thao tác quản trị kèm IP |

---

## 🚀 Hướng dẫn cài đặt

### Yêu cầu
- Windows 10/11
- Visual Studio 2022 (workload **ASP.NET and web development**, kèm IIS Express)
- SQL Server / SQL Server Express / LocalDB + SSMS

### Các bước chạy nhanh

1. **Khởi tạo cơ sở dữ liệu**
   - Mở SSMS, kết nối SQL Server, mở file [`Database/CloudCampus.sql`](Database/CloudCampus.sql) và bấm **Execute**.
   - Script hoàn toàn **idempotent**: tạo database `CloudCampus`, đủ **18 bảng**, bổ sung cột/index còn thiếu và seed dữ liệu mẫu. Chạy lại nhiều lần không lỗi và không mất dữ liệu.

2. **Kiểm tra chuỗi kết nối trong [`Web.config`](Web.config)**
   ```xml
   <!-- Mặc định trong Web.config -->
   <add name="CloudCampusDb"
        connectionString="Data Source=localhost;Initial Catalog=CloudCampus;Integrated Security=True;TrustServerCertificate=True"
        providerName="System.Data.SqlClient" />
   ```
   > Đổi `Data Source` thành `.\SQLEXPRESS` hoặc `(localdb)\MSSQLLocalDB` nếu máy bạn dùng instance khác.

3. **Mở và chạy ứng dụng**
   - Trong Visual Studio: **File → Open → Web Site…** → chọn thư mục gốc `CloudCampus-ASPX/`.
   - Đặt `Default.aspx` làm trang bắt đầu rồi nhấn **F5** (IIS Express).
   - Đây là **Web Site Project** (.NET Framework 4.8.1): `App_Code` biên dịch động, không cần `.sln`/`.csproj` hay NuGet restore.

4. **Docker (tùy chọn)**
   - Dự án kèm [`Dockerfile`](Dockerfile) và [`docker-compose.yml`](docker-compose.yml) (yêu cầu Docker Desktop chuyển sang chế độ **Windows containers**).

5. **Lỗi thường gặp**
   - *Cannot open database* → chưa chạy `Database/CloudCampus.sql` hoặc sai tên instance trong `Web.config`.
   - *Login failed* → tài khoản Windows chưa được cấp quyền truy cập database (`Integrated Security=True`).

---

## 🧪 Tài khoản Demo

> **Cảnh báo:** Chỉ dùng cho môi trường local và demo học phần. Hãy đổi mật khẩu bằng [`Scripts/TaoHashMatKhau.ps1`](Scripts/TaoHashMatKhau.ps1) hoặc xóa dữ liệu seed trước khi triển khai thật.

| Vai trò | Email | Mật khẩu | Ghi chú |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@cloudcampus.local` | `Admin@123` | Toàn quyền quản trị, giám sát, báo cáo, cài đặt |
| **Technician** | `tech@cloudcampus.local` | `Tech@123` | Xử lý đơn hàng/hoàn tiền, Node, Ticket, Chat |
| **Customer** | `user@cloudcampus.local` | `User@123` | Có sẵn **500.000 đ** trong ví mẫu |

**Mã giảm giá mẫu:** `SINHVIEN20` (giảm 20%) · `GPU10` (giảm 10% gói GPU T4).

---

## 📚 Tài liệu

- [Kịch bản quản lý & tự phản biện cho 10.000 người dùng](docs/kich-ban-quan-ly-10000-user.md)
- [Quy trình nâng cấp chuẩn hóa theo học phần IN4309N](docs/quy-trinh-nang-cap-chuan-hoc-phan.md)
- [Báo cáo đồ án 10 chương](docs/bao-cao-do-an.md)
- [Slide thuyết trình](docs/slide-thuyet-trinh.html)
- [Hướng dẫn triển khai](docs/deploy-guide.md)

### Lưu ý phần mô phỏng
Cấp phát máy ảo, nạp ví, Console SSH/RDP, Snapshot, Firewall, container Docker GPU, Marketplace, thưởng giới thiệu, banner bảo trì, uptime trên `Status.aspx` và quên mật khẩu đều là **mô phỏng nghiệp vụ trong SQL Server** (không tạo VM thật hay kết nối cổng thanh toán thực tế). API Key mới quản lý vòng đời khóa, chưa có endpoint xác thực API bên ngoài. Doanh thu Admin là **doanh thu ròng** (tổng thu trừ hoàn tiền hủy/trả hàng).

---

## 👥 Phân công nhóm

| Thành viên | Phụ trách |
| :--- | :--- |
| **Ly Ly** | Khung project, `App_Code` (bảo mật, ví, cấp máy), database, trang khách hàng |
| **Trinh (`TrinhTrinh-TM`)** | UI/design system, trang người dùng, review code (gồm logic ví/hóa đơn), kiểm thử, tài liệu/demo |
| **MinhTriTM** | Chốt yêu cầu, quản lý repo, demo, nộp bài |

---

<p align="center">
  <sub>Repo gốc: <a href="https://github.com/MinhTriTM/CloudCampus-ASPX">MinhTriTM/CloudCampus-ASPX</a> · Xây dựng với ASP.NET Web Forms & SQL Server</sub>
</p>
