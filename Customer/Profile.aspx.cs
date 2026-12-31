using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class CustomerProfile : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
            if (!IsPostBack) Bind();
        }

        private void Bind()
        {
            // UserId luôn lấy từ session, không nhận từ URL/form (chống IDOR).
            int uid = AuthHelper.CurrentUserId.Value;
            var table = DataAccess.Query(
                "SELECT u.FullName, u.Phone, u.Email, u.CreatedAt, r.Name AS RoleName " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@uid",
                DataAccess.Param("@uid", uid));
            if (table.Rows.Count == 0)
            {
                ShowMsg("Không tìm thấy tài khoản của bạn.", false);
                return;
            }
            var row = table.Rows[0];
            string fullName = Convert.ToString(row["FullName"]);
            string phone = row["Phone"] == DBNull.Value ? "" : Convert.ToString(row["Phone"]);

            txtFullName.Text = fullName;
            txtPhone.Text = phone;
            lblDisplayName.Text = HttpUtility.HtmlEncode(fullName);
            lblPhoneView.Text = string.IsNullOrWhiteSpace(phone) ? "Chưa cập nhật" : HttpUtility.HtmlEncode(phone);
            lblEmail.Text = HttpUtility.HtmlEncode(Convert.ToString(row["Email"]));
            lblRole.Text = HttpUtility.HtmlEncode(Convert.ToString(row["RoleName"]));
            lblCustomerCode.Text = HttpUtility.HtmlEncode(EntityCode.CustomerCode(uid));
            lblCreatedAt.Text = Convert.ToDateTime(row["CreatedAt"]).ToString("dd/MM/yyyy");
            lblInitials.Text = HttpUtility.HtmlEncode(GetInitials(fullName));

            var vmObj = DataAccess.Scalar("SELECT COUNT(*) FROM VirtualMachines WHERE UserId=@uid AND Status<>'Cancelled'", DataAccess.Param("@uid", uid));
            var invObj = DataAccess.Scalar("SELECT COUNT(*) FROM Invoices WHERE UserId=@uid", DataAccess.Param("@uid", uid));
            var balObj = DataAccess.Scalar("SELECT Balance FROM Wallets WHERE UserId=@uid", DataAccess.Param("@uid", uid));
            decimal bal = balObj == null || balObj == DBNull.Value ? 0m : Convert.ToDecimal(balObj);

            lblVmCount.Text = vmObj == null || vmObj == DBNull.Value ? "0" : Convert.ToString(vmObj);
            lblInvoiceCount.Text = invObj == null || invObj == DBNull.Value ? "0" : Convert.ToString(invObj);
            lblBalance.Text = string.Format("{0:N0} đ", bal);

            BindMonthlyChart(uid);
            BindDonutChart(uid);
            BindResourceBars(uid);
            BindHeatmap(uid);
        }

        protected void ddlSpendRange_SelectedIndexChanged(object sender, EventArgs e)
        {
            BindMonthlyChart(AuthHelper.CurrentUserId.Value);
        }

        private void BindMonthlyChart(int uid)
        {
            bool byYear = ddlSpendRange.SelectedValue == "year";
            lblSpendChartTitle.Text = byYear
                ? "Chi tiêu theo năm (5 năm gần nhất)"
                : "Chi tiêu theo tháng (6 tháng gần nhất)";

            var map = new Dictionary<string, decimal[]>();
            var order = new List<DateTime>();
            DateTime start;

            if (byYear)
            {
                int curYear = DateTime.Today.Year;
                start = new DateTime(curYear - 4, 1, 1);
                for (int i = 0; i < 5; i++)
                {
                    var y = new DateTime(curYear - 4 + i, 1, 1);
                    order.Add(y);
                    map[y.Year.ToString(CultureInfo.InvariantCulture)] = new decimal[3];
                }
            }
            else
            {
                start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
                for (int i = 0; i < 6; i++)
                {
                    var m = start.AddMonths(i);
                    order.Add(m);
                    map[m.ToString("yyyy-MM")] = new decimal[3]; // 0: Deposit, 1: Spend, 2: Refund
                }
            }

            string sql = byYear
                ? "SELECT YEAR(CreatedAt) AS Y, 1 AS M, Type, SUM(ABS(Amount)) AS Total " +
                  "FROM Transactions WHERE UserId=@uid AND CreatedAt>=@start " +
                  "GROUP BY YEAR(CreatedAt), Type"
                : "SELECT YEAR(CreatedAt) AS Y, MONTH(CreatedAt) AS M, Type, SUM(ABS(Amount)) AS Total " +
                  "FROM Transactions WHERE UserId=@uid AND CreatedAt>=@start " +
                  "GROUP BY YEAR(CreatedAt), MONTH(CreatedAt), Type";

            var dt = DataAccess.Query(sql,
                DataAccess.Param("@uid", uid),
                DataAccess.Param("@start", start));

            decimal maxVal = 1m;
            foreach (DataRow r in dt.Rows)
            {
                string key = byYear
                    ? Convert.ToInt32(r["Y"]).ToString(CultureInfo.InvariantCulture)
                    : string.Format("{0:D4}-{1:D2}", Convert.ToInt32(r["Y"]), Convert.ToInt32(r["M"]));
                if (!map.ContainsKey(key)) continue;
                string type = Convert.ToString(r["Type"]);
                decimal total = r["Total"] == DBNull.Value ? 0m : Convert.ToDecimal(r["Total"]);
                if (type == "Deposit") map[key][0] += total;
                else if (type == "Refund") map[key][2] += total;
                else map[key][1] += total; // Rent, Renew, DockerGpu
            }
            foreach (var arr in map.Values)
            {
                if (arr[0] > maxVal) maxVal = arr[0];
                if (arr[1] > maxVal) maxVal = arr[1];
                if (arr[2] > maxVal) maxVal = arr[2];
            }

            var sb = new StringBuilder();
            sb.AppendFormat("<div class='pf-bar-chart' style='grid-template-columns:repeat({0},minmax(0,1fr))'>", order.Count);
            foreach (var item in order)
            {
                string key = byYear ? item.Year.ToString(CultureInfo.InvariantCulture) : item.ToString("yyyy-MM");
                var arr = map[key];
                int h0 = arr[0] > 0 ? Math.Max(6, (int)Math.Round(arr[0] / maxVal * 100)) : 2;
                int h1 = arr[1] > 0 ? Math.Max(6, (int)Math.Round(arr[1] / maxVal * 100)) : 2;
                int h2 = arr[2] > 0 ? Math.Max(6, (int)Math.Round(arr[2] / maxVal * 100)) : 2;
                string label = byYear ? item.Year.ToString(CultureInfo.InvariantCulture) : ("T" + item.Month + "/" + (item.Year % 100));
                sb.Append("<div class='pf-bar-group'>");
                sb.Append("<div class='pf-bars'>");
                sb.AppendFormat("<i class='b-dep' style='height:{0}%' title='Nạp ví {1}: {2:N0} đ'></i>", h0, label, arr[0]);
                sb.AppendFormat("<i class='b-spend' style='height:{0}%' title='Chi thuê &amp; gia hạn {1}: {2:N0} đ'></i>", h1, label, arr[1]);
                sb.AppendFormat("<i class='b-ref' style='height:{0}%' title='Hoàn tiền {1}: {2:N0} đ'></i>", h2, label, arr[2]);
                sb.Append("</div>");
                sb.AppendFormat("<span class='pf-bar-lbl'>{0}</span>", HttpUtility.HtmlEncode(label));
                sb.Append("</div>");
            }
            sb.Append("</div>");
            litMonthlyChart.Text = sb.ToString();
        }

        private void BindDonutChart(int uid)
        {
            var dt = DataAccess.Query(
                "SELECT p.Category, SUM(i.Amount) AS Total " +
                "FROM Invoices i " +
                "JOIN VirtualMachines vm ON vm.VmId=i.VmId " +
                "JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE i.UserId=@uid " +
                "GROUP BY p.Category",
                DataAccess.Param("@uid", uid));

            var cats = new[] { "VPS", "GPU", "Storage", "API" };
            var colors = new[] { "#0284C7", "#06B6D4", "#10B981", "#F59E0B" };
            var vals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            decimal sum = 0m;
            foreach (DataRow r in dt.Rows)
            {
                string cat = Convert.ToString(r["Category"]);
                decimal amt = r["Total"] == DBNull.Value ? 0m : Convert.ToDecimal(r["Total"]);
                vals[cat] = amt;
                sum += amt;
            }

            const double radius = 52;
            double circ = 2 * Math.PI * radius;
            double offset = 0;

            var sb = new StringBuilder();
            sb.Append("<div class='pf-donut-wrap'>");
            sb.Append("<svg viewBox='0 0 140 140' class='pf-donut-svg' aria-label='Cơ cấu dịch vụ'>");
            sb.AppendFormat("<circle cx='70' cy='70' r='{0}' fill='none' stroke='var(--surface-high)' stroke-width='18' />", radius);
            if (sum > 0)
            {
                for (int i = 0; i < cats.Length; i++)
                {
                    decimal v = vals.ContainsKey(cats[i]) ? vals[cats[i]] : 0m;
                    if (v <= 0) continue;
                    double frac = (double)(v / sum);
                    double dash = frac * circ;
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "<circle cx='70' cy='70' r='{0}' fill='none' stroke='{1}' stroke-width='18' stroke-dasharray='{2:F2} {3:F2}' stroke-dashoffset='{4:F2}' transform='rotate(-90 70 70)'><title>{5}: {6:N0} đ ({7:F1}%)</title></circle>",
                        radius, colors[i], dash, circ, -offset, cats[i], v, frac * 100);
                    offset += dash;
                }
            }
            sb.AppendFormat("<text x='70' y='67' text-anchor='middle' class='pf-donut-mid-val'>{0}</text>",
                sum > 0 ? FormatShortVnd(sum) : "0 đ");
            sb.Append("<text x='70' y='84' text-anchor='middle' class='pf-donut-mid-sub'>tổng chi</text>");
            sb.Append("</svg>");

            sb.Append("<div class='pf-donut-legend'>");
            for (int i = 0; i < cats.Length; i++)
            {
                decimal v = vals.ContainsKey(cats[i]) ? vals[cats[i]] : 0m;
                double pct = sum > 0 ? (double)(v / sum) * 100 : 0;
                sb.AppendFormat(
                    "<div class='pf-dl-row'><span><i style='background:{0}'></i>{1}</span><strong>{2:N0} đ <small>({3:F0}%)</small></strong></div>",
                    colors[i], cats[i], v, pct);
            }
            sb.Append("</div></div>");
            litDonutChart.Text = sb.ToString();
        }

        private void BindResourceBars(int uid)
        {
            var dt = DataAccess.Query(
                "SELECT ISNULL(SUM(p.CpuCores),0) AS Cpu, ISNULL(SUM(p.RamGb),0) AS Ram, " +
                "ISNULL(SUM(p.SsdGb),0) AS Ssd, ISNULL(SUM(p.GpuCount),0) AS Gpu " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.UserId=@uid AND vm.Status<>'Cancelled'",
                DataAccess.Param("@uid", uid));

            int cpu = 0, ram = 0, ssd = 0, gpu = 0;
            if (dt.Rows.Count > 0)
            {
                cpu = Convert.ToInt32(dt.Rows[0]["Cpu"]);
                ram = Convert.ToInt32(dt.Rows[0]["Ram"]);
                ssd = Convert.ToInt32(dt.Rows[0]["Ssd"]);
                gpu = Convert.ToInt32(dt.Rows[0]["Gpu"]);
            }

            var items = new[]
            {
                new { Label = "vCPU", Val = cpu, Max = Math.Max(16, cpu), Unit = " core", Color = "#0284C7" },
                new { Label = "RAM", Val = ram, Max = Math.Max(64, ram), Unit = " GB", Color = "#06B6D4" },
                new { Label = "SSD", Val = ssd, Max = Math.Max(500, ssd), Unit = " GB", Color = "#10B981" },
                new { Label = "GPU", Val = gpu, Max = Math.Max(4, gpu), Unit = " GPU", Color = "#F59E0B" }
            };

            var sb = new StringBuilder();
            sb.Append("<div class='pf-res-list'>");
            foreach (var it in items)
            {
                int pct = it.Val > 0 ? Math.Min(100, Math.Max(5, (int)Math.Round(it.Val * 100.0 / it.Max))) : 0;
                sb.Append("<div class='pf-res-row'>");
                sb.AppendFormat("<div class='pf-res-top'><span>{0}</span><strong>{1}{2}</strong></div>",
                    it.Label, it.Val, it.Unit);
                sb.AppendFormat("<div class='pf-res-track'><i style='width:{0}%;background:{1}'></i></div>",
                    pct, it.Color);
                sb.Append("</div>");
            }
            sb.Append("</div>");
            litResourceBars.Text = sb.ToString();
        }

        private void BindHeatmap(int uid)
        {
            var start = DateTime.Today.AddDays(-83); // 12 tuần = 84 ngày
            var counts = new Dictionary<string, int>();

            var dtTx = DataAccess.Query(
                "SELECT CAST(CreatedAt AS DATE) AS D, COUNT(*) AS C FROM Transactions " +
                "WHERE UserId=@uid AND CreatedAt>=@start GROUP BY CAST(CreatedAt AS DATE)",
                DataAccess.Param("@uid", uid),
                DataAccess.Param("@start", start));
            foreach (DataRow r in dtTx.Rows)
            {
                string k = Convert.ToDateTime(r["D"]).ToString("yyyy-MM-dd");
                counts[k] = (counts.ContainsKey(k) ? counts[k] : 0) + Convert.ToInt32(r["C"]);
            }

            var dtLog = DataAccess.Query(
                "SELECT CAST(ul.RecordedAt AS DATE) AS D, COUNT(*) AS C FROM UsageLogs ul " +
                "JOIN VirtualMachines vm ON vm.VmId=ul.VmId " +
                "WHERE vm.UserId=@uid AND ul.RecordedAt>=@start GROUP BY CAST(ul.RecordedAt AS DATE)",
                DataAccess.Param("@uid", uid),
                DataAccess.Param("@start", start));
            foreach (DataRow r in dtLog.Rows)
            {
                string k = Convert.ToDateTime(r["D"]).ToString("yyyy-MM-dd");
                counts[k] = (counts.ContainsKey(k) ? counts[k] : 0) + Convert.ToInt32(r["C"]);
            }

            var sb = new StringBuilder();
            sb.Append("<div class='pf-hm-grid'>");
            for (int i = 0; i < 84; i++)
            {
                var d = start.AddDays(i);
                string k = d.ToString("yyyy-MM-dd");
                int c = counts.ContainsKey(k) ? counts[k] : 0;
                int lv = c == 0 ? 0 : c == 1 ? 1 : c <= 3 ? 2 : c <= 6 ? 3 : 4;
                sb.AppendFormat("<i class='lv{0}' title='{1:dd/MM/yyyy}: {2} hoạt động'></i>", lv, d, c);
            }
            sb.Append("</div>");
            litHeatmap.Text = sb.ToString();
        }

        private static string FormatShortVnd(decimal v)
        {
            if (v >= 1000000m) return string.Format("{0:0.#}M", v / 1000000m);
            if (v >= 1000m) return string.Format("{0:0.#}K", v / 1000m);
            return string.Format("{0:N0}", v);
        }

        protected void btnEditToggle_Click(object sender, EventArgs e)
        {
            pnlEdit.Visible = true;
            btnEditToggle.Visible = false;
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            pnlEdit.Visible = false;
            btnEditToggle.Visible = true;
            Bind();
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            string fullName = txtFullName.Text.Trim();
            string phone = txtPhone.Text.Trim();
            if (fullName.Length < 2 || fullName.Length > 100)
            { ShowMsg("Họ tên phải từ 2 đến 100 ký tự.", false); return; }
            if (phone.Length > 0)
            {
                string phoneDigits = phone.Replace(" ", "");
                if (phone.Length > 20 || !Regex.IsMatch(phone, @"^\+?[0-9 ]+$") || !Regex.IsMatch(phoneDigits, @"^\+?[0-9]{9,15}$"))
                { ShowMsg("Số điện thoại chưa đúng định dạng (9-15 chữ số).", false); return; }
            }

            int changed = DataAccess.Execute(
                "UPDATE Users SET FullName=@name, Phone=@phone WHERE UserId=@uid",
                DataAccess.Param("@name", fullName),
                DataAccess.Param("@phone", phone.Length == 0 ? (object)DBNull.Value : phone),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (changed == 0)
            { ShowMsg("Không cập nhật được hồ sơ.", false); return; }

            Session["UserName"] = fullName;
            AuditLog.Write("UpdateProfile", "Cập nhật họ tên/số điện thoại");
            pnlEdit.Visible = false;
            btnEditToggle.Visible = true;
            ShowMsg("Đã lưu hồ sơ.", true);
            Bind();
        }

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "CC";
            var parts = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
            return (parts[parts.Length - 2].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }
    }
}
