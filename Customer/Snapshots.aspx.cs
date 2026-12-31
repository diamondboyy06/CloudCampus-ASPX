using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    /// <summary>
    /// Snapshot mô phỏng cho một máy của khách hàng (Snapshots.aspx?vm=...).
    /// Chỉ ghi siêu dữ liệu vào bảng Snapshots, không sao lưu đĩa thật.
    /// Mọi truy vấn đều kèm UserId của phiên đăng nhập (chống IDOR):
    /// sửa vm/Id trên URL hay trong postback cũng không chạm được máy
    /// hay snapshot của người khác.
    /// </summary>
    public partial class CustomerSnapshots : Page
    {
        private const int MaxSnapshotsPerVm = 10;

        private int VmId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["vm"], out id) ? id : 0;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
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
            if (VmId <= 0) { BindPicker(); return; }

            var rows = DataAccess.Query(
                "SELECT vm.VmId, vm.OsName, vm.Status, vm.ExpireAt, p.Name AS PlanName, p.SsdGb " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.VmId=@vm AND vm.UserId=@uid",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                // Không phải máy của mình (hoặc không tồn tại): không lộ thêm gì.
                pnlDetail.Visible = false;
                ShowMsg("Không tìm thấy máy của bạn. Hãy chọn máy trong danh sách dưới đây.", false);
                BindPicker();
                return;
            }

            var r = rows.Rows[0];
            pnlPick.Visible = false;
            pnlDetail.Visible = true;
            lblVmId.Text = "#" + Convert.ToInt32(r["VmId"]);
            hlDetail.NavigateUrl = "MachineDetail.aspx?id=" + Convert.ToInt32(r["VmId"]);
            hlConsole.NavigateUrl = "Console.aspx?id=" + Convert.ToInt32(r["VmId"]);
            // HtmlEncode mọi chuỗi lấy từ DB trước khi đưa vào Label (chống XSS).
            lblPlanName.Text = HttpUtility.HtmlEncode(Convert.ToString(r["PlanName"]));
            lblOs.Text = HttpUtility.HtmlEncode(Convert.ToString(r["OsName"]));
            lblSsd.Text = Convert.ToInt32(r["SsdGb"]).ToString();
            lblExpireAt.Text = Convert.ToDateTime(r["ExpireAt"]).ToString("dd/MM/yyyy HH:mm");
            var status = Convert.ToString(r["Status"]);
            lblStatus.Text = "<span class=\"badge " + StatusClass(status) + "\">" +
                             HttpUtility.HtmlEncode(status) + "</span>";
            // Máy đã hủy hoặc đang tạm khóa: không tạo thêm snapshot.
            bool locked = status == "Cancelled" || status == "Suspended";
            btnCreate.Enabled = !locked;
            txtName.Enabled = !locked;

            gv.DataSource = DataAccess.Query(
                "SELECT s.Id, s.Name, s.SizeGB, s.CreatedAt FROM Snapshots s " +
                "JOIN VirtualMachines vm ON vm.VmId=s.VmId " +
                "WHERE s.VmId=@vm AND vm.UserId=@uid AND s.IsActive=1 " +
                "ORDER BY s.CreatedAt DESC, s.Id DESC",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gv.DataBind();
        }

        /// <summary>Không có ?vm= hợp lệ: cho chọn trong các máy của chính mình.</summary>
        private void BindPicker()
        {
            pnlPick.Visible = true;
            var machines = DataAccess.Query(
                "SELECT vm.VmId, p.Name AS PlanName, vm.Status FROM VirtualMachines vm " +
                "JOIN Plans p ON p.PlanId=vm.PlanId WHERE vm.UserId=@uid ORDER BY vm.VmId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            ddlVm.Items.Clear();
            foreach (System.Data.DataRow m in machines.Rows)
            {
                ddlVm.Items.Add(new ListItem(
                    "Máy #" + Convert.ToInt32(m["VmId"]) + " — " +
                    Convert.ToString(m["PlanName"]) + " (" + Convert.ToString(m["Status"]) + ")",
                    Convert.ToInt32(m["VmId"]).ToString()));
            }
            btnOpen.Enabled = ddlVm.Items.Count > 0;
            ddlVm.Enabled = ddlVm.Items.Count > 0;
        }

        protected void btnOpen_Click(object sender, EventArgs e)
        {
            int id;
            // Chỉ chuyển hướng tới máy nằm trong danh sách của chính mình:
            // kiểm tra lại quyền sở hữu ở server, không tin giá trị postback.
            if (!int.TryParse(ddlVm.SelectedValue, out id) || !OwnsVm(id))
            { ShowMsg("Máy không hợp lệ.", false); Bind(); return; }
            Response.Redirect("Snapshots.aspx?vm=" + id);
        }

        private bool OwnsVm(int vmId)
        {
            var count = DataAccess.Scalar(
                "SELECT COUNT(*) FROM VirtualMachines WHERE VmId=@vm AND UserId=@uid",
                DataAccess.Param("@vm", vmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            return Convert.ToInt32(count) > 0;
        }

        protected void btnCreate_Click(object sender, EventArgs e)
        {
            var name = txtName.Text.Trim();
            if (name.Length == 0)
                name = "Snapshot " + DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            if (name.Length > 100) name = name.Substring(0, 100);

            // INSERT ... SELECT kèm điều kiện sở hữu + chưa hủy + chưa chạm trần
            // 10 snapshot trong cùng một câu lệnh: bấm đúp/race cũng không vượt trần
            // và không tạo được snapshot cho máy của người khác.
            // SizeGB mô phỏng: 60% SSD của gói, tối thiểu 1 GB.
            var inserted = DataAccess.Execute(
                "INSERT INTO Snapshots(VmId, Name, SizeGB) " +
                "SELECT vm.VmId, @name, CASE WHEN p.SsdGb * 0.6 < 1 THEN 1 ELSE p.SsdGb * 0.6 END " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.VmId=@vm AND vm.UserId=@uid AND vm.Status NOT IN ('Cancelled','Suspended') " +
                "AND (SELECT COUNT(*) FROM Snapshots s WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE s.VmId=vm.VmId AND s.IsActive=1) < @max",
                DataAccess.Param("@name", name),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value),
                DataAccess.Param("@max", MaxSnapshotsPerVm));
            if (inserted == 0)
            {
                ShowMsg("Không tạo được snapshot: máy không hợp lệ, đã hủy hoặc đang tạm khóa (Suspended), " +
                        "hoặc đã đủ " + MaxSnapshotsPerVm + " snapshot cho máy này.", false);
            }
            else
            {
                AuditLog.Write("CreateSnapshot",
                    "VmId=" + VmId + "; Name=" + name);
                ShowMsg("Đã tạo snapshot mô phỏng \"" + name + "\".", true);
                txtName.Text = "";
            }
            Bind();
        }

        protected void gv_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "DeleteSnap") return;
            int snapId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out snapId))
            { ShowMsg("Snapshot không hợp lệ.", false); Bind(); return; }

            // Xóa mềm (chỉ cập nhật IsActive=0) kèm JOIN quyền sở hữu và chặn máy đã hủy/tạm khóa.
            var deleted = DataAccess.Execute(
                "UPDATE s SET s.IsActive=0 FROM Snapshots s JOIN VirtualMachines vm ON vm.VmId=s.VmId " +
                "WHERE s.Id=@id AND s.VmId=@vm AND vm.UserId=@uid AND s.IsActive=1 " +
                "AND vm.Status NOT IN ('Cancelled','Suspended')",
                DataAccess.Param("@id", snapId),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (deleted == 0)
            {
                ShowMsg("Không xóa được snapshot: không tìm thấy snapshot của bạn, hoặc máy đã hủy/đang tạm khóa (Suspended).", false);
            }
            else
            {
                AuditLog.Write("DeleteSnapshot", "SnapshotId=" + snapId + "; VmId=" + VmId);
                ShowMsg("Đã xóa snapshot #" + snapId + ".", true);
            }
            Bind();
        }

        private static string StatusClass(string status)
        {
            // Whitelist class CSS, không đưa thẳng chuỗi DB vào thuộc tính class.
            switch (status)
            {
                case "Running": return "running";
                case "Stopped": return "stopped";
                case "Suspended": return "suspended";
                case "Cancelled": return "cancelled";
                default: return "stopped";
            }
        }
    }
}
