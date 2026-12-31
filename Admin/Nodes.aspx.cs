using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class AdminNodes : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack)
            {
                var added = Request.QueryString["added"];
                if (!string.IsNullOrWhiteSpace(added))
                    ShowMsg("Đã thêm node mới: " + added + ".", true);
                Bind();
            }
        }

        protected bool IsEditMode
        {
            get { return ViewState["EditMode"] != null && (bool)ViewState["EditMode"]; }
            set { ViewState["EditMode"] = value; }
        }

        private void SyncEditButtons()
        {
            btnEditMode.Visible = !IsEditMode;
            btnCancelAll.Visible = IsEditMode;
            btnSaveAll.Visible = IsEditMode;
        }

        private void Bind()
        {
            SyncEditButtons();
            gv.DataSource = DataAccess.Query("SELECT * FROM Nodes ORDER BY NodeId");
            gv.DataBind();
        }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private static bool TryNonNegativeInt(object value, out int result)
        {
            return int.TryParse(Convert.ToString(value), out result) && result >= 0;
        }

        protected void btnEditMode_Click(object sender, EventArgs e)
        {
            IsEditMode = true;
            Bind();
        }

        protected void btnCancelAll_Click(object sender, EventArgs e)
        {
            IsEditMode = false;
            Bind();
            ShowMsg("Đã hủy các thay đổi chưa lưu.", true);
        }

        protected void btnSaveAll_Click(object sender, EventArgs e)
        {
            var updates = new System.Collections.Generic.List<Tuple<int, string, string, int, int, int, int, Tuple<bool>>>();
            var seenNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (GridViewRow row in gv.Rows)
            {
                if (row.RowType != DataControlRowType.DataRow) continue;
                int nodeId = Convert.ToInt32(gv.DataKeys[row.RowIndex].Value);
                var name = ((TextBox)row.FindControl("txtName")).Text.Trim();
                var location = ((TextBox)row.FindControl("txtLocation")).Text.Trim();
                int cpu, ram, ssd, gpu;
                if (name.Length == 0 || name.Length > 100 || location.Length > 100 ||
                    !TryNonNegativeInt(((TextBox)row.FindControl("txtCpuTotal")).Text.Trim(), out cpu) ||
                    !TryNonNegativeInt(((TextBox)row.FindControl("txtRamTotal")).Text.Trim(), out ram) ||
                    !TryNonNegativeInt(((TextBox)row.FindControl("txtSsdTotal")).Text.Trim(), out ssd) ||
                    !TryNonNegativeInt(((TextBox)row.FindControl("txtGpuTotal")).Text.Trim(), out gpu))
                {
                    ShowMsg("Node #" + nodeId + ": tên/vị trí tối đa 100 ký tự và các tổng tài nguyên phải không âm.", false);
                    return;
                }
                if (!seenNames.Add(name))
                {
                    ShowMsg("Tên node \"" + name + "\" bị trùng trong danh sách chỉnh sửa.", false);
                    return;
                }

                var current = DataAccess.Query(
                    "SELECT CpuUsed, RamUsedGb, SsdUsedGb, GpuUsed FROM Nodes WHERE NodeId=@id",
                    DataAccess.Param("@id", nodeId));
                if (current.Rows.Count == 0)
                {
                    ShowMsg("Node #" + nodeId + " không còn tồn tại.", false);
                    return;
                }
                var used = current.Rows[0];
                if (cpu < Convert.ToInt32(used["CpuUsed"]) || ram < Convert.ToInt32(used["RamUsedGb"]) ||
                    ssd < Convert.ToInt32(used["SsdUsedGb"]) || gpu < Convert.ToInt32(used["GpuUsed"]))
                {
                    ShowMsg("Node #" + nodeId + ": tổng tài nguyên không được nhỏ hơn phần đang dùng.", false);
                    return;
                }

                bool active = ((CheckBox)row.FindControl("chkActive")).Checked;
                updates.Add(Tuple.Create(nodeId, name, location, cpu, ram, ssd, gpu, active));
            }

            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (var u in updates)
                        {
                            using (var cmdCheck = new System.Data.SqlClient.SqlCommand(
                                "SELECT CpuUsed, RamUsedGb, SsdUsedGb, GpuUsed FROM Nodes WITH (UPDLOCK) WHERE NodeId=@id", conn, tx))
                            {
                                cmdCheck.Parameters.AddWithValue("@id", u.Item1);
                                using (var reader = cmdCheck.ExecuteReader())
                                {
                                    if (!reader.Read())
                                    {
                                        tx.Rollback();
                                        ShowMsg("Node #" + u.Item1 + " không còn tồn tại.", false);
                                        return;
                                    }
                                    if (u.Item4 < Convert.ToInt32(reader["CpuUsed"]) ||
                                        u.Item5 < Convert.ToInt32(reader["RamUsedGb"]) ||
                                        u.Item6 < Convert.ToInt32(reader["SsdUsedGb"]) ||
                                        u.Item7 < Convert.ToInt32(reader["GpuUsed"]))
                                    {
                                        tx.Rollback();
                                        ShowMsg("Node #" + u.Item1 + ": tổng tài nguyên không được nhỏ hơn phần đang dùng.", false);
                                        return;
                                    }
                                }
                            }
                            using (var cmdDup = new System.Data.SqlClient.SqlCommand(
                                "SELECT COUNT(*) FROM Nodes WITH (UPDLOCK, HOLDLOCK) WHERE Name=@Name AND NodeId<>@id", conn, tx))
                            {
                                cmdDup.Parameters.AddWithValue("@Name", u.Item2);
                                cmdDup.Parameters.AddWithValue("@id", u.Item1);
                                if (Convert.ToInt32(cmdDup.ExecuteScalar()) > 0)
                                {
                                    tx.Rollback();
                                    ShowMsg("Node #" + u.Item1 + ": tên node \"" + u.Item2 + "\" đã tồn tại.", false);
                                    return;
                                }
                            }
                            using (var cmdUpd = new System.Data.SqlClient.SqlCommand(
                                "UPDATE Nodes SET Name=@Name, Location=@Location, CpuTotal=@CpuTotal, RamTotalGb=@RamTotalGb, " +
                                "SsdTotalGb=@SsdTotalGb, GpuTotal=@GpuTotal, IsActive=@IsActive WHERE NodeId=@id", conn, tx))
                            {
                                cmdUpd.Parameters.AddWithValue("@Name", u.Item2);
                                cmdUpd.Parameters.AddWithValue("@Location", u.Item3.Length == 0 ? (object)DBNull.Value : u.Item3);
                                cmdUpd.Parameters.AddWithValue("@CpuTotal", u.Item4);
                                cmdUpd.Parameters.AddWithValue("@RamTotalGb", u.Item5);
                                cmdUpd.Parameters.AddWithValue("@SsdTotalGb", u.Item6);
                                cmdUpd.Parameters.AddWithValue("@GpuTotal", u.Item7);
                                cmdUpd.Parameters.AddWithValue("@IsActive", u.Rest.Item1);
                                cmdUpd.Parameters.AddWithValue("@id", u.Item1);
                                if (cmdUpd.ExecuteNonQuery() != 1)
                                {
                                    tx.Rollback();
                                    ShowMsg("Node #" + u.Item1 + " không thể cập nhật; chưa lưu thay đổi nào.", false);
                                    Bind();
                                    return;
                                }
                            }
                        }
                        tx.Commit();
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
            AuditLog.Write("AdminBulkUpdate", "Nodes count=" + updates.Count);
            IsEditMode = false;
            Bind();
            ShowMsg("Đã lưu thay đổi cho " + updates.Count + " node (transaction nguyên tử).", true);
        }

        protected void gv_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            // Chính sách không xóa cứng: chỉ cập nhật trạng thái IsActive để giữ lịch sử máy ảo/log.
            int nodeId = Convert.ToInt32(e.Keys[0]);
            DataAccess.Execute("UPDATE Nodes SET IsActive = CASE WHEN IsActive=1 THEN 0 ELSE 1 END WHERE NodeId=@id",
                DataAccess.Param("@id", nodeId));
            string code = EntityCode.NodeCode(nodeId);
            AuditLog.Write("ToggleNodeStatus", code);
            ShowMsg("Đã cập nhật trạng thái node " + code + " (lưu trữ an toàn, không xóa dữ liệu).", true);
            Bind();
        }
    }
}
