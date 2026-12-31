using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class Register : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;
            // Link giới thiệu ?ref=CC-000123-45: chỉ báo khi mã hợp lệ và
            // người giới thiệu tồn tại; mã sai thì im lặng bỏ qua.
            if (ResolveReferrerId().HasValue)
            {
                lblRef.Text = "Bạn được một thành viên CloudCampus giới thiệu. " +
                              "Đăng ký xong, hệ thống sẽ ghi nhận cho người giới thiệu.";
                lblRef.Visible = true;
            }
        }

        /// <summary>
        /// Giải mã ?ref= và kiểm tra người giới thiệu tồn tại, đang hoạt động.
        /// Trả null nếu không có mã, mã sai số kiểm tra, hoặc tài khoản không
        /// còn hoạt động — đăng ký vẫn diễn ra bình thường, chỉ không ghi nhận.
        /// </summary>
        private int? ResolveReferrerId()
        {
            int referrerId;
            if (!ReferralCode.TryParseUserId(Request.QueryString["ref"], out referrerId))
                return null;
            try
            {
                var count = DataAccess.Scalar(
                    "SELECT COUNT(*) FROM Users WHERE UserId=@id AND IsActive=1",
                    DataAccess.Param("@id", referrerId));
                return Convert.ToInt32(count) > 0 ? (int?)referrerId : null;
            }
            catch
            {
                // Database chưa sẵn sàng: không chặn trang đăng ký vì mã giới thiệu.
                return null;
            }
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase)
                    && email.IndexOf('.') > email.IndexOf('@') + 1;
            }
            catch
            {
                return false;
            }
        }

        protected void btnRegister_Click(object sender, EventArgs e)
        {
            string fullName = txtName.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;

            if (fullName.Length < 2 || fullName.Length > 100)
            { lblError.Text = "Họ và tên phải từ 2 đến 100 ký tự."; lblError.Visible = true; return; }
            if (email.Length == 0 || email.Length > 150 || !IsValidEmail(email))
            { lblError.Text = "Địa chỉ email không hợp lệ (tối đa 150 ký tự)."; lblError.Visible = true; return; }
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            { lblError.Text = "Mật khẩu tối thiểu 8 ký tự và không được chỉ chứa khoảng trắng."; lblError.Visible = true; return; }
            var exists = DataAccess.Scalar("SELECT COUNT(*) FROM Users WHERE Email=@e",
                DataAccess.Param("@e", email));
            if (Convert.ToInt32(exists) > 0)
            { lblError.Text = "Email đã được đăng ký."; lblError.Visible = true; return; }
            // Kiểm tra lại người giới thiệu ở server lúc ghi (không tin query string).
            var referrerId = ResolveReferrerId();
            int userId;
            try
            {
                userId = Convert.ToInt32(DataAccess.Scalar(
                    "INSERT INTO Users(RoleId,FullName,Email,PasswordHash,ReferredByUserId) " +
                    "OUTPUT INSERTED.UserId " +
                    "VALUES((SELECT RoleId FROM Roles WHERE Name='Customer'),@name,@email,@hash,@ref)",
                    DataAccess.Param("@name", fullName),
                    DataAccess.Param("@email", email),
                    DataAccess.Param("@hash", PasswordHasher.Hash(password)),
                    DataAccess.Param("@ref", (object)referrerId ?? DBNull.Value)));
            }
            catch (System.Data.SqlClient.SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627)
                {
                    lblError.Text = "Email đã được đăng ký.";
                    lblError.Visible = true;
                    return;
                }
                throw;
            }
            WalletService.EnsureWallet(userId);
            AuthHelper.SignIn(userId, fullName, Roles.Customer);
            AuditLog.Write("Register", email +
                (referrerId.HasValue ? "; ReferredBy=" + referrerId.Value : ""));
            Response.Redirect("~/Customer/Plans.aspx");
        }
    }
}
