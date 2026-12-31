using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerSupport : Page
    {

        protected void Page_Load(object sender, EventArgs e)
        { AuthHelper.RequireRole(Roles.Customer); if (!IsPostBack) Bind(); }
        private void Bind()
        {
            gv.DataSource = DataAccess.Query(
                "SELECT * FROM SupportTickets WHERE UserId=@uid ORDER BY TicketId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gv.DataBind();
        }
        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private static bool IsValidImageMagicBytes(System.IO.Stream stream, string ext)
        {
            if (stream == null || !stream.CanRead) return false;
            long originalPos = stream.CanSeek ? stream.Position : 0;
            var header = new byte[4];
            int read = stream.Read(header, 0, header.Length);
            if (stream.CanSeek) stream.Position = originalPos;
            if (read < 3) return false;
            if (ext == ".jpg" || ext == ".jpeg")
                return header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            if (ext == ".png")
                return read >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
            return false;
        }

        protected void btnSend_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
            string title = txtTitle.Text.Trim();
            string content = txtContent.Text.Trim();
            if (title.Length < 1 || title.Length > 200)
            {
                ShowMsg("Tiêu đề phải từ 1 đến 200 ký tự.", false);
                return;
            }
            if (content.Length < 1 || content.Length > 2000)
            {
                ShowMsg("Nội dung phải từ 1 đến 2000 ký tự.", false);
                return;
            }

            // Kiểm tra file upload: whitelist đuôi + dung lượng + magic bytes, đổi tên ngẫu nhiên.
            if (fuImage.HasFile)
            {
                var ext = System.IO.Path.GetExtension(fuImage.FileName).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png")
                { ShowMsg("Chỉ nhận ảnh jpg/png.", false); return; }
                if (fuImage.PostedFile.ContentLength > 2 * 1024 * 1024)
                { ShowMsg("Ảnh tối đa 2MB.", false); return; }
                if (!IsValidImageMagicBytes(fuImage.PostedFile.InputStream, ext))
                { ShowMsg("Tệp tải lên không phải ảnh JPEG/PNG hợp lệ.", false); return; }
                var dir = Server.MapPath("~/Uploads");
                System.IO.Directory.CreateDirectory(dir);
                fuImage.SaveAs(System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ext));
            }
            DataAccess.Execute(
                "INSERT INTO SupportTickets(UserId,Title,Content) VALUES(@uid,@t,@c)",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value),
                DataAccess.Param("@t", title),
                DataAccess.Param("@c", content));
            AuditLog.Write("CreateTicket", title);
            txtTitle.Text = "";
            txtContent.Text = "";
            ShowMsg("Đã gửi yêu cầu hỗ trợ thành công.", true);
            Bind();
        }
    }
}
