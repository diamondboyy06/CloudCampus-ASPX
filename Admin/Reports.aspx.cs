using System;
using System.Data;
using System.Globalization;
using System.Text;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class AdminReports : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack) Bind();
        }

        protected void Filter_Changed(object sender, EventArgs e)
        {
            Bind();
        }

        private DataTable QueryRevenue(string period)
        {
            string unionSrc =
                "(SELECT CreatedAt AS dt, CASE WHEN Type<>'Refund' THEN 1 ELSE 0 END AS ord, -Amount AS rev " +
                " FROM Transactions WHERE Type IN ('Rent','Renew','DockerGpu','Refund') " +
                " UNION ALL " +
                " SELECT ISNULL(ReviewedAt, CreatedAt) AS dt, 1 AS ord, TotalAmount AS rev " +
                " FROM Orders WHERE Status='Approved') x";

            if (period == "year")
            {
                return DataAccess.Query(
                    "SELECT CAST(YEAR(dt) AS VARCHAR(4)) AS Period, " +
                    "SUM(ord) AS Orders, ISNULL(SUM(rev),0) AS Revenue " +
                    "FROM " + unionSrc + " GROUP BY YEAR(dt) ORDER BY YEAR(dt) ASC");
            }
            return DataAccess.Query(
                "SELECT CAST(YEAR(dt) AS VARCHAR(4)) + '-' + RIGHT('0' + CAST(MONTH(dt) AS VARCHAR(2)), 2) AS Period, " +
                "SUM(ord) AS Orders, ISNULL(SUM(rev),0) AS Revenue " +
                "FROM " + unionSrc + " GROUP BY YEAR(dt), MONTH(dt) ORDER BY YEAR(dt) ASC, MONTH(dt) ASC");
        }

        private void Bind()
        {
            bool byYear = ddlPeriod.SelectedValue == "year";
            bool showChart = ddlView.SelectedValue == "chart";

            DataTable dt = QueryRevenue(ddlPeriod.SelectedValue);
            decimal totalRev = 0m;
            int totalOrders = 0;
            foreach (DataRow r in dt.Rows)
            {
                totalRev += Convert.ToDecimal(r["Revenue"]);
                totalOrders += Convert.ToInt32(r["Orders"]);
            }
            decimal avgRev = dt.Rows.Count > 0 ? Math.Round(totalRev / dt.Rows.Count, 0) : 0m;

            lblSumRevenue.Text = totalRev.ToString("N0") + " đ";
            lblSumOrders.Text = totalOrders.ToString("N0");
            lblAvgLabel.Text = byYear ? "TB / năm có giao dịch" : "TB / tháng có giao dịch";
            lblAvgRevenue.Text = avgRev.ToString("N0") + " đ";

            string title = byYear ? "Doanh thu theo năm" : "Doanh thu theo tháng";
            lblChartTitle.Text = title;
            lblTableTitle.Text = title + " (bảng Excel)";

            pnlChart.Visible = showChart;
            pnlExcel.Visible = !showChart;

            if (showChart)
            {
                litRevenueChart.Text = BuildBarChartSvg(dt);
            }
            else
            {
                // Bảng Excel hiển thị mới nhất lên đầu
                DataView dv = dt.DefaultView;
                dv.Sort = "Period DESC";
                gvRevenue.DataSource = dv;
                gvRevenue.DataBind();
            }

            gvPlan.DataSource = DataAccess.Query(
                "SELECT p.Name, COUNT(*) AS Rentals FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "GROUP BY p.Name ORDER BY Rentals DESC");
            gvPlan.DataBind();
            gvNode.DataSource = DataAccess.Query("SELECT * FROM Nodes ORDER BY NodeId");
            gvNode.DataBind();
        }

        private static string BuildBarChartSvg(DataTable dt)
        {
            if (dt.Rows.Count == 0)
                return "<div class=\"md-chart-empty\">Chưa có dữ liệu doanh thu.</div>";

            decimal maxPos = 0m;
            decimal maxNeg = 0m;
            foreach (DataRow r in dt.Rows)
            {
                decimal v = Convert.ToDecimal(r["Revenue"]);
                if (v > maxPos) maxPos = v;
                if (v < 0m && -v > maxNeg) maxNeg = -v;
            }
            decimal totalSpan = maxPos + maxNeg;
            if (totalSpan <= 0m)
            {
                maxPos = 1m;
                totalSpan = 1m;
            }
            bool hasNeg = maxNeg > 0m;

            int n = dt.Rows.Count;
            const double w = 780, h = 290, padL = 74, padR = 24, padT = 32, padB = 46;
            double plotW = w - padL - padR;
            double plotH = h - padT - padB;
            double step = plotW / n;
            double barW = Math.Min(64, Math.Max(18, step * 0.56));
            double zeroY = hasNeg
                ? padT + plotH * (double)(maxPos / totalSpan)
                : padT + plotH;
            var ci = CultureInfo.InvariantCulture;

            var sb = new StringBuilder();
            sb.Append("<div class=\"md-chart-wrap\">");
            sb.Append("<svg viewBox=\"0 0 780 290\" class=\"rpt-bar-svg\" role=\"img\" aria-label=\"Biểu đồ cột doanh thu\">");
            sb.Append("<defs>");
            sb.Append("<linearGradient id=\"rptBarGrad\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\">");
            sb.Append("<stop offset=\"0%\" stop-color=\"#3D60BF\"/><stop offset=\"100%\" stop-color=\"#0EA5E9\"/>");
            sb.Append("</linearGradient>");
            sb.Append("<linearGradient id=\"rptBarNegGrad\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\">");
            sb.Append("<stop offset=\"0%\" stop-color=\"#F97316\"/><stop offset=\"100%\" stop-color=\"#DC2626\"/>");
            sb.Append("</linearGradient>");
            sb.Append("</defs>");

            for (int t = 0; t <= 4; t++)
            {
                double frac = t / 4.0;
                double y = padT + plotH * (1.0 - frac);
                decimal tickVal = Math.Round(-maxNeg + totalSpan * (decimal)frac, 0);
                sb.AppendFormat(ci, "<line x1=\"{0:0.#}\" y1=\"{1:0.#}\" x2=\"{2:0.#}\" y2=\"{1:0.#}\" class=\"md-grid-line\" />", padL, y, w - padR);
                sb.AppendFormat(ci, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"end\" class=\"md-axis-lbl\">{2}</text>",
                    padL - 8, y + 4, FormatShortMoney(tickVal));
            }
            if (hasNeg)
            {
                sb.AppendFormat(ci,
                    "<line x1=\"{0:0.#}\" y1=\"{1:0.#}\" x2=\"{2:0.#}\" y2=\"{1:0.#}\" stroke=\"#64748b\" stroke-width=\"1.4\" />",
                    padL, zeroY, w - padR);
            }

            for (int i = 0; i < n; i++)
            {
                var r = dt.Rows[i];
                string period = Convert.ToString(r["Period"]);
                decimal rev = Convert.ToDecimal(r["Revenue"]);
                int orders = Convert.ToInt32(r["Orders"]);
                double bh = Math.Max(rev != 0m ? 4 : 1, (double)(Math.Abs(rev) / totalSpan) * plotH);
                double x = padL + step * i + (step - barW) / 2.0;
                double y = rev >= 0m ? zeroY - bh : zeroY;
                double cx = x + barW / 2.0;
                string fill = rev >= 0m ? "url(#rptBarGrad)" : "url(#rptBarNegGrad)";
                double lblY = rev >= 0m ? y - 7 : y + bh + 13;

                sb.AppendFormat(ci,
                    "<rect x=\"{0:0.#}\" y=\"{1:0.#}\" width=\"{2:0.#}\" height=\"{3:0.#}\" rx=\"6\" fill=\"{4}\" class=\"rpt-bar\"><title>{5}: {6:N0} đ ({7} đơn)</title></rect>",
                    x, y, barW, bh, fill, HttpUtility.HtmlAttributeEncode(period), rev, orders);
                sb.AppendFormat(ci,
                    "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"middle\" class=\"rpt-val-lbl\" fill=\"{2}\">{3}</text>",
                    cx, lblY, rev < 0m ? "#DC2626" : "", FormatShortMoney(rev));
                sb.AppendFormat(ci,
                    "<text x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"middle\" class=\"md-axis-lbl\">{2}</text>",
                    cx, h - 14, HttpUtility.HtmlEncode(period));
            }

            sb.Append("</svg></div>");
            return sb.ToString();
        }

        private static string FormatShortMoney(decimal val)
        {
            if (Math.Abs(val) >= 1000000000m) return (val / 1000000000m).ToString("0.#") + "T";
            if (Math.Abs(val) >= 1000000m) return (val / 1000000m).ToString("0.#") + "M";
            if (Math.Abs(val) >= 1000m) return (val / 1000m).ToString("0.#") + "K";
            return val.ToString("0");
        }

        protected void btnExportCsv_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            string period = ddlPeriod.SelectedValue == "year" ? "year" : "month";
            DataTable dt = QueryRevenue(period);
            string csv = CsvExport.BuildCsv(dt);
            AuditLog.Write("ExportCsv", "Reports period=" + period + "; Rows=" + dt.Rows.Count);
            string fileName = "cloudcampus-revenue-" + period + "-" +
                DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv";
            CsvExport.Download(fileName, csv);
        }
    }
}
