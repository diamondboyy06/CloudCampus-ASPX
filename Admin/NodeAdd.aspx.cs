using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class AdminNodeAdd : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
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

        protected void btnAdd_Click(object sender, EventArgs e)
        {
            int cpu, ram, ssd, gpu;
            var name = txtName.Text.Trim();
            var location = txtLocation.Text.Trim();
            if (name.Length == 0 || name.Length > 100 || location.Length > 100 ||
                !TryNonNegativeInt(txtCpuTotal.Text, out cpu) ||
                !TryNonNegativeInt(txtRamTotalGb.Text, out ram) ||
                !TryNonNegativeInt(txtSsdTotalGb.Text, out ssd) ||
                !TryNonNegativeInt(txtGpuTotal.Text, out gpu))
            {
                ShowMsg("Dữ liệu node không hợp lệ: tên/vị trí tối đa 100 ký tự và các tổng tài nguyên không âm.", false);
                return;
            }
            int dupCount = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Nodes WHERE Name=@Name",
                DataAccess.Param("@Name", name)));
            if (dupCount > 0)
            {
                ShowMsg("Tên node \"" + name + "\" đã tồn tại.", false);
                return;
            }

            DataAccess.Execute(
                "INSERT INTO Nodes(Name,Location,CpuTotal,RamTotalGb,SsdTotalGb,GpuTotal) " +
                "VALUES(@Name,@Location,@CpuTotal,@RamTotalGb,@SsdTotalGb,@GpuTotal)",
                DataAccess.Param("@Name", name),
                DataAccess.Param("@Location", location.Length == 0 ? (object)DBNull.Value : location),
                DataAccess.Param("@CpuTotal", cpu), DataAccess.Param("@RamTotalGb", ram),
                DataAccess.Param("@SsdTotalGb", ssd), DataAccess.Param("@GpuTotal", gpu));
            AuditLog.Write("AdminAdd", "Nodes " + name);
            Response.Redirect("Nodes.aspx?added=" + HttpUtility.UrlEncode(name), false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
