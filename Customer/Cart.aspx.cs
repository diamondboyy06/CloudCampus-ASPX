using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerCart : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                RequestToken.Get(ViewState);
                Bind();
            }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void Bind()
        {
            var items = CartService.GetItems();
            pnlEmpty.Visible = items.Count == 0;
            pnlCart.Visible = items.Count > 0;
            if (items.Count == 0) return;

            gvCart.DataSource = items;
            gvCart.DataBind();

            decimal total = items.Sum(x => x.EstimatedSubtotal);
            decimal balance = WalletService.GetBalance(AuthHelper.CurrentUserId.Value);
            lblBalance.Text = balance.ToString("N0") + " đ";
            lblTotal.Text = total.ToString("N0") + " đ";
        }

        protected void gvCart_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName == "Remove")
            {
                CartService.Remove(Convert.ToString(e.CommandArgument));
                ShowMsg("Đã xóa gói khỏi giỏ hàng.", true);
                Bind();
            }
        }

        protected void btnClear_Click(object sender, EventArgs e)
        {
            CartService.Clear();
            ShowMsg("Đã xóa toàn bộ giỏ hàng.", true);
            Bind();
        }

        protected void btnCheckout_Click(object sender, EventArgs e)
        {
            var items = CartService.GetItems().ToList();
            if (items.Count == 0)
            {
                Bind();
                return;
            }

            int uid = AuthHelper.CurrentUserId.Value;
            string baseToken = RequestToken.Get(ViewState);
            int okCount = 0;
            var errors = new List<string>();

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                // Ghép token riêng cho từng dòng để không đụng khóa idempotency giữa các gói
                string itemToken = baseToken + "_" + it.ItemId.Substring(0, 8);
                string err = ProvisioningService.RentMachine(uid, it.PlanId, it.Months, it.OsName, it.CouponCode, itemToken);
                if (err == null)
                {
                    okCount++;
                    CartService.Remove(it.ItemId);
                }
                else
                {
                    errors.Add(it.PlanName + ": " + err);
                }
            }

            RequestToken.Rotate(ViewState);

            if (errors.Count == 0)
            {
                ShowMsg("Thanh toán thành công " + okCount + " gói! Xem máy ở trang Máy của tôi.", true);
            }
            else if (okCount > 0)
            {
                ShowMsg("Đã thuê " + okCount + " gói. Một số gói chưa thuê được: " + string.Join(" | ", errors), false);
            }
            else
            {
                ShowMsg("Không thể thanh toán: " + string.Join(" | ", errors), false);
            }
            Bind();
        }
    }
}
