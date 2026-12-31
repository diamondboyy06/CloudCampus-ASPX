using System;
using System.Data;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class Default : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;

            var loggedIn = AuthHelper.IsLoggedIn;
            phLanding.Visible = !loggedIn;
            phWorkspace.Visible = loggedIn;

            if (string.Equals(Request.QueryString["error"], "forbidden", StringComparison.OrdinalIgnoreCase))
            {
                string forbiddenMsg = HttpUtility.HtmlEncode("Bạn không có quyền truy cập trang vừa rồi. Vui lòng đăng nhập bằng tài khoản phù hợp hoặc quay về trang chủ.");
                lblForbiddenWs.Text = forbiddenMsg;
                lblForbiddenWs.Visible = loggedIn;
                lblForbiddenLanding.Text = forbiddenMsg;
                lblForbiddenLanding.Visible = !loggedIn;
            }

            if (loggedIn)
            {
                BindWorkspace();
                return;
            }

            try
            {
                // Bảng giá lấy trực tiếp từ CSDL (gói đang bật), nhóm theo loại.
                rptPlans.DataSource = DataAccess.Query(
                    "SELECT Plans.*" + PlanPricing.SlotColumn + "FROM Plans WHERE IsActive=1 ORDER BY Category, PricePerMonth");
                rptPlans.DataBind();
            }
            catch (Exception)
            {
                // CSDL chưa sẵn sàng: trang chủ vẫn mở được, chỉ ẩn bảng giá.
                lblMsg.Text = "Chưa tải được bảng giá. Hãy chạy script Database/CloudCampus.sql rồi tải lại trang.";
                lblMsg.Visible = true;
            }
        }

        private void BindWorkspace()
        {
            lblWsName.Text = HttpUtility.HtmlEncode(AuthHelper.CurrentUserName);
            lblWsRole.Text = HttpUtility.HtmlEncode(AuthHelper.CurrentRole);

            try
            {
                string role = AuthHelper.CurrentRole;
                int uid = AuthHelper.CurrentUserId.HasValue ? AuthHelper.CurrentUserId.Value : 0;

                if (role == Roles.Admin)
                {
                    lnkKpi1.NavigateUrl = "~/Admin/Users.aspx";
                    lblKpi1Label.Text = "Người dùng";
                    lblKpi1Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM Users"));
                    lblKpi1Cta.Text = "Quản lý người dùng →";

                    lnkKpi2.NavigateUrl = "~/Admin/Monitoring.aspx";
                    lblKpi2Label.Text = "Máy ảo đang chạy";
                    lblKpi2Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM VirtualMachines WHERE Status='Running'"));
                    lblKpi2Cta.Text = "Xem giám sát →";

                    lnkKpi3.NavigateUrl = "~/Admin/Nodes.aspx";
                    lblKpi3Label.Text = "Node hoạt động";
                    lblKpi3Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM Nodes WHERE IsActive=1"));
                    lblKpi3Cta.Text = "Quản lý Node →";

                    lnkAct1.NavigateUrl = "~/Admin/Dashboard.aspx";
                    lblAct1Title.Text = "Tổng quan quản trị";
                    lblAct1Desc.Text = "Xem doanh thu ròng và chỉ số hệ thống.";

                    lnkAct2.NavigateUrl = "~/Admin/Monitoring.aspx";
                    lblAct2Title.Text = "Giám sát tài nguyên";
                    lblAct2Desc.Text = "Theo dõi tải CPU, RAM, SSD, GPU từng node.";

                    lnkAct3.NavigateUrl = "~/Admin/SystemSettings.aspx";
                    lblAct3Title.Text = "Cài đặt hệ thống";
                    lblAct3Desc.Text = "Bảo trì, giảm kỳ, giao diện Sáng/Tối và tài khoản.";
                }
                else if (role == Roles.Technician)
                {
                    lnkKpi1.NavigateUrl = "~/Tech/Nodes.aspx";
                    lblKpi1Label.Text = "Node hoạt động";
                    lblKpi1Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM Nodes WHERE IsActive=1"));
                    lblKpi1Cta.Text = "Xem tài nguyên Node →";

                    lnkKpi2.NavigateUrl = "~/Tech/Tickets.aspx";
                    lblKpi2Label.Text = "Ticket đang mở";
                    lblKpi2Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM SupportTickets WHERE Status IN ('Open','InProgress')"));
                    lblKpi2Cta.Text = "Xử lý ticket →";

                    lnkKpi3.NavigateUrl = "~/Tech/Nodes.aspx";
                    lblKpi3Label.Text = "Máy ảo hệ thống";
                    lblKpi3Value.Text = Convert.ToString(SafeScalar("SELECT COUNT(*) FROM VirtualMachines WHERE Status<>'Cancelled'"));
                    lblKpi3Cta.Text = "Kiểm tra cụm →";

                    lnkAct1.NavigateUrl = "~/Tech/Nodes.aspx";
                    lblAct1Title.Text = "Tài nguyên Node";
                    lblAct1Desc.Text = "Kiểm tra tải và trạng thái cụm node.";

                    lnkAct2.NavigateUrl = "~/Tech/Tickets.aspx";
                    lblAct2Title.Text = "Ticket sự cố";
                    lblAct2Desc.Text = "Tiếp nhận và xử lý yêu cầu hỗ trợ.";

                    lnkAct3.NavigateUrl = "~/Account/ChangePassword.aspx";
                    lblAct3Title.Text = "Hồ sơ & Mật khẩu";
                    lblAct3Desc.Text = "Đổi mật khẩu và bảo mật tài khoản.";
                }
                else
                {
                    var vms = SafeScalar("SELECT COUNT(*) FROM VirtualMachines WHERE UserId=@uid AND Status<>'Cancelled'", DataAccess.Param("@uid", uid));
                    var inv = SafeScalar("SELECT COUNT(*) FROM Invoices WHERE UserId=@uid", DataAccess.Param("@uid", uid));
                    var balObj = SafeScalar("SELECT Balance FROM Wallets WHERE UserId=@uid", DataAccess.Param("@uid", uid));
                    decimal bal = balObj == null || balObj == DBNull.Value ? 0m : Convert.ToDecimal(balObj);

                    lnkKpi1.NavigateUrl = "~/Customer/MyMachines.aspx";
                    lblKpi1Label.Text = "Máy ảo của tôi";
                    lblKpi1Value.Text = Convert.ToString(vms);
                    lblKpi1Cta.Text = "Mở máy ảo của tôi →";

                    lnkKpi2.NavigateUrl = "~/Customer/Wallet.aspx";
                    lblKpi2Label.Text = "Ví của tôi";
                    lblKpi2Value.Text = string.Format("{0:N0} đ", bal);
                    lblKpi2Cta.Text = "Đi đến ví của tôi →";

                    lnkKpi3.NavigateUrl = "~/Customer/Invoices.aspx";
                    lblKpi3Label.Text = "Hóa đơn";
                    lblKpi3Value.Text = Convert.ToString(inv);
                    lblKpi3Cta.Text = "Xem hóa đơn điện tử →";

                    lnkAct1.NavigateUrl = "~/Customer/Plans.aspx";
                    lblAct1Title.Text = "Thuê VPS & GPU";
                    lblAct1Desc.Text = "Chọn cấu hình và khởi tạo máy mới.";

                    lnkAct2.NavigateUrl = "~/Customer/DockerGpu.aspx";
                    lblAct2Title.Text = "Docker GPU theo giờ";
                    lblAct2Desc.Text = "Chạy PyTorch, JupyterLab, Ollama theo giờ.";

                    lnkAct3.NavigateUrl = "~/Customer/Profile.aspx";
                    lblAct3Title.Text = "Hồ sơ & Cài đặt";
                    lblAct3Desc.Text = "Thông tin cá nhân, giao diện Sáng/Tối, mật khẩu.";
                }
            }
            catch (Exception)
            {
                // Giữ giao diện ổn định nếu CSDL tạm thời lỗi.
            }
        }

        private static object SafeScalar(string sql, params System.Data.SqlClient.SqlParameter[] parameters)
        {
            var val = DataAccess.Scalar(sql, parameters);
            return val == null || val == DBNull.Value ? 0 : val;
        }

        protected string SlotBadge(object item) { return PlanPricing.SlotBadge(item); }
        protected string TermPrices(object item) { return PlanPricing.TermPricesText(item); }

        // Dòng thông số gọn theo loại gói, bỏ thành phần bằng 0.
        protected string SpecText(object dataItem)
        {
            var row = (DataRowView)dataItem;
            var parts = new System.Collections.Generic.List<string>();
            int cpu = Convert.ToInt32(row["CpuCores"]);
            int ram = Convert.ToInt32(row["RamGb"]);
            int ssd = Convert.ToInt32(row["SsdGb"]);
            int gpu = Convert.ToInt32(row["GpuCount"]);
            if (cpu > 0) parts.Add(cpu + " vCPU");
            if (ram > 0) parts.Add(ram + " GB RAM");
            if (ssd > 0) parts.Add(ssd + " GB SSD");
            if (gpu > 0) parts.Add(gpu + " GPU");
            return HttpUtility.HtmlEncode(string.Join(" · ", parts));
        }

        // GPU tính theo giờ là chính; gói khác hiển thị giá sau Sale và đúng đơn vị năm/tháng.
        protected string PriceText(object dataItem)
        {
            var row = (DataRowView)dataItem;
            decimal perHour = Convert.ToDecimal(row["PricePerHour"]);
            decimal original = Convert.ToDecimal(row["PricePerMonth"]);
            int sale = row.Row.Table.Columns.Contains("SalePercent") ? PlanPricing.ClampSale(row["SalePercent"]) : 0;
            string cycle = row.Row.Table.Columns.Contains("BillingCycle") ? PlanPricing.NormalizeCycle(row["BillingCycle"]) : "Monthly";
            decimal effective = PlanPricing.EffectivePrice(original, sale);
            string unit = cycle == "Yearly" ? "năm" : "tháng";
            string category = Convert.ToString(row["Category"]);
            if (category == "GPU" && perHour > 0)
                return string.Format("{0:N0}₫ <small>/ giờ</small>", perHour);
            string text = string.Format("{0:N0}₫ <small>/ {1}</small>", effective, unit);
            if (sale > 0)
                text += string.Format(" <small style=\"text-decoration:line-through;opacity:.7\">{0:N0}₫</small>", original);
            if (perHour > 0)
                text += string.Format("<br /><small>hoặc {0:N0}₫/giờ</small>", perHour);
            return text;
        }
    }
}
