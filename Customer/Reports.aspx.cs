using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    /// <summary>
    /// Báo cáo cá nhân của khách hàng: KPI nạp/chi/hoàn, giao dịch và máy thuê
    /// mới theo khoảng ngày, kèm xuất CSV giao dịch.
    /// Mọi truy vấn đều kèm UserId lấy từ session (chống IDOR: khách không xem
    /// được dữ liệu của người khác kể cả khi sửa request) và dùng SqlParameter,
    /// không nối chuỗi dữ liệu người dùng vào SQL.
    /// </summary>
    public partial class CustomerReports : Page
    {
        // Khoảng lọc tối đa 366 ngày (gồm cả ngày đầu và ngày cuối).
        private const int MaxRangeDays = 366;

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                // Mặc định 30 ngày gần nhất: hôm nay-29 đến hôm nay.
                DateTime today = DateTime.Today;
                txtFrom.Text = today.AddDays(-29).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                txtTo.Text = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                LoadReport();
            }
        }

        protected void btnView_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            LoadReport();
        }

        protected void btnExportCsv_Click(object sender, EventArgs e)
        {
            // Kiểm tra quyền lại ngay trước khi xuất, không chỉ dựa vào Page_Load.
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);

            DateTime from, to, toExclusive;
            string error;
            if (!TryParseRange(out from, out to, out toExclusive, out error))
            {
                ShowError(error);
                ClearReport();
                return;
            }

            int uid = AuthHelper.CurrentUserId.Value;
            DataTable table = DataAccess.Query(
                "SELECT TOP (5000) TransactionId, Type, Amount, Note, CreatedAt " +
                "FROM Transactions " +
                "WHERE UserId=@uid AND CreatedAt>=@from AND CreatedAt<@toExclusive " +
                "ORDER BY CreatedAt DESC, TransactionId DESC",
                RangeParams(uid, from, toExclusive));

            AuditLog.Write("ExportMyReportCsv",
                "From=" + from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                "; To=" + to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                "; Rows=" + table.Rows.Count.ToString(CultureInfo.InvariantCulture));

            // Tên file cố định an toàn, không chứa dữ liệu người dùng nhập.
            string fileName = "cloudcampus-bao-cao-" +
                DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv";

            // BuildCsv quote chuẩn + chống CSV injection; Download ghi BOM UTF-8
            // và kết thúc response, nên đây là câu lệnh cuối của handler.
            CsvExport.Download(fileName, CsvExport.BuildCsv(table));
        }

        private void LoadReport()
        {
            DateTime from, to, toExclusive;
            string error;
            if (!TryParseRange(out from, out to, out toExclusive, out error))
            {
                // Ngày sai: báo lỗi và không truy vấn gì cả.
                ShowError(error);
                ClearReport();
                return;
            }

            lblMsg.Visible = false;
            int uid = AuthHelper.CurrentUserId.Value;

            // KPI trong kỳ trong một query aggregate. SUM(CASE...) trả NULL khi
            // không có dòng khớp nên bọc ISNULL(...,0); COUNT luôn có giá trị.
            // Amount dương là nạp/hoàn, âm là chi nên tổng chi lấy SUM(-Amount).
            DataTable kpi = DataAccess.Query(
                "SELECT " +
                "ISNULL(SUM(CASE WHEN Type='Deposit' THEN Amount END), 0) AS TotalDeposit, " +
                "ISNULL(SUM(CASE WHEN Amount<0 THEN -Amount END), 0) AS TotalSpend, " +
                "ISNULL(SUM(CASE WHEN Type='Refund' THEN Amount END), 0) AS TotalRefund, " +
                "COUNT(*) AS TxCount, " +
                "(SELECT COUNT(*) FROM VirtualMachines " +
                " WHERE UserId=@uid AND StartAt>=@from AND StartAt<@toExclusive) AS NewMachines " +
                "FROM Transactions " +
                "WHERE UserId=@uid AND CreatedAt>=@from AND CreatedAt<@toExclusive",
                RangeParams(uid, from, toExclusive));
            DataRow row = kpi.Rows[0];

            lblTotalDeposit.Text = Money(Convert.ToDecimal(row["TotalDeposit"]));
            lblTotalSpend.Text = Money(Convert.ToDecimal(row["TotalSpend"]));
            lblTotalRefund.Text = Money(Convert.ToDecimal(row["TotalRefund"]));
            lblTxCount.Text = Convert.ToInt32(row["TxCount"]).ToString("N0");
            lblNewMachines.Text = Convert.ToInt32(row["NewMachines"]).ToString("N0");
            lblBalance.Text = Money(WalletService.GetBalance(uid));
            lblPeriod.Text = HttpUtility.HtmlEncode(
                "Kỳ báo cáo: " + from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                " – " + to.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                " (" + ((to - from).Days + 1).ToString(CultureInfo.InvariantCulture) + " ngày).");

            gvTransactions.DataSource = DataAccess.Query(
                "SELECT TOP (1000) TransactionId, Type, Amount, Note, CreatedAt " +
                "FROM Transactions " +
                "WHERE UserId=@uid AND CreatedAt>=@from AND CreatedAt<@toExclusive " +
                "ORDER BY CreatedAt DESC, TransactionId DESC",
                RangeParams(uid, from, toExclusive));
            gvTransactions.DataBind();

            gvMachines.DataSource = DataAccess.Query(
                "SELECT TOP (1000) vm.VmId, p.Name AS PlanName, vm.OsName, vm.Status, " +
                "vm.StartAt, vm.ExpireAt " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.UserId=@uid AND vm.StartAt>=@from AND vm.StartAt<@toExclusive " +
                "ORDER BY vm.StartAt DESC, vm.VmId DESC",
                RangeParams(uid, from, toExclusive));
            gvMachines.DataBind();
        }

        /// <summary>
        /// Validate khoảng ngày ở server (không tin TextMode=Date phía client):
        /// parse đúng yyyy-MM-dd, từ &lt;= đến, tối đa 366 ngày.
        /// toExclusive = ngày cuối + 1 để lọc CreatedAt &lt; toExclusive, lấy trọn
        /// ngày cuối bất kể giờ giấc.
        /// </summary>
        private bool TryParseRange(out DateTime from, out DateTime to,
            out DateTime toExclusive, out string error)
        {
            from = DateTime.MinValue;
            to = DateTime.MinValue;
            toExclusive = DateTime.MinValue;
            error = null;

            DateTime parsedFrom, parsedTo;
            if (!DateTime.TryParseExact((txtFrom.Text ?? string.Empty).Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedFrom))
            {
                error = "Ngày bắt đầu không hợp lệ. Hãy chọn ngày theo định dạng ngày/tháng/năm.";
                return false;
            }
            if (!DateTime.TryParseExact((txtTo.Text ?? string.Empty).Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedTo))
            {
                error = "Ngày kết thúc không hợp lệ. Hãy chọn ngày theo định dạng ngày/tháng/năm.";
                return false;
            }

            from = parsedFrom.Date;
            to = parsedTo.Date;
            if (from > to)
            {
                error = "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.";
                return false;
            }
            if ((to - from).Days + 1 > MaxRangeDays)
            {
                error = "Khoảng ngày tối đa là 366 ngày. Hãy thu hẹp kỳ báo cáo.";
                return false;
            }
            if (to >= DateTime.MaxValue.Date)
            {
                error = "Ngày kết thúc quá xa. Hãy chọn ngày hợp lệ.";
                return false;
            }

            toExclusive = to.AddDays(1);
            return true;
        }

        // Mỗi query cần bộ SqlParameter riêng (một parameter chỉ thuộc một command).
        private static SqlParameter[] RangeParams(int uid, DateTime from, DateTime toExclusive)
        {
            return new[]
            {
                DataAccess.Param("@uid", uid),
                DataAccess.Param("@from", from),
                DataAccess.Param("@toExclusive", toExclusive)
            };
        }

        /// <summary>
        /// Class badge cho Status theo whitelist cố định; giá trị lạ từ DB chỉ
        /// nhận class "badge" trơn, không bao giờ chèn thẳng vào thuộc tính class.
        /// </summary>
        protected string StatusBadgeClass(object status)
        {
            string s = Convert.ToString(status);
            if (string.Equals(s, "Running", StringComparison.OrdinalIgnoreCase)) return "running";
            if (string.Equals(s, "Stopped", StringComparison.OrdinalIgnoreCase)) return "stopped";
            if (string.Equals(s, "Suspended", StringComparison.OrdinalIgnoreCase)) return "suspended";
            if (string.Equals(s, "Cancelled", StringComparison.OrdinalIgnoreCase)) return "cancelled";
            return string.Empty;
        }

        private static string Money(decimal amount)
        {
            return amount.ToString("N0") + " đ";
        }

        private void ShowError(string message)
        {
            lblMsg.Text = HttpUtility.HtmlEncode(message);
            lblMsg.CssClass = "msg-error";
            lblMsg.Visible = true;
        }

        // Xóa số liệu kỳ cũ khi ngày lọc sai, tránh hiểu nhầm số cũ là của kỳ mới.
        // Số dư ví hiện tại không thuộc kỳ lọc nên giữ nguyên.
        private void ClearReport()
        {
            lblPeriod.Text = string.Empty;
            lblTotalDeposit.Text = "—";
            lblTotalSpend.Text = "—";
            lblTotalRefund.Text = "—";
            lblTxCount.Text = "—";
            lblNewMachines.Text = "—";
            gvTransactions.DataSource = null;
            gvTransactions.DataBind();
            gvMachines.DataSource = null;
            gvMachines.DataBind();
        }
    }
}
