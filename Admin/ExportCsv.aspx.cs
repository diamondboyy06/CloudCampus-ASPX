using System;
using System.Data;
using System.Globalization;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    /// <summary>
    /// Xuất CSV cho quản trị viên: doanh thu theo tháng, giao dịch, người dùng.
    /// Xuất bằng nút postback với CommandArgument thuộc whitelist cố định;
    /// SQL là chuỗi tĩnh theo từng loại, không nối dữ liệu người dùng vào SQL.
    /// </summary>
    public partial class AdminExportCsv : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
        }

        protected void btnExport_Command(object sender, CommandEventArgs e)
        {
            // Kiểm tra quyền lại ngay trước khi xuất, không chỉ dựa vào Page_Load.
            AuthHelper.RequireRole(Roles.Admin);

            string type = e.CommandArgument as string;
            string sql;
            string filePrefix;
            switch (type)
            {
                case "revenue":
                    // Doanh thu ròng: thuê/gia hạn/Docker GPU trừ hoàn tiền. Dùng YEAR/MONTH thay vì CLR FORMAT().
                    sql = "SELECT CAST(YEAR(dt) AS VARCHAR(4)) + '-' + RIGHT('0' + CAST(MONTH(dt) AS VARCHAR(2)), 2) AS Month, " +
                          "SUM(ord) AS Orders, ISNULL(SUM(rev),0) AS Revenue FROM (" +
                          "SELECT CreatedAt AS dt, CASE WHEN Type<>'Refund' THEN 1 ELSE 0 END AS ord, -Amount AS rev " +
                          "FROM Transactions WHERE Type IN ('Rent','Renew','DockerGpu','Refund') " +
                          "UNION ALL " +
                          "SELECT ISNULL(ReviewedAt, CreatedAt) AS dt, 1 AS ord, TotalAmount AS rev " +
                          "FROM Orders WHERE Status='Approved') x " +
                          "GROUP BY YEAR(dt), MONTH(dt) ORDER BY YEAR(dt) DESC, MONTH(dt) DESC";
                    filePrefix = "cloudcampus-revenue";
                    break;
                case "transactions":
                    sql = "SELECT TOP (5000) t.TransactionId, u.Email, t.Type, t.Amount, " +
                          "t.Note, t.CreatedAt FROM Transactions t " +
                          "JOIN Users u ON u.UserId = t.UserId " +
                          "ORDER BY t.CreatedAt DESC, t.TransactionId DESC";
                    filePrefix = "cloudcampus-transactions";
                    break;
                case "users":
                    // Chỉ chọn các cột liệt kê rõ ràng; không lấy cột mật khẩu/mã băm.
                    sql = "SELECT TOP (10000) u.UserId, u.Email, u.FullName, u.Phone, r.Name AS Role, " +
                          "u.IsActive, ISNULL(w.Balance, 0) AS Balance, u.CreatedAt " +
                          "FROM Users u JOIN Roles r ON r.RoleId = u.RoleId " +
                          "LEFT JOIN Wallets w ON w.UserId = u.UserId ORDER BY u.UserId";
                    filePrefix = "cloudcampus-users";
                    break;
                default:
                    // Ngoài whitelist: không xuất gì cả.
                    return;
            }

            DataTable table = DataAccess.Query(sql);
            string csv = CsvExport.BuildCsv(table);

            AuditLog.Write("ExportCsv",
                "Type=" + type + "; Rows=" + table.Rows.Count.ToString(CultureInfo.InvariantCulture));

            string fileName = filePrefix + "-" +
                DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv";

            // CsvExport.Download gửi BOM UTF-8 + file và kết thúc response tại đó.
            CsvExport.Download(fileName, csv);
        }

    }
}
