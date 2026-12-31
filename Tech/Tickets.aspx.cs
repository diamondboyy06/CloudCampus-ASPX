using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class TechTickets : Page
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
            gv.DataSource = DataAccess.Query(
                "SELECT TOP (200) TicketId, Title, Content, Status, AssignedTo, CreatedAt, UpdatedAt " +
                "FROM SupportTickets ORDER BY TicketId DESC");
            gv.DataBind();
        }
        protected void gv_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "Take" && e.CommandName != "Resolve") return;
            int ticketId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out ticketId) || ticketId <= 0)
            {
                ShowMsg("Mã ticket không hợp lệ.", false);
                return;
            }

            string targetStatus = e.CommandName == "Take" ? "InProgress" : "Resolved";
            string sql = e.CommandName == "Take"
                ? "UPDATE SupportTickets SET Status='InProgress', AssignedTo=@uid, UpdatedAt=GETDATE() WHERE TicketId=@id AND Status='Open'"
                : "UPDATE SupportTickets SET Status='Resolved', AssignedTo=@uid, UpdatedAt=GETDATE() WHERE TicketId=@id AND Status IN ('Open','InProgress')";

            int rows = DataAccess.Execute(sql,
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value),
                DataAccess.Param("@id", ticketId));
            if (rows != 1)
            {
                ShowMsg("Không thể chuyển trạng thái ticket #" + ticketId + " (trạng thái hiện tại không hợp lệ hoặc đã thay đổi).", false);
                Bind();
                return;
            }

            AuditLog.Write("Ticket" + targetStatus, ticketId.ToString());
            ShowMsg(e.CommandName == "Take"
                ? "Đã nhận xử lý ticket #" + ticketId + "."
                : "Đã đánh dấu hoàn tất ticket #" + ticketId + ".", true);
            Bind();
        }
    }
}
