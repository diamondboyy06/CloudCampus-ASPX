using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class SiteMaster : MasterPage
    {
        protected override void OnInit(EventArgs e)
        {
            base.OnInit(e);
            if (Page != null && Context != null && Context.Session != null && !string.IsNullOrEmpty(Context.Session.SessionID))
            {
                Page.ViewStateUserKey = Context.Session.SessionID;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            var loggedIn = AuthHelper.IsLoggedIn;
            lnkLogin.Visible = !loggedIn;
            lnkRegister.Visible = !loggedIn;
            lnkUserChip.Visible = loggedIn;
            if (loggedIn)
            {
                // Cập nhật LastSeenAt để Admin theo dõi trạng thái Online/Offline (giới hạn 120 giây/lần để giảm tải ghi ở quy mô lớn)
                try
                {
                    var lastPing = Session["CC_LAST_SEEN_PING"] as DateTime?;
                    if (!lastPing.HasValue || (DateTime.Now - lastPing.Value).TotalSeconds >= 120)
                    {
                        DataAccess.Execute("UPDATE Users SET LastSeenAt=GETDATE() WHERE UserId=@uid",
                            DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
                        Session["CC_LAST_SEEN_PING"] = DateTime.Now;
                    }
                }
                catch { /* Không làm gián đoạn tải trang nếu DB cũ chưa có cột LastSeenAt */ }

                // HtmlEncode chống XSS khi hiển thị tên người dùng.
                lblUser.Text = HttpUtility.HtmlEncode(AuthHelper.CurrentUserName) + " (" +
                    HttpUtility.HtmlEncode(AuthHelper.CurrentRole) + ")";
                if (AuthHelper.CurrentRole == Roles.Admin)
                    lnkUserChip.NavigateUrl = "~/Admin/Profile.aspx";
                else if (AuthHelper.CurrentRole == Roles.Technician)
                    lnkUserChip.NavigateUrl = "~/Tech/Profile.aspx";
                else
                    lnkUserChip.NavigateUrl = "~/Customer/Profile.aspx";
            }
            else
            {
                lblUser.Text = "";
            }
            phCustomer.Visible = loggedIn && AuthHelper.CurrentRole == Roles.Customer;
            phAdmin.Visible = loggedIn && AuthHelper.CurrentRole == Roles.Admin;
            phTech.Visible = loggedIn && AuthHelper.CurrentRole == Roles.Technician;
            lnkAdminHeader.Visible = loggedIn && AuthHelper.CurrentRole == Roles.Admin;
            lnkChatHeader.Visible = loggedIn && AuthHelper.CurrentRole == Roles.Technician;
            lnkChatHeader.NavigateUrl = "~/Tech/Chat.aspx";
            lnkHeaderCart.Visible = !loggedIn || AuthHelper.CurrentRole == Roles.Customer;
        }

        protected override void OnPreRender(EventArgs e)
        {
            base.OnPreRender(e);
            if (lnkHeaderCart.Visible)
            {
                int count = CartService.Count;
                lblHeaderCartBadge.Visible = count > 0;
                lblHeaderCartBadge.Text = count > 99 ? "99+" : count.ToString();
            }
        }
    }
}
