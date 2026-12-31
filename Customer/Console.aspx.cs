using System;
using System.Data;
using System.Text;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    /// <summary>
    /// Console mô phỏng cho một máy của khách hàng (Console.aspx?id=...).
    /// Chỉ hiển thị thông tin máy, lệnh mẫu dạng văn bản và nhật ký sử dụng;
    /// KHÔNG kết nối SSH/RDP thật và không thực thi lệnh nào trên máy.
    /// </summary>
    public partial class MachineConsole : Page
    {
        private int VmId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["id"], out id) ? id : 0;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            // Chỉ Customer; truy vấn trong Bind() luôn kèm UserId nên sửa id trên URL
            // cũng không xem/thao tác được máy của người khác (chống IDOR).
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack) { RequestToken.Get(ViewState); /* seed token ở GET: bấm đúp dùng chung token */ Bind(); }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void Bind()
        {
            var rows = DataAccess.Query(
                "SELECT vm.VmId, vm.OsName, vm.IpAddress, vm.Status, vm.StartAt, vm.ExpireAt, " +
                "p.Name AS PlanName, p.Category, p.BillingCycle, p.SalePercent, p.CpuCores, p.RamGb, p.SsdGb, p.GpuCount, " +
                "p.PricePerHour, p.PricePerMonth, n.Name AS NodeName, n.Location AS NodeLocation " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "JOIN Nodes n ON n.NodeId=vm.NodeId WHERE vm.VmId=@vm AND vm.UserId=@uid",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                // Không tìm thấy (hoặc không phải máy của mình): dừng tại đây,
                // không truy vấn thêm UsageLogs hay dữ liệu nào khác của máy.
                pnlDetail.Visible = false;
                ShowMsg("Không tìm thấy máy của bạn. Kiểm tra lại đường link hoặc quay về danh sách máy.", false);
                return;
            }

            var r = rows.Rows[0];
            pnlDetail.Visible = true;
            lblVmId.Text = "#" + Convert.ToInt32(r["VmId"]);
            hlDetail.NavigateUrl = "MachineDetail.aspx?id=" + Convert.ToInt32(r["VmId"]);

            // HtmlEncode mọi chuỗi lấy từ DB trước khi đưa vào Label (chống XSS).
            lblPlanName.Text = HttpUtility.HtmlEncode(Convert.ToString(r["PlanName"]));
            lblCategory.Text = HttpUtility.HtmlEncode(Convert.ToString(r["Category"]));
            lblCpu.Text = Convert.ToInt32(r["CpuCores"]).ToString();
            lblRam.Text = Convert.ToInt32(r["RamGb"]).ToString();
            lblSsd.Text = Convert.ToInt32(r["SsdGb"]).ToString();
            lblGpu.Text = Convert.ToInt32(r["GpuCount"]).ToString();
            string cycle = PlanPricing.NormalizeCycle(r["BillingCycle"]);
            bool isYearly = cycle == "Yearly";
            int salePct = PlanPricing.ClampSale(r["SalePercent"]);
            decimal effectivePrice = PlanPricing.EffectivePrice(Convert.ToDecimal(r["PricePerMonth"]), salePct);
            lblPriceMonth.Text = effectivePrice.ToString("N0");
            lblPriceUnit.Text = isYearly ? "đ/năm" : "đ/tháng";
            lblPriceHour.Text = Convert.ToDecimal(r["PricePerHour"]).ToString("N0");
            string unitWord = isYearly ? "năm" : "tháng";
            foreach (System.Web.UI.WebControls.ListItem item in ddlMonths.Items)
                item.Text = item.Value + " " + unitWord;

            var status = Convert.ToString(r["Status"]);
            var osName = Convert.ToString(r["OsName"]);
            var ip = r["IpAddress"] == DBNull.Value ? "" : Convert.ToString(r["IpAddress"]);
            lblStatus.Text = "<span class=\"badge " + StatusClass(status) + "\">" +
                             HttpUtility.HtmlEncode(status) + "</span>";
            lblOs.Text = HttpUtility.HtmlEncode(osName);
            lblIp.Text = ip.Length == 0 ? "chưa cấp" : HttpUtility.HtmlEncode(ip);
            lblNode.Text = HttpUtility.HtmlEncode(Convert.ToString(r["NodeName"])) +
                           (r["NodeLocation"] == DBNull.Value ? "" :
                            " (" + HttpUtility.HtmlEncode(Convert.ToString(r["NodeLocation"])) + ")");
            lblStartAt.Text = Convert.ToDateTime(r["StartAt"]).ToString("dd/MM/yyyy HH:mm");
            var expireAt = Convert.ToDateTime(r["ExpireAt"]);
            lblExpireAt.Text = expireAt.ToString("dd/MM/yyyy HH:mm");
            var now = DateTime.Now;
            if (status == "Cancelled")
            {
                lblDaysLeft.Text = "đã hủy";
            }
            else if (expireAt <= now)
            {
                var overdueDays = (int)(now - expireAt).TotalDays;
                lblDaysLeft.Text = overdueDays == 0 ? "đã quá hạn" : "đã quá hạn " + overdueDays + " ngày";
            }
            else
            {
                var daysLeft = (expireAt - now).Days;
                lblDaysLeft.Text = "còn " + daysLeft + " ngày";
            }

            // Máy đã hủy: khóa toàn bộ thao tác (service ở server cũng chặn sẵn).
            var cancelled = status == "Cancelled";
            btnStart.Enabled = !cancelled && status != "Running";
            btnStop.Enabled = !cancelled && status == "Running";
            btnRenew.Enabled = !cancelled;
            ddlMonths.Enabled = !cancelled;

            BindConsole(osName, ip, status);
            BindUsage();
        }

        /// <summary>
        /// Khối console + lệnh mẫu: thuần văn bản mô phỏng, không SSH thật,
        /// không thực thi lệnh. Mọi chuỗi từ DB đều qua HtmlEncode.
        /// </summary>
        private void BindConsole(string osName, string ip, string status)
        {
            var isWindows = osName.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) >= 0;
            var prompt = isWindows ? "PS C:\\Users\\cloudcampus&gt;" : "cloudcampus@vm:~$";

            var console = new StringBuilder();
            console.Append(HttpUtility.HtmlEncode(
                "CloudCampus Console — MÔ PHỎNG (không kết nối SSH/RDP thật)")).Append("<br />");
            console.Append(HttpUtility.HtmlEncode(
                "Máy #" + VmId + " · " + osName +
                (ip.Length == 0 ? "" : " · IP nội bộ " + ip) +
                " · Trạng thái: " + status)).Append("<br />");
            if (status == "Running")
            {
                console.Append(prompt).Append(" whoami<br />");
                console.Append(HttpUtility.HtmlEncode(
                    "cloudcampus (kết quả mô phỏng — lệnh không được chạy thật)")).Append("<br />");
                console.Append(prompt).Append(" <span style=\"opacity:.65\">" +
                    HttpUtility.HtmlEncode("đang chờ lệnh… (mô phỏng)") + "</span>");
            }
            else
            {
                console.Append(HttpUtility.HtmlEncode(
                    "Máy đang ở trạng thái " + status +
                    " nên console mô phỏng không nhận lệnh. Hãy bật máy để xem bản mô phỏng khi máy chạy."));
            }
            litConsole.Text = console.ToString();

            // Lệnh mẫu chỉ-đọc, an toàn, theo hệ điều hành; hiển thị dạng text đã HtmlEncode.
            var commands = isWindows
                ? new[] { "whoami", "systeminfo" }
                : new[] { "whoami", "uptime", "df -h", "free -h" };
            var sb = new StringBuilder();
            foreach (var cmd in commands)
            {
                if (sb.Length > 0) sb.Append("<br />");
                sb.Append(prompt).Append(' ').Append(HttpUtility.HtmlEncode(cmd));
            }
            litCommands.Text = sb.ToString();
        }

        private void BindUsage()
        {
            // Chỉ gọi sau khi Bind() đã xác minh máy thuộc về người dùng hiện tại;
            // vẫn JOIN kèm UserId để phòng thủ nhiều lớp (chống IDOR).
            gvUsage.DataSource = DataAccess.Query(
                "SELECT TOP 20 u.UsageId, u.CpuPercent, u.RamPercent, u.BandwidthMb, u.RecordedAt " +
                "FROM UsageLogs u JOIN VirtualMachines vm ON vm.VmId=u.VmId " +
                "WHERE u.VmId=@vm AND vm.UserId=@uid " +
                "ORDER BY u.RecordedAt DESC, u.UsageId DESC",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gvUsage.DataBind();
        }

        private static string StatusClass(string status)
        {
            // Whitelist class CSS, không đưa thẳng chuỗi DB vào thuộc tính class.
            switch (status)
            {
                case "Running": return "running";
                case "Stopped": return "stopped";
                case "Suspended": return "suspended";
                case "Cancelled": return "cancelled";
                default: return "stopped";
            }
        }

        protected void btnStart_Click(object sender, EventArgs e)
        {
            // SetStatus tự lọc theo UserId và bỏ qua máy Cancelled ở server.
            var error = ProvisioningService.SetStatus(AuthHelper.CurrentUserId.Value, VmId, "Running");
            ShowMsg(error ?? "Đã bật máy.", error == null);
            Bind();
        }

        protected void btnStop_Click(object sender, EventArgs e)
        {
            var error = ProvisioningService.SetStatus(AuthHelper.CurrentUserId.Value, VmId, "Stopped");
            ShowMsg(error ?? "Đã tắt máy.", error == null);
            Bind();
        }

        protected void btnRenew_Click(object sender, EventArgs e)
        {
            int months;
            if (!int.TryParse(ddlMonths.SelectedValue, out months) ||
                (months != 1 && months != 3 && months != 6 && months != 12))
            { ShowMsg("Số kỳ gia hạn không hợp lệ.", false); return; }
            var error = ProvisioningService.RenewMachine(AuthHelper.CurrentUserId.Value, VmId, months,
                RequestToken.Get(ViewState));
            if (error == null || RequestToken.IsDuplicateMessage(error))
                RequestToken.Rotate(ViewState);
            ShowMsg(error ?? "Đã gia hạn " + months + " kỳ.", error == null);
            Bind();
        }
    }
}
