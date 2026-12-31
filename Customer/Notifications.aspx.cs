using System;
using System.Data;
using System.Text;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class CustomerNotifications : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
            if (!IsPostBack) Bind();
        }

        // Không có bảng thông báo riêng: suy ra từ VirtualMachines/Invoices/SupportTickets.
        private void Bind()
        {
            int uid = AuthHelper.CurrentUserId.Value;
            var html = new StringBuilder();

            var expiring = DataAccess.Query(
                "SELECT TOP 20 vm.VmId, vm.Status, vm.ExpireAt, p.Name AS PlanName " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.UserId=@uid AND vm.Status<>'Cancelled' " +
                "AND vm.ExpireAt<=DATEADD(DAY,7,GETDATE()) ORDER BY vm.ExpireAt",
                DataAccess.Param("@uid", uid));
            foreach (DataRow row in expiring.Rows)
            {
                var expireAt = Convert.ToDateTime(row["ExpireAt"]);
                var now = DateTime.Now;
                bool overdue = expireAt <= now;
                int days = overdue ? 0 : (int)Math.Ceiling((expireAt - now).TotalDays);
                string when = overdue ? "đã quá hạn" : "còn " + days + " ngày";
                AddItem(html, overdue || days <= 1 ? "cancelled" : "unpaid", "Máy sắp hết hạn",
                    "Máy #" + Convert.ToInt32(row["VmId"]) + " (" +
                    Convert.ToString(row["PlanName"]) + ") " + when + " — " +
                    expireAt.ToString("dd/MM/yyyy") + ". Gia hạn để tránh gián đoạn.",
                    "/Customer/MachineDetail.aspx?id=" + Convert.ToInt32(row["VmId"]));
            }

            var unpaid = DataAccess.Query(
                "SELECT TOP 20 InvoiceId, Amount, CreatedAt FROM Invoices " +
                "WHERE UserId=@uid AND Status='Unpaid' ORDER BY CreatedAt DESC",
                DataAccess.Param("@uid", uid));
            foreach (DataRow row in unpaid.Rows)
            {
                AddItem(html, "unpaid", "Hóa đơn chưa thanh toán",
                    "Hóa đơn #" + Convert.ToInt32(row["InvoiceId"]) + " trị giá " +
                    Convert.ToDecimal(row["Amount"]).ToString("N0") + " đ, tạo ngày " +
                    Convert.ToDateTime(row["CreatedAt"]).ToString("dd/MM/yyyy") + ".",
                    "/Customer/Invoices.aspx");
            }

            var tickets = DataAccess.Query(
                "SELECT TOP 20 TicketId, Title, Status, UpdatedAt FROM SupportTickets " +
                "WHERE UserId=@uid AND (Status<>'Open' OR AssignedTo IS NOT NULL) " +
                "ORDER BY UpdatedAt DESC",
                DataAccess.Param("@uid", uid));
            foreach (DataRow row in tickets.Rows)
            {
                string status = Convert.ToString(row["Status"]);
                AddItem(html, BadgeClass(status), "Ticket hỗ trợ: " + status,
                    "Ticket #" + Convert.ToInt32(row["TicketId"]) + " — " +
                    Convert.ToString(row["Title"]) + " (cập nhật " +
                    Convert.ToDateTime(row["UpdatedAt"]).ToString("dd/MM/yyyy HH:mm") + ").",
                    "/Customer/Support.aspx");
            }

            litNotifications.Text = html.ToString();
            lblEmpty.Visible = html.Length == 0;
        }

        private static string BadgeClass(string status)
        {
            // Whitelist class badge, không đưa chuỗi từ CSDL thẳng vào thuộc tính.
            switch (status)
            {
                case "Resolved": return "resolved";
                case "InProgress": return "inprogress";
                case "Closed": return "closed";
                default: return "open";
            }
        }

        private static void AddItem(StringBuilder html, string badgeClass, string title,
            string body, string url)
        {
            html.Append("<div class=\"card notify-item\"><p><span class=\"badge ")
                .Append(badgeClass).Append("\">")
                .Append(HttpUtility.HtmlEncode(title)).Append("</span></p><p>")
                .Append(HttpUtility.HtmlEncode(body))
                .Append("</p><p><a class=\"btn secondary btn-sm\" href=\"")
                .Append(HttpUtility.HtmlAttributeEncode(url))
                .Append("\">Xem chi tiết</a></p></div>");
        }
    }
}
