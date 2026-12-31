using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class CustomerCheckout : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            // Cho phép cả Customer, Technician và Admin (người bán) mua và thanh toán đơn hàng.
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                RequestToken.Get(ViewState);
                int uid = AuthHelper.CurrentUserId.Value;
                lblTransferContent.Text = "CCPAY-" + uid + "-" + DateTime.Now.ToString("MMddHHmm");
                Bind();
            }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void UpdatePaymentPanels()
        {
            string pm = rblPayment.SelectedValue;
            pnlWalletInfo.Visible = pm == "Wallet";
            pnlBankInfo.Visible = pm == "BankTransfer";
            pnlVnPayInfo.Visible = pm == "VNPaySim";
        }

        private void Bind()
        {
            var items = CartService.GetItems();
            pnlEmpty.Visible = items.Count == 0;
            pnlCheckout.Visible = items.Count > 0;
            if (items.Count == 0) return;

            var quote = OrderService.BuildLiveQuote(items, txtCoupon.Text);
            gvQuote.DataSource = quote.Lines;
            gvQuote.DataBind();

            lblSubtotal.Text = quote.SubtotalAmount.ToString("N0") + " đ";
            lblDiscount.Text = quote.DiscountAmount.ToString("N0") + " đ";
            lblTotal.Text = quote.TotalAmount.ToString("N0") + " đ";

            decimal balance = WalletService.GetBalance(AuthHelper.CurrentUserId.Value);
            lblWalletBalance.Text = balance.ToString("N0") + " đ";
            decimal after = balance - quote.TotalAmount;
            lblWalletAfter.Text = after >= 0
                ? after.ToString("N0") + " đ"
                : "Thiếu " + (-after).ToString("N0") + " đ";
            lblWalletAfter.ForeColor = after >= 0 ? System.Drawing.Color.Empty : System.Drawing.ColorTranslator.FromHtml("#dc2626");

            btnSubmitOrder.Enabled = quote.Error == null;
            if (quote.Error != null && !lblMsg.Visible)
            {
                ShowMsg(quote.Error, false);
            }
            UpdatePaymentPanels();
        }

        protected void btnApplyCoupon_Click(object sender, EventArgs e)
        {
            lblMsg.Visible = false;
            Bind();
        }

        protected void rblPayment_SelectedIndexChanged(object sender, EventArgs e)
        {
            lblMsg.Visible = false;
            UpdatePaymentPanels();
            Bind();
        }

        protected void btnSubmitOrder_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            var items = CartService.GetItems();
            if (items.Count == 0)
            {
                Bind();
                return;
            }

            string pm = rblPayment.SelectedValue;
            string pref = pm == "BankTransfer" ? txtPaymentRef.Text.Trim() : "";
            string token = RequestToken.Get(ViewState);

            var res = OrderService.PlaceOrder(
                AuthHelper.CurrentUserId.Value,
                items,
                pm,
                pref,
                txtCoupon.Text.Trim(),
                txtBuyerNote.Text.Trim(),
                token);

            if (res.Success || (res.Message != null && res.Message.IndexOf("chống gửi trùng", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                RequestToken.Rotate(ViewState);
            }

            if (res.Success)
            {
                CartService.Clear();
                Response.Redirect("~/Customer/Orders.aspx?placed=" + res.OrderId, false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }

            ShowMsg(res.Message, false);
            Bind();
        }
    }
}
