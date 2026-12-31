using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class Login : Page
    {

        private static readonly string DummyHash = PasswordHasher.Hash(Guid.NewGuid().ToString("N"));

        protected void btnLogin_Click(object sender, EventArgs e)
        {
            var email = txtEmail.Text.Trim();
            var rows = DataAccess.Query(
                "SELECT u.*, r.Name AS RoleName, " +
                "CASE WHEN u.LockedUntil IS NOT NULL AND u.LockedUntil > GETDATE() THEN 1 ELSE 0 END AS IsLocked " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                "WHERE u.Email=@email AND u.IsActive=1", DataAccess.Param("@email", email));
            if (rows.Rows.Count == 0)
            {
                PasswordHasher.Verify(txtPassword.Text, DummyHash);
                ShowError();
                return;
            }
            var u = rows.Rows[0];
            if (Convert.ToInt32(u["IsLocked"]) == 1)
            {
                PasswordHasher.Verify(txtPassword.Text, DummyHash);
                ShowError();
                return;
            }
            if (!PasswordHasher.Verify(txtPassword.Text, u["PasswordHash"].ToString()))
            {
                // Khóa 15 phút sau 5 lần sai liên tiếp; nếu khóa cũ đã hết hạn thì reset bộ đếm.
                DataAccess.Execute(
                    "UPDATE Users SET " +
                    "FailedLoginCount=CASE WHEN LockedUntil IS NOT NULL AND LockedUntil<=GETDATE() THEN 1 ELSE FailedLoginCount+1 END, " +
                    "LockedUntil=CASE WHEN LockedUntil IS NOT NULL AND LockedUntil<=GETDATE() THEN NULL " +
                    "WHEN FailedLoginCount+1>=5 THEN DATEADD(MINUTE,15,GETDATE()) ELSE LockedUntil END " +
                    "WHERE UserId=@id", DataAccess.Param("@id", Convert.ToInt32(u["UserId"])));
                ShowError(); return;
            }
            DataAccess.Execute("UPDATE Users SET FailedLoginCount=0, LockedUntil=NULL WHERE UserId=@id",
                DataAccess.Param("@id", Convert.ToInt32(u["UserId"])));
            AuthHelper.SignIn(Convert.ToInt32(u["UserId"]), u["FullName"].ToString(), u["RoleName"].ToString());
            AuditLog.Write("Login", email);
            var ret = Request.QueryString["returnUrl"];
            bool safeLocal = IsSafeLocalReturnUrl(ret);
            Response.Redirect(safeLocal ? ret : "~/Default.aspx");
        }
        private static bool IsSafeLocalReturnUrl(string ret)
        {
            if (string.IsNullOrEmpty(ret) || ret[0] != '/') return false;
            if (ret.Length > 1 && (ret[1] == '/' || ret[1] == '\\')) return false;
            if (ret.IndexOf('\\') >= 0) return false;
            for (int i = 0; i < ret.Length; i++)
            {
                char c = ret[i];
                if (c < 0x20 || c == 0x7F) return false;
            }
            return true;
        }
        private void ShowError()
        { lblError.Text = "Email hoặc mật khẩu không đúng."; lblError.Visible = true; }
    }
}
