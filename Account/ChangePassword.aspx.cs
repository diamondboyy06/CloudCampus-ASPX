using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class ChangePassword : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            // Mọi vai trò đã đăng nhập đều đổi được mật khẩu của chính mình.
            AuthHelper.RequireRole(Roles.Admin, Roles.Technician, Roles.Customer);
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private const string FailCountKey = "CC_CPW_FailCount";
        private const string LockUntilKey = "CC_CPW_LockUntil";

        protected void btnChange_Click(object sender, EventArgs e)
        {
            if (Session[LockUntilKey] is DateTime)
            {
                var lockUntil = (DateTime)Session[LockUntilKey];
                if (lockUntil > DateTime.UtcNow)
                {
                    ShowMsg("Bạn đã nhập sai mật khẩu hiện tại quá nhiều lần. Vui lòng thử lại sau 15 phút.", false);
                    return;
                }
                Session.Remove(LockUntilKey);
                Session.Remove(FailCountKey);
            }

            if (string.IsNullOrWhiteSpace(txtNew.Text) || txtNew.Text.Length < 8)
            { ShowMsg("Mật khẩu mới tối thiểu 8 ký tự và không được chỉ chứa khoảng trắng.", false); return; }
            if (txtNew.Text != txtConfirm.Text)
            { ShowMsg("Mật khẩu mới nhập lại chưa khớp.", false); return; }
            if (txtNew.Text == txtCurrent.Text)
            { ShowMsg("Mật khẩu mới phải khác mật khẩu hiện tại.", false); return; }

            // Chỉ lấy hash của đúng người đang đăng nhập trong session,
            // không nhận UserId từ form/URL nên không đổi được mật khẩu người khác.
            var rows = DataAccess.Query(
                "SELECT PasswordHash FROM Users WHERE UserId=@id AND IsActive=1",
                DataAccess.Param("@id", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            { ShowMsg("Tài khoản không còn hoạt động.", false); return; }
            if (!PasswordHasher.Verify(txtCurrent.Text, rows.Rows[0]["PasswordHash"].ToString()))
            {
                int fails = Session[FailCountKey] is int ? (int)Session[FailCountKey] + 1 : 1;
                Session[FailCountKey] = fails;
                if (fails >= 5)
                {
                    Session[LockUntilKey] = DateTime.UtcNow.AddMinutes(15);
                    AuditLog.Write("ChangePasswordLocked", "Khóa tạm 15 phút do sai mật khẩu hiện tại");
                    ShowMsg("Bạn đã nhập sai mật khẩu hiện tại quá nhiều lần. Vui lòng thử lại sau 15 phút.", false);
                    return;
                }
                AuditLog.Write("ChangePasswordFailed", "Sai mật khẩu hiện tại");
                ShowMsg("Mật khẩu hiện tại không đúng.", false);
                return;
            }

            Session.Remove(FailCountKey);
            Session.Remove(LockUntilKey);

            string newHash = PasswordHasher.Hash(txtNew.Text);
            int uid = AuthHelper.CurrentUserId.Value;
            try
            {
                var newVerObj = DataAccess.Scalar(
                    "UPDATE Users SET PasswordHash=@hash, FailedLoginCount=0, LockedUntil=NULL, " +
                    "SessionVersion=ISNULL(SessionVersion,0)+1 " +
                    "OUTPUT INSERTED.SessionVersion WHERE UserId=@id",
                    DataAccess.Param("@hash", newHash),
                    DataAccess.Param("@id", uid));
                if (newVerObj != null && newVerObj != DBNull.Value)
                    Session["SessionVersion"] = Convert.ToInt32(newVerObj);
            }
            catch (System.Data.SqlClient.SqlException ex)
            {
                // Fallback an toàn nếu cột SessionVersion chưa tồn tại trong giai đoạn rollout.
                if (ex.Number == 207)
                {
                    DataAccess.Execute(
                        "UPDATE Users SET PasswordHash=@hash, FailedLoginCount=0, LockedUntil=NULL WHERE UserId=@id",
                        DataAccess.Param("@hash", newHash),
                        DataAccess.Param("@id", uid));
                }
                else
                {
                    throw;
                }
            }
            // Audit log chỉ ghi hành động, tuyệt đối không ghi mật khẩu/hash.
            AuditLog.Write("ChangePassword", "Đổi mật khẩu thành công");
            txtCurrent.Text = txtNew.Text = txtConfirm.Text = "";
            ShowMsg("Đã đổi mật khẩu thành công.", true);
        }
    }
}
