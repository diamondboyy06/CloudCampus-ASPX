using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class CustomerChat : Page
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
            AuthHelper.RequireRole(Roles.Customer);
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

        protected string ThreadStatusClass(object stObj)
        {
            string s = Convert.ToString(stObj);
            if (s == "InProgress") return "suspended";
            if (s == "Closed") return "stopped";
            return "running";
        }

        private void Bind()
        {
            var threads = DataAccess.Query(
                "SELECT TOP (100) ct.ThreadId, ct.Subject, ct.Status, ct.UpdatedAt, " +
                "ISNULL(t.FullName, N'Chưa phân công') AS TechName " +
                "FROM ChatThreads ct " +
                "LEFT JOIN Users t ON t.UserId=ct.AssignedTechUserId " +
                "WHERE ct.CustomerUserId=@uid " +
                "ORDER BY ct.UpdatedAt DESC, ct.ThreadId DESC",
                DataAccess.Param("@uid", CurrentUid));

            rptThreads.DataSource = threads;
            rptThreads.DataBind();
            lblNoThreads.Visible = threads.Rows.Count == 0;

            int tid = ActiveThreadId;
            if (tid <= 0 && threads.Rows.Count > 0)
            {
                pnlEmptyChat.Visible = true;
                pnlConversation.Visible = false;
                return;
            }

            if (tid <= 0)
            {
                pnlEmptyChat.Visible = true;
                pnlConversation.Visible = false;
                return;
            }

            var detail = DataAccess.Query(
                "SELECT ct.ThreadId, ct.Subject, ct.Status, ISNULL(t.FullName, N'Chưa phân công') AS TechName, " +
                "ISNULL(t.Email, '') AS TechEmail " +
                "FROM ChatThreads ct LEFT JOIN Users t ON t.UserId=ct.AssignedTechUserId " +
                "WHERE ct.ThreadId=@tid AND ct.CustomerUserId=@uid",
                DataAccess.Param("@tid", tid),
                DataAccess.Param("@uid", CurrentUid));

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
            lblAssignedTech.Text = HttpUtility.HtmlEncode(Convert.ToString(r["TechName"]));
            string st = Convert.ToString(r["Status"]);
            lblThreadStatus.Text = "<span class=\"badge " + ThreadStatusClass(st) + "\">" + HttpUtility.HtmlEncode(st) + "</span>";
            txtReply.Enabled = st != "Closed";
            btnSend.Enabled = st != "Closed";

            rptMessages.DataSource = DataAccess.Query(
                "SELECT * FROM (" +
                "SELECT TOP (200) m.MessageId, m.SenderUserId, m.SenderRole, m.Body, m.CreatedAt, u.FullName AS SenderName " +
                "FROM ChatMessages m JOIN Users u ON u.UserId=m.SenderUserId " +
                "WHERE m.ThreadId=@tid ORDER BY m.MessageId DESC" +
                ") sub ORDER BY sub.MessageId ASC",
                DataAccess.Param("@tid", tid));
            rptMessages.DataBind();
        }

        protected void btnNewThread_Click(object sender, EventArgs e)
        {
            string subject = txtSubject.Text.Trim();
            string body = txtFirstMsg.Text.Trim();
            if (subject.Length < 3 || body.Length < 2)
            {
                ShowMsg("Vui lòng nhập chủ đề và nội dung tin nhắn đầu tiên.", false);
                return;
            }
            if (subject.Length > 150)
            {
                ShowMsg("Chủ đề tối đa 150 ký tự.", false);
                return;
            }
            if (body.Length > 1000)
            {
                ShowMsg("Nội dung tin nhắn tối đa 1000 ký tự.", false);
                return;
            }

            string token = RequestToken.Get(ViewState);
            var usedTokens = Session["CC_CHAT_USED_TOKENS"] as System.Collections.Generic.HashSet<string>;
            if (usedTokens == null)
            {
                usedTokens = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                Session["CC_CHAT_USED_TOKENS"] = usedTokens;
            }
            if (usedTokens.Contains(token))
            {
                ShowMsg("Yêu cầu tạo hội thoại này đã được xử lý, không tạo trùng.", false);
                Bind();
                return;
            }
            if (usedTokens.Count >= 50) usedTokens.Clear();
            usedTokens.Add(token);

            int threadId;
            try
            {
                // Phân công KTV tự động bằng thuật toán Weighted Least-Load + Online-Priority + Round-Robin
                var agent = ChatAssignmentService.PickOptimalAgent();
                object techIdObj = agent != null ? (object)agent.UserId : DBNull.Value;

                threadId = Convert.ToInt32(DataAccess.Scalar(
                    "INSERT INTO ChatThreads(CustomerUserId, AssignedTechUserId, Subject, Status) " +
                    "OUTPUT INSERTED.ThreadId VALUES(@cid, @tid, @subj, 'Open')",
                    DataAccess.Param("@cid", CurrentUid),
                    DataAccess.Param("@tid", techIdObj),
                    DataAccess.Param("@subj", subject)));

                DataAccess.Execute(
                    "INSERT INTO ChatMessages(ThreadId, SenderUserId, SenderRole, Body) VALUES(@th, @uid, 'Customer', @body)",
                    DataAccess.Param("@th", threadId),
                    DataAccess.Param("@uid", CurrentUid),
                    DataAccess.Param("@body", body));

                string assignInfo = agent != null
                    ? agent.FullName + (agent.IsOnline ? " (Online" : " (Offline") + ", " + agent.ActiveChats + " chat đang mở)"
                    : "chờ phân công";
                AuditLog.Write("ChatCreate", "Thread=" + threadId + "; Assigned=" + assignInfo);
            }
            catch
            {
                usedTokens.Remove(token);
                throw;
            }

            RequestToken.Rotate(ViewState);
            Response.Redirect("Chat.aspx?t=" + threadId, false);
            Context.ApplicationInstance.CompleteRequest();
        }

        protected void btnSend_Click(object sender, EventArgs e)
        {
            int tid = ActiveThreadId;
            string body = txtReply.Text.Trim();
            if (tid <= 0)
            {
                ShowMsg("Vui lòng chọn một cuộc trò chuyện.", false);
                return;
            }
            if (body.Length == 0)
            {
                ShowMsg("Vui lòng nhập nội dung tin nhắn trước khi gửi.", false);
                Bind();
                return;
            }
            if (body.Length > 1000)
            {
                ShowMsg("Nội dung tin nhắn tối đa 1000 ký tự.", false);
                Bind();
                return;
            }

            var inserted = DataAccess.Execute(
                "INSERT INTO ChatMessages(ThreadId, SenderUserId, SenderRole, Body) " +
                "SELECT ct.ThreadId, @uid, 'Customer', @body " +
                "FROM ChatThreads ct " +
                "WHERE ct.ThreadId=@th AND ct.CustomerUserId=@uid AND ct.Status<>'Closed'",
                DataAccess.Param("@th", tid),
                DataAccess.Param("@uid", CurrentUid),
                DataAccess.Param("@body", body));
            if (inserted != 1)
            {
                ShowMsg("Cuộc trò chuyện này đã đóng hoặc không tồn tại.", false);
                Bind();
                return;
            }
            DataAccess.Execute("UPDATE ChatThreads SET UpdatedAt=GETDATE() WHERE ThreadId=@tid AND CustomerUserId=@uid",
                DataAccess.Param("@tid", tid),
                DataAccess.Param("@uid", CurrentUid));
            txtReply.Text = "";
            Bind();
        }

        protected void btnRefresh_Click(object sender, EventArgs e) { Bind(); }
    }
}
