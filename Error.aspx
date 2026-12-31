<%@ Page Title="Lỗi" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" %>
<script runat="server">
    protected bool IsNotFound = true;

    protected void Page_Load(object sender, EventArgs e)
    {
        var code = (Request.QueryString["code"] ?? "").Trim();
        var errPath = (Request.QueryString["aspxerrorpath"] ?? "").Trim();
        var lastEx = Server.GetLastError();
        if (lastEx != null) lastEx = lastEx.GetBaseException();

        if (code == "404")
        {
            IsNotFound = true;
        }
        else if (!string.IsNullOrEmpty(code))
        {
            IsNotFound = false;
        }
        else if (lastEx != null)
        {
            var httpEx = lastEx as HttpException;
            IsNotFound = httpEx != null && httpEx.GetHttpCode() == 404;
        }
        else if (!string.IsNullOrEmpty(errPath))
        {
            // Web.config không truyền ?code=, nên nếu aspxerrorpath trỏ tới một file tồn tại
            // thì nhiều khả năng đây là lỗi 500 hoặc RequestValidation thay vì 404.
            int qIdx = errPath.IndexOf('?');
            string cleanPath = qIdx >= 0 ? errPath.Substring(0, qIdx) : errPath;
            if (cleanPath.StartsWith("/") && !cleanPath.StartsWith("//")
                && cleanPath.IndexOf('\\') < 0 && !cleanPath.Contains(".."))
            {
                try
                {
                    string mapped = Server.MapPath("~" + cleanPath);
                    IsNotFound = !System.IO.File.Exists(mapped);
                }
                catch
                {
                    IsNotFound = false;
                }
            }
            else
            {
                IsNotFound = false;
            }
        }
        else
        {
            IsNotFound = true;
        }

        if (IsNotFound)
        {
            litTitle.Text = "404 - CloudCampus";
            lblCode.Text = "404";
            lblHeading.Text = "Trang bạn tìm không tồn tại";
            litDesc.Text = "Đường dẫn có thể đã đổi hoặc máy ảo này đã trôi đi nơi khác. Quay về trang chủ để xem bảng giá và các gói dịch vụ nhé.";
        }
        else
        {
            bool isValidation = lastEx is HttpRequestValidationException;
            litTitle.Text = "Lỗi - CloudCampus";
            lblCode.Text = isValidation ? "400" : "Lỗi";
            lblHeading.Text = "Không thể xử lý yêu cầu";
            litDesc.Text = "Đã xảy ra lỗi hoặc dữ liệu nhập chứa ký tự không hợp lệ (<code>&lt;</code>, <code>&gt;</code>). Vui lòng thử lại.";
        }
    }
</script>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server"><asp:Literal ID="litTitle" runat="server" Text="404 - CloudCampus" /></asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="error-hero">
<p class="code grad-text"><asp:Label ID="lblCode" runat="server" Text="404" /></p>
<h2><asp:Label ID="lblHeading" runat="server" Text="Trang bạn tìm không tồn tại" /></h2>
<p><asp:Literal ID="litDesc" runat="server" Text="Đường dẫn có thể đã đổi hoặc máy ảo này đã trôi đi nơi khác. Quay về trang chủ để xem bảng giá và các gói dịch vụ nhé." /></p>
<a class="btn" href="/Default.aspx">Về trang chủ</a>
<a class="btn secondary" href="/Customer/Plans.aspx">Xem gói dịch vụ</a>
</div>
</asp:Content>
