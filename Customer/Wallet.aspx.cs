using System;
using System.Globalization;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerWallet : Page
    {

        protected void Page_Load(object sender, EventArgs e)
        { AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin); if (!IsPostBack) { RequestToken.Get(ViewState); /* seed token ở GET: bấm đúp dùng chung token */ Bind(); } }
        protected string FormatTxCode(object idObj, object createdObj)
        {
            return EntityCode.TransactionCode(idObj, createdObj);
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private void Bind()
        {
            lblBalance.Text = WalletService.GetBalance(AuthHelper.CurrentUserId.Value).ToString("N0") + " đ";
            gv.DataSource = DataAccess.Query(
                "SELECT TOP 50 * FROM Transactions WHERE UserId=@uid ORDER BY TransactionId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gv.DataBind();
        }
        // Nạp nhanh mệnh giá sẵn (mô phỏng); whitelist số tiền ở server.
        protected void btnDenom_Command(object sender, CommandEventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            long amount;
            var allowed = new long[] { 50000, 100000, 200000, 500000, 1000000 };
            if (long.TryParse(Convert.ToString(e.CommandArgument).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out amount)
                && Array.IndexOf(allowed, amount) >= 0)
            {
                var error = WalletService.Deposit(AuthHelper.CurrentUserId.Value, amount,
                    "Nạp tiền mô phỏng mệnh giá " + amount.ToString("N0") + " đ",
                    RequestToken.Get(ViewState));
                if (error == null || RequestToken.IsDuplicateMessage(error))
                    RequestToken.Rotate(ViewState);
                if (error == null)
                {
                    AuditLog.Write("Deposit", amount.ToString("N0"));
                    ShowMsg("Đã nạp " + amount.ToString("N0") + " đ vào ví thành công.", true);
                }
                else
                {
                    ShowMsg(error, false);
                }
            }
            else
            {
                ShowMsg("Mệnh giá nạp không hợp lệ.", false);
            }
            Bind();
        }
        protected void btnDeposit_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            string raw = txtAmount.Text.Trim();
            long amount;
            if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out amount)
                || amount < 1000 || amount > 10000000)
            {
                ShowMsg("Số tiền nạp không hợp lệ. Vui lòng nhập số nguyên VNĐ từ 1.000 đến 10.000.000 (không chứa dấu chấm, dấu phẩy hoặc phần thập phân).", false);
                Bind();
                return;
            }
            var error = WalletService.Deposit(AuthHelper.CurrentUserId.Value, amount,
                "Nạp tiền mô phỏng", RequestToken.Get(ViewState));
            if (error == null || RequestToken.IsDuplicateMessage(error))
                RequestToken.Rotate(ViewState);
            if (error == null)
            {
                AuditLog.Write("Deposit", amount.ToString("N0"));
                txtAmount.Text = "";
                ShowMsg("Đã nạp " + amount.ToString("N0") + " đ vào ví thành công.", true);
            }
            else
            {
                ShowMsg(error, false);
            }
            Bind();
        }
    }
}
