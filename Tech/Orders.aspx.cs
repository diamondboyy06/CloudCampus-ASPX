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

        protected void btnFilter_Click(object sender, EventArgs e) { Bind(); }

        private static string EscapeLike(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
        }

        private void Bind()
        {
            var where = new List<string>();
            var parms = new List<SqlParameter>();

            string kw = txtSearch.Text.Trim();
            if (kw.Length > 0)
            {
                int invId = 0, vmId = 0;
                if (kw.StartsWith("DH-", StringComparison.OrdinalIgnoreCase))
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

            // Xác thực phía server: hóa đơn phải tồn tại, thuộc đúng khách hàng/máy ảo và đang ở trạng thái Paid.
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
                Bind();
                return;
            }

            var prevTxObj = DataAccess.Scalar(
                "SELECT ISNULL(MAX(TransactionId), 0) FROM Transactions WHERE UserId=@uid AND Type='Refund'",
                DataAccess.Param("@uid", ownerId));
            int prevTxId = prevTxObj == null || prevTxObj == DBNull.Value ? 0 : Convert.ToInt32(prevTxObj);

            // Sử dụng đúng transaction nguyên tử CancelMachine để hoàn tiền đúng phần chưa dùng và trả tài nguyên node.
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
            Bind();
        }
    }
}
