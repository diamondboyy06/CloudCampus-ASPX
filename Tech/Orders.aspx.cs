using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class TechOrders : Page
    {
        private string ActiveTab
        {
            get { return Convert.ToString(ViewState["ActiveTab"] ?? "orders"); }
            set { ViewState["ActiveTab"] = value ?? "orders"; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                string t = (Request.QueryString["tab"] ?? "").Trim().ToLowerInvariant();
                if (t == "refunds" || t == "invoices") ActiveTab = t;
                BindAll();
            }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        protected void Tab_Click(object sender, EventArgs e)
        {
            var btn = (LinkButton)sender;
            ActiveTab = btn.CommandArgument;
            lblMsg.Visible = false;
            BindAll();
        }

        protected void btnFilterOrders_Click(object sender, EventArgs e) { BindAll(); }
        protected void btnFilterRefunds_Click(object sender, EventArgs e) { BindAll(); }
        protected void btnFilter_Click(object sender, EventArgs e) { BindAll(); }

        protected string OrderBadgeCss(object statusObj)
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

        private static string EscapeLike(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
        }

        private void BindAll()
        {
            string tab = ActiveTab;
            tabOrders.CssClass = tab == "orders" ? "cycle-tab active" : "cycle-tab";
            tabRefunds.CssClass = tab == "refunds" ? "cycle-tab active" : "cycle-tab";
            tabInvoices.CssClass = tab == "invoices" ? "cycle-tab active" : "cycle-tab";

            pnlOrdersTab.Visible = tab == "orders";
            pnlRefundsTab.Visible = tab == "refunds";
            pnlInvoicesTab.Visible = tab == "invoices";

            try
            {
                int pendOrd = Convert.ToInt32(DataAccess.Scalar("SELECT COUNT(*) FROM Orders WHERE Status='PendingApproval'"));
                lblPendingOrderCount.Text = pendOrd > 0 ? "(" + pendOrd + ")" : "";
                int pendRef = Convert.ToInt32(DataAccess.Scalar("SELECT COUNT(*) FROM RefundRequests WHERE Status='Pending'"));
                lblPendingRefundCount.Text = pendRef > 0 ? "(" + pendRef + ")" : "";
            }
            catch { }

            if (tab == "orders") BindApprovalOrders();
            else if (tab == "refunds") BindRefundQueue();
            else BindInvoices();
        }

        private void BindApprovalOrders()
        {
            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string kw = txtOrderSearch.Text.Trim();
            int exactOrderId = 0;
            if (kw.Length > 0)
            {
                if (kw.StartsWith("DH-", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = kw.Split('-');
                    if (parts.Length >= 3) int.TryParse(parts[2], out exactOrderId);
                }
                if (exactOrderId > 0)
                {
                    where.Add("o.OrderId=@oid");
                    parms.Add(DataAccess.Param("@oid", exactOrderId));
                }
                else
                {
                    where.Add("(u.Email LIKE '%' + @kw + '%' ESCAPE '\\' OR u.FullName LIKE '%' + @kw + '%' ESCAPE '\\' OR ISNULL(o.PaymentRef,'') LIKE '%' + @kw + '%' ESCAPE '\\')");
                    parms.Add(DataAccess.Param("@kw", EscapeLike(kw)));
                }
            }

            string st = ddlOrderStatus.SelectedValue;
            if (exactOrderId == 0 && (st == "PendingApproval" || st == "Approved" || st == "Rejected" || st == "Cancelled" || st == "PendingPayment"))
            {
                where.Add("o.Status=@st");
                parms.Add(DataAccess.Param("@st", st));
            }

            string sql =
                "SELECT TOP (100) o.OrderId, o.BuyerUserId, o.Status, o.PaymentMethod, o.PaymentRef, " +
                "o.TotalAmount, o.BuyerNote, o.ApproverNote, o.CreatedAt, u.Email AS BuyerEmail, r.Name AS BuyerRole, " +
                "STUFF((SELECT ', ' + oi.PlanName + ' (' + CAST(oi.Months AS NVARCHAR(10)) + CASE oi.BillingCycle WHEN 'Yearly' THEN N' năm)' ELSE N' tháng)' END " +
                "       FROM OrderItems oi WHERE oi.OrderId = o.OrderId ORDER BY oi.OrderItemId FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS ItemSummary " +
                "FROM Orders o " +
                "JOIN Users u ON u.UserId=o.BuyerUserId " +
                "JOIN Roles r ON r.RoleId=u.RoleId" +
                (where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "") +
                " ORDER BY CASE o.Status WHEN 'PendingApproval' THEN 0 ELSE 1 END, o.OrderId DESC";

            gvApprovalOrders.DataSource = DataAccess.Query(sql, parms.ToArray());
            gvApprovalOrders.DataBind();
        }

        private void BindRefundQueue()
        {
            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string st = ddlRefundStatus.SelectedValue;
            if (st == "Pending" || st == "Approved" || st == "Rejected" || st == "Cancelled")
            {
                where.Add("rr.Status=@st");
                parms.Add(DataAccess.Param("@st", st));
            }

            string sql =
                "SELECT TOP (100) rr.RefundRequestId, rr.VmId, rr.BuyerUserId, rr.Reason, rr.RequestedAmount, " +
                "rr.ApprovedAmount, rr.Status, rr.ReviewNote, rr.CreatedAt, u.Email AS BuyerEmail, " +
                "ISNULL(p.Name, N'—') AS PlanName " +
                "FROM RefundRequests rr " +
                "JOIN Users u ON u.UserId=rr.BuyerUserId " +
                "LEFT JOIN VirtualMachines vm ON vm.VmId=rr.VmId " +
                "LEFT JOIN Plans p ON p.PlanId=vm.PlanId" +
                (where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "") +
                " ORDER BY CASE rr.Status WHEN 'Pending' THEN 0 ELSE 1 END, rr.RefundRequestId DESC";

            gvRefundQueue.DataSource = DataAccess.Query(sql, parms.ToArray());
            gvRefundQueue.DataBind();
        }

        private void BindInvoices()
        {
            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string kw = txtSearch.Text.Trim();
            if (kw.Length > 0)
            {
                int invId = 0, vmId = 0;
                if (kw.StartsWith("HD-", StringComparison.OrdinalIgnoreCase) || kw.StartsWith("DH-", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = kw.Split('-');
                    if (parts.Length >= 3) int.TryParse(parts[2], out invId);
                }
                else if (kw.StartsWith("VM-", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = kw.Split('-');
                    if (parts.Length >= 3) int.TryParse(parts[2], out vmId);
                }

                if (invId > 0)
                {
                    where.Add("i.InvoiceId=@invId");
                    parms.Add(DataAccess.Param("@invId", invId));
                }
                else if (vmId > 0)
                {
                    where.Add("i.VmId=@vmId");
                    parms.Add(DataAccess.Param("@vmId", vmId));
                }
                else
                {
                    where.Add("(u.Email LIKE '%' + @kw + '%' ESCAPE '\\' OR u.FullName LIKE '%' + @kw + '%' ESCAPE '\\' OR p.Name LIKE '%' + @kw + '%' ESCAPE '\\')");
                    parms.Add(DataAccess.Param("@kw", EscapeLike(kw)));
                }
            }

            string st = ddlVmStatus.SelectedValue;
            if (st == "Running" || st == "Stopped" || st == "Suspended" || st == "Cancelled")
            {
                where.Add("vm.Status=@st");
                parms.Add(DataAccess.Param("@st", st));
            }

            string sql =
                "SELECT TOP 200 i.InvoiceId, i.UserId, i.VmId, i.Amount, i.DiscountPercent, " +
                "i.Status AS InvoiceStatus, i.CreatedAt, u.Email AS CustomerEmail, " +
                "ISNULL(p.Name, N'—') AS PlanName, ISNULL(vm.Status, 'Cancelled') AS VmStatus, " +
                "ISNULL(vm.StartAt, i.CreatedAt) AS VmStartAt " +
                "FROM Invoices i " +
                "JOIN Users u ON u.UserId=i.UserId " +
                "LEFT JOIN VirtualMachines vm ON vm.VmId=i.VmId " +
                "LEFT JOIN Plans p ON p.PlanId=vm.PlanId" +
                (where.Count > 0 ? " WHERE " + string.Join(" AND ", where.ToArray()) : "") +
                " ORDER BY i.InvoiceId DESC";

            gvOrders.DataSource = DataAccess.Query(sql, parms.ToArray());
            gvOrders.DataBind();
        }

        protected void gvApprovalOrders_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "ApproveOrder" && e.CommandName != "RejectOrder") return;
            int orderId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out orderId) || orderId <= 0) return;

            int actorId = AuthHelper.CurrentUserId.Value;
            string actorRole = AuthHelper.CurrentRole;
            string note = txtApproverNote.Text.Trim();

            OrderResult res;
            if (e.CommandName == "ApproveOrder")
                res = OrderService.ApproveOrder(actorId, actorRole, orderId, note);
            else
                res = OrderService.RejectOrCancelPendingOrder(actorId, actorRole, orderId, note, false);

            if (res.Success) txtApproverNote.Text = "";
            ShowMsg(res.Message, res.Success);
            BindAll();
        }

        protected void gvRefundQueue_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "ApproveRefund" && e.CommandName != "RejectRefund") return;
            int reqId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out reqId) || reqId <= 0) return;

            int actorId = AuthHelper.CurrentUserId.Value;
            string actorRole = AuthHelper.CurrentRole;
            string note = txtRefundNote.Text.Trim();

            OrderResult res;
            if (e.CommandName == "ApproveRefund")
                res = OrderService.ApproveRefundRequest(actorId, actorRole, reqId, note);
            else
                res = OrderService.RejectRefundRequest(actorId, actorRole, reqId, note);

            if (res.Success) txtRefundNote.Text = "";
            ShowMsg(res.Message, res.Success);
            BindAll();
        }

        protected void gvOrders_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "RefundVm") return;
            var parts = Convert.ToString(e.CommandArgument).Split('|');
            if (parts.Length < 3) return;
            int ownerId, vmId, invId;
            if (!int.TryParse(parts[0], out ownerId) || !int.TryParse(parts[1], out vmId) || !int.TryParse(parts[2], out invId) ||
                ownerId <= 0 || vmId <= 0 || invId <= 0)
            {
                ShowMsg("Thông tin đơn hàng không hợp lệ.", false);
                return;
            }

            var invDt = DataAccess.Query(
                "SELECT UserId, VmId, Status FROM Invoices WHERE InvoiceId=@invId",
                DataAccess.Param("@invId", invId));
            if (invDt.Rows.Count == 0 ||
                invDt.Rows[0]["VmId"] == DBNull.Value ||
                Convert.ToInt32(invDt.Rows[0]["UserId"]) != ownerId ||
                Convert.ToInt32(invDt.Rows[0]["VmId"]) != vmId ||
                !string.Equals(Convert.ToString(invDt.Rows[0]["Status"]), "Paid", StringComparison.OrdinalIgnoreCase))
            {
                ShowMsg("Hóa đơn không hợp lệ, không khớp chủ sở hữu/máy ảo hoặc không ở trạng thái Paid.", false);
                BindAll();
                return;
            }

            if (ownerId == AuthHelper.CurrentUserId.Value && AuthHelper.CurrentRole != Roles.Admin)
            {
                ShowMsg("Kỹ thuật viên không được tự hoàn tiền hóa đơn của chính mình.", false);
                return;
            }

            var prevTxObj = DataAccess.Scalar(
                "SELECT ISNULL(MAX(TransactionId), 0) FROM Transactions WHERE UserId=@uid AND Type='Refund'",
                DataAccess.Param("@uid", ownerId));
            int prevTxId = prevTxObj == null || prevTxObj == DBNull.Value ? 0 : Convert.ToInt32(prevTxObj);

            string err = ProvisioningService.CancelMachine(ownerId, vmId);
            if (err != null)
            {
                AuditLog.Write("TechRefundFailed",
                    "Actor=" + AuthHelper.CurrentUserId.Value + "; InvoiceId=" + invId + "; VmId=" + vmId + "; Owner=" + ownerId + "; Err=" + err);
                ShowMsg("Không xử lý được hoàn tiền: " + err, false);
            }
            else
            {
                var refundObj = DataAccess.Scalar(
                    "SELECT TOP 1 Amount FROM Transactions " +
                    "WHERE UserId=@uid AND Type='Refund' AND TransactionId>@prevTxId " +
                    "AND Note LIKE @prefix ESCAPE '\\' ORDER BY TransactionId DESC",
                    DataAccess.Param("@uid", ownerId),
                    DataAccess.Param("@prevTxId", prevTxId),
                    DataAccess.Param("@prefix", EscapeLike("Hoàn tiền hủy máy #" + vmId + " (") + "%"));
                decimal actualRefund = refundObj == null || refundObj == DBNull.Value ? 0m : Convert.ToDecimal(refundObj);
                AuditLog.Write("TechRefund",
                    "Actor=" + AuthHelper.CurrentUserId.Value + "; InvoiceId=" + invId + "; VmId=" + vmId +
                    "; Owner=" + ownerId + "; Refund=" + actualRefund.ToString("0"));
                ShowMsg("Đã hủy VM #" + vmId + " (đơn #" + invId + "), hoàn " + actualRefund.ToString("N0") + " đ vào ví khách hàng.", true);
            }
            BindAll();
        }
    }
}
