using System;
using System.Data;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerOrders : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                int placedId;
                if (int.TryParse(Request.QueryString["placed"], out placedId) && placedId > 0)
                {
                    ShowMsg("Đặt hàng thành công đơn #" + placedId + "! Đơn đang chờ người duyệt kiểm tra & cấp phát máy ảo.", true);
                }
                Bind();
            }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        protected string StatusBadgeCss(object statusObj)
        {
            string s = Convert.ToString(statusObj) ?? "";
            if (s == "Approved") return "running";
            if (s == "PendingApproval" || s == "PendingPayment") return "stopped";
            return "cancelled";
        }

        protected string RefundBadgeCss(object statusObj)
        {
            string s = Convert.ToString(statusObj) ?? "";
            if (s == "Approved") return "running";
            if (s == "Pending") return "stopped";
            return "cancelled";
        }

        private void Bind()
        {
            int uid = AuthHelper.CurrentUserId.Value;

            var dtOrders = DataAccess.Query(
                "SELECT TOP (100) o.OrderId, o.Status, o.PaymentMethod, o.PaymentRef, o.TotalAmount, o.ApproverNote, o.CreatedAt, " +
                "STUFF((SELECT ', ' + oi.PlanName + ' (' + CAST(oi.Months AS NVARCHAR(10)) + CASE oi.BillingCycle WHEN 'Yearly' THEN N' năm)' ELSE N' tháng)' END " +
                "       FROM OrderItems oi WHERE oi.OrderId = o.OrderId ORDER BY oi.OrderItemId FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS ItemSummary " +
                "FROM Orders o WHERE o.BuyerUserId=@uid ORDER BY o.OrderId DESC",
                DataAccess.Param("@uid", uid));
            gvOrders.DataSource = dtOrders;
            gvOrders.DataBind();

            var dtVms = DataAccess.Query(
                "SELECT TOP (100) vm.VmId, p.Name AS PlanName, vm.Status " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.UserId=@uid AND vm.Status<>'Cancelled' " +
                "AND NOT EXISTS (SELECT 1 FROM RefundRequests rr WHERE rr.VmId=vm.VmId AND rr.Status='Pending') " +
                "ORDER BY vm.VmId DESC",
                DataAccess.Param("@uid", uid));

            ddlVmRefund.Items.Clear();
            foreach (DataRow r in dtVms.Rows)
            {
                ddlVmRefund.Items.Add(new ListItem(
                    "#" + r["VmId"] + " — " + Convert.ToString(r["PlanName"]) + " (" + Convert.ToString(r["Status"]) + ")",
                    Convert.ToString(r["VmId"])));
            }
            bool hasVm = ddlVmRefund.Items.Count > 0;
            pnlRefundForm.Visible = hasVm;
            lblNoVm.Visible = !hasVm;
            UpdateEstRefund();

            var dtRef = DataAccess.Query(
                "SELECT TOP (100) rr.RefundRequestId, rr.VmId, rr.Reason, rr.RequestedAmount, rr.ApprovedAmount, rr.Status, rr.ReviewNote, rr.CreatedAt, " +
                "ISNULL(p.Name, N'—') AS PlanName " +
                "FROM RefundRequests rr " +
                "LEFT JOIN VirtualMachines vm ON vm.VmId=rr.VmId " +
                "LEFT JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE rr.BuyerUserId=@uid ORDER BY rr.RefundRequestId DESC",
                DataAccess.Param("@uid", uid));
            gvRefunds.DataSource = dtRef;
            gvRefunds.DataBind();
        }

        private void UpdateEstRefund()
        {
            int vmId;
            if (ddlVmRefund.Items.Count > 0 && int.TryParse(ddlVmRefund.SelectedValue, out vmId) && vmId > 0)
            {
                decimal est = OrderService.EstimateVmRefund(AuthHelper.CurrentUserId.Value, vmId);
                lblEstRefund.Text = est.ToString("N0") + " đ";
            }
            else
            {
                lblEstRefund.Text = "0 đ";
            }
        }

        protected void ddlVmRefund_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateEstRefund();
        }

        protected void gvOrders_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "CancelOrder") return;
            int orderId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out orderId) || orderId <= 0) return;

            var res = OrderService.RejectOrCancelPendingOrder(
                AuthHelper.CurrentUserId.Value, AuthHelper.CurrentRole, orderId, "Người mua tự hủy đơn trước khi duyệt", true);
            ShowMsg(res.Message, res.Success);
            Bind();
        }

        protected void btnSubmitRefund_Click(object sender, EventArgs e)
        {
            int vmId;
            if (!int.TryParse(ddlVmRefund.SelectedValue, out vmId) || vmId <= 0)
            {
                ShowMsg("Vui lòng chọn máy ảo cần hoàn tiền.", false);
                return;
            }
            var res = OrderService.CreateRefundRequest(
                AuthHelper.CurrentUserId.Value, vmId, txtRefundReason.Text.Trim());
            if (res.Success) txtRefundReason.Text = "";
            ShowMsg(res.Message, res.Success);
            Bind();
        }
    }
}
