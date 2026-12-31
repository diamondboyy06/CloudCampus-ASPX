using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class MyMachines : Page
    {

        protected void Page_Load(object sender, EventArgs e)
        { AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin); if (!IsPostBack) { RequestToken.Get(ViewState); /* seed token ở GET: bấm đúp dùng chung token */ Bind(); } }

        private void Bind()
        {
            var dt = DataAccess.Query(
                "SELECT TOP (100) vm.*, p.Name AS PlanName, p.Category, p.BillingCycle, p.CpuCores, p.RamGb, p.SsdGb, p.GpuCount, n.Name AS NodeName " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "JOIN Nodes n ON n.NodeId=vm.NodeId " +
                "WHERE vm.UserId=@uid ORDER BY vm.VmId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            rptMachines.DataSource = dt;
            rptMachines.DataBind();
            pnlEmpty.Visible = dt.Rows.Count == 0;
        }

        protected string FormatRenewButtonText(object cycleObj)
        {
            return PlanPricing.NormalizeCycle(cycleObj) == "Yearly" ? "Gia hạn 1 năm" : "Gia hạn 1 tháng";
        }

        protected string FormatDaysLeft(object expireAtObj, object statusObj)
        {
            var status = Convert.ToString(statusObj);
            if (status == "Cancelled") return "đã hủy";
            var expireAt = Convert.ToDateTime(expireAtObj);
            var now = DateTime.Now;
            if (expireAt <= now)
            {
                var overdueDays = (int)(now - expireAt).TotalDays;
                return overdueDays == 0 ? "đã quá hạn" : "quá hạn " + overdueDays + " ngày";
            }
            var daysLeft = (expireAt - now).Days;
            return "còn " + daysLeft + " ngày";
        }

        protected void rptMachines_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            var vmId = Convert.ToInt32(e.CommandArgument);
            string error = null;
            string okMsg = null;
            if (e.CommandName == "Start")
            {
                error = ProvisioningService.SetStatus(AuthHelper.CurrentUserId.Value, vmId, "Running");
                okMsg = "Đã bật máy.";
            }
            else if (e.CommandName == "Stop")
            {
                error = ProvisioningService.SetStatus(AuthHelper.CurrentUserId.Value, vmId, "Stopped");
                okMsg = "Đã tắt máy.";
            }
            else if (e.CommandName == "Renew")
            {
                error = ProvisioningService.RenewMachine(AuthHelper.CurrentUserId.Value, vmId, 1,
                    RequestToken.Get(ViewState));
                if (error == null || RequestToken.IsDuplicateMessage(error))
                    RequestToken.Rotate(ViewState);
                okMsg = "Đã gia hạn thêm 1 kỳ.";
            }
            else if (e.CommandName == "Cancel")
            {
                error = ProvisioningService.CancelMachine(AuthHelper.CurrentUserId.Value, vmId);
                okMsg = "Đã hủy máy và hoàn tiền phần chưa dùng (nếu có).";
            }

            if (error != null)
            {
                lblMsg.Visible = true;
                lblMsg.CssClass = "msg-error";
                lblMsg.Text = HttpUtility.HtmlEncode(error);
            }
            else if (okMsg != null)
            {
                lblMsg.Visible = true;
                lblMsg.CssClass = "msg-ok";
                lblMsg.Text = HttpUtility.HtmlEncode(okMsg);
            }
            Bind();
        }
    }
}
