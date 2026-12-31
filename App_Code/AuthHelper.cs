using System;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;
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
        private const string AuthCookieName = "CC_AUTH";
        private const string AuthTokenSessionKey = "CC_AUTH_TOKEN";
        private const string SessionVersionSessionKey = "SessionVersion";

        private static string GenerateAuthToken()
        {
            var bytes = new byte[32];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            const string hex = "0123456789abcdef";
            var chars = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                chars[i * 2] = hex[bytes[i] >> 4];
                chars[i * 2 + 1] = hex[bytes[i] & 0x0F];
            }
            return new string(chars);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null) return false;
            byte[] ba = Encoding.UTF8.GetBytes(a);
            byte[] bb = Encoding.UTF8.GetBytes(b);
            int diff = ba.Length ^ bb.Length;
            int maxLen = ba.Length > bb.Length ? ba.Length : bb.Length;
            for (int i = 0; i < maxLen; i++)
            {
                byte x = i < ba.Length ? ba[i] : (byte)0;
                byte y = i < bb.Length ? bb[i] : (byte)0;
                diff |= x ^ y;
            }
            return diff == 0;
        }

        private static void ExpireCookie(HttpContext ctx, string name)
        {
            if (ctx == null || ctx.Response == null) return;
            var expired = new HttpCookie(name, string.Empty);
            expired.Expires = DateTime.UtcNow.AddDays(-1);
            expired.HttpOnly = true;
            expired.SameSite = SameSiteMode.Lax;
            expired.Secure = ctx.Request != null && ctx.Request.IsSecureConnection;
            expired.Path = "/";
            ctx.Response.Cookies.Set(expired);
        }

        private static int ReadUserSessionVersion(int userId)
        {
            try
            {
                var val = DataAccess.Scalar(
                    "SELECT SessionVersion FROM Users WHERE UserId=@uid",
                    DataAccess.Param("@uid", userId));
                if (val == null || val == DBNull.Value) return 1;
                return Convert.ToInt32(val);
            }
            catch (SqlException ex)
            {
                if (ex.Number == 207) return 1;
                throw;
            }
        }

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
            session[SessionVersionSessionKey] = ReadUserSessionVersion(userId);

            string ccAuthToken = GenerateAuthToken();
            session[AuthTokenSessionKey] = ccAuthToken;
            if (ctx.Response != null)
            {
                var cookie = new HttpCookie(AuthCookieName, ccAuthToken);
                cookie.HttpOnly = true;
                cookie.SameSite = SameSiteMode.Lax;
                cookie.Secure = ctx.Request != null && ctx.Request.IsSecureConnection;
                cookie.Path = "/";
                ctx.Response.Cookies.Set(cookie);
            }
        }

        public static void SignOut()
        {
            var ctx = HttpContext.Current;
            if (ctx == null) return;
            if (ctx.Session != null)
            {
                ctx.Session.Clear();
                ctx.Session.Abandon();
            }
            ExpireCookie(ctx, "ASP.NET_SessionId");
            ExpireCookie(ctx, AuthCookieName);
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

            var expectedToken = ctx.Session[AuthTokenSessionKey] as string;
            if (!string.IsNullOrEmpty(expectedToken))
            {
                var authCookie = ctx.Request != null ? ctx.Request.Cookies[AuthCookieName] : null;
                var providedToken = authCookie != null ? authCookie.Value : null;
                if (string.IsNullOrEmpty(providedToken) || !FixedTimeEquals(expectedToken, providedToken))
                {
                    SignOut();
                    ctx.Response.Redirect("~/Account/Login.aspx", true);
                    return;
                }
            }

            string dbRole = null;
            bool isActive = false;
            int? dbSessionVersion = null;
            bool hasSessionVersionCol = true;
            DataTable dt;
            try
            {
                dt = DataAccess.Query(
                    "SELECT u.IsActive, r.Name AS RoleName, u.SessionVersion " +
                    "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                    "WHERE u.UserId=@uid",
                    DataAccess.Param("@uid", userId.Value));
            }
            catch (SqlException ex)
            {
                if (ex.Number != 207) throw;
                hasSessionVersionCol = false;
                dt = DataAccess.Query(
                    "SELECT u.IsActive, r.Name AS RoleName " +
                    "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                    "WHERE u.UserId=@uid",
                    DataAccess.Param("@uid", userId.Value));
            }
            if (dt.Rows.Count == 1)
            {
                isActive = dt.Rows[0]["IsActive"] != DBNull.Value && Convert.ToBoolean(dt.Rows[0]["IsActive"]);
                dbRole = Convert.ToString(dt.Rows[0]["RoleName"]);
                if (hasSessionVersionCol && dt.Columns.Contains("SessionVersion"))
                {
                    dbSessionVersion = dt.Rows[0]["SessionVersion"] == DBNull.Value
                        ? 1
                        : Convert.ToInt32(dt.Rows[0]["SessionVersion"]);
                }
            }
            if (!isActive || string.IsNullOrEmpty(dbRole))
            {
                SignOut();
                ctx.Response.Redirect("~/Account/Login.aspx", true);
                return;
            }
            var sessionVerObj = ctx.Session[SessionVersionSessionKey];
            if (sessionVerObj != null && dbSessionVersion.HasValue)
            {
                int sessionVer = Convert.ToInt32(sessionVerObj);
                if (dbSessionVersion.Value != sessionVer)
                {
                    SignOut();
                    ctx.Response.Redirect("~/Account/Login.aspx", true);
                    return;
                }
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
