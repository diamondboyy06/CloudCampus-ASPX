using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class AdminPlanAdd : Page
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

        private static bool TryNonNegativeVnd(object value, out decimal result)
        {
            result = 0m;
            long vnd;
            string s = Convert.ToString(value);
            if (s == null) return false;
            s = s.Trim();
            if (!long.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out vnd))
                return false;
            result = vnd;
            return true;
        }

        private static bool TrySalePercent(object value, out int pct)
        {
            return int.TryParse(Convert.ToString(value), out pct) && pct >= 0 && pct <= 90;
        }

        private static bool IsValidCategory(string category)
        {
            return category == "VPS" || category == "GPU" ||
                   category == "Storage" || category == "API";
        }

        protected void btnAdd_Click(object sender, EventArgs e)
        {
            int cpu, ram, ssd, gpu, salePct; decimal priceHour, priceMonth;
            var name = txtName.Text.Trim();
            var category = ddlCategory.SelectedValue;
            var cycle = PlanPricing.NormalizeCycle(ddlBillingCycle.SelectedValue);
            var desc = txtDescription.Text.Trim();
            if (name.Length == 0 || name.Length > 100 || desc.Length > 500 || !IsValidCategory(category) ||
                !TryNonNegativeInt(txtCpuCores.Text, out cpu) ||
                !TryNonNegativeInt(txtRamGb.Text, out ram) ||
                !TryNonNegativeInt(txtSsdGb.Text, out ssd) ||
                !TryNonNegativeInt(txtGpuCount.Text, out gpu) ||
                !TrySalePercent(txtSalePercent.Text, out salePct))
            {
                ShowMsg("Dữ liệu gói không hợp lệ: tên tối đa 100 ký tự, mô tả tối đa 500 ký tự, cấu hình không âm và Sale từ 0 đến 90%.", false);
                return;
            }
            if (!TryNonNegativeVnd(txtPricePerHour.Text, out priceHour) ||
                !TryNonNegativeVnd(txtPricePerMonth.Text, out priceMonth))
            {
                ShowMsg("Giá phải là số nguyên VND không âm (chỉ nhập chữ số, không dùng dấu chấm/phẩy như 199.000).", false);
                return;
            }
            int dupCount = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Plans WHERE Name=@Name",
                DataAccess.Param("@Name", name)));
            if (dupCount > 0)
            {
                ShowMsg("Tên gói \"" + name + "\" đã tồn tại.", false);
                return;
            }

            string planStatus = PlanPricing.NormalizePlanStatus(ddlPlanStatus.SelectedValue, true);
            bool isActive = planStatus == "Active";

            int newPlanId = Convert.ToInt32(DataAccess.Scalar(
                "INSERT INTO Plans(Name,Category,BillingCycle,CpuCores,RamGb,SsdGb,GpuCount,PricePerHour,PricePerMonth,SalePercent,Description,PlanStatus,IsActive) " +
                "OUTPUT INSERTED.PlanId " +
                "VALUES(@Name,@Category,@Cycle,@CpuCores,@RamGb,@SsdGb,@GpuCount,@PricePerHour,@PricePerMonth,@SalePercent,@Description,@Status,@Active)",
                DataAccess.Param("@Name", name), DataAccess.Param("@Category", category),
                DataAccess.Param("@Cycle", cycle),
                DataAccess.Param("@CpuCores", cpu), DataAccess.Param("@RamGb", ram),
                DataAccess.Param("@SsdGb", ssd), DataAccess.Param("@GpuCount", gpu),
                DataAccess.Param("@PricePerHour", priceHour), DataAccess.Param("@PricePerMonth", priceMonth),
                DataAccess.Param("@SalePercent", salePct),
                DataAccess.Param("@Description", desc.Length == 0 ? (object)DBNull.Value : desc),
                DataAccess.Param("@Status", planStatus),
                DataAccess.Param("@Active", isActive)));
            string planCode = EntityCode.PlanCode(newPlanId);
            AuditLog.Write("AdminAdd", "Plans " + planCode + " " + name + " (" + cycle + ", sale " + salePct + "%)");
            Response.Redirect("Plans.aspx?added=" + HttpUtility.UrlEncode(name) + "&code=" + HttpUtility.UrlEncode(planCode), false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
