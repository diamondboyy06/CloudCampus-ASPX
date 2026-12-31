using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class TechChat : Page
    {
        protected int CurrentUid
        {
            get { return AuthHelper.CurrentUserId.Value; }
        }

        protected int ActiveThreadId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["t"], out id) ? id : 0;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Technician, Roles.Admin);
            if (!IsPostBack)
            {
                if (AuthHelper.CurrentRole == Roles.Admin)
                    ddlFilter.SelectedValue = "all";
                Bind();
            }
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        protected string ThreadStatusClass(object stObj)
        {
            string s = Convert.ToString(stObj);
            if (s == "InProgress") return "suspended";
            if (s == "Closed") return "stopped";
            return "running";
        }

        protected void ddlFilter_Changed(object sender, EventArgs e) { Bind(); }

        private void Bind()
        {
            gvAgents.DataSource = ChatAssignmentService.GetAgentWorkloadTable();
            gvAgents.DataBind();

            string f = ddlFilter.SelectedValue;
            string where = "";
            if (f == "mine") where = " WHERE ct.AssignedTechUserId=@uid";
            else if (f == "open") where = " WHERE ct.Status IN ('Open','InProgress')";

            var threads = DataAccess.Query(
                "SELECT TOP (100) ct.ThreadId, ct.Subject, ct.Status, ct.UpdatedAt, " +
                "c.FullName AS CustomerName, ISNULL(t.FullName, N'Chưa phân công') AS TechName " +
                "FROM ChatThreads ct " +
                "JOIN Users c ON c.UserId=ct.CustomerUserId " +
                "LEFT JOIN Users t ON t.UserId=ct.AssignedTechUserId" + where +
                " ORDER BY CASE ct.Status WHEN 'Open' THEN 0 WHEN 'InProgress' THEN 1 ELSE 2 END, ct.UpdatedAt DESC",
                DataAccess.Param("@uid", CurrentUid));

            rptThreads.DataSource = threads;
            rptThreads.DataBind();
            lblNoThreads.Visible = threads.Rows.Count == 0;

            int tid = ActiveThreadId;
            if (tid <= 0)
            {
                pnlEmptyChat.Visible = true;
                pnlConversation.Visible = false;
                return;
            }

            var detail = DataAccess.Query(
                "SELECT ct.ThreadId, ct.Subject, ct.Status, ct.AssignedTechUserId, " +
                "c.FullName AS CustomerName, c.Email AS CustomerEmail, " +
                "ISNULL(t.FullName, N'Chưa phân công') AS TechName " +
                "FROM ChatThreads ct " +
                "JOIN Users c ON c.UserId=ct.CustomerUserId " +
                "LEFT JOIN Users t ON t.UserId=ct.AssignedTechUserId " +
                "WHERE ct.ThreadId=@tid",
                DataAccess.Param("@tid", tid));

            if (detail.Rows.Count == 0)
            {
                pnlEmptyChat.Visible = true;
                pnlConversation.Visible = false;
                return;
            }

            var r = detail.Rows[0];
            pnlEmptyChat.Visible = false;
            pnlConversation.Visible = true;
            lblSubject.Text = HttpUtility.HtmlEncode(Convert.ToString(r["Subject"]));
            lblCustomer.Text = HttpUtility.HtmlEncode(Convert.ToString(r["CustomerName"]) + " (" + Convert.ToString(r["CustomerEmail"]) + ")");
            lblAssignedTech.Text = HttpUtility.HtmlEncode(Convert.ToString(r["TechName"]));
            string st = Convert.ToString(r["Status"]);
            lblThreadStatus.Text = "<span class=\"badge " + ThreadStatusClass(st) + "\">" + HttpUtility.HtmlEncode(st) + "</span>";
            bool isClosed = st == "Closed";
            btnClose.Text = isClosed ? "Mở lại chat" : "Đóng chat";
            btnClose.CssClass = isClosed ? "btn secondary btn-sm" : "btn danger btn-sm";
            txtReply.Enabled = !isClosed;
            btnSend.Enabled = !isClosed;
            txtReply.Attributes["placeholder"] = isClosed
                ? "Hội thoại đã đóng — mở lại chat để trả lời."
                : "Nhập phản hồi cho khách hàng...";

            rptMessages.DataSource = DataAccess.Query(
                "SELECT MessageId, SenderUserId, SenderRole, Body, CreatedAt, SenderName FROM (" +
                "SELECT TOP (200) m.MessageId, m.SenderUserId, m.SenderRole, m.Body, m.CreatedAt, u.FullName AS SenderName " +
                "FROM ChatMessages m JOIN Users u ON u.UserId=m.SenderUserId " +
                "WHERE m.ThreadId=@tid ORDER BY m.MessageId DESC" +
                ") recent ORDER BY MessageId ASC",
                DataAccess.Param("@tid", tid));
            rptMessages.DataBind();
        }

        private bool TryAuthorizeThread(int tid, out string currentStatus, out int assignedTechId)
        {
            currentStatus = null;
            assignedTechId = 0;
            if (tid <= 0)
            {
                ShowMsg("Hội thoại không hợp lệ.", false);
                return false;
            }
            var dt = DataAccess.Query(
                "SELECT Status, AssignedTechUserId FROM ChatThreads WHERE ThreadId=@tid",
                DataAccess.Param("@tid", tid));
            if (dt.Rows.Count == 0)
            {
                ShowMsg("Không tìm thấy hội thoại.", false);
                return false;
            }
            currentStatus = Convert.ToString(dt.Rows[0]["Status"]);
            assignedTechId = dt.Rows[0]["AssignedTechUserId"] == DBNull.Value
                ? 0 : Convert.ToInt32(dt.Rows[0]["AssignedTechUserId"]);

            bool isAdmin = string.Equals(AuthHelper.CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && assignedTechId > 0 && assignedTechId != CurrentUid)
            {
                ShowMsg("Bạn không có quyền thao tác hội thoại đang được phân công cho nhân sự khác.", false);
                return false;
            }
            return true;
        }

        protected void btnSend_Click(object sender, EventArgs e)
        {
            int tid = ActiveThreadId;
            string body = txtReply.Text.Trim();
            if (tid <= 0 || body.Length == 0) return;
            if (body.Length > 1000)
            {
                ShowMsg("Nội dung phản hồi không được vượt quá 1.000 ký tự.", false);
                return;
            }

            string currentStatus;
            int assignedTechId;
            if (!TryAuthorizeThread(tid, out currentStatus, out assignedTechId))
            {
                Bind();
                return;
            }
            if (currentStatus == "Closed")
            {
                ShowMsg("Hội thoại đã đóng. Vui lòng mở lại chat trước khi gửi phản hồi.", false);
                Bind();
                return;
            }

            int isAdmin = string.Equals(AuthHelper.CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int inserted = DataAccess.Execute(
                "INSERT INTO ChatMessages(ThreadId, SenderUserId, SenderRole, Body) " +
                "SELECT ct.ThreadId, @uid, @role, @body FROM ChatThreads ct " +
                "WHERE ct.ThreadId=@th AND ct.Status<>'Closed' " +
                "AND (@isAdmin=1 OR ct.AssignedTechUserId IS NULL OR ct.AssignedTechUserId=@uid)",
                DataAccess.Param("@th", tid),
                DataAccess.Param("@uid", CurrentUid),
                DataAccess.Param("@role", AuthHelper.CurrentRole),
                DataAccess.Param("@body", body),
                DataAccess.Param("@isAdmin", isAdmin));
            if (inserted != 1)
            {
                ShowMsg("Không thể gửi phản hồi (hội thoại đã đóng, không tồn tại hoặc đã chuyển giao).", false);
                Bind();
                return;
            }

            DataAccess.Execute(
                "UPDATE ChatThreads SET Status=CASE WHEN Status='Open' THEN 'InProgress' ELSE Status END, " +
                "AssignedTechUserId=ISNULL(AssignedTechUserId, @uid), UpdatedAt=GETDATE() " +
                "WHERE ThreadId=@tid AND Status<>'Closed'",
                DataAccess.Param("@uid", CurrentUid),
                DataAccess.Param("@tid", tid));
            txtReply.Text = "";
            Bind();
        }

        protected void btnInProgress_Click(object sender, EventArgs e)
        {
            int tid = ActiveThreadId;
            string currentStatus;
            int assignedTechId;
            if (!TryAuthorizeThread(tid, out currentStatus, out assignedTechId))
            {
                Bind();
                return;
            }
            if (currentStatus == "Closed")
            {
                ShowMsg("Hội thoại đã đóng. Vui lòng mở lại chat trước khi chuyển sang Đang xử lý.", false);
                Bind();
                return;
            }

            int isAdmin = string.Equals(AuthHelper.CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int rows = DataAccess.Execute(
                "UPDATE ChatThreads SET Status='InProgress', AssignedTechUserId=ISNULL(AssignedTechUserId,@uid), UpdatedAt=GETDATE() " +
                "WHERE ThreadId=@tid AND Status<>'Closed' AND (@isAdmin=1 OR AssignedTechUserId IS NULL OR AssignedTechUserId=@uid)",
                DataAccess.Param("@uid", CurrentUid),
                DataAccess.Param("@tid", tid),
                DataAccess.Param("@isAdmin", isAdmin));
            if (rows != 1)
            {
                ShowMsg("Không thể cập nhật trạng thái hội thoại (có thể đã thay đổi hoặc chuyển giao).", false);
                Bind();
                return;
            }
            AuditLog.Write("ChatInProgress", "Thread=" + tid);
            ShowMsg("Đã chuyển trạng thái hội thoại sang Đang xử lý.", true);
            Bind();
        }

        protected void btnClose_Click(object sender, EventArgs e)
        {
            int tid = ActiveThreadId;
            string currentStatus;
            int assignedTechId;
            if (!TryAuthorizeThread(tid, out currentStatus, out assignedTechId))
            {
                Bind();
                return;
            }

            string targetStatus = currentStatus == "Closed" ? "Open" : "Closed";
            int isAdmin = string.Equals(AuthHelper.CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int rows = DataAccess.Execute(
                "UPDATE ChatThreads SET Status=@targetStatus, UpdatedAt=GETDATE() " +
                "WHERE ThreadId=@tid AND Status=@expectedStatus " +
                "AND (@isAdmin=1 OR AssignedTechUserId IS NULL OR AssignedTechUserId=@uid)",
                DataAccess.Param("@targetStatus", targetStatus),
                DataAccess.Param("@expectedStatus", currentStatus),
                DataAccess.Param("@tid", tid),
                DataAccess.Param("@isAdmin", isAdmin),
                DataAccess.Param("@uid", CurrentUid));
            if (rows != 1)
            {
                ShowMsg("Không thể cập nhật trạng thái cuộc trò chuyện (trạng thái hoặc người phụ trách đã thay đổi).", false);
                Bind();
                return;
            }
            AuditLog.Write("ChatToggleStatus", "Thread=" + tid + " -> " + targetStatus);
            ShowMsg(targetStatus == "Closed" ? "Đã đóng cuộc trò chuyện." : "Đã mở lại cuộc trò chuyện.", true);
            Bind();
        }

        protected void btnReassign_Click(object sender, EventArgs e)
        {
            int tid = ActiveThreadId;
            string currentStatus;
            int excludeId;
            if (!TryAuthorizeThread(tid, out currentStatus, out excludeId))
            {
                Bind();
                return;
            }
            if (currentStatus == "Closed")
            {
                ShowMsg("Không thể chuyển giao hội thoại đã đóng. Vui lòng mở lại trước.", false);
                Bind();
                return;
            }

            var next = ChatAssignmentService.PickOptimalAgent(excludeId);
            if (next == null || next.UserId == excludeId)
            {
                ShowMsg("Hiện không có nhân sự nào khác phù hợp để chuyển giao hội thoại này.", false);
                return;
            }

            int isAdmin = string.Equals(AuthHelper.CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int rows = DataAccess.Execute(
                "UPDATE ChatThreads SET AssignedTechUserId=@newId, UpdatedAt=GETDATE() " +
                "WHERE ThreadId=@tid AND Status<>'Closed' " +
                "AND (@isAdmin=1 OR AssignedTechUserId IS NULL OR AssignedTechUserId=@uid)",
                DataAccess.Param("@newId", next.UserId),
                DataAccess.Param("@tid", tid),
                DataAccess.Param("@isAdmin", isAdmin),
                DataAccess.Param("@uid", CurrentUid));
            if (rows != 1)
            {
                ShowMsg("Không thể chuyển giao hội thoại (trạng thái hoặc quyền phụ trách đã thay đổi).", false);
                Bind();
                return;
            }
            AuditLog.Write("ChatReassign", "Thread=" + tid + " -> " + next.Email + " (score=" + next.Score + ")");
            ShowMsg("Đã chuyển giao cho " + next.FullName + " (điểm tải: " + next.Score + ").", true);
            Bind();
        }
    }
}
