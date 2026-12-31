/* ============================================================
   CloudCampus - ASP.NET Web Forms 4.8.1 + SQL Server
   Chạy toàn bộ file này trong SSMS để tạo database + dữ liệu mẫu.
   IDEMPOTENT: chạy lại nhiều lần không lỗi, KHÔNG xóa dữ liệu cũ —
   bảng/cột/index/dữ liệu mẫu nào đã có thì bỏ qua, thiếu thì bổ sung.
   Dùng chung một file này cho cài mới lẫn nâng cấp DB cũ.
   Tài khoản mẫu (BẮT BUỘC đổi mật khẩu sau khi demo):
     admin@cloudcampus.local / Admin@123  (Admin)
     tech@cloudcampus.local  / Tech@123   (Technician)
     user@cloudcampus.local  / User@123   (Customer)
   Mật khẩu lưu dạng hash PBKDF2 (iterations.salt.hash), xem
   Scripts/TaoHashMatKhau.ps1 để tạo hash mới.
   ============================================================ */
SET XACT_ABORT ON;
IF DB_ID('CloudCampus') IS NULL CREATE DATABASE CloudCampus;
GO
USE CloudCampus;
GO
SET XACT_ABORT ON;
GO


IF OBJECT_ID('dbo.Roles', 'U') IS NULL
BEGIN
    CREATE TABLE Roles (
        RoleId INT IDENTITY(1,1) PRIMARY KEY,
        Name NVARCHAR(50) NOT NULL UNIQUE
    );
END

IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE Users (
        UserId INT IDENTITY(1,1) PRIMARY KEY,
        RoleId INT NOT NULL REFERENCES Roles(RoleId),
        FullName NVARCHAR(100) NOT NULL,
        Phone NVARCHAR(20) NULL,
        Email NVARCHAR(150) NOT NULL UNIQUE,
        PasswordHash NVARCHAR(300) NOT NULL,
        FailedLoginCount INT NOT NULL DEFAULT 0,
        LockedUntil DATETIME NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        SessionVersion INT NOT NULL CONSTRAINT DF_Users_SessionVersion DEFAULT 1,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        /* Người giới thiệu (mã ?ref= khi đăng ký); NULL nếu đăng ký trực tiếp. */
        ReferredByUserId INT NULL REFERENCES Users(UserId)
    );
END


/* Cột bổ sung cho DB cũ (chạy lại không lỗi) */
IF COL_LENGTH('dbo.Users', 'Phone') IS NULL
    ALTER TABLE Users ADD Phone NVARCHAR(20) NULL;
IF COL_LENGTH('dbo.Users', 'ReferredByUserId') IS NULL
    ALTER TABLE Users ADD ReferredByUserId INT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys
               WHERE parent_object_id = OBJECT_ID('dbo.Users')
                 AND referenced_object_id = OBJECT_ID('dbo.Users'))
   AND COL_LENGTH('dbo.Users', 'ReferredByUserId') IS NOT NULL
    ALTER TABLE Users ADD CONSTRAINT FK_Users_ReferredBy
        FOREIGN KEY (ReferredByUserId) REFERENCES Users(UserId);
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.Plans', 'PricePerHour') IS NULL
    ALTER TABLE Plans ADD PricePerHour DECIMAL(18,0) NOT NULL DEFAULT 0;
GO

/* API key của khách hàng: chỉ lưu SHA-256 hex của key gốc (KeyHash),
   Prefix chỉ để nhận diện trên giao diện; key gốc không khôi phục được. */
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NULL
BEGIN
    CREATE TABLE ApiKeys (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL REFERENCES Users(UserId),
        Name NVARCHAR(100) NOT NULL,
        KeyHash NVARCHAR(64) NOT NULL,
        Prefix NVARCHAR(20) NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        LastUsedAt DATETIME NULL
    );
END
IF OBJECT_ID('dbo.Plans', 'U') IS NULL
BEGIN
    CREATE TABLE Plans (
        PlanId INT IDENTITY(1,1) PRIMARY KEY,
        Name NVARCHAR(100) NOT NULL,
        Category NVARCHAR(30) NOT NULL CHECK (Category IN ('VPS','GPU','Storage','API')),
        CpuCores INT NOT NULL DEFAULT 0 CHECK (CpuCores >= 0),
        RamGb INT NOT NULL DEFAULT 0 CHECK (RamGb >= 0),
        SsdGb INT NOT NULL DEFAULT 0 CHECK (SsdGb >= 0),
        GpuCount INT NOT NULL DEFAULT 0 CHECK (GpuCount >= 0),
        PricePerHour DECIMAL(18,0) NOT NULL DEFAULT 0 CHECK (PricePerHour >= 0),
        PricePerMonth DECIMAL(18,0) NOT NULL CHECK (PricePerMonth >= 0),
        Description NVARCHAR(500) NULL,
        IsActive BIT NOT NULL DEFAULT 1
    );
END

IF OBJECT_ID('dbo.Nodes', 'U') IS NULL
BEGIN
    CREATE TABLE Nodes (
        NodeId INT IDENTITY(1,1) PRIMARY KEY,
        Name NVARCHAR(100) NOT NULL,
        Location NVARCHAR(100) NULL,
        CpuTotal INT NOT NULL CHECK (CpuTotal >= 0),
        CpuUsed INT NOT NULL DEFAULT 0 CHECK (CpuUsed >= 0),
        RamTotalGb INT NOT NULL CHECK (RamTotalGb >= 0),
        RamUsedGb INT NOT NULL DEFAULT 0 CHECK (RamUsedGb >= 0),
        SsdTotalGb INT NOT NULL CHECK (SsdTotalGb >= 0),
        SsdUsedGb INT NOT NULL DEFAULT 0 CHECK (SsdUsedGb >= 0),
        GpuTotal INT NOT NULL DEFAULT 0 CHECK (GpuTotal >= 0),
        GpuUsed INT NOT NULL DEFAULT 0 CHECK (GpuUsed >= 0),
        IsActive BIT NOT NULL DEFAULT 1,
        CONSTRAINT CK_Nodes_Cpu CHECK (CpuUsed <= CpuTotal),
        CONSTRAINT CK_Nodes_Ram CHECK (RamUsedGb <= RamTotalGb),
        CONSTRAINT CK_Nodes_Ssd CHECK (SsdUsedGb <= SsdTotalGb),
        CONSTRAINT CK_Nodes_Gpu CHECK (GpuUsed <= GpuTotal)
    );
END

IF OBJECT_ID('dbo.Wallets', 'U') IS NULL
BEGIN
    CREATE TABLE Wallets (
        WalletId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL UNIQUE REFERENCES Users(UserId),
        Balance DECIMAL(18,0) NOT NULL DEFAULT 0 CHECK (Balance >= 0)
    );
END

IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NULL
BEGIN
    CREATE TABLE VirtualMachines (
        VmId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL REFERENCES Users(UserId),
        PlanId INT NOT NULL REFERENCES Plans(PlanId),
        NodeId INT NOT NULL REFERENCES Nodes(NodeId),
        OsName NVARCHAR(50) NOT NULL DEFAULT 'Ubuntu 22.04',
        IpAddress NVARCHAR(50) NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Running'
            CHECK (Status IN ('Running','Stopped','Suspended','Cancelled')),
        StartAt DATETIME NOT NULL DEFAULT GETDATE(),
        ExpireAt DATETIME NOT NULL
    );
END

/* Ảnh chụp trạng thái máy ảo (mô phỏng): chỉ ghi siêu dữ liệu,
   không sao lưu đĩa thật. Xóa máy/hủy máy không tự xóa snapshot. */
IF OBJECT_ID('dbo.Snapshots', 'U') IS NULL
BEGIN
    CREATE TABLE Snapshots (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        VmId INT NOT NULL REFERENCES VirtualMachines(VmId),
        Name NVARCHAR(100) NOT NULL,
        SizeGB DECIMAL(10,2) NOT NULL CHECK (SizeGB > 0),
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
/* Quy tắc tường lửa theo máy (mô phỏng): chỉ ghi cấu hình,
   chưa áp lên firewall thật của máy chủ. */
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NULL
BEGIN
    CREATE TABLE FirewallRules (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        VmId INT NOT NULL REFERENCES VirtualMachines(VmId),
        Port INT NOT NULL CHECK (Port BETWEEN 1 AND 65535),
        Protocol NVARCHAR(10) NOT NULL CHECK (Protocol IN ('TCP','UDP')),
        Action NVARCHAR(10) NOT NULL CHECK (Action IN ('Allow','Deny')),
        SourceIp NVARCHAR(45) NOT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
/* Cài đặt hệ thống mô phỏng (Admin/SystemSettings.aspx):
   bảo trì, % giảm giá theo kỳ, thưởng giới thiệu. */
IF OBJECT_ID('dbo.Settings', 'U') IS NULL
BEGIN
    CREATE TABLE Settings (
        [Key] NVARCHAR(100) NOT NULL PRIMARY KEY,
        [Value] NVARCHAR(500) NOT NULL
    );
END

IF OBJECT_ID('dbo.Transactions', 'U') IS NULL
BEGIN
    CREATE TABLE Transactions (
        TransactionId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL REFERENCES Users(UserId),
        Type NVARCHAR(30) NOT NULL,
        Amount DECIMAL(18,0) NOT NULL,
        Note NVARCHAR(300) NULL,
        /* Token chống bấm đúp/F5: unique theo (UserId, IdempotencyKey)
           ở index lọc phía dưới; giao dịch nội bộ để NULL. */
        IdempotencyKey NVARCHAR(64) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END

IF OBJECT_ID('dbo.Invoices', 'U') IS NULL
BEGIN
    CREATE TABLE Invoices (
        InvoiceId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL REFERENCES Users(UserId),
        VmId INT NULL REFERENCES VirtualMachines(VmId),
        Amount DECIMAL(18,0) NOT NULL,
        RefundedAmount DECIMAL(18,0) NOT NULL CONSTRAINT DF_Invoices_RefundedAmount DEFAULT 0,
        DiscountPercent INT NOT NULL DEFAULT 0 CHECK (DiscountPercent BETWEEN 0 AND 100),
        Status NVARCHAR(20) NOT NULL DEFAULT 'Paid' CHECK (Status IN ('Paid','Unpaid','Refunded')),
        /* Kỳ đã thanh toán của hóa đơn: gia hạn sớm kỳ sau bắt đầu khi kỳ
           trước kết thúc, hủy máy hoàn theo từng kỳ không chồng/trùng. */
        PeriodStart DATETIME NULL,
        PeriodEnd DATETIME NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END

IF OBJECT_ID('dbo.Coupons', 'U') IS NULL
BEGIN
    CREATE TABLE Coupons (
        CouponId INT IDENTITY(1,1) PRIMARY KEY,
        Code NVARCHAR(50) NOT NULL UNIQUE,
        DiscountPercent INT NOT NULL CHECK (DiscountPercent BETWEEN 1 AND 100),
        PlanId INT NULL REFERENCES Plans(PlanId),
        MaxUses INT NOT NULL DEFAULT 100 CHECK (MaxUses > 0),
        UsedCount INT NOT NULL DEFAULT 0 CHECK (UsedCount >= 0),
        ExpiresAt DATETIME NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1
    );
END

IF OBJECT_ID('dbo.UsageLogs', 'U') IS NULL
BEGIN
    CREATE TABLE UsageLogs (
        UsageId INT IDENTITY(1,1) PRIMARY KEY,
        VmId INT NOT NULL REFERENCES VirtualMachines(VmId),
        CpuPercent INT NOT NULL DEFAULT 0 CHECK (CpuPercent BETWEEN 0 AND 100),
        RamPercent INT NOT NULL DEFAULT 0 CHECK (RamPercent BETWEEN 0 AND 100),
        BandwidthMb BIGINT NOT NULL DEFAULT 0,
        RecordedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END

IF OBJECT_ID('dbo.SupportTickets', 'U') IS NULL
BEGIN
    CREATE TABLE SupportTickets (
        TicketId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL REFERENCES Users(UserId),
        VmId INT NULL REFERENCES VirtualMachines(VmId),
        Title NVARCHAR(200) NOT NULL,
        Content NVARCHAR(2000) NOT NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Open'
            CHECK (Status IN ('Open','InProgress','Resolved','Closed')),
        AssignedTo INT NULL REFERENCES Users(UserId),
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END

IF OBJECT_ID('dbo.AuditLogs', 'U') IS NULL
BEGIN
    CREATE TABLE AuditLogs (
        AuditId INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NULL REFERENCES Users(UserId),
        Action NVARCHAR(100) NOT NULL,
        Detail NVARCHAR(500) NULL,
        IpAddress NVARCHAR(50) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

/* ---------- Bổ sung đủ cột cho DB cũ (idempotent) ---------- */
/* Bảng đã có từ bản cũ mà thiếu cột nào thì thêm cột đó kèm DEFAULT để
   không lỗi trên dữ liệu cũ; cột khóa chính identity của bảng cũ được
   giữ nguyên. Chạy lại: COL_LENGTH đã có giá trị nên bỏ qua hết. */
IF OBJECT_ID('dbo.Roles', 'U') IS NOT NULL AND COL_LENGTH('dbo.Roles', 'Name') IS NULL
    ALTER TABLE Roles ADD Name NVARCHAR(50) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'RoleId') IS NULL
    ALTER TABLE Users ADD RoleId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'FullName') IS NULL
    ALTER TABLE Users ADD FullName NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'Phone') IS NULL
    ALTER TABLE Users ADD Phone NVARCHAR(20) NULL;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'Email') IS NULL
    ALTER TABLE Users ADD Email NVARCHAR(150) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'PasswordHash') IS NULL
    ALTER TABLE Users ADD PasswordHash NVARCHAR(300) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'FailedLoginCount') IS NULL
    ALTER TABLE Users ADD FailedLoginCount INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'LockedUntil') IS NULL
    ALTER TABLE Users ADD LockedUntil DATETIME NULL;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'IsActive') IS NULL
    ALTER TABLE Users ADD IsActive BIT NOT NULL DEFAULT 1;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'CreatedAt') IS NULL
    ALTER TABLE Users ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'ReferredByUserId') IS NULL
    ALTER TABLE Users ADD ReferredByUserId INT NULL;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'LastSeenAt') IS NULL
    ALTER TABLE Users ADD LastSeenAt DATETIME NULL;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND COL_LENGTH('dbo.Users', 'SessionVersion') IS NULL
    ALTER TABLE dbo.Users ADD SessionVersion INT NOT NULL CONSTRAINT DF_Users_SessionVersion DEFAULT 1;
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'UserId') IS NULL
    ALTER TABLE ApiKeys ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'Name') IS NULL
    ALTER TABLE ApiKeys ADD Name NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'KeyHash') IS NULL
    ALTER TABLE ApiKeys ADD KeyHash NVARCHAR(64) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'Prefix') IS NULL
    ALTER TABLE ApiKeys ADD Prefix NVARCHAR(20) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'IsActive') IS NULL
    ALTER TABLE ApiKeys ADD IsActive BIT NOT NULL DEFAULT 1;
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'CreatedAt') IS NULL
    ALTER TABLE ApiKeys ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND COL_LENGTH('dbo.ApiKeys', 'LastUsedAt') IS NULL
    ALTER TABLE ApiKeys ADD LastUsedAt DATETIME NULL;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'Name') IS NULL
    ALTER TABLE Plans ADD Name NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'Category') IS NULL
    ALTER TABLE Plans ADD Category NVARCHAR(30) NOT NULL DEFAULT 'VPS';
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'CpuCores') IS NULL
    ALTER TABLE Plans ADD CpuCores INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'RamGb') IS NULL
    ALTER TABLE Plans ADD RamGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'SsdGb') IS NULL
    ALTER TABLE Plans ADD SsdGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'GpuCount') IS NULL
    ALTER TABLE Plans ADD GpuCount INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'PricePerHour') IS NULL
    ALTER TABLE Plans ADD PricePerHour DECIMAL(18,0) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'PricePerMonth') IS NULL
    ALTER TABLE Plans ADD PricePerMonth DECIMAL(18,0) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'Description') IS NULL
    ALTER TABLE Plans ADD Description NVARCHAR(500) NULL;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'IsActive') IS NULL
    ALTER TABLE Plans ADD IsActive BIT NOT NULL DEFAULT 1;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'BillingCycle') IS NULL
    ALTER TABLE Plans ADD BillingCycle NVARCHAR(10) NOT NULL CONSTRAINT DF_Plans_BillingCycle DEFAULT 'Monthly';
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'SalePercent') IS NULL
    ALTER TABLE Plans ADD SalePercent INT NOT NULL CONSTRAINT DF_Plans_SalePercent DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'Name') IS NULL
    ALTER TABLE Nodes ADD Name NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'Location') IS NULL
    ALTER TABLE Nodes ADD Location NVARCHAR(100) NULL;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'CpuTotal') IS NULL
    ALTER TABLE Nodes ADD CpuTotal INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'CpuUsed') IS NULL
    ALTER TABLE Nodes ADD CpuUsed INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'RamTotalGb') IS NULL
    ALTER TABLE Nodes ADD RamTotalGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'RamUsedGb') IS NULL
    ALTER TABLE Nodes ADD RamUsedGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'SsdTotalGb') IS NULL
    ALTER TABLE Nodes ADD SsdTotalGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'SsdUsedGb') IS NULL
    ALTER TABLE Nodes ADD SsdUsedGb INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'GpuTotal') IS NULL
    ALTER TABLE Nodes ADD GpuTotal INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'GpuUsed') IS NULL
    ALTER TABLE Nodes ADD GpuUsed INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Nodes', 'U') IS NOT NULL AND COL_LENGTH('dbo.Nodes', 'IsActive') IS NULL
    ALTER TABLE Nodes ADD IsActive BIT NOT NULL DEFAULT 1;
IF OBJECT_ID('dbo.Wallets', 'U') IS NOT NULL AND COL_LENGTH('dbo.Wallets', 'UserId') IS NULL
    ALTER TABLE Wallets ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Wallets', 'U') IS NOT NULL AND COL_LENGTH('dbo.Wallets', 'Balance') IS NULL
    ALTER TABLE Wallets ADD Balance DECIMAL(18,0) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'UserId') IS NULL
    ALTER TABLE VirtualMachines ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'PlanId') IS NULL
    ALTER TABLE VirtualMachines ADD PlanId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'NodeId') IS NULL
    ALTER TABLE VirtualMachines ADD NodeId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'OsName') IS NULL
    ALTER TABLE VirtualMachines ADD OsName NVARCHAR(50) NOT NULL DEFAULT N'Ubuntu 22.04';
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'IpAddress') IS NULL
    ALTER TABLE VirtualMachines ADD IpAddress NVARCHAR(50) NULL;
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'Status') IS NULL
    ALTER TABLE VirtualMachines ADD Status NVARCHAR(20) NOT NULL DEFAULT 'Stopped';
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'StartAt') IS NULL
    ALTER TABLE VirtualMachines ADD StartAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND COL_LENGTH('dbo.VirtualMachines', 'ExpireAt') IS NULL
    ALTER TABLE VirtualMachines ADD ExpireAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Snapshots', 'U') IS NOT NULL AND COL_LENGTH('dbo.Snapshots', 'VmId') IS NULL
    ALTER TABLE Snapshots ADD VmId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Snapshots', 'U') IS NOT NULL AND COL_LENGTH('dbo.Snapshots', 'Name') IS NULL
    ALTER TABLE Snapshots ADD Name NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Snapshots', 'U') IS NOT NULL AND COL_LENGTH('dbo.Snapshots', 'SizeGB') IS NULL
    ALTER TABLE Snapshots ADD SizeGB DECIMAL(10,2) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Snapshots', 'U') IS NOT NULL AND COL_LENGTH('dbo.Snapshots', 'CreatedAt') IS NULL
    ALTER TABLE Snapshots ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'VmId') IS NULL
    ALTER TABLE FirewallRules ADD VmId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'Port') IS NULL
    ALTER TABLE FirewallRules ADD Port INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'Protocol') IS NULL
    ALTER TABLE FirewallRules ADD Protocol NVARCHAR(10) NOT NULL DEFAULT 'TCP';
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'Action') IS NULL
    ALTER TABLE FirewallRules ADD Action NVARCHAR(10) NOT NULL DEFAULT 'Deny';
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'SourceIp') IS NULL
    ALTER TABLE FirewallRules ADD SourceIp NVARCHAR(45) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'CreatedAt') IS NULL
    ALTER TABLE FirewallRules ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Settings', 'U') IS NOT NULL AND COL_LENGTH('dbo.Settings', 'Key') IS NULL
    ALTER TABLE Settings ADD [Key] NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Settings', 'U') IS NOT NULL AND COL_LENGTH('dbo.Settings', 'Value') IS NULL
    ALTER TABLE Settings ADD [Value] NVARCHAR(500) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'UserId') IS NULL
    ALTER TABLE Transactions ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'Type') IS NULL
    ALTER TABLE Transactions ADD Type NVARCHAR(30) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'Amount') IS NULL
    ALTER TABLE Transactions ADD Amount DECIMAL(18,0) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'Note') IS NULL
    ALTER TABLE Transactions ADD Note NVARCHAR(300) NULL;
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'IdempotencyKey') IS NULL
    ALTER TABLE Transactions ADD IdempotencyKey NVARCHAR(64) NULL;
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND COL_LENGTH('dbo.Transactions', 'CreatedAt') IS NULL
    ALTER TABLE Transactions ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'UserId') IS NULL
    ALTER TABLE Invoices ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'VmId') IS NULL
    ALTER TABLE Invoices ADD VmId INT NULL;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'Amount') IS NULL
    ALTER TABLE Invoices ADD Amount DECIMAL(18,0) NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'RefundedAmount') IS NULL
    ALTER TABLE dbo.Invoices ADD RefundedAmount DECIMAL(18,0) NOT NULL CONSTRAINT DF_Invoices_RefundedAmount DEFAULT 0;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'DiscountPercent') IS NULL
    ALTER TABLE Invoices ADD DiscountPercent INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'Status') IS NULL
    ALTER TABLE Invoices ADD Status NVARCHAR(20) NOT NULL DEFAULT 'Paid';
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'PeriodStart') IS NULL
    ALTER TABLE Invoices ADD PeriodStart DATETIME NULL;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'PeriodEnd') IS NULL
    ALTER TABLE Invoices ADD PeriodEnd DATETIME NULL;
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND COL_LENGTH('dbo.Invoices', 'CreatedAt') IS NULL
    ALTER TABLE Invoices ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'Code') IS NULL
    ALTER TABLE Coupons ADD Code NVARCHAR(50) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'DiscountPercent') IS NULL
    ALTER TABLE Coupons ADD DiscountPercent INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'PlanId') IS NULL
    ALTER TABLE Coupons ADD PlanId INT NULL;
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'MaxUses') IS NULL
    ALTER TABLE Coupons ADD MaxUses INT NOT NULL DEFAULT 100;
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'UsedCount') IS NULL
    ALTER TABLE Coupons ADD UsedCount INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'ExpiresAt') IS NULL
    ALTER TABLE Coupons ADD ExpiresAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.Coupons', 'U') IS NOT NULL AND COL_LENGTH('dbo.Coupons', 'IsActive') IS NULL
    ALTER TABLE Coupons ADD IsActive BIT NOT NULL DEFAULT 1;
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.UsageLogs', 'VmId') IS NULL
    ALTER TABLE UsageLogs ADD VmId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.UsageLogs', 'CpuPercent') IS NULL
    ALTER TABLE UsageLogs ADD CpuPercent INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.UsageLogs', 'RamPercent') IS NULL
    ALTER TABLE UsageLogs ADD RamPercent INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.UsageLogs', 'BandwidthMb') IS NULL
    ALTER TABLE UsageLogs ADD BandwidthMb BIGINT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.UsageLogs', 'RecordedAt') IS NULL
    ALTER TABLE UsageLogs ADD RecordedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'UserId') IS NULL
    ALTER TABLE SupportTickets ADD UserId INT NOT NULL DEFAULT 0;
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'VmId') IS NULL
    ALTER TABLE SupportTickets ADD VmId INT NULL;
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'Title') IS NULL
    ALTER TABLE SupportTickets ADD Title NVARCHAR(200) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'Content') IS NULL
    ALTER TABLE SupportTickets ADD Content NVARCHAR(2000) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'Status') IS NULL
    ALTER TABLE SupportTickets ADD Status NVARCHAR(20) NOT NULL DEFAULT 'Open';
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'AssignedTo') IS NULL
    ALTER TABLE SupportTickets ADD AssignedTo INT NULL;
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'CreatedAt') IS NULL
    ALTER TABLE SupportTickets ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.SupportTickets', 'UpdatedAt') IS NULL
    ALTER TABLE SupportTickets ADD UpdatedAt DATETIME NOT NULL DEFAULT (GETDATE());
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.AuditLogs', 'UserId') IS NULL
    ALTER TABLE AuditLogs ADD UserId INT NULL;
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.AuditLogs', 'Action') IS NULL
    ALTER TABLE AuditLogs ADD Action NVARCHAR(100) NOT NULL DEFAULT N'';
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.AuditLogs', 'Detail') IS NULL
    ALTER TABLE AuditLogs ADD Detail NVARCHAR(500) NULL;
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.AuditLogs', 'IpAddress') IS NULL
    ALTER TABLE AuditLogs ADD IpAddress NVARCHAR(50) NULL;
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND COL_LENGTH('dbo.AuditLogs', 'CreatedAt') IS NULL
    ALTER TABLE AuditLogs ADD CreatedAt DATETIME NOT NULL DEFAULT (GETDATE());

GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
/* Index tạo ở batch RIÊNG sau khi đã đủ cột: SQL Server biên dịch cả batch
   trước khi chạy, nên nếu CREATE INDEX nằm cùng batch với ALTER TABLE ADD
   cột (vd IdempotencyKey) thì DB cũ thiếu cột sẽ lỗi Invalid column name
   ngay lúc biên dịch, dù ALTER ở phía trên. GO tách batch để cột đã tồn
   tại thật trước khi index được biên dịch. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ApiKeys_UserId_IsActive' AND object_id = OBJECT_ID('dbo.ApiKeys'))
    CREATE INDEX IX_ApiKeys_UserId_IsActive ON ApiKeys(UserId, IsActive);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Snapshots_VmId_CreatedAt' AND object_id = OBJECT_ID('dbo.Snapshots'))
    CREATE INDEX IX_Snapshots_VmId_CreatedAt ON Snapshots(VmId, CreatedAt DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_FirewallRules_VmId' AND object_id = OBJECT_ID('dbo.FirewallRules'))
    CREATE INDEX IX_FirewallRules_VmId ON FirewallRules(VmId, Port);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Transactions_UserId_IdempotencyKey' AND object_id = OBJECT_ID('dbo.Transactions'))
    CREATE UNIQUE INDEX UX_Transactions_UserId_IdempotencyKey
        ON Transactions(UserId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
GO
/* ---------- Dữ liệu mẫu (chỉ chèn khi chưa có) ---------- */
INSERT INTO Roles(Name)
SELECT v.Name FROM (VALUES ('Admin'), ('Technician'), ('Customer')) AS v(Name)
WHERE NOT EXISTS (SELECT 1 FROM Roles r WHERE r.Name = v.Name);

INSERT INTO Users(RoleId, FullName, Email, PasswordHash)
SELECT r.RoleId, v.FullName, v.Email, v.PasswordHash
FROM (VALUES
    ('Admin', N'Quản trị viên', 'admin@cloudcampus.local',
     '100000.ctjCVBgf6d5kXSw5qsRIlg==.AE0qGgvJoGnvpNoee4Oa50JpjfrTNNbOKQzO5qUMfZw='),
    ('Technician', N'Kỹ thuật viên', 'tech@cloudcampus.local',
     '100000.8ReVGi3I8jeAMW8EFF3a4g==.Uzhgv/Db97kXLylg12KnZuaFjDwuFeR9XUWGXcpqdUg='),
    ('Customer', N'Sinh viên mẫu', 'user@cloudcampus.local',
     '100000.ayrGz/rgPpmSNcRcQ/quAw==.s5W42g5o7Mdf0voCveG46hkK9a4qspM9fG7IceIa8wI=')
) AS v(RoleName, FullName, Email, PasswordHash)
JOIN Roles r ON r.Name = v.RoleName
WHERE NOT EXISTS (SELECT 1 FROM Users u WHERE u.Email = v.Email);

INSERT INTO Wallets(UserId, Balance)
SELECT u.UserId, CASE WHEN u.Email = 'user@cloudcampus.local' THEN 500000 ELSE 0 END
FROM Users u
WHERE NOT EXISTS (SELECT 1 FROM Wallets w WHERE w.UserId = u.UserId);

INSERT INTO Plans(Name, Category, CpuCores, RamGb, SsdGb, GpuCount, PricePerHour, PricePerMonth, Description)
SELECT v.Name, v.Category, v.CpuCores, v.RamGb, v.SsdGb, v.GpuCount, v.PricePerHour, v.PricePerMonth, v.Description
FROM (VALUES
    (N'VPS Sinh viên S', 'VPS', 2, 4, 40, 0, 300, 99000, N'Làm bài tập, chạy web nhỏ, học Linux'),
    (N'VPS Sinh viên M', 'VPS', 4, 8, 80, 0, 600, 189000, N'Đồ án nhóm, database, Docker cơ bản'),
    (N'VPS Pro L', 'VPS', 8, 16, 160, 0, 1200, 359000, N'Chạy nhiều dịch vụ, CI/CD'),
    (N'GPU Train AI T4', 'GPU', 4, 16, 100, 1, 8000, 2900000, N'Train YOLO/LLM nhỏ theo giờ, tính tiền linh hoạt'),
    (N'GPU Train AI A10', 'GPU', 8, 32, 200, 1, 15000, 5400000, N'Fine-tune model lớn hơn, batch size cao'),
    (N'Lưu trữ 500GB', 'Storage', 0, 0, 500, 0, 100, 49000, N'Backup dataset, ảnh, tài liệu đồ án'),
    (N'Gói API AI 1M token', 'API', 0, 0, 0, 0, 0, 149000, N'API LLM cho ứng dụng sinh viên')
) AS v(Name, Category, CpuCores, RamGb, SsdGb, GpuCount, PricePerHour, PricePerMonth, Description)
WHERE NOT EXISTS (SELECT 1 FROM Plans p WHERE p.Name = v.Name);

INSERT INTO Nodes(Name, Location, CpuTotal, RamTotalGb, SsdTotalGb, GpuTotal)
SELECT v.Name, v.Location, v.CpuTotal, v.RamTotalGb, v.SsdTotalGb, v.GpuTotal
FROM (VALUES
    (N'Node Đồng Tháp 01', N'Phòng lab trường', 64, 256, 4000, 4),
    (N'Node Cần Thơ 01', N'Trung tâm dữ liệu thuê', 128, 512, 8000, 8)
) AS v(Name, Location, CpuTotal, RamTotalGb, SsdTotalGb, GpuTotal)
WHERE NOT EXISTS (SELECT 1 FROM Nodes n WHERE n.Name = v.Name);

INSERT INTO Settings([Key], [Value])
SELECT v.[Key], v.[Value]
FROM (VALUES
    ('maintenance_mode', '0'),
    ('maintenance_message', N'Hệ thống đang bảo trì theo kế hoạch. Máy ảo hiện tại vẫn hoạt động; vui lòng quay lại sau ít phút.'),
    ('term_discount_3m', '5'),
    ('term_discount_6m', '10'),
    ('term_discount_12m', '15'),
    ('referral_reward', '20000')
) AS v([Key], [Value])
WHERE NOT EXISTS (SELECT 1 FROM Settings st WHERE st.[Key] = v.[Key]);

INSERT INTO Coupons(Code, DiscountPercent, PlanId, MaxUses, ExpiresAt)
SELECT 'SINHVIEN20', 20, NULL, 200, DATEADD(MONTH, 3, GETDATE())
WHERE NOT EXISTS (SELECT 1 FROM Coupons WHERE Code = 'SINHVIEN20');

INSERT INTO Coupons(Code, DiscountPercent, PlanId, MaxUses, ExpiresAt)
SELECT 'GPU10', 10, p.PlanId, 50, DATEADD(MONTH, 1, GETDATE())
FROM (SELECT TOP 1 PlanId FROM Plans WHERE Name = N'GPU Train AI T4' ORDER BY PlanId) p
WHERE NOT EXISTS (SELECT 1 FROM Coupons WHERE Code = 'GPU10');
GO

-- Index tối ưu quy mô 10.000+ người dùng (idempotent)
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Users_LastSeenAt' AND object_id=OBJECT_ID('dbo.Users'))
    CREATE INDEX IX_Users_LastSeenAt ON dbo.Users(LastSeenAt DESC) INCLUDE (IsActive, RoleId);
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_VirtualMachines_Status_ExpireAt' AND object_id=OBJECT_ID('dbo.VirtualMachines'))
    CREATE INDEX IX_VirtualMachines_Status_ExpireAt ON dbo.VirtualMachines(Status, ExpireAt) INCLUDE (StartAt, UserId, PlanId, NodeId);
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_VirtualMachines_UserId_VmId' AND object_id=OBJECT_ID('dbo.VirtualMachines'))
    CREATE INDEX IX_VirtualMachines_UserId_VmId ON dbo.VirtualMachines(UserId, VmId DESC);
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Transactions_Type_CreatedAt' AND object_id=OBJECT_ID('dbo.Transactions'))
    CREATE INDEX IX_Transactions_Type_CreatedAt ON dbo.Transactions(Type, CreatedAt) INCLUDE (Amount);
IF OBJECT_ID('dbo.Transactions', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Transactions_UserId_TransactionId' AND object_id=OBJECT_ID('dbo.Transactions'))
    CREATE INDEX IX_Transactions_UserId_TransactionId ON dbo.Transactions(UserId, TransactionId DESC);
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Invoices_VmId_UserId_Status' AND object_id=OBJECT_ID('dbo.Invoices'))
    CREATE INDEX IX_Invoices_VmId_UserId_Status ON dbo.Invoices(VmId, UserId, Status) INCLUDE (Amount, CreatedAt, PeriodStart, PeriodEnd);
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Invoices_UserId_InvoiceId' AND object_id=OBJECT_ID('dbo.Invoices'))
    CREATE INDEX IX_Invoices_UserId_InvoiceId ON dbo.Invoices(UserId, InvoiceId DESC);
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_UsageLogs_VmId_RecordedAt' AND object_id=OBJECT_ID('dbo.UsageLogs'))
    CREATE INDEX IX_UsageLogs_VmId_RecordedAt ON dbo.UsageLogs(VmId, RecordedAt DESC, UsageId DESC) INCLUDE (CpuPercent, RamPercent, BandwidthMb);
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_AuditLogs_UserId_AuditId' AND object_id=OBJECT_ID('dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_UserId_AuditId ON dbo.AuditLogs(UserId, AuditId DESC);
IF OBJECT_ID('dbo.SupportTickets', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_SupportTickets_Open' AND object_id=OBJECT_ID('dbo.SupportTickets'))
    CREATE INDEX IX_SupportTickets_Open ON dbo.SupportTickets(Status) WHERE Status = 'Open';
GO

GO
-- Soft-delete & thời gian tạo gói (idempotent)
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'CreatedAt') IS NULL
    ALTER TABLE dbo.Plans ADD CreatedAt DATETIME NOT NULL CONSTRAINT DF_Plans_CreatedAt DEFAULT GETDATE();
IF OBJECT_ID('dbo.FirewallRules', 'U') IS NOT NULL AND COL_LENGTH('dbo.FirewallRules', 'IsActive') IS NULL
    ALTER TABLE dbo.FirewallRules ADD IsActive BIT NOT NULL CONSTRAINT DF_FirewallRules_IsActive DEFAULT 1;
IF OBJECT_ID('dbo.Snapshots', 'U') IS NOT NULL AND COL_LENGTH('dbo.Snapshots', 'IsActive') IS NULL
    ALTER TABLE dbo.Snapshots ADD IsActive BIT NOT NULL CONSTRAINT DF_Snapshots_IsActive DEFAULT 1;
GO

GO
-- Trạng thái chi tiết của gói dịch vụ (Active / Scheduled / OutOfStock / Discontinued)
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND COL_LENGTH('dbo.Plans', 'PlanStatus') IS NULL
    ALTER TABLE dbo.Plans ADD PlanStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_Plans_PlanStatus DEFAULT 'Active';
GO

GO
-- Hệ thống Chat hỗ trợ & phân công KTV tối ưu công việc (idempotent)
IF OBJECT_ID('dbo.ChatThreads', 'U') IS NULL
CREATE TABLE dbo.ChatThreads (
    ThreadId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerUserId INT NOT NULL REFERENCES Users(UserId),
    AssignedTechUserId INT NULL REFERENCES Users(UserId),
    Subject NVARCHAR(150) NOT NULL,
    Status NVARCHAR(20) NOT NULL DEFAULT 'Open',
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
);
IF OBJECT_ID('dbo.ChatMessages', 'U') IS NULL
CREATE TABLE dbo.ChatMessages (
    MessageId INT IDENTITY(1,1) PRIMARY KEY,
    ThreadId INT NOT NULL REFERENCES ChatThreads(ThreadId),
    SenderUserId INT NOT NULL REFERENCES Users(UserId),
    SenderRole NVARCHAR(20) NOT NULL,
    Body NVARCHAR(1000) NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
);
IF OBJECT_ID('dbo.ChatThreads', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ChatThreads_Assigned_Status' AND object_id=OBJECT_ID('dbo.ChatThreads'))
    CREATE INDEX IX_ChatThreads_Assigned_Status ON dbo.ChatThreads(AssignedTechUserId, Status, UpdatedAt DESC);
IF OBJECT_ID('dbo.ChatThreads', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ChatThreads_Customer' AND object_id=OBJECT_ID('dbo.ChatThreads'))
    CREATE INDEX IX_ChatThreads_Customer ON dbo.ChatThreads(CustomerUserId, UpdatedAt DESC);
IF OBJECT_ID('dbo.ChatMessages', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_ChatMessages_ThreadId' AND object_id=OBJECT_ID('dbo.ChatMessages'))
    CREATE INDEX IX_ChatMessages_ThreadId ON dbo.ChatMessages(ThreadId, MessageId ASC);
GO

/* ---------- Ràng buộc toàn vẹn dữ liệu & index bổ sung (idempotent) ---------- */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Plans_SalePercent')
    ALTER TABLE dbo.Plans ADD CONSTRAINT CK_Plans_SalePercent CHECK (SalePercent BETWEEN 0 AND 90);
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Plans_BillingCycle')
    ALTER TABLE dbo.Plans ADD CONSTRAINT CK_Plans_BillingCycle CHECK (BillingCycle IN ('Monthly', 'Yearly'));
IF OBJECT_ID('dbo.Plans', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Plans_PlanStatus')
    ALTER TABLE dbo.Plans ADD CONSTRAINT CK_Plans_PlanStatus CHECK (PlanStatus IN ('Active', 'Scheduled', 'OutOfStock', 'Discontinued'));
IF OBJECT_ID('dbo.Invoices', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Invoices_Amount')
    ALTER TABLE dbo.Invoices ADD CONSTRAINT CK_Invoices_Amount CHECK (Amount >= 0);
IF OBJECT_ID('dbo.ChatThreads', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ChatThreads_Status')
    ALTER TABLE dbo.ChatThreads ADD CONSTRAINT CK_ChatThreads_Status CHECK (Status IN ('Open', 'InProgress', 'Closed'));
IF OBJECT_ID('dbo.ChatMessages', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ChatMessages_SenderRole')
    ALTER TABLE dbo.ChatMessages ADD CONSTRAINT CK_ChatMessages_SenderRole CHECK (SenderRole IN ('Customer', 'Technician', 'Admin'));
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Users_FailedLoginCount')
    ALTER TABLE dbo.Users ADD CONSTRAINT CK_Users_FailedLoginCount CHECK (FailedLoginCount >= 0);
IF OBJECT_ID('dbo.UsageLogs', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_UsageLogs_BandwidthMb')
    ALTER TABLE dbo.UsageLogs ADD CONSTRAINT CK_UsageLogs_BandwidthMb CHECK (BandwidthMb >= 0);
IF OBJECT_ID('dbo.VirtualMachines', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_VirtualMachines_Dates')
    ALTER TABLE dbo.VirtualMachines ADD CONSTRAINT CK_VirtualMachines_Dates CHECK (ExpireAt >= StartAt);
IF OBJECT_ID('dbo.ApiKeys', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ApiKeys_KeyHash' AND object_id = OBJECT_ID('dbo.ApiKeys'))
    CREATE INDEX IX_ApiKeys_KeyHash ON dbo.ApiKeys(KeyHash);
GO

/* ---------- Hệ thống Đơn hàng, Thanh toán & Yêu cầu Hoàn hàng/Tiền (idempotent) ---------- */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
IF OBJECT_ID('dbo.Orders', 'U') IS NULL
CREATE TABLE dbo.Orders (
    OrderId INT IDENTITY(1,1) PRIMARY KEY,
    BuyerUserId INT NOT NULL REFERENCES Users(UserId),
    Status NVARCHAR(24) NOT NULL DEFAULT 'PendingApproval'
        CONSTRAINT CK_Orders_Status CHECK (Status IN ('PendingPayment', 'PendingApproval', 'Approved', 'Rejected', 'Cancelled')),
    PaymentMethod NVARCHAR(24) NOT NULL
        CONSTRAINT CK_Orders_PaymentMethod CHECK (PaymentMethod IN ('Wallet', 'BankTransfer', 'VNPaySim')),
    PaymentRef NVARCHAR(64) NULL,
    SubtotalAmount DECIMAL(18,0) NOT NULL CONSTRAINT CK_Orders_Subtotal CHECK (SubtotalAmount >= 0),
    DiscountAmount DECIMAL(18,0) NOT NULL DEFAULT 0 CONSTRAINT CK_Orders_Discount CHECK (DiscountAmount >= 0),
    TotalAmount DECIMAL(18,0) NOT NULL CONSTRAINT CK_Orders_Total CHECK (TotalAmount >= 0),
    CouponCode NVARCHAR(50) NULL,
    BuyerNote NVARCHAR(500) NULL,
    ApprovedByUserId INT NULL REFERENCES Users(UserId),
    ApproverNote NVARCHAR(500) NULL,
    PaidAt DATETIME NULL,
    ReviewedAt DATETIME NULL,
    IdempotencyKey NVARCHAR(64) NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
);
IF OBJECT_ID('dbo.OrderItems', 'U') IS NULL
CREATE TABLE dbo.OrderItems (
    OrderItemId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL REFERENCES Orders(OrderId),
    PlanId INT NOT NULL REFERENCES Plans(PlanId),
    PlanName NVARCHAR(100) NOT NULL,
    Category NVARCHAR(20) NOT NULL,
    BillingCycle NVARCHAR(20) NOT NULL
        CONSTRAINT CK_OrderItems_Cycle CHECK (BillingCycle IN ('Monthly', 'Yearly')),
    OsName NVARCHAR(50) NOT NULL DEFAULT 'Ubuntu 22.04',
    Months INT NOT NULL CONSTRAINT CK_OrderItems_Months CHECK (Months BETWEEN 1 AND 12),
    UnitPrice DECIMAL(18,0) NOT NULL CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice >= 0),
    SalePercent INT NOT NULL DEFAULT 0 CONSTRAINT CK_OrderItems_Sale CHECK (SalePercent BETWEEN 0 AND 90),
    TermDiscountPercent INT NOT NULL DEFAULT 0 CONSTRAINT CK_OrderItems_TermDisc CHECK (TermDiscountPercent BETWEEN 0 AND 90),
    CouponDiscountPercent INT NOT NULL DEFAULT 0 CONSTRAINT CK_OrderItems_CouponDisc CHECK (CouponDiscountPercent BETWEEN 0 AND 90),
    CouponCode NVARCHAR(50) NULL,
    LineTotal DECIMAL(18,0) NOT NULL CONSTRAINT CK_OrderItems_LineTotal CHECK (LineTotal >= 0),
    ProvisionedVmId INT NULL REFERENCES VirtualMachines(VmId),
    ProvisionedInvoiceId INT NULL REFERENCES Invoices(InvoiceId),
    ItemStatus NVARCHAR(24) NOT NULL DEFAULT 'Pending'
        CONSTRAINT CK_OrderItems_Status CHECK (ItemStatus IN ('Pending', 'Provisioned', 'Failed', 'RefundRequested', 'Refunded', 'Cancelled'))
);
IF OBJECT_ID('dbo.RefundRequests', 'U') IS NULL
CREATE TABLE dbo.RefundRequests (
    RefundRequestId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NULL REFERENCES Orders(OrderId),
    OrderItemId INT NULL REFERENCES OrderItems(OrderItemId),
    VmId INT NULL REFERENCES VirtualMachines(VmId),
    InvoiceId INT NULL REFERENCES Invoices(InvoiceId),
    BuyerUserId INT NOT NULL REFERENCES Users(UserId),
    Reason NVARCHAR(500) NOT NULL,
    RequestedAmount DECIMAL(18,0) NOT NULL CONSTRAINT CK_RefundRequests_ReqAmt CHECK (RequestedAmount >= 0),
    ApprovedAmount DECIMAL(18,0) NOT NULL DEFAULT 0 CONSTRAINT CK_RefundRequests_AppAmt CHECK (ApprovedAmount >= 0),
    Status NVARCHAR(20) NOT NULL DEFAULT 'Pending'
        CONSTRAINT CK_RefundRequests_Status CHECK (Status IN ('Pending', 'Approved', 'Rejected', 'Cancelled')),
    ReviewedByUserId INT NULL REFERENCES Users(UserId),
    ReviewNote NVARCHAR(500) NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    ReviewedAt DATETIME NULL
);
IF OBJECT_ID('dbo.Orders', 'U') IS NOT NULL AND COL_LENGTH('dbo.Orders', 'CouponCode') < 100
    ALTER TABLE dbo.Orders ALTER COLUMN CouponCode NVARCHAR(50) NULL;
IF OBJECT_ID('dbo.OrderItems', 'U') IS NOT NULL AND COL_LENGTH('dbo.OrderItems', 'CouponCode') < 100
    ALTER TABLE dbo.OrderItems ALTER COLUMN CouponCode NVARCHAR(50) NULL;
IF OBJECT_ID('dbo.Orders', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Orders_Buyer_IdempotencyKey' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE UNIQUE INDEX UX_Orders_Buyer_IdempotencyKey ON dbo.Orders(BuyerUserId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
IF OBJECT_ID('dbo.Orders', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_Status_CreatedAt' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE INDEX IX_Orders_Status_CreatedAt ON dbo.Orders(Status, CreatedAt DESC);
IF OBJECT_ID('dbo.Orders', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_Buyer_OrderId' AND object_id = OBJECT_ID('dbo.Orders'))
    CREATE INDEX IX_Orders_Buyer_OrderId ON dbo.Orders(BuyerUserId, OrderId DESC);
IF OBJECT_ID('dbo.OrderItems', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OrderItems_OrderId' AND object_id = OBJECT_ID('dbo.OrderItems'))
    CREATE INDEX IX_OrderItems_OrderId ON dbo.OrderItems(OrderId);
IF OBJECT_ID('dbo.RefundRequests', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_RefundRequests_Pending_Vm' AND object_id = OBJECT_ID('dbo.RefundRequests'))
    CREATE UNIQUE INDEX UX_RefundRequests_Pending_Vm ON dbo.RefundRequests(VmId) WHERE VmId IS NOT NULL AND Status = 'Pending';
IF OBJECT_ID('dbo.RefundRequests', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_RefundRequests_Status_CreatedAt' AND object_id = OBJECT_ID('dbo.RefundRequests'))
    CREATE INDEX IX_RefundRequests_Status_CreatedAt ON dbo.RefundRequests(Status, CreatedAt DESC);
IF OBJECT_ID('dbo.RefundRequests', 'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_RefundRequests_Buyer' AND object_id = OBJECT_ID('dbo.RefundRequests'))
    CREATE INDEX IX_RefundRequests_Buyer ON dbo.RefundRequests(BuyerUserId, RefundRequestId DESC);
GO

/* ---------- Đối chiếu đủ 21 bảng ---------- */
SELECT t.TableName,
       CASE WHEN OBJECT_ID('dbo.' + t.TableName, 'U') IS NOT NULL
            THEN N'OK' ELSE N'THIẾU' END AS TrangThai
FROM (VALUES
    ('Roles'), ('Users'), ('ApiKeys'), ('Plans'), ('Nodes'), ('Wallets'),
    ('VirtualMachines'), ('Snapshots'), ('FirewallRules'), ('Settings'),
    ('Transactions'), ('Invoices'), ('Coupons'), ('UsageLogs'),
    ('SupportTickets'), ('AuditLogs'), ('ChatThreads'), ('ChatMessages'),
    ('Orders'), ('OrderItems'), ('RefundRequests')
) AS t(TableName);
GO
PRINT N'CloudCampus database sẵn sàng (21/21 bảng, script idempotent, chạy lại không xóa dữ liệu).';
GO
