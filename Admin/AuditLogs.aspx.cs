using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class AdminAuditLogs : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack)
            {
                Bind();
            }
        }

        protected void btnFilter_Click(object sender, EventArgs e)
        {
            Bind();
        }

        private static string EscapeLike(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
        }

        private System.Data.DataTable QueryLogs(out string action, out string email, out string ip)
        {
            var where = new List<string>();
            var parameters = new List<SqlParameter>();

            action = txtAction.Text.Trim();
            if (action.Length > 0)
            {
                where.Add("a.Action LIKE '%' + @action + '%' ESCAPE '\\'");
                parameters.Add(DataAccess.Param("@action", EscapeLike(action)));
            }
            email = txtUserEmail.Text.Trim();
            if (email.Length > 0)
            {
                where.Add("u.Email LIKE '%' + @email + '%' ESCAPE '\\'");
                parameters.Add(DataAccess.Param("@email", EscapeLike(email)));
            }
            ip = txtIp.Text.Trim();
            if (ip.Length > 0)
            {
                where.Add("a.IpAddress LIKE @ip + '%' ESCAPE '\\'");
                parameters.Add(DataAccess.Param("@ip", EscapeLike(ip)));
            }

            string sql =
                "SELECT TOP 200 a.CreatedAt, a.Action, a.Detail, a.IpAddress, " +
                "ISNULL(u.Email, N'(hệ thống)') AS UserEmail " +
                "FROM AuditLogs a LEFT JOIN Users u ON u.UserId=a.UserId" +
                (where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "") +
                " ORDER BY a.AuditId DESC";
            return DataAccess.Query(sql, parameters.ToArray());
        }

        protected void btnExportCsv_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            string action, email, ip;
            var rows = QueryLogs(out action, out email, out ip);
            string csv = CsvExport.BuildCsv(rows);
            AuditLog.Write("ExportCsv", "AuditLogs rows=" + rows.Rows.Count);
            CsvExport.Download("cloudcampus-auditlogs-" + DateTime.Now.ToString("yyyyMMdd") + ".csv", csv);
        }

        private void Bind()
        {
            // Chỉ ghép mảnh WHERE cố định; mọi giá trị lọc đều qua SqlParameter.
            // Không nạp toàn bộ bảng Users vào DropDownList để đảm bảo scale 10.000+ user.
            string action, email, ip;
            var rows = QueryLogs(out action, out email, out ip);

            var cmdLine = new System.Text.StringBuilder("C:\\CloudCampus\\Logs> audit --limit 200");
            if (action.Length > 0) cmdLine.Append(" --action=\"").Append(action).Append("\"");
            if (email.Length > 0) cmdLine.Append(" --user=\"").Append(email).Append("\"");
            if (ip.Length > 0) cmdLine.Append(" --ip=\"").Append(ip).Append("\"");
            lblCmdTitle.Text = System.Web.HttpUtility.HtmlEncode(cmdLine.ToString());
            lblRowCount.Text = rows.Rows.Count + " dòng";

            if (rows.Rows.Count == 0)
            {
                litAuditCmd.Text = "<div class=\"cmd-log-empty\">(Không có nhật ký nào khớp bộ lọc.)</div>";
                return;
            }

            var sb = new System.Text.StringBuilder();
            foreach (System.Data.DataRow r in rows.Rows)
            {
                string ts = Convert.ToDateTime(r["CreatedAt"]).ToString("dd/MM/yyyy HH:mm:ss");
                string act = Convert.ToString(r["Action"] ?? "");
                string detail = Convert.ToString(r["Detail"] ?? "");
                string rowIp = Convert.ToString(r["IpAddress"] ?? "-");
                string rowEmail = Convert.ToString(r["UserEmail"] ?? "system");

                string actClass = "act-info";
                string actUpper = act.ToUpperInvariant();
                if (actUpper.Contains("FAIL") || actUpper.Contains("ERR") || actUpper.Contains("DELETE") || actUpper.Contains("LOCK"))
                    actClass = "act-err";
                else if (actUpper.Contains("CANCEL") || actUpper.Contains("REFUND") || actUpper.Contains("WARN"))
                    actClass = "act-warn";
                else if (actUpper.Contains("LOGIN") || actUpper.Contains("ADD") || actUpper.Contains("RENT") || actUpper.Contains("DEPOSIT") || actUpper.Contains("CREATE"))
                    actClass = "act-ok";

                sb.Append("<div class=\"cmd-log-line\">");
                sb.Append("<span class=\"cmd-ts\">[").Append(System.Web.HttpUtility.HtmlEncode(ts)).Append("]</span> ");
                sb.Append("<span class=\"cmd-act ").Append(actClass).Append("\">").Append(System.Web.HttpUtility.HtmlEncode(act)).Append("</span> ");
                sb.Append("<span class=\"cmd-user\">").Append(System.Web.HttpUtility.HtmlEncode(rowEmail)).Append("</span> ");
                sb.Append("<span class=\"cmd-detail\">").Append(System.Web.HttpUtility.HtmlEncode(detail)).Append("</span> ");
                sb.Append("<span class=\"cmd-ip\">@").Append(System.Web.HttpUtility.HtmlEncode(rowIp)).Append("</span>");
                sb.Append("</div>");
            }
            litAuditCmd.Text = sb.ToString();
        }
    }
}
