using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class TechProfile : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Technician, Roles.Admin);
            if (!IsPostBack) Bind();
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void Bind()
        {
            int uid = AuthHelper.CurrentUserId.Value;
            var dt = DataAccess.Query(
                "SELECT u.UserId, u.FullName, u.Email, u.Phone, u.CreatedAt, r.Name AS RoleName " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@id",
                DataAccess.Param("@id", uid));
            if (dt.Rows.Count == 0) return;

            var r = dt.Rows[0];
            lblCode.Text = "<code class=\"mono vm-code\" style=\"vertical-align:middle;margin-left:6px\">" +
                HttpUtility.HtmlEncode(EntityCode.CustomerCode(uid)) + "</code>";
            lblFullName.Text = HttpUtility.HtmlEncode(Convert.ToString(r["FullName"]));
            lblEmail.Text = HttpUtility.HtmlEncode(Convert.ToString(r["Email"]));
            lblPhone.Text = r["Phone"] == DBNull.Value || string.IsNullOrWhiteSpace(Convert.ToString(r["Phone"]))
                ? "—" : HttpUtility.HtmlEncode(Convert.ToString(r["Phone"]));
            lblRole.Text = HttpUtility.HtmlEncode(Convert.ToString(r["RoleName"]));
            lblCreatedAt.Text = Convert.ToDateTime(r["CreatedAt"]).ToString("dd/MM/yyyy HH:mm");
            txtFullName.Text = Convert.ToString(r["FullName"]);
            txtPhone.Text = r["Phone"] == DBNull.Value ? "" : Convert.ToString(r["Phone"]);
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            var name = txtFullName.Text.Trim();
            var phone = txtPhone.Text.Trim();
            if (name.Length < 2 || name.Length > 100)
            {
                ShowMsg("Họ tên phải từ 2 đến 100 ký tự.", false);
                return;
            }
            if (phone.Length > 20)
            {
                ShowMsg("Số điện thoại không được vượt quá 20 ký tự.", false);
                return;
            }
            int uid = AuthHelper.CurrentUserId.Value;
            DataAccess.Execute(
                "UPDATE Users SET FullName=@name, Phone=@phone WHERE UserId=@id",
                DataAccess.Param("@name", name),
                DataAccess.Param("@phone", phone.Length == 0 ? (object)DBNull.Value : phone),
                DataAccess.Param("@id", uid));
            Session["UserName"] = name;
            AuditLog.Write("UpdateProfile", "Tech " + EntityCode.CustomerCode(uid));
            ShowMsg("Đã cập nhật hồ sơ cá nhân.", true);
            Bind();
        }

        protected void btnLogout_Click(object sender, EventArgs e)
        {
            AuthHelper.SignOut();
            Response.Redirect("~/Default.aspx", false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
