using System;
using System.Web;

namespace CloudCampus
{
    public static class Roles
    {
        public const string Admin = "Admin";
        public const string Technician = "Technician";
        public const string Customer = "Customer";
    }

    /// <summary>
    /// Phân quyền kiểm tra ở server cho từng trang.
    /// Ẩn menu chỉ là giao diện; RequireRole mới là chốt chặn thật.
    /// </summary>
    public static class AuthHelper
    {
        public static int? CurrentUserId
        {
            get
            {
                var ctx = HttpContext.Current;
                if (ctx == null || ctx.Session == null) return null;
                var v = ctx.Session["UserId"];
                return v == null ? (int?)null : Convert.ToInt32(v);
            }
        }

        public static string CurrentRole
        {
            get
            {
                var ctx = HttpContext.Current;
                return (ctx != null && ctx.Session != null) ? ctx.Session["Role"] as string : null;
            }
        }

        public static string CurrentUserName
        {
            get
            {
                var ctx = HttpContext.Current;
                return (ctx != null && ctx.Session != null) ? ctx.Session["UserName"] as string : null;
            }
        }

        public static bool IsLoggedIn { get { return CurrentUserId.HasValue; } }

        public static void SignIn(int userId, string userName, string role)
        {
            var ctx = HttpContext.Current;
            if (ctx == null || ctx.Session == null) return;
            var session = ctx.Session;
            session.Clear();
            session["UserId"] = userId;
            session["UserName"] = userName;
            session["Role"] = role;
        }

        public static void SignOut()
        {
            var ctx = HttpContext.Current;
            if (ctx == null || ctx.Session == null) return;
            ctx.Session.Clear();
            ctx.Session.Abandon();
        }

        /// <summary>Gọi ở Page_Load của mọi trang cần quyền. Sai quyền hoặc tài khoản bị khóa thì chuyển hướng.</summary>
        public static void RequireRole(params string[] allowedRoles)
        {
            var ctx = HttpContext.Current;
            if (ctx == null || ctx.Session == null) return;
            var userId = CurrentUserId;
            if (!userId.HasValue)
            {
                ctx.Response.Redirect("~/Account/Login.aspx?returnUrl=" +
                    HttpUtility.UrlEncode(ctx.Request.RawUrl), true);
                return;
            }

            string dbRole = null;
            bool isActive = false;
            var dt = DataAccess.Query(
                "SELECT u.IsActive, r.Name AS RoleName " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                "WHERE u.UserId=@uid",
                DataAccess.Param("@uid", userId.Value));
            if (dt.Rows.Count == 1)
            {
                isActive = dt.Rows[0]["IsActive"] != DBNull.Value && Convert.ToBoolean(dt.Rows[0]["IsActive"]);
                dbRole = Convert.ToString(dt.Rows[0]["RoleName"]);
            }
            if (!isActive || string.IsNullOrEmpty(dbRole))
            {
                SignOut();
                ctx.Response.Redirect("~/Account/Login.aspx", true);
                return;
            }
            if (!string.Equals(CurrentRole, dbRole, StringComparison.OrdinalIgnoreCase))
            {
                ctx.Session["Role"] = dbRole;
            }

            if (allowedRoles != null)
            {
                foreach (var role in allowedRoles)
                    if (string.Equals(role, dbRole, StringComparison.OrdinalIgnoreCase)) return;
            }
            ctx.Response.Redirect("~/Default.aspx?error=forbidden", true);
        }

        public static string HomeForRole(string role)
        {
            if (string.Equals(role, Roles.Admin, StringComparison.OrdinalIgnoreCase))
                return "~/Admin/Dashboard.aspx";
            if (string.Equals(role, Roles.Technician, StringComparison.OrdinalIgnoreCase))
                return "~/Tech/Nodes.aspx";
            return "~/Customer/MyMachines.aspx";
        }
    }

    /// <summary>Ghi nhật ký thao tác quan trọng vào AuditLogs.</summary>
    public static class AuditLog
    {
        public static void Write(string action, string detail)
        {
            try
            {
                var ctx = HttpContext.Current;
                var req = ctx != null ? ctx.Request : null;
                string safeAction = Truncate(action ?? string.Empty, 100);
                string safeDetail = detail == null ? null : Truncate(detail, 500);
                string safeIp = (req != null && req.UserHostAddress != null)
                    ? Truncate(req.UserHostAddress, 50)
                    : null;
                DataAccess.Execute(
                    "INSERT INTO AuditLogs(UserId, Action, Detail, IpAddress) VALUES(@uid,@action,@detail,@ip)",
                    DataAccess.Param("@uid", (object)AuthHelper.CurrentUserId ?? DBNull.Value),
                    DataAccess.Param("@action", safeAction),
                    DataAccess.Param("@detail", (object)safeDetail ?? DBNull.Value),
                    DataAccess.Param("@ip", (object)safeIp ?? DBNull.Value));
            }
            catch { /* log lỗi không được làm sập nghiệp vụ chính */ }
        }

        private static string Truncate(string value, int maxLength)
        {
            if (value == null) return null;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
