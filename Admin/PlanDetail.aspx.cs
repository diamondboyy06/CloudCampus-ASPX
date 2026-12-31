using System;
using System.Web;
using System.Web.UI;

namespace CloudCampus
{
    public partial class AdminPlanDetail : Page
    {
        private int PlanId
        {
            get
            {
                int id;
                return int.TryParse(Request.QueryString["id"], out id) ? id : 0;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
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
            var dt = DataAccess.Query("SELECT * FROM Plans WHERE PlanId=@id",
                DataAccess.Param("@id", PlanId));
            if (dt.Rows.Count == 0)
            {
                pnlForm.Visible = false;
                lblPlanId.Text = "—";
                ShowMsg("Không tìm thấy gói dịch vụ.", false);
                return;
            }

            var r = dt.Rows[0];
            pnlForm.Visible = true;
            lblPlanId.Text = "<code class=\"mono vm-code\" style=\"vertical-align:middle\">" +
                HttpUtility.HtmlEncode(EntityCode.PlanCode(PlanId)) + "</code>";
            txtName.Text = Convert.ToString(r["Name"]);
            string cat = Convert.ToString(r["Category"]);
            if (ddlCategory.Items.FindByValue(cat) != null) ddlCategory.SelectedValue = cat;
            string cycle = PlanPricing.NormalizeCycle(r["BillingCycle"]);
            ddlBillingCycle.SelectedValue = cycle;
            txtCpuCores.Text = Convert.ToString(r["CpuCores"]);
            txtRamGb.Text = Convert.ToString(r["RamGb"]);
            txtSsdGb.Text = Convert.ToString(r["SsdGb"]);
            txtGpuCount.Text = Convert.ToString(r["GpuCount"]);
            decimal price = Convert.ToDecimal(r["PricePerMonth"]);
            int sale = PlanPricing.ClampSale(r["SalePercent"]);
            txtPricePerHour.Text = Convert.ToDecimal(r["PricePerHour"]).ToString("0");
            txtPricePerMonth.Text = price.ToString("0");
            txtSalePercent.Text = sale.ToString();
            txtDescription.Text = r["Description"] == DBNull.Value ? "" : Convert.ToString(r["Description"]);
            string planStatus = PlanPricing.NormalizePlanStatus(r["PlanStatus"], r["IsActive"]);
            ddlPlanStatus.SelectedValue = planStatus;
            UpdatePreview(price, sale, cycle);
        }

        private void UpdatePreview(decimal original, int sale, string cycle)
        {
            decimal finalPrice = PlanPricing.EffectivePrice(original, sale);
            string unit = cycle == "Yearly" ? "đ/năm" : "đ/tháng";
            lblPreviewPrice.Text = finalPrice.ToString("N0") + " " + unit;
            lblPreviewSale.Text = sale > 0
                ? "<span class=\"pl-sale-badge\">SALE -" + sale + "%</span>"
                : "<span class=\"badge stopped\">Không sale</span>";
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

        private static bool IsValidCategory(string category)
        {
            return category == "VPS" || category == "GPU" ||
                   category == "Storage" || category == "API";
        }

        private static bool TrySalePercent(object value, out int pct)
        {
            return int.TryParse(Convert.ToString(value), out pct) && pct >= 0 && pct <= 90;
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            int cpu, ram, ssd, gpu, salePct; decimal priceHour, priceMonth;
            var name = txtName.Text.Trim();
            var category = ddlCategory.SelectedValue;
            var cycle = PlanPricing.NormalizeCycle(ddlBillingCycle.SelectedValue);
            var desc = txtDescription.Text.Trim();

            if (PlanId <= 0)
            {
                ShowMsg("Mã gói dịch vụ không hợp lệ.", false);
                return;
            }

            if (name.Length == 0 || name.Length > 100 || desc.Length > 500 || !IsValidCategory(category) ||
                !TryNonNegativeInt(txtCpuCores.Text, out cpu) ||
                !TryNonNegativeInt(txtRamGb.Text, out ram) ||
                !TryNonNegativeInt(txtSsdGb.Text, out ssd) ||
                !TryNonNegativeInt(txtGpuCount.Text, out gpu) ||
                !TrySalePercent(txtSalePercent.Text, out salePct))
            {
                ShowMsg("Dữ liệu không hợp lệ: tên tối đa 100 ký tự, mô tả tối đa 500 ký tự, cấu hình không âm và Sale từ 0 đến 90%.", false);
                return;
            }
            if (!TryNonNegativeVnd(txtPricePerHour.Text, out priceHour) ||
                !TryNonNegativeVnd(txtPricePerMonth.Text, out priceMonth))
            {
                ShowMsg("Giá phải là số nguyên VND không âm (chỉ nhập chữ số, không dùng dấu chấm/phẩy như 199.000).", false);
                return;
            }
            int dupCount = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Plans WHERE Name=@Name AND PlanId<>@id",
                DataAccess.Param("@Name", name),
                DataAccess.Param("@id", PlanId)));
            if (dupCount > 0)
            {
                ShowMsg("Tên gói \"" + name + "\" đã tồn tại ở gói khác.", false);
                return;
            }

            string planStatus = PlanPricing.NormalizePlanStatus(ddlPlanStatus.SelectedValue, true);
            bool isActive = planStatus == "Active";

            int rows = DataAccess.Execute(
                "UPDATE Plans SET Name=@Name, Category=@Category, BillingCycle=@Cycle, CpuCores=@CpuCores, RamGb=@RamGb, " +
                "SsdGb=@SsdGb, GpuCount=@GpuCount, PricePerHour=@PricePerHour, PricePerMonth=@PricePerMonth, " +
                "SalePercent=@SalePercent, Description=@Description, PlanStatus=@Status, IsActive=@IsActive WHERE PlanId=@id",
                DataAccess.Param("@Name", name), DataAccess.Param("@Category", category),
                DataAccess.Param("@Cycle", cycle),
                DataAccess.Param("@CpuCores", cpu), DataAccess.Param("@RamGb", ram),
                DataAccess.Param("@SsdGb", ssd), DataAccess.Param("@GpuCount", gpu),
                DataAccess.Param("@PricePerHour", priceHour), DataAccess.Param("@PricePerMonth", priceMonth),
                DataAccess.Param("@SalePercent", salePct),
                DataAccess.Param("@Description", desc.Length == 0 ? (object)DBNull.Value : desc),
                DataAccess.Param("@Status", planStatus),
                DataAccess.Param("@IsActive", isActive),
                DataAccess.Param("@id", PlanId));
            if (rows != 1)
            {
                ShowMsg("Không tìm thấy gói dịch vụ để cập nhật (có thể đã bị xóa).", false);
                return;
            }

            AuditLog.Write("AdminUpdate", "Plans " + EntityCode.PlanCode(PlanId) + " status=" + planStatus + " sale=" + salePct + "%");
            UpdatePreview(priceMonth, salePct, cycle);
            ShowMsg("Đã lưu thay đổi gói " + EntityCode.PlanCode(PlanId) + " (" + PlanPricing.PlanStatusLabel(planStatus) + ").", true);
        }
    }
}
