using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerPlans : Page
    {

        private string SelectedCycle
        {
            get { return Convert.ToString(ViewState["CycleFilter"] ?? ""); }
            set { ViewState["CycleFilter"] = value ?? ""; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                RequestToken.Get(ViewState); /* seed token ở GET: bấm đúp dùng chung token */
                Bind("");
            }
            UpdateCartBadge();
        }
        private void UpdateCartBadge()
        {
            int c = CartService.Count;
            lblCartCount.Text = c > 0 ? " (" + c + ")" : "";
        }
        private void Bind(string keyword)
        {
            string cycle = SelectedCycle;
            btnCycleAll.CssClass = cycle == "" ? "cycle-tab active" : "cycle-tab";
            btnCycleMonthly.CssClass = cycle == "Monthly" ? "cycle-tab active" : "cycle-tab";
            btnCycleYearly.CssClass = cycle == "Yearly" ? "cycle-tab active" : "cycle-tab";

            var dt = DataAccess.Query(
                "SELECT Plans.*" + PlanPricing.SlotColumn + "FROM Plans WHERE PlanStatus IN ('Active','Scheduled','OutOfStock') " +
                "AND (@cat='' OR Category=@cat) " +
                "AND (@cyc='' OR BillingCycle=@cyc) " +
                "AND (@kw='' OR Name LIKE '%' + @kw + '%' OR Description LIKE '%' + @kw + '%') " +
                "ORDER BY CASE PlanStatus WHEN 'Active' THEN 0 WHEN 'Scheduled' THEN 1 ELSE 2 END, BillingCycle, PricePerMonth",
                DataAccess.Param("@cat", ddlCategory.SelectedValue),
                DataAccess.Param("@cyc", cycle),
                DataAccess.Param("@kw", keyword));
            rptPlans.DataSource = dt;
            rptPlans.DataBind();
            pnlNoPlans.Visible = dt.Rows.Count == 0;
        }
        protected void btnCycle_Click(object sender, EventArgs e)
        {
            var btn = (LinkButton)sender;
            SelectedCycle = btn.CommandArgument;
            Bind(txtSearch.Text.Trim());
        }
        protected string CycleLabel(object cycleObj)
        {
            return PlanPricing.NormalizeCycle(cycleObj) == "Yearly" ? "Gói năm" : "Gói tháng";
        }
        protected string PriceUnit(object cycleObj)
        {
            return PlanPricing.NormalizeCycle(cycleObj) == "Yearly" ? "đ/năm" : "đ/tháng";
        }
        protected string QtyUnit(object cycleObj)
        {
            return PlanPricing.NormalizeCycle(cycleObj) == "Yearly" ? "năm" : "tháng";
        }
        protected string FormatFinalPrice(object priceObj, object saleObj)
        {
            decimal original = Convert.ToDecimal(priceObj);
            int sale = PlanPricing.ClampSale(saleObj);
            return PlanPricing.EffectivePrice(original, sale).ToString("N0");
        }
        protected string OriginalPriceHtml(object priceObj, object saleObj, object cycleObj)
        {
            int sale = PlanPricing.ClampSale(saleObj);
            if (sale <= 0) return "";
            decimal original = Convert.ToDecimal(priceObj);
            return "<div class=\"pl-price-old\">" + original.ToString("N0") + " " + PriceUnit(cycleObj) + "</div>";
        }
        protected string SaleBadgeHtml(object saleObj)
        {
            int sale = PlanPricing.ClampSale(saleObj);
            if (sale <= 0) return "";
            return "<span class=\"pl-sale-badge\">SALE -" + sale + "%</span>";
        }
        protected string SlotBadge(object item) { return PlanPricing.SlotBadge(item); }
        protected bool HasSlot(object item) { return PlanPricing.HasSlot(item); }
        protected string StatusOrSlotBadge(object item)
        {
            var row = (System.Data.DataRowView)item;
            string st = PlanPricing.NormalizePlanStatus(row["PlanStatus"], row["IsActive"]);
            if (st == "Active") return PlanPricing.SlotBadge(item);
            return PlanPricing.PlanStatusBadge(st);
        }
        protected bool CanOrder(object item)
        {
            var row = (System.Data.DataRowView)item;
            string st = PlanPricing.NormalizePlanStatus(row["PlanStatus"], row["IsActive"]);
            return st == "Active" && PlanPricing.HasSlot(item);
        }
        protected string OrderButtonText(object item)
        {
            var row = (System.Data.DataRowView)item;
            string st = PlanPricing.NormalizePlanStatus(row["PlanStatus"], row["IsActive"]);
            if (st == "Scheduled") return "Sắp mở bán";
            if (st == "OutOfStock") return "Hết hàng";
            if (!PlanPricing.HasSlot(item)) return "Hết slot";
            return "Thuê ngay";
        }
        protected string TermPrices(object item) { return PlanPricing.TermPricesText(item); }

        protected string CategorySlug(object catObj)
        {
            var cat = (Convert.ToString(catObj) ?? "").Trim().ToLowerInvariant();
            if (cat == "gpu" || cat == "vps" || cat == "storage" || cat == "api") return cat;
            return "vps";
        }

        protected string CategoryIcon(object catObj)
        {
            switch (CategorySlug(catObj))
            {
                case "gpu":
                    return "<svg width=\"13\" height=\"13\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><polygon points=\"13 2 3 14 12 14 11 22 21 10 12 10 13 2\"/></svg>";
                case "storage":
                    return "<svg width=\"13\" height=\"13\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><ellipse cx=\"12\" cy=\"5\" rx=\"9\" ry=\"3\"/><path d=\"M21 12c0 1.66-4 3-9 3s-9-1.34-9-3\"/><path d=\"M3 5v14c0 1.66 4 3 9 3s9-1.34 9-3V5\"/></svg>";
                case "api":
                    return "<svg width=\"13\" height=\"13\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><polyline points=\"16 18 22 12 16 6\"/><polyline points=\"8 6 2 12 8 18\"/></svg>";
                default:
                    return "<svg width=\"13\" height=\"13\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><rect x=\"2\" y=\"3\" width=\"20\" height=\"7\" rx=\"2\"/><rect x=\"2\" y=\"14\" width=\"20\" height=\"7\" rx=\"2\"/></svg>";
            }
        }
        protected void btnSearch_Click(object sender, EventArgs e) { Bind(txtSearch.Text.Trim()); }
        protected void rptPlans_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "AddToCart" && e.CommandName != "Rent") return;
            int planId = Convert.ToInt32(e.CommandArgument);
            string monthsRaw = ((TextBox)e.Item.FindControl("txtMonths")).Text.Trim();
            int months;
            if (!int.TryParse(monthsRaw, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out months)
                || months < 1 || months > 12)
            {
                lblMsg.Visible = true;
                lblMsg.CssClass = "msg-error";
                lblMsg.Text = "Số lượng kỳ (tháng/năm) phải là số nguyên từ 1 đến 12.";
                return;
            }
            var coupon = ((TextBox)e.Item.FindControl("txtCoupon")).Text;

            if (e.CommandName == "AddToCart")
            {
                AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
                var dt = DataAccess.Query(
                    "SELECT PlanId, Name, Category, BillingCycle, PricePerMonth, SalePercent FROM Plans WHERE PlanId=@pid AND IsActive=1 AND PlanStatus='Active'",
                    DataAccess.Param("@pid", planId));
                if (dt.Rows.Count == 0)
                {
                    lblMsg.Visible = true;
                    lblMsg.CssClass = "msg-error";
                    lblMsg.Text = "Không tìm thấy gói dịch vụ.";
                    return;
                }
                var row = dt.Rows[0];
                int salePct = PlanPricing.ClampSale(row["SalePercent"]);
                string cycle = PlanPricing.NormalizeCycle(row["BillingCycle"]);
                decimal effective = PlanPricing.EffectivePrice(Convert.ToDecimal(row["PricePerMonth"]), salePct);
                CartService.Add(new CartItem
                {
                    PlanId = planId,
                    PlanName = Convert.ToString(row["Name"]),
                    Category = Convert.ToString(row["Category"]),
                    BillingCycle = cycle,
                    SalePercent = salePct,
                    PricePerMonth = effective,
                    Months = months,
                    CouponCode = coupon,
                    OsName = "Ubuntu 22.04"
                });
                UpdateCartBadge();
                lblMsg.Visible = true;
                lblMsg.CssClass = "msg-ok";
                string unit = cycle == "Yearly" ? "năm" : "tháng";
                lblMsg.Text = "Đã thêm \"" + HttpUtility.HtmlEncode(Convert.ToString(row["Name"])) + "\" (" + months + " " + unit + ") vào giỏ hàng.";
                return;
            }

            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (e.CommandName != "Rent") return;
            var error = ProvisioningService.RentMachine(AuthHelper.CurrentUserId.Value,
                planId, months, "Ubuntu 22.04", coupon,
                RequestToken.Get(ViewState));
            if (error == null || RequestToken.IsDuplicateMessage(error))
                RequestToken.Rotate(ViewState);
            lblMsg.Visible = true;
            lblMsg.CssClass = error == null ? "msg-ok" : "msg-error";
            lblMsg.Text = error ?? "Thuê máy thành công! Xem ở trang Máy của tôi.";
        }
    }
}
