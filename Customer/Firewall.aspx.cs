using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    /// <summary>
    /// Tường lửa mô phỏng cho một máy của khách hàng (Firewall.aspx?vm=...).
    /// Quy tắc chỉ ghi vào bảng FirewallRules, chưa áp lên firewall thật.
    /// Mọi truy vấn đều kèm UserId của phiên đăng nhập (chống IDOR):
    /// sửa vm/Id trên URL hay trong postback cũng không chạm được máy
    /// hay quy tắc của người khác.
    /// </summary>
    public partial class CustomerFirewall : Page
    {
        private const int MaxRulesPerVm = 50;

        // Trạng thái máy ở lần Bind gần nhất, để khóa nút Sửa khi máy đã hủy.
        private bool _machineCancelled;

        private int VmId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["vm"], out id) ? id : 0;
            }
        }

        /// <summary>Id quy tắc đang sửa (0 = đang thêm mới), giữ qua postback.</summary>
        private int EditingId
        {
            get
            {
                var v = ViewState["EditingId"];
                return v == null ? 0 : Convert.ToInt32(v);
            }
            set { ViewState["EditingId"] = value > 0 ? (object)value : null; }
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
            if (VmId <= 0)
            {
                pnlDetail.Visible = false;
                BindPicker();
                return;
            }

            var rows = DataAccess.Query(
                "SELECT vm.VmId, vm.OsName, vm.Status, vm.ExpireAt, p.Name AS PlanName " +
                "FROM VirtualMachines vm JOIN Plans p ON p.PlanId=vm.PlanId " +
                "WHERE vm.VmId=@vm AND vm.UserId=@uid",
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                // Không phải máy của mình (hoặc không tồn tại): không lộ thêm gì.
                EditingId = 0;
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
            hlSnapshots.NavigateUrl = "Snapshots.aspx?vm=" + Convert.ToInt32(r["VmId"]);
            // HtmlEncode mọi chuỗi lấy từ DB trước khi đưa vào Label (chống XSS).
            lblPlanName.Text = HttpUtility.HtmlEncode(Convert.ToString(r["PlanName"]));
            lblOs.Text = HttpUtility.HtmlEncode(Convert.ToString(r["OsName"]));
            lblExpireAt.Text = Convert.ToDateTime(r["ExpireAt"]).ToString("dd/MM/yyyy HH:mm");
            var status = Convert.ToString(r["Status"]);
            lblStatus.Text = "<span class=\"badge " + StatusClass(status) + "\">" +
                             HttpUtility.HtmlEncode(status) + "</span>";

            // Máy đã hủy hoặc đang tạm khóa: khóa biểu mẫu thêm/sửa.
            _machineCancelled = status == "Cancelled" || status == "Suspended";
            var canEdit = !_machineCancelled;
            txtPort.Enabled = canEdit;
            ddlProtocol.Enabled = canEdit;
            ddlAction.Enabled = canEdit;
            txtSourceIp.Enabled = canEdit;
            btnSave.Enabled = canEdit;
            lblFormNote.Visible = _machineCancelled;
            UpdateFormMode();

            gv.DataSource = DataAccess.Query(
                "SELECT fr.Id, fr.Port, fr.Protocol, fr.[Action] AS [Action], " +
                "fr.SourceIp, fr.CreatedAt FROM FirewallRules fr " +
                "JOIN VirtualMachines vm ON vm.VmId=fr.VmId " +
                "WHERE fr.VmId=@vm AND vm.UserId=@uid AND fr.IsActive=1 " +
                "ORDER BY fr.Port ASC, fr.Protocol ASC, fr.Id ASC",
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
            Response.Redirect("Firewall.aspx?vm=" + id);
        }

        private bool OwnsVm(int vmId)
        {
            var count = DataAccess.Scalar(
                "SELECT COUNT(*) FROM VirtualMachines WHERE VmId=@vm AND UserId=@uid",
                DataAccess.Param("@vm", vmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            return Convert.ToInt32(count) > 0;
        }

        private void UpdateFormMode()
        {
            var editing = EditingId > 0;
            lblFormTitle.Text = editing ? "Sửa quy tắc #" + EditingId : "Thêm quy tắc mới";
            btnSave.Text = editing ? "Cập nhật quy tắc" : "Thêm quy tắc";
            btnCancelEdit.Visible = editing;
        }

        private void ResetForm()
        {
            EditingId = 0;
            txtPort.Text = "";
            txtSourceIp.Text = "";
            ddlProtocol.SelectedValue = "TCP";
            ddlAction.SelectedValue = "Allow";
            UpdateFormMode();
        }

        protected void btnCancelEdit_Click(object sender, EventArgs e)
        {
            ResetForm();
            ShowMsg("Đã hủy sửa quy tắc.", true);
            Bind();
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            int port;
            string protocol, action, sourceIp, error;
            // Kiểm tra ở server, không tin postback: sai là báo lỗi, không ghi DB.
            if (!TryValidateForm(out port, out protocol, out action, out sourceIp, out error))
            { ShowMsg(error, false); Bind(); return; }

            if (EditingId > 0) UpdateRule(port, protocol, action, sourceIp);
            else AddRule(port, protocol, action, sourceIp);
        }

        private void AddRule(int port, string protocol, string action, string sourceIp)
        {
            // INSERT ... SELECT kèm điều kiện sở hữu + chưa hủy + chưa chạm trần
            // 50 quy tắc trong cùng một câu lệnh: bấm đúp/race cũng không vượt trần
            // và không thêm được quy tắc cho máy của người khác.
            var inserted = DataAccess.Execute(
                "INSERT INTO FirewallRules(VmId, Port, Protocol, [Action], SourceIp) " +
                "SELECT vm.VmId, @port, @protocol, @action, @sourceIp " +
                "FROM VirtualMachines vm " +
                "WHERE vm.VmId=@vm AND vm.UserId=@uid AND vm.Status NOT IN ('Cancelled','Suspended') " +
                "AND (SELECT COUNT(*) FROM FirewallRules fr WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE fr.VmId=vm.VmId AND fr.IsActive=1) < @max",
                DataAccess.Param("@port", port),
                DataAccess.Param("@protocol", protocol),
                DataAccess.Param("@action", action),
                DataAccess.Param("@sourceIp", sourceIp),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value),
                DataAccess.Param("@max", MaxRulesPerVm));
            if (inserted == 0)
            {
                ShowMsg("Không thêm được quy tắc: máy không hợp lệ, đã hủy hoặc đang tạm khóa (Suspended), " +
                        "hoặc đã đủ " + MaxRulesPerVm + " quy tắc cho máy này.", false);
            }
            else
            {
                AuditLog.Write("AddFirewallRule",
                    "VmId=" + VmId + "; Port=" + port + "; Protocol=" + protocol +
                    "; Action=" + action + "; SourceIp=" + sourceIp);
                ResetForm();
                ShowMsg(SuccessText("Đã thêm", port, protocol, action, sourceIp), true);
            }
            Bind();
        }

        private void UpdateRule(int port, string protocol, string action, string sourceIp)
        {
            var ruleId = EditingId;
            // UPDATE kèm JOIN quyền sở hữu + máy chưa hủy: chỉ sửa được quy tắc
            // của chính mình trên đúng máy đang mở.
            var updated = DataAccess.Execute(
                "UPDATE fr SET fr.Port=@port, fr.Protocol=@protocol, " +
                "fr.[Action]=@action, fr.SourceIp=@sourceIp " +
                "FROM FirewallRules fr JOIN VirtualMachines vm ON vm.VmId=fr.VmId " +
                "WHERE fr.Id=@id AND fr.VmId=@vm AND vm.UserId=@uid AND fr.IsActive=1 " +
                "AND vm.Status NOT IN ('Cancelled','Suspended')",
                DataAccess.Param("@port", port),
                DataAccess.Param("@protocol", protocol),
                DataAccess.Param("@action", action),
                DataAccess.Param("@sourceIp", sourceIp),
                DataAccess.Param("@id", ruleId),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (updated == 0)
            {
                ShowMsg("Không cập nhật được quy tắc: quy tắc/máy không hợp lệ " +
                        "hoặc máy đã hủy/đang tạm khóa (Suspended).", false);
            }
            else
            {
                AuditLog.Write("UpdateFirewallRule",
                    "RuleId=" + ruleId + "; VmId=" + VmId + "; Port=" + port +
                    "; Protocol=" + protocol + "; Action=" + action +
                    "; SourceIp=" + sourceIp);
                ResetForm();
                ShowMsg(SuccessText("Đã cập nhật", port, protocol, action, sourceIp), true);
            }
            Bind();
        }

        protected void gv_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "EditRule" && e.CommandName != "DeleteRule") return;
            int ruleId;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out ruleId))
            { ShowMsg("Quy tắc không hợp lệ.", false); Bind(); return; }

            if (e.CommandName == "EditRule") LoadRuleForEdit(ruleId);
            else DeleteRule(ruleId);
        }

        private void LoadRuleForEdit(int ruleId)
        {
            // Chỉ nạp quy tắc thuộc máy của chính mình vào biểu mẫu.
            var rows = DataAccess.Query(
                "SELECT fr.Id, fr.Port, fr.Protocol, fr.[Action] AS [Action], " +
                "fr.SourceIp, vm.Status FROM FirewallRules fr " +
                "JOIN VirtualMachines vm ON vm.VmId=fr.VmId " +
                "WHERE fr.Id=@id AND fr.VmId=@vm AND vm.UserId=@uid AND fr.IsActive=1",
                DataAccess.Param("@id", ruleId),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                ShowMsg("Không tìm thấy quy tắc của bạn để sửa.", false);
                Bind();
                return;
            }

            var r = rows.Rows[0];
            var vmStatus = Convert.ToString(r["Status"]);
            if (vmStatus == "Cancelled" || vmStatus == "Suspended")
            {
                ShowMsg("Máy đã hủy hoặc đang tạm khóa (" + vmStatus + "): không thể sửa quy tắc tường lửa.", false);
                Bind();
                return;
            }

            EditingId = Convert.ToInt32(r["Id"]);
            txtPort.Text = Convert.ToInt32(r["Port"]).ToString();
            // Giá trị DB cũng qua whitelist trước khi gán cho DropDownList.
            var protocol = Convert.ToString(r["Protocol"]);
            ddlProtocol.SelectedValue = protocol == "UDP" ? "UDP" : "TCP";
            var action = Convert.ToString(r["Action"]);
            ddlAction.SelectedValue = action == "Deny" ? "Deny" : "Allow";
            txtSourceIp.Text = Convert.ToString(r["SourceIp"]);
            ShowMsg("Đang sửa quy tắc #" + EditingId +
                    ". Thay đổi rồi bấm \"Cập nhật quy tắc\".", true);
            Bind();
        }

        private void DeleteRule(int ruleId)
        {
            // Đọc trước (kèm JOIN sở hữu) để kiểm tra trạng thái và ghi audit đủ chi tiết quy tắc bị xóa.
            var rows = DataAccess.Query(
                "SELECT fr.Port, fr.Protocol, fr.[Action] AS [Action], fr.SourceIp, vm.Status " +
                "FROM FirewallRules fr JOIN VirtualMachines vm ON vm.VmId=fr.VmId " +
                "WHERE fr.Id=@id AND fr.VmId=@vm AND vm.UserId=@uid AND fr.IsActive=1",
                DataAccess.Param("@id", ruleId),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (rows.Rows.Count == 0)
            {
                ShowMsg("Không tìm thấy quy tắc của bạn để xóa.", false);
                Bind();
                return;
            }

            var vmStatus = Convert.ToString(rows.Rows[0]["Status"]);
            if (vmStatus == "Cancelled" || vmStatus == "Suspended")
            {
                ShowMsg("Máy đã hủy hoặc đang tạm khóa (" + vmStatus + "): không thể xóa quy tắc tường lửa.", false);
                Bind();
                return;
            }

            // Xóa mềm (chỉ cập nhật IsActive=0) kèm JOIN quyền sở hữu và chặn máy đã hủy/tạm khóa.
            var deleted = DataAccess.Execute(
                "UPDATE fr SET fr.IsActive=0 FROM FirewallRules fr " +
                "JOIN VirtualMachines vm ON vm.VmId=fr.VmId " +
                "WHERE fr.Id=@id AND fr.VmId=@vm AND vm.UserId=@uid AND fr.IsActive=1 " +
                "AND vm.Status NOT IN ('Cancelled','Suspended')",
                DataAccess.Param("@id", ruleId),
                DataAccess.Param("@vm", VmId),
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            if (deleted == 0)
            {
                ShowMsg("Không tìm thấy quy tắc của bạn hoặc máy đã hủy/đang tạm khóa (Suspended).", false);
            }
            else
            {
                var r = rows.Rows[0];
                AuditLog.Write("DeleteFirewallRule",
                    "RuleId=" + ruleId + "; VmId=" + VmId +
                    "; Port=" + Convert.ToInt32(r["Port"]) +
                    "; Protocol=" + Convert.ToString(r["Protocol"]) +
                    "; Action=" + Convert.ToString(r["Action"]) +
                    "; SourceIp=" + Convert.ToString(r["SourceIp"]));
                if (EditingId == ruleId) ResetForm();
                ShowMsg("Đã xóa quy tắc #" + ruleId + ".", true);
            }
            Bind();
        }

        protected void gv_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow) return;
            // Máy đã hủy: khóa nút Sửa, nút Xóa vẫn dùng được.
            var btnEdit = e.Row.FindControl("btnEdit") as Button;
            if (btnEdit != null) btnEdit.Enabled = !_machineCancelled;
        }

        // ===== Kiểm tra dữ liệu nhập (server-side, whitelist cứng) =====

        private bool TryValidateForm(out int port, out string protocol,
            out string action, out string sourceIp, out string error)
        {
            port = 0;
            protocol = null;
            action = null;
            sourceIp = null;
            error = null;

            var portText = txtPort.Text.Trim();
            if (!IsAllDigits(portText) || portText.Length > 5 ||
                !int.TryParse(portText, out port) || port < 1 || port > 65535)
            {
                error = "Cổng không hợp lệ: hãy nhập số nguyên từ 1 đến 65535.";
                return false;
            }

            // Whitelist cứng, không tin giá trị postback của DropDownList.
            switch (ddlProtocol.SelectedValue)
            {
                case "TCP": protocol = "TCP"; break;
                case "UDP": protocol = "UDP"; break;
                default:
                    error = "Giao thức không hợp lệ: chỉ chấp nhận TCP hoặc UDP.";
                    return false;
            }

            switch (ddlAction.SelectedValue)
            {
                case "Allow": action = "Allow"; break;
                case "Deny": action = "Deny"; break;
                default:
                    error = "Hành động không hợp lệ: chỉ chấp nhận Cho phép hoặc Chặn.";
                    return false;
            }

            if (!TryNormalizeSourceIp(txtSourceIp.Text.Trim(), out sourceIp))
            {
                error = "IP nguồn không hợp lệ: hãy nhập IPv4 hoặc IPv4/CIDR, " +
                        "ví dụ 0.0.0.0/0 hoặc 203.0.113.10/32 " +
                        "(mỗi octet 0–255, tiền tố CIDR 0–32, không khoảng trắng).";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Tự phân tích IPv4 hoặc IPv4/CIDR: 4 octet 0–255, tiền tố tùy chọn
        /// 0–32, tối đa 45 ký tự, không khoảng trắng/ký tự lạ.
        /// Trả về dạng chuẩn hóa (bỏ số 0 dẫn đầu) để so sánh nguy hiểm
        /// như 0.0.0.0/0 không bị lách bằng 0.0.0.0/00.
        /// </summary>
        private static bool TryNormalizeSourceIp(string raw, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrEmpty(raw) || raw.Length > 45) return false;
            foreach (var c in raw)
            {
                if (!(c >= '0' && c <= '9') && c != '.' && c != '/') return false;
            }

            var slashParts = raw.Split('/');
            if (slashParts.Length > 2) return false;

            var octets = slashParts[0].Split('.');
            if (octets.Length != 4) return false;
            var values = new int[4];
            for (var i = 0; i < 4; i++)
            {
                int value;
                if (octets[i].Length == 0 || octets[i].Length > 3 ||
                    !IsAllDigits(octets[i]) ||
                    !int.TryParse(octets[i], out value) || value > 255)
                    return false;
                values[i] = value;
            }

            normalized = values[0] + "." + values[1] + "." + values[2] + "." + values[3];
            if (slashParts.Length == 2)
            {
                int prefix;
                if (slashParts[1].Length == 0 || slashParts[1].Length > 3 ||
                    !IsAllDigits(slashParts[1]) ||
                    !int.TryParse(slashParts[1], out prefix) || prefix > 32)
                {
                    normalized = null;
                    return false;
                }
                normalized += "/" + prefix;
            }
            return true;
        }

        private static bool IsAllDigits(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var c in text)
                if (c < '0' || c > '9') return false;
            return true;
        }

        // ===== Cảnh báo mở cổng quản trị cho mọi IP =====

        private static bool IsDangerous(int port, string action, string sourceIp)
        {
            if (action != "Allow" || (port != 22 && port != 3389)) return false;
            string normalized;
            return TryNormalizeSourceIp(sourceIp, out normalized) &&
                   normalized == "0.0.0.0/0";
        }

        private static string SuccessText(string verb, int port, string protocol,
            string action, string sourceIp)
        {
            var text = verb + " quy tắc tường lửa (mô phỏng): " +
                       (action == "Allow" ? "Cho phép" : "Chặn") + " " + protocol +
                       " cổng " + port + " từ " + sourceIp + ".";
            if (IsDangerous(port, action, sourceIp))
            {
                text += " ⚠ CẢNH BÁO NGUY HIỂM: bạn vừa mở cổng quản trị " + port +
                        (port == 22 ? " (SSH)" : " (RDP)") +
                        " cho mọi IP (0.0.0.0/0). Bot trên Internet có thể quét và " +
                        "tấn công đăng nhập; hãy sửa IP nguồn thành IP của chính bạn " +
                        "dạng /32 ngay khi có thể.";
            }
            return text;
        }

        // ===== Hiển thị badge trong GridView (whitelist class CSS) =====

        protected string ActionBadge(object actionValue)
        {
            var action = Convert.ToString(actionValue);
            switch (action)
            {
                case "Allow":
                    return "<span class=\"badge running\">Cho phép (Allow)</span>";
                case "Deny":
                    return "<span class=\"badge cancelled\">Chặn (Deny)</span>";
                default:
                    return "<span class=\"badge stopped\">" +
                           HttpUtility.HtmlEncode(action) + "</span>";
            }
        }

        protected string WarningBadge(object portValue, object actionValue,
            object sourceIpValue)
        {
            int port;
            if (int.TryParse(Convert.ToString(portValue), out port) &&
                IsDangerous(port, Convert.ToString(actionValue),
                            Convert.ToString(sourceIpValue)))
            {
                return "<span class=\"badge cancelled\">Nguy hiểm: mở cho mọi IP</span>";
            }
            return "<span class=\"muted\">—</span>";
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
