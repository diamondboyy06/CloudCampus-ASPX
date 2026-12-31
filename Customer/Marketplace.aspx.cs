using System;
using System.Collections.Generic;
using System.Data;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    /// <summary>
    /// Marketplace ứng dụng một chạm (mô phỏng): chọn máy của mình rồi "cài"
    /// WordPress/Jupyter/Ollama/n8n/MySQL/Redis. Không chạy lệnh thật;
    /// hệ thống ghi UsageLogs + AuditLogs để có lịch sử kiểm chứng được.
    /// Danh mục ứng dụng là whitelist cố định trong code — khóa ứng dụng
    /// gửi từ trình duyệt không nằm trong danh mục sẽ bị từ chối.
    /// </summary>
    public partial class CustomerMarketplace : Page
    {
        private sealed class AppInfo
        {
            public string Key, Name, Description, Category, Requirement;
            public int Port, CpuPercent, RamPercent;
        }

        // Whitelist ứng dụng: CommandArgument chỉ là khóa tra cứu tại đây,
        // không bao giờ đưa thẳng vào SQL hay lệnh hệ thống.
        private static readonly Dictionary<string, AppInfo> Catalog =
            new Dictionary<string, AppInfo>
            {
                { "wordpress", new AppInfo { Key = "wordpress", Name = "WordPress",
                    Description = "Website/blog cho đồ án và portfolio sinh viên, kèm PHP + MariaDB.",
                    Category = "Web", Port = 80, Requirement = "2 CPU, 2 GB RAM",
                    CpuPercent = 15, RamPercent = 25 } },
                { "jupyter", new AppInfo { Key = "jupyter", Name = "JupyterLab",
                    Description = "Notebook Python cho học máy, phân tích dữ liệu và bài tập AI.",
                    Category = "AI / Dữ liệu", Port = 8888, Requirement = "2 CPU, 4 GB RAM",
                    CpuPercent = 20, RamPercent = 30 } },
                { "ollama", new AppInfo { Key = "ollama", Name = "Ollama",
                    Description = "Chạy mô hình ngôn ngữ lớn tại máy (LLM) qua API nội bộ, hợp gói GPU.",
                    Category = "AI / Dữ liệu", Port = 11434, Requirement = "GPU hoặc 8 GB RAM",
                    CpuPercent = 35, RamPercent = 45 } },
                { "n8n", new AppInfo { Key = "n8n", Name = "n8n",
                    Description = "Tự động hóa quy trình kéo-thả: webhook, lịch chạy, nối API.",
                    Category = "Tự động hóa", Port = 5678, Requirement = "1 CPU, 1 GB RAM",
                    CpuPercent = 10, RamPercent = 15 } },
                { "mysql", new AppInfo { Key = "mysql", Name = "MySQL",
                    Description = "Cơ sở dữ liệu quan hệ cho đồ án web và bài tập SQL.",
                    Category = "Cơ sở dữ liệu", Port = 3306, Requirement = "1 CPU, 1 GB RAM",
                    CpuPercent = 12, RamPercent = 20 } },
                { "redis", new AppInfo { Key = "redis", Name = "Redis",
                    Description = "Cache và hàng đợi trong bộ nhớ cho ứng dụng web thời gian thực.",
                    Category = "Cơ sở dữ liệu", Port = 6379, Requirement = "1 CPU, 512 MB RAM",
                    CpuPercent = 8, RamPercent = 10 } },
            };

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer);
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
            // Chỉ liệt kê máy của chính mình đang chạy (Running).
            var machines = DataAccess.Query(
                "SELECT vm.VmId, p.Name AS PlanName, vm.Status FROM VirtualMachines vm " +
                "JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.UserId=@uid AND vm.Status='Running' ORDER BY vm.VmId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            var selected = ddlVm.SelectedValue;
            ddlVm.Items.Clear();
            foreach (DataRow m in machines.Rows)
            {
                ddlVm.Items.Add(new ListItem(
                    "Máy #" + Convert.ToInt32(m["VmId"]) + " — " +
                    Convert.ToString(m["PlanName"]) + " (" + Convert.ToString(m["Status"]) + ")",
                    Convert.ToInt32(m["VmId"]).ToString()));
            }
            if (selected.Length > 0 && ddlVm.Items.FindByValue(selected) != null)
                ddlVm.SelectedValue = selected;
            ddlVm.Enabled = ddlVm.Items.Count > 0;

            var apps = new DataTable();
            apps.Columns.Add("Key", typeof(string));
            apps.Columns.Add("Name", typeof(string));
            apps.Columns.Add("Description", typeof(string));
            apps.Columns.Add("Category", typeof(string));
            apps.Columns.Add("Port", typeof(int));
            apps.Columns.Add("Requirement", typeof(string));
            foreach (var app in Catalog.Values)
                apps.Rows.Add(app.Key, app.Name, app.Description,
                              app.Category, app.Port, app.Requirement);
            rptApps.DataSource = apps;
            rptApps.DataBind();

            // Lịch sử cài đặt lấy từ AuditLogs của chính người dùng.
            gvHistory.DataSource = DataAccess.Query(
                "SELECT TOP 10 CreatedAt, Detail FROM AuditLogs " +
                "WHERE UserId=@uid AND Action='InstallApp' ORDER BY CreatedAt DESC, AuditId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gvHistory.DataBind();
        }

        protected void rptApps_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Install") return;

            AppInfo app;
            if (!Catalog.TryGetValue(Convert.ToString(e.CommandArgument), out app))
            { ShowMsg("Ứng dụng không nằm trong danh mục.", false); Bind(); return; }

            int vmId;
            if (!int.TryParse(ddlVm.SelectedValue, out vmId))
            { ShowMsg("Hãy thuê và bật một máy trước khi cài ứng dụng.", false); Bind(); return; }

            // Kiểm tra sở hữu + trạng thái Running ở server trong cùng câu INSERT:
            // máy của người khác, máy tắt/đã hủy đều không ghi được UsageLogs.
            var inserted = DataAccess.Execute(
                "INSERT INTO UsageLogs(VmId, CpuPercent, RamPercent, BandwidthMb) " +
                "SELECT vm.VmId, @cpu, @ram, 0 FROM VirtualMachines vm " +
                "WHERE vm.VmId=@vm AND vm.UserId=@uid AND vm.Status='Running'",
                DataAccess.Param("@cpu", app.CpuPercent),
                DataAccess.Param("@ram", app.RamPercent),
                DataAccess.Param("@vm", vmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (inserted == 0)
            {
                ShowMsg("Không cài được: máy không thuộc về bạn hoặc chưa bật (Running). " +
                        "Hãy bật máy ở trang Máy của tôi rồi thử lại.", false);
            }
            else
            {
                AuditLog.Write("InstallApp",
                    app.Name + " -> VmId=" + vmId + " (cổng " + app.Port + ", mô phỏng)");
                ShowMsg("Đã cài mô phỏng " + app.Name + " lên máy #" + vmId +
                        " (cổng mặc định " + app.Port + "). " +
                        "Bản demo không chạy lệnh thật trên máy.", true);
            }
            Bind();
        }
    }
}
