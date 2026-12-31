using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class AdminUserDetail : Page
    {
        private int TargetUserId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["id"], out id) ? id : 0;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack) Bind();
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void Bind()
        {
            var dt = DataAccess.Query(
                "SELECT u.*, r.Name AS RoleName, ISNULL(w.Balance, 0) AS Balance " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                "LEFT JOIN Wallets w ON w.UserId=u.UserId " +
                "WHERE u.UserId=@id",
                DataAccess.Param("@id", TargetUserId));
            if (dt.Rows.Count == 0)
            {
                pnlDetail.Visible = false;
                btnToggle.Visible = false;
                lblCustomerCode.Text = "";
                ShowMsg("Không tìm thấy người dùng.", false);
                return;
            }

            var r = dt.Rows[0];
            pnlDetail.Visible = true;
            btnToggle.Visible = true;
            string code = EntityCode.CustomerCode(TargetUserId);
            lblCustomerCode.Text = "<code class=\"mono vm-code\" style=\"vertical-align:middle;margin-left:6px\">" +
                HttpUtility.HtmlEncode(code) + "</code>";

            lblFullName.Text = HttpUtility.HtmlEncode(Convert.ToString(r["FullName"]));
            lblEmail.Text = HttpUtility.HtmlEncode(Convert.ToString(r["Email"]));
            lblPhone.Text = r["Phone"] == DBNull.Value || string.IsNullOrWhiteSpace(Convert.ToString(r["Phone"]))
                ? "—" : HttpUtility.HtmlEncode(Convert.ToString(r["Phone"]));
            lblRole.Text = "<span class=\"badge\">" + HttpUtility.HtmlEncode(Convert.ToString(r["RoleName"])) + "</span>";

            bool online = false;
            string lastSeenText = "Chưa ghi nhận";
            if (r["LastSeenAt"] != DBNull.Value)
            {
                var ls = Convert.ToDateTime(r["LastSeenAt"]);
                online = (DateTime.Now - ls).TotalMinutes <= 5;
                lastSeenText = ls.ToString("dd/MM/yyyy HH:mm:ss");
            }
            lblPresence.Text = online
                ? "<span class=\"badge running\">● Online</span>"
                : "<span class=\"badge stopped\">● Offline</span>";
            lblLastSeen.Text = HttpUtility.HtmlEncode(lastSeenText);

            bool active = Convert.ToBoolean(r["IsActive"]);
            lblAccountStatus.Text = active
                ? "<span class=\"badge running\">Hoạt động</span>"
                : "<span class=\"badge cancelled\">Đã khóa</span>";
            btnToggle.Text = active ? "Khóa tài khoản" : "Mở khóa tài khoản";
            btnToggle.CssClass = active ? "btn danger btn-sm" : "btn btn-sm";

            lblCreatedAt.Text = Convert.ToDateTime(r["CreatedAt"]).ToString("dd/MM/yyyy HH:mm");
            lblBalance.Text = Convert.ToDecimal(r["Balance"]).ToString("N0") + " đ";
            lblFailedLogins.Text = Convert.ToInt32(r["FailedLoginCount"]).ToString();

            var summary = DataAccess.Query(
                "SELECT " +
                "ISNULL(SUM(CASE WHEN Type IN ('Topup','Deposit') AND Amount > 0 THEN Amount ELSE 0 END),0) AS Topup, " +
                "ISNULL(SUM(CASE WHEN Type IN ('Charge','Rent','Renew','DockerGpu') THEN ABS(Amount) ELSE 0 END),0) AS Spend, " +
                "ISNULL(SUM(CASE WHEN Type='Refund' THEN ABS(Amount) ELSE 0 END),0) AS Refund " +
                "FROM Transactions WHERE UserId=@id",
                DataAccess.Param("@id", TargetUserId));
            var s = summary.Rows[0];
            lblTotalTopup.Text = Convert.ToDecimal(s["Topup"]).ToString("N0") + " đ";
            lblTotalSpend.Text = Convert.ToDecimal(s["Spend"]).ToString("N0") + " đ";
            lblTotalRefund.Text = Convert.ToDecimal(s["Refund"]).ToString("N0") + " đ";

            var vms = DataAccess.Query(
                "SELECT vm.*, p.Name AS PlanName, p.Category, p.CpuCores, p.RamGb, p.SsdGb, p.GpuCount, " +
                "n.Name AS NodeName, ulog.CpuPercent, ulog.RamPercent, ulog.BandwidthMb " +
                "FROM VirtualMachines vm " +
                "JOIN Plans p ON p.PlanId=vm.PlanId " +
                "LEFT JOIN Nodes n ON n.NodeId=vm.NodeId " +
                "OUTER APPLY (SELECT TOP 1 CpuPercent, RamPercent, BandwidthMb FROM UsageLogs WHERE VmId=vm.VmId ORDER BY RecordedAt DESC, UsageId DESC) ulog " +
                "WHERE vm.UserId=@id ORDER BY vm.VmId DESC",
                DataAccess.Param("@id", TargetUserId));
            lblVmCount.Text = vms.Rows.Count.ToString();
            int runningCount = 0;
            foreach (System.Data.DataRow vr in vms.Rows)
                if (Convert.ToString(vr["Status"]) == "Running") runningCount++;
            lblRunningVms.Text = runningCount.ToString();
            gvMachines.DataSource = vms;
            gvMachines.DataBind();

            var invoices = DataAccess.Query(
                "SELECT i.InvoiceId, i.Amount, i.DiscountPercent, i.Status, i.PeriodStart, i.PeriodEnd, i.CreatedAt, " +
                "ISNULL(p.Name, N'—') AS PlanName " +
                "FROM Invoices i " +
                "LEFT JOIN VirtualMachines vm ON vm.VmId=i.VmId " +
                "LEFT JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE i.UserId=@id ORDER BY i.InvoiceId DESC",
                DataAccess.Param("@id", TargetUserId));
            lblInvoiceCount.Text = invoices.Rows.Count.ToString();
            gvInvoices.DataSource = invoices;
            gvInvoices.DataBind();

            int snapCnt = SafeCount("SELECT COUNT(*) FROM Snapshots s JOIN VirtualMachines vm ON vm.VmId=s.VmId WHERE vm.UserId=@id AND s.IsActive=1");
            int fwCnt = SafeCount("SELECT COUNT(*) FROM FirewallRules f JOIN VirtualMachines vm ON vm.VmId=f.VmId WHERE vm.UserId=@id AND f.IsActive=1");
            int apiCnt = SafeCount("SELECT COUNT(*) FROM ApiKeys WHERE UserId=@id AND IsActive=1");
            int ticketCnt = SafeCount("SELECT COUNT(*) FROM SupportTickets WHERE UserId=@id");
            lblSnapshotCount.Text = snapCnt.ToString();
            lblFirewallCount.Text = fwCnt.ToString();
            lblApiTicketCount.Text = apiCnt + " / " + ticketCnt;

            gvTx.DataSource = DataAccess.Query(
                "SELECT TOP 15 TransactionId, Type, Amount, Note, CreatedAt FROM Transactions " +
                "WHERE UserId=@id ORDER BY TransactionId DESC",
                DataAccess.Param("@id", TargetUserId));
            gvTx.DataBind();
        }

        private int SafeCount(string sql)
        {
            try
            {
                var v = DataAccess.Scalar(sql, DataAccess.Param("@id", TargetUserId));
                return v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);
            }
            catch { return 0; }
        }

        protected string FormatSpec(object cpu, object ram, object ssd, object gpu)
        {
            var parts = new System.Collections.Generic.List<string>();
            int c = Convert.ToInt32(cpu), r = Convert.ToInt32(ram), s = Convert.ToInt32(ssd), g = Convert.ToInt32(gpu);
            if (c > 0) parts.Add(c + " vCPU");
            if (r > 0) parts.Add(r + " GB RAM");
            if (s > 0) parts.Add(s + " GB SSD");
            if (g > 0) parts.Add(g + " GPU");
            return parts.Count == 0 ? "—" : string.Join(" · ", parts);
        }

        protected string FormatUsage(object cpuObj, object ramObj, object bwObj)
        {
            if (cpuObj == null || cpuObj == DBNull.Value) return "<span class=\"muted\">—</span>";
            return Convert.ToInt32(cpuObj) + "% / " + Convert.ToInt32(ramObj) + "% · " +
                Convert.ToInt64(bwObj).ToString("N0") + " MB";
        }

        protected string FormatPeriod(object pStart, object pEnd)
        {
            if (pStart == null || pStart == DBNull.Value || pEnd == null || pEnd == DBNull.Value)
                return "<span class=\"muted\">—</span>";
            return Convert.ToDateTime(pStart).ToString("dd/MM/yyyy") + " → " +
                Convert.ToDateTime(pEnd).ToString("dd/MM/yyyy");
        }

        protected void btnToggle_Click(object sender, EventArgs e)
        {
            int targetId = TargetUserId;
            if (targetId <= 0)
            {
                ShowMsg("Mã người dùng không hợp lệ.", false);
                return;
            }
            if (targetId == AuthHelper.CurrentUserId.Value)
            {
                ShowMsg("Không thể tự khóa tài khoản quản trị đang đăng nhập.", false);
                return;
            }

            int rows = 0;
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        bool isActive = false;
                        string roleName = null;
                        using (var cmd = new System.Data.SqlClient.SqlCommand(
                            "SELECT u.IsActive, r.Name FROM Users u WITH (UPDLOCK) " +
                            "JOIN Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@id", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", targetId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (reader.Read())
                                {
                                    isActive = Convert.ToBoolean(reader["IsActive"]);
                                    roleName = Convert.ToString(reader["Name"]);
                                }
                            }
                        }
                        if (roleName == null)
                        {
                            tx.Rollback();
                            ShowMsg("Không tìm thấy tài khoản #" + targetId + ".", false);
                            Bind();
                            return;
                        }
                        if (isActive && string.Equals(roleName, Roles.Admin, StringComparison.OrdinalIgnoreCase))
                        {
                            using (var cmdCnt = new System.Data.SqlClient.SqlCommand(
                                "SELECT COUNT(*) FROM Users u WITH (UPDLOCK, HOLDLOCK) " +
                                "JOIN Roles r ON r.RoleId=u.RoleId WHERE u.IsActive=1 AND r.Name='Admin'", conn, tx))
                            {
                                int activeAdmins = Convert.ToInt32(cmdCnt.ExecuteScalar());
                                if (activeAdmins <= 1)
                                {
                                    tx.Rollback();
                                    ShowMsg("Không thể khóa tài khoản Admin hoạt động cuối cùng của hệ thống.", false);
                                    return;
                                }
                            }
                        }
                        using (var cmdUpd = new System.Data.SqlClient.SqlCommand(
                            "UPDATE Users SET IsActive=1-IsActive WHERE UserId=@id", conn, tx))
                        {
                            cmdUpd.Parameters.AddWithValue("@id", targetId);
                            rows = cmdUpd.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
            if (rows != 1)
            {
                ShowMsg("Không thể cập nhật trạng thái tài khoản #" + targetId + ".", false);
                Bind();
                return;
            }
            AuditLog.Write("ToggleUser", targetId.ToString());
            ShowMsg("Đã cập nhật trạng thái tài khoản #" + targetId + ".", true);
            Bind();
        }
    }
}
