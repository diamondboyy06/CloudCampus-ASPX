using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web.UI;

namespace CloudCampus
{
    public partial class TechUsers : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Technician, Roles.Admin);
            if (!IsPostBack) Bind();
        }

        protected void btnFilter_Click(object sender, EventArgs e) { Bind(); }

        private static string EscapeLike(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
        }

        private void Bind()
        {
            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string kw = txtSearch.Text.Trim();
            if (kw.Length > 0)
            {
                int uid = 0;
                if (kw.StartsWith("KH-", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = kw.Split('-');
                    if (parts.Length >= 2) int.TryParse(parts[1], out uid);
                }
                if (uid > 0)
                {
                    where.Add("u.UserId=@uid");
                    parms.Add(DataAccess.Param("@uid", uid));
                }
                else
                {
                    where.Add("(u.FullName LIKE '%' + @kw + '%' ESCAPE '\\' OR u.Email LIKE '%' + @kw + '%' ESCAPE '\\' OR EXISTS (SELECT 1 FROM VirtualMachines vm WHERE vm.UserId=u.UserId AND vm.IpAddress LIKE @kw + '%' ESCAPE '\\'))");
                    parms.Add(DataAccess.Param("@kw", EscapeLike(kw)));
                }
            }

            string st = ddlStatus.SelectedValue;
            if (st == "online") where.Add("u.LastSeenAt >= DATEADD(MINUTE, -5, GETDATE())");
            else if (st == "offline") where.Add("(u.LastSeenAt IS NULL OR u.LastSeenAt < DATEADD(MINUTE, -5, GETDATE()))");
            else if (st == "locked") where.Add("u.IsActive=0");

            string sql =
                "SELECT TOP 200 u.UserId, u.FullName, u.Email, u.IsActive, u.LastSeenAt, r.Name AS RoleName, " +
                "ISNULL(w.Balance, 0) AS Balance, " +
                "(SELECT COUNT(*) FROM VirtualMachines vm WHERE vm.UserId=u.UserId AND vm.Status='Running') AS RunningVms, " +
                "(SELECT COUNT(*) FROM SupportTickets st WHERE st.UserId=u.UserId AND st.Status IN ('Open','InProgress')) AS OpenTickets " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                "LEFT JOIN Wallets w ON w.UserId=u.UserId" +
                (where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "") +
                " ORDER BY u.UserId";

            gvUsers.DataSource = DataAccess.Query(sql, parms.ToArray());
            gvUsers.DataBind();
        }

        protected string FormatPresence(object lastSeenObj)
        {
            bool online = lastSeenObj != null && lastSeenObj != DBNull.Value &&
                          (DateTime.Now - Convert.ToDateTime(lastSeenObj)).TotalMinutes <= 5;
            return online
                ? "<span class=\"badge running\">● Online</span>"
                : "<span class=\"badge stopped\">● Offline</span>";
        }
    }
}
