using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerSupport : Page
    {
        private const int MaxTicketsPer24h = 10;
        private const long MaxUploadsDirBytes = 50L * 1024 * 1024;
        private const string UsedTokensSessionKey = "CC_SUPPORT_USED_TOKENS";
        private const int MaxUsedTokens = 50;

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
            if (!IsPostBack)
            {
                RequestToken.Get(ViewState);
                Bind();
            }
        }
        private void Bind()
        {
            gv.DataSource = DataAccess.Query(
                "SELECT TOP (100) * FROM SupportTickets WHERE UserId=@uid ORDER BY TicketId DESC",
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
            var header = new byte[8];
            int totalRead = 0;
            while (totalRead < header.Length)
            {
                int r = stream.Read(header, totalRead, header.Length - totalRead);
                if (r <= 0) break;
                totalRead += r;
            }
            if (stream.CanSeek) stream.Position = originalPos;
            if (ext == ".jpg" || ext == ".jpeg")
                return totalRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            if (ext == ".png")
                return totalRead >= 8
                    && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                    && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
            return false;
        }

        private static long GetDirectorySize(string dir)
        {
            if (!System.IO.Directory.Exists(dir)) return 0;
            long total = 0;
            var files = System.IO.Directory.GetFiles(dir, "*", System.IO.SearchOption.AllDirectories);
            foreach (var file in files)
            {
                try { total += new System.IO.FileInfo(file).Length; }
                catch { /* bỏ qua file đã bị xóa trong lúc quét */ }
            }
            return total;
        }

        protected void btnSend_Click(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
            int uid = AuthHelper.CurrentUserId.Value;

            string token = RequestToken.Get(ViewState);
            var usedTokens = Session[UsedTokensSessionKey] as System.Collections.Generic.List<string>;
            if (usedTokens == null)
            {
                usedTokens = new System.Collections.Generic.List<string>();
                Session[UsedTokensSessionKey] = usedTokens;
            }
            if (usedTokens.Contains(token))
            {
                ShowMsg("Yêu cầu hỗ trợ này đã được xử lý, không gửi trùng.", false);
                Bind();
                return;
            }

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

            var recentCount = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM SupportTickets WHERE UserId=@uid AND CreatedAt>=DATEADD(HOUR,-24,GETDATE())",
                DataAccess.Param("@uid", uid)));
            if (recentCount >= MaxTicketsPer24h)
            {
                ShowMsg("Bạn đã gửi tối đa " + MaxTicketsPer24h + " yêu cầu hỗ trợ trong 24 giờ. Vui lòng thử lại sau.", false);
                Bind();
                return;
            }

            // Kiểm tra file upload: whitelist đuôi + dung lượng + magic bytes + hạn mức thư mục Uploads.
            string uploadDir = null;
            string ext = null;
            if (fuImage.HasFile)
            {
                ext = System.IO.Path.GetExtension(fuImage.FileName).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png")
                { ShowMsg("Chỉ nhận ảnh jpg/png.", false); return; }
                if (fuImage.PostedFile.ContentLength > 2 * 1024 * 1024)
                { ShowMsg("Ảnh tối đa 2MB.", false); return; }
                if (!IsValidImageMagicBytes(fuImage.PostedFile.InputStream, ext))
                { ShowMsg("Tệp tải lên không phải ảnh JPEG/PNG hợp lệ.", false); return; }
                uploadDir = Server.MapPath("~/Uploads");
                if (GetDirectorySize(uploadDir) + fuImage.PostedFile.ContentLength > MaxUploadsDirBytes)
                { ShowMsg("Kho ảnh đính kèm đã đầy (giới hạn 50MB). Vui lòng gửi không kèm ảnh hoặc thử lại sau.", false); return; }
            }

            while (usedTokens.Count >= MaxUsedTokens) usedTokens.RemoveAt(0);
            usedTokens.Add(token);

            string savedFilePath = null;
            try
            {
                if (fuImage.HasFile)
                {
                    System.IO.Directory.CreateDirectory(uploadDir);
                    savedFilePath = System.IO.Path.Combine(uploadDir, Guid.NewGuid().ToString("N") + ext);
                    fuImage.SaveAs(savedFilePath);
                }
                DataAccess.Execute(
                    "INSERT INTO SupportTickets(UserId,Title,Content) VALUES(@uid,@t,@c)",
                    DataAccess.Param("@uid", uid),
                    DataAccess.Param("@t", title),
                    DataAccess.Param("@c", content));
            }
            catch
            {
                usedTokens.Remove(token);
                if (!string.IsNullOrEmpty(savedFilePath))
                {
                    try
                    {
                        if (System.IO.File.Exists(savedFilePath))
                            System.IO.File.Delete(savedFilePath);
                    }
                    catch { /* không che ngoại lệ gốc */ }
                }
                throw;
            }

            RequestToken.Rotate(ViewState);
            AuditLog.Write("CreateTicket", title);
            txtTitle.Text = "";
            txtContent.Text = "";
            ShowMsg("Đã gửi yêu cầu hỗ trợ thành công.", true);
            Bind();
        }
    }
}
