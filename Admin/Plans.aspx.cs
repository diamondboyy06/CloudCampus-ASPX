using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class AdminPlans : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack)
            {
                var added = Request.QueryString["added"];
                var code = Request.QueryString["code"];
                if (!string.IsNullOrWhiteSpace(added))
                    ShowMsg("Đã thêm gói mới: " + added + (!string.IsNullOrWhiteSpace(code) ? " (Mã gói: " + code + ")" : "") + ".", true);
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
            gv.DataSource = DataAccess.Query("SELECT * FROM Plans ORDER BY BillingCycle, PricePerMonth, PlanId");
            gv.DataBind();
        }

        protected string FormatSalePrice(object priceObj, object saleObj, object cycleObj)
        {
            decimal original = Convert.ToDecimal(priceObj);
            int sale = PlanPricing.ClampSale(saleObj);
            string cycle = PlanPricing.NormalizeCycle(cycleObj);
            string suffix = cycle == "Yearly" ? "/năm" : "/tháng";
            decimal finalPrice = PlanPricing.EffectivePrice(original, sale);
            if (sale > 0)
                return "<span style=\"color:var(--primary)\">" + finalPrice.ToString("N0") + " đ" + suffix + "</span> <span class=\"badge running\">-" + sale + "%</span>";
            return finalPrice.ToString("N0") + " đ" + suffix;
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
            var updates = new System.Collections.Generic.List<Tuple<int, string, decimal, int, string, bool>>();
            foreach (GridViewRow row in gv.Rows)
            {
                if (row.RowType != DataControlRowType.DataRow) continue;
                int planId = Convert.ToInt32(gv.DataKeys[row.RowIndex].Value);
                var ddlCycle = (DropDownList)row.FindControl("ddlCycle");
                var txtPrice = (TextBox)row.FindControl("txtPrice");
                var txtSale = (TextBox)row.FindControl("txtSale");
                var ddlStatus = (DropDownList)row.FindControl("ddlStatus");

                decimal price;
                int sale;
                if (!TryNonNegativeVnd(txtPrice.Text.Trim(), out price))
                {
                    ShowMsg("Gói #" + planId + ": Giá gốc phải là số nguyên VND không âm (không dùng dấu chấm/phẩy như 199.000).", false);
                    return;
                }
                if (!TrySalePercent(txtSale.Text.Trim(), out sale))
                {
                    ShowMsg("Gói #" + planId + ": Sale (%) phải từ 0 đến 90.", false);
                    return;
                }
                string cycle = PlanPricing.NormalizeCycle(ddlCycle.SelectedValue);
                string status = PlanPricing.NormalizePlanStatus(ddlStatus.SelectedValue, true);
                bool active = status == "Active";
                updates.Add(Tuple.Create(planId, cycle, price, sale, status, active));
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
                            string curName = null;
                            string curCycle = null;
                            bool found = false;
                            using (var selCmd = new System.Data.SqlClient.SqlCommand(
                                "SELECT Name, BillingCycle FROM Plans WITH (UPDLOCK, HOLDLOCK) WHERE PlanId=@id", conn, tx))
                            {
                                selCmd.Parameters.AddWithValue("@id", u.Item1);
                                using (var rd = selCmd.ExecuteReader())
                                {
                                    if (rd.Read())
                                    {
                                        found = true;
                                        curName = Convert.ToString(rd["Name"]);
                                        curCycle = PlanPricing.NormalizeCycle(rd["BillingCycle"]);
                                    }
                                }
                            }
                            if (!found)
                            {
                                tx.Rollback();
                                ShowMsg("Gói #" + u.Item1 + " không còn tồn tại; chưa lưu thay đổi nào.", false);
                                Bind();
                                return;
                            }
                            if (!string.Equals(curCycle, u.Item2, StringComparison.OrdinalIgnoreCase))
                            {
                                int hasActiveVm;
                                using (var vmCmd = new System.Data.SqlClient.SqlCommand(
                                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM VirtualMachines WITH (UPDLOCK, HOLDLOCK) WHERE PlanId=@id AND Status<>'Cancelled') THEN 1 ELSE 0 END",
                                    conn, tx))
                                {
                                    vmCmd.Parameters.AddWithValue("@id", u.Item1);
                                    hasActiveVm = Convert.ToInt32(vmCmd.ExecuteScalar());
                                }
                                if (hasActiveVm == 1)
                                {
                                    tx.Rollback();
                                    ShowMsg("Gói " + EntityCode.PlanCode(u.Item1) + " (" + curName + ") đang có máy ảo hoạt động, không thể thay đổi chu kỳ thanh toán. Vui lòng tạo gói mới.", false);
                                    Bind();
                                    return;
                                }
                            }

                            using (var cmd = new System.Data.SqlClient.SqlCommand(
                                "UPDATE Plans SET BillingCycle=@Cycle, PricePerMonth=@Price, SalePercent=@Sale, PlanStatus=@Status, IsActive=@Active WHERE PlanId=@id", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@Cycle", u.Item2);
                                cmd.Parameters.AddWithValue("@Price", u.Item3);
                                cmd.Parameters.AddWithValue("@Sale", u.Item4);
                                cmd.Parameters.AddWithValue("@Status", u.Item5);
                                cmd.Parameters.AddWithValue("@Active", u.Item6);
                                cmd.Parameters.AddWithValue("@id", u.Item1);
                                if (cmd.ExecuteNonQuery() != 1)
                                {
                                    tx.Rollback();
                                    ShowMsg("Gói #" + u.Item1 + " không còn tồn tại; chưa lưu thay đổi nào.", false);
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
            AuditLog.Write("AdminBulkUpdate", "Plans count=" + updates.Count);
            IsEditMode = false;
            Bind();
            ShowMsg("Đã lưu thay đổi cho " + updates.Count + " gói dịch vụ.", true);
        }
    }
}
