using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class AdminUsers : Page
    {
        private const int PageSize = 25;

        private int CurrentPage
        {
            get
            {
                int p = 1;
                if (ViewState["Page"] != null) int.TryParse(ViewState["Page"].ToString(), out p);
                return Math.Max(1, p);
            }
            set { ViewState["Page"] = Math.Max(1, value); }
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
            var stats = DataAccess.Query(
                "SELECT COUNT(*) AS Total, " +
                "ISNULL(SUM(CASE WHEN LastSeenAt >= DATEADD(MINUTE, -5, GETDATE()) THEN 1 ELSE 0 END), 0) AS OnlineCnt, " +
                "ISNULL(SUM(CASE WHEN IsActive = 0 THEN 1 ELSE 0 END), 0) AS LockedCnt " +
                "FROM Users");
            if (stats.Rows.Count > 0)
            {
                lblTotalUsers.Text = Convert.ToInt32(stats.Rows[0]["Total"]).ToString("N0");
                lblOnlineUsers.Text = Convert.ToInt32(stats.Rows[0]["OnlineCnt"]).ToString("N0");
                lblLockedUsers.Text = Convert.ToInt32(stats.Rows[0]["LockedCnt"]).ToString("N0");
            }

            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string kw = txtSearch.Text.Trim();
            if (kw.Length > 0)
            {
                // Hỗ trợ tìm theo mã KH-000003-XX, UserId, tên, email hoặc IP máy ảo
                int parsedId = 0;
                if (kw.StartsWith("KH-", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = kw.Split('-');
                    if (parts.Length >= 2) int.TryParse(parts[1], out parsedId);
                }
                else
                {
                    int.TryParse(kw, out parsedId);
                }

                if (parsedId > 0)
                {
                    where.Add("(u.UserId=@pid OR u.FullName LIKE '%' + @kw + '%' ESCAPE '\\' OR u.Email LIKE '%' + @kw + '%' ESCAPE '\\')");
                    parms.Add(DataAccess.Param("@pid", parsedId));
                    parms.Add(DataAccess.Param("@kw", EscapeLike(kw)));
                }
                else
                {
                    where.Add("(u.FullName LIKE '%' + @kw + '%' ESCAPE '\\' OR u.Email LIKE '%' + @kw + '%' ESCAPE '\\' OR EXISTS (SELECT 1 FROM VirtualMachines vm WHERE vm.UserId=u.UserId AND vm.IpAddress LIKE @kw + '%' ESCAPE '\\'))");
                    parms.Add(DataAccess.Param("@kw", EscapeLike(kw)));
                }
            }

            string role = ddlRole.SelectedValue;
            if (role == "Customer" || role == "Technician" || role == "Admin")
            {
                where.Add("r.Name=@role");
                parms.Add(DataAccess.Param("@role", role));
            }

            string status = ddlStatus.SelectedValue;
            if (status == "online") where.Add("u.LastSeenAt >= DATEADD(MINUTE, -5, GETDATE())");
            else if (status == "offline") where.Add("(u.LastSeenAt IS NULL OR u.LastSeenAt < DATEADD(MINUTE, -5, GETDATE()))");
            else if (status == "active") where.Add("u.IsActive=1");
            else if (status == "locked") where.Add("u.IsActive=0");

            string whereSql = where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "";

            // Đếm tổng kết quả khớp bộ lọc
            var countParms = new List<SqlParameter>();
            foreach (var p in parms) countParms.Add(new SqlParameter(p.ParameterName, p.Value));
            int totalMatch = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Users u JOIN Roles r ON r.RoleId=u.RoleId" + whereSql,
                countParms.ToArray()));

            int totalPages = Math.Max(1, (int)Math.Ceiling((double)totalMatch / PageSize));
            if (CurrentPage > totalPages) CurrentPage = totalPages;
            int offset = (CurrentPage - 1) * PageSize;

            parms.Add(DataAccess.Param("@offset", offset));
            parms.Add(DataAccess.Param("@limit", PageSize));

            // Chỉ chọn cột cần thiết — KHÔNG bao giờ kéo PasswordHash
            gv.DataSource = DataAccess.Query(
                "SELECT u.UserId, u.FullName, u.Email, u.IsActive, u.LastSeenAt, r.Name AS RoleName " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId" + whereSql +
                " ORDER BY u.UserId OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY",
                parms.ToArray());
            gv.DataBind();

            lblPageInfo.Text = "Trang " + CurrentPage + " / " + totalPages + " · " + totalMatch.ToString("N0") + " kết quả";
            btnPrev.Enabled = CurrentPage > 1;
            btnNext.Enabled = CurrentPage < totalPages;
        }

        protected void btnFilter_Click(object sender, EventArgs e)
        {
            CurrentPage = 1;
            Bind();
        }

        protected void btnPrev_Click(object sender, EventArgs e)
        {
            CurrentPage = Math.Max(1, CurrentPage - 1);
            Bind();
        }

        protected void btnNext_Click(object sender, EventArgs e)
        {
            CurrentPage = CurrentPage + 1;
            Bind();
        }

        protected string FormatPresence(object lastSeenObj)
        {
            bool online = false;
            if (lastSeenObj != null && lastSeenObj != DBNull.Value)
            {
                var dt = Convert.ToDateTime(lastSeenObj);
                online = (DateTime.Now - dt).TotalMinutes <= 5;
            }
            if (online)
                return "<span class=\"badge running\" style=\"display:inline-flex;align-items:center;gap:5px\"><span style=\"width:7px;height:7px;border-radius:99px;background:#10b981;display:inline-block\"></span>Online</span>";
            return "<span class=\"badge stopped\" style=\"display:inline-flex;align-items:center;gap:5px\"><span style=\"width:7px;height:7px;border-radius:99px;background:#94a3b8;display:inline-block\"></span>Offline</span>";
        }

        protected string FormatLastSeen(object lastSeenObj)
        {
            if (lastSeenObj == null || lastSeenObj == DBNull.Value)
                return "<span class=\"muted\">Chưa ghi nhận</span>";
            var dt = Convert.ToDateTime(lastSeenObj);
            var diff = DateTime.Now - dt;
            if (diff.TotalSeconds < 60) return "Vừa xong";
            if (diff.TotalMinutes < 60) return ((int)diff.TotalMinutes) + " phút trước";
            return dt.ToString("dd/MM/yyyy HH:mm");
        }

        protected void gv_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "Toggle") return;
            int targetId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out targetId) || targetId <= 0)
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
                        using (var cmd = new SqlCommand(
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
                            using (var cmdCnt = new SqlCommand(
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
                        using (var cmdUpd = new SqlCommand(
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
