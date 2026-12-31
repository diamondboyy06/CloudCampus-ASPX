using System;
using System.Data;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class MachineDetail : Page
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
            // Chỉ Customer, và truy vấn luôn kèm UserId nên không xem được máy người khác
            // dù sửa id trên URL (chống IDOR).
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
                "SELECT vm.*, p.Name AS PlanName, p.Category, p.BillingCycle, p.SalePercent, p.CpuCores, p.RamGb, p.SsdGb, " +
                "p.GpuCount, p.PricePerHour, p.PricePerMonth, n.Name AS NodeName, n.Location AS NodeLocation " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "JOIN Nodes n ON n.NodeId=vm.NodeId WHERE vm.VmId=@vm AND vm.UserId=@uid",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                pnlDetail.Visible = false;
                ShowMsg("Không tìm thấy máy của bạn. Kiểm tra lại đường link hoặc quay về danh sách máy.", false);
                return;
            }

            var r = rows.Rows[0];
            pnlDetail.Visible = true;
            lblVmId.Text = "#" + Convert.ToInt32(r["VmId"]);
            lblMachineCode.Text = "<code class=\"mono vm-code\" style=\"vertical-align:middle;margin-left:6px\">" +
                HttpUtility.HtmlEncode(EntityCode.MachineCode(r["VmId"], r["StartAt"])) + "</code>";
            lnkConsole.NavigateUrl = "Console.aspx?id=" + VmId;
            lnkSnapshots.NavigateUrl = "Snapshots.aspx?vm=" + VmId;
            lnkFirewall.NavigateUrl = "Firewall.aspx?vm=" + VmId;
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
            lblStatus.Text = "<span class=\"badge " + StatusClass(status) + "\">" +
                             HttpUtility.HtmlEncode(status) + "</span>";
            lblOs.Text = HttpUtility.HtmlEncode(Convert.ToString(r["OsName"]));
            lblIp.Text = HttpUtility.HtmlEncode(Convert.ToString(r["IpAddress"]));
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

            var cancelled = status == "Cancelled";
            btnStart.Enabled = !cancelled && status != "Running";
            btnStop.Enabled = !cancelled && status == "Running";
            btnRenew.Enabled = !cancelled;
            ddlMonths.Enabled = !cancelled;
            btnCancel.Enabled = !cancelled;

            BindUsage();
            gvInvoices.DataSource = DataAccess.Query(
                "SELECT InvoiceId, Amount, DiscountPercent, Status, CreatedAt FROM Invoices " +
                "WHERE VmId=@vm AND UserId=@uid ORDER BY InvoiceId DESC",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gvInvoices.DataBind();
        }

        private void BindUsage()
        {
            var usage = DataAccess.Query(
                "SELECT TOP 12 CpuPercent, RamPercent, BandwidthMb, RecordedAt FROM UsageLogs " +
                "WHERE VmId=@vm ORDER BY RecordedAt DESC, UsageId DESC",
                DataAccess.Param("@vm", VmId));
            if (usage.Rows.Count == 0)
            {
                lblUsageCpu.Text = lblUsageRam.Text = lblBandwidth.Text = lblUsageAt.Text = "chưa có dữ liệu";
                barCpu.Attributes["style"] = "width:0%";
                barRam.Attributes["style"] = "width:0%";
                lblChartNote.Text = "Chưa có bản ghi UsageLogs cho máy này.";
                litCpuChart.Text = "<div class=\"md-chart-empty\">Chưa có dữ liệu sử dụng để vẽ biểu đồ.</div>";
                return;
            }
            var u = usage.Rows[0];
            int cpuNow = Math.Max(0, Math.Min(100, Convert.ToInt32(u["CpuPercent"])));
            int ramNow = Math.Max(0, Math.Min(100, Convert.ToInt32(u["RamPercent"])));
            lblUsageCpu.Text = cpuNow + "%";
            lblUsageRam.Text = ramNow + "%";
            barCpu.Attributes["style"] = "width:" + cpuNow + "%";
            barRam.Attributes["style"] = "width:" + ramNow + "%";
            lblBandwidth.Text = Convert.ToInt64(u["BandwidthMb"]).ToString("N0") + " MB";
            lblUsageAt.Text = Convert.ToDateTime(u["RecordedAt"]).ToString("dd/MM/yyyy HH:mm");

            // Đảo thứ tự để vẽ từ cũ -> mới
            var list = new System.Collections.Generic.List<DataRow>();
            for (int i = usage.Rows.Count - 1; i >= 0; i--) list.Add(usage.Rows[i]);

            int count = list.Count;
            int sumCpu = 0, peakCpu = 0;
            foreach (var row in list)
            {
                int c = Math.Max(0, Math.Min(100, Convert.ToInt32(row["CpuPercent"])));
                sumCpu += c;
                if (c > peakCpu) peakCpu = c;
            }
            double avgCpu = (double)sumCpu / count;

            lblChartNote.Text = count == 1
                ? "1 điểm ghi nhận (mức tham chiếu ngang) · Đỉnh CPU " + peakCpu + "%"
                : count + " điểm ghi nhận gần nhất · TB CPU " + avgCpu.ToString("0.#") + "% · Đỉnh CPU " + peakCpu + "%";

            // Tạo SVG line chart (viewBox 760 x 220)
            const double w = 760, h = 220, padL = 44, padR = 20, padT = 18, padB = 34;
            double plotW = w - padL - padR;
            double plotH = h - padT - padB;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();

            sb.Append("<div class=\"md-chart-wrap\">");
            sb.Append("<svg viewBox=\"0 0 760 220\" class=\"md-line-svg\" role=\"img\" aria-label=\"Biểu đồ đường CPU và RAM\">");
            sb.Append("<defs><linearGradient id=\"cpuAreaGrad\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\">");
            sb.Append("<stop offset=\"0%\" stop-color=\"#0284c7\" stop-opacity=\"0.24\"/>");
            sb.Append("<stop offset=\"100%\" stop-color=\"#0284c7\" stop-opacity=\"0.01\"/>");
            sb.Append("</linearGradient></defs>");

            // Grid ngang 0, 25, 50, 75, 100%
            foreach (int tick in new[] { 0, 25, 50, 75, 100 })
            {
                double y = padT + plotH * (1.0 - tick / 100.0);
                sb.AppendFormat(ci, "<line x1=\"{0:0.#}\" y1=\"{1:0.#}\" x2=\"{2:0.#}\" y2=\"{1:0.#}\" class=\"md-grid-line\" />", padL, y, w - padR);
                sb.AppendFormat(ci, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"end\" class=\"md-axis-lbl\">{2}%</text>", padL - 8, y + 4, tick);
            }

            var cpuPts = new System.Collections.Generic.List<string>();
            var ramPts = new System.Collections.Generic.List<string>();
            var cpuCoords = new System.Collections.Generic.List<double[]>();
            var ramCoords = new System.Collections.Generic.List<double[]>();

            if (count == 1)
            {
                int c0 = Math.Max(0, Math.Min(100, Convert.ToInt32(list[0]["CpuPercent"])));
                int r0 = Math.Max(0, Math.Min(100, Convert.ToInt32(list[0]["RamPercent"])));
                double yc = padT + plotH * (1.0 - c0 / 100.0);
                double yr = padT + plotH * (1.0 - r0 / 100.0);
                double xLeft = padL, xRight = w - padR, xMid = padL + plotW / 2.0;
                cpuPts.Add(xLeft.ToString("0.#", ci) + "," + yc.ToString("0.#", ci));
                cpuPts.Add(xRight.ToString("0.#", ci) + "," + yc.ToString("0.#", ci));
                ramPts.Add(xLeft.ToString("0.#", ci) + "," + yr.ToString("0.#", ci));
                ramPts.Add(xRight.ToString("0.#", ci) + "," + yr.ToString("0.#", ci));
                cpuCoords.Add(new[] { xMid, yc, c0 });
                ramCoords.Add(new[] { xMid, yr, r0 });
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    double x = padL + plotW * i / (count - 1);
                    int cv = Math.Max(0, Math.Min(100, Convert.ToInt32(list[i]["CpuPercent"])));
                    int rv = Math.Max(0, Math.Min(100, Convert.ToInt32(list[i]["RamPercent"])));
                    double yc = padT + plotH * (1.0 - cv / 100.0);
                    double yr = padT + plotH * (1.0 - rv / 100.0);
                    cpuPts.Add(x.ToString("0.#", ci) + "," + yc.ToString("0.#", ci));
                    ramPts.Add(x.ToString("0.#", ci) + "," + yr.ToString("0.#", ci));
                    cpuCoords.Add(new[] { x, yc, cv });
                    ramCoords.Add(new[] { x, yr, rv });
                }
            }

            // Area dưới đường CPU
            string areaPath = "M " + padL.ToString("0.#", ci) + "," + (padT + plotH).ToString("0.#", ci) +
                " L " + string.Join(" L ", cpuPts) +
                " L " + (w - padR).ToString("0.#", ci) + "," + (padT + plotH).ToString("0.#", ci) + " Z";
            sb.Append("<path d=\"" + areaPath + "\" fill=\"url(#cpuAreaGrad)\" />");

            // Đường RAM (nét đứt) & CPU (nét liền)
            sb.Append("<polyline points=\"" + string.Join(" ", ramPts) + "\" fill=\"none\" class=\"md-line-ram\" />");
            sb.Append("<polyline points=\"" + string.Join(" ", cpuPts) + "\" fill=\"none\" class=\"md-line-cpu\" />");

            // Điểm + tooltip
            for (int i = 0; i < cpuCoords.Count; i++)
            {
                string ts = Convert.ToDateTime(list[count == 1 ? 0 : i]["RecordedAt"]).ToString("dd/MM HH:mm");
                sb.AppendFormat(ci, "<circle cx=\"{0:0.#}\" cy=\"{1:0.#}\" r=\"4\" class=\"md-dot-ram\"><title>RAM {2:0}% · {3}</title></circle>",
                    ramCoords[i][0], ramCoords[i][1], ramCoords[i][2], HttpUtility.HtmlAttributeEncode(ts));
                sb.AppendFormat(ci, "<circle cx=\"{0:0.#}\" cy=\"{1:0.#}\" r=\"4.5\" class=\"md-dot-cpu\"><title>CPU {2:0}% · {3}</title></circle>",
                    cpuCoords[i][0], cpuCoords[i][1], cpuCoords[i][2], HttpUtility.HtmlAttributeEncode(ts));
            }

            // Nhãn trục thời gian X
            if (count == 1)
            {
                string ts = Convert.ToDateTime(list[0]["RecordedAt"]).ToString("dd/MM/yyyy HH:mm");
                sb.AppendFormat(ci, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"middle\" class=\"md-axis-lbl\">{2}</text>",
                    padL + plotW / 2.0, h - 10, HttpUtility.HtmlEncode(ts));
            }
            else
            {
                string tsFirst = Convert.ToDateTime(list[0]["RecordedAt"]).ToString("dd/MM HH:mm");
                string tsLast = Convert.ToDateTime(list[count - 1]["RecordedAt"]).ToString("dd/MM HH:mm");
                sb.AppendFormat(ci, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"start\" class=\"md-axis-lbl\">{2}</text>",
                    padL, h - 10, HttpUtility.HtmlEncode(tsFirst));
                sb.AppendFormat(ci, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"end\" class=\"md-axis-lbl\">{2}</text>",
                    w - padR, h - 10, HttpUtility.HtmlEncode(tsLast));
            }

            sb.Append("</svg></div>");
            litCpuChart.Text = sb.ToString();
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

        protected void btnCancel_Click(object sender, EventArgs e)
        {
            var error = ProvisioningService.CancelMachine(AuthHelper.CurrentUserId.Value, VmId);
            ShowMsg(error ?? "Đã hủy máy và hoàn tiền phần chưa dùng vào ví.", error == null);
            Bind();
        }
    }
}
