using System;
using System.Globalization;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class AdminCoupons : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        { AuthHelper.RequireRole(Roles.Admin); if (!IsPostBack) Bind(); }

        private void Bind()
        { gv.DataSource = DataAccess.Query("SELECT * FROM Coupons ORDER BY CouponId DESC"); gv.DataBind(); }

        private void ShowMsg(string text, bool ok)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
        }

        private static bool TryParseCoupon(object codeValue, object discountValue,
            object maxUsesValue, object expiresValue,
            out string code, out int discount, out int maxUses, out DateTime expiresAt)
        {
            code = Convert.ToString(codeValue).Trim().ToUpperInvariant();
            discount = 0; maxUses = 0; expiresAt = DateTime.MinValue;
            return code.Length > 0 && code.Length <= 50 &&
                   int.TryParse(Convert.ToString(discountValue), out discount) &&
                   discount >= 1 && discount <= 100 &&
                   int.TryParse(Convert.ToString(maxUsesValue), out maxUses) && maxUses > 0 &&
                   DateTime.TryParse(Convert.ToString(expiresValue),
                       CultureInfo.InvariantCulture, DateTimeStyles.None, out expiresAt);
        }

        protected void btnAdd_Click(object sender, EventArgs e)
        {
            string code; int discount, maxUses; DateTime expiresAt;
            if (!TryParseCoupon(txtCode.Text, txtDiscountPercent.Text, txtMaxUses.Text, txtExpiresAt.Text,
                    out code, out discount, out maxUses, out expiresAt))
            { ShowMsg("Mã giảm giá không hợp lệ: cần mã, giảm 1-100%, MaxUses > 0 và ngày hết hạn hợp lệ.", false); return; }
            if (expiresAt.Date < DateTime.Today)
            { ShowMsg("Ngày hết hạn không được nhỏ hơn ngày hôm nay.", false); return; }
            expiresAt = expiresAt.Date.AddDays(1).AddSeconds(-1);

            var exists = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Coupons WHERE Code=@code", DataAccess.Param("@code", code)));
            if (exists > 0) { ShowMsg("Mã " + code + " đã tồn tại.", false); return; }

            DataAccess.Execute("INSERT INTO Coupons(Code,DiscountPercent,MaxUses,ExpiresAt) VALUES(@Code,@DiscountPercent,@MaxUses,@ExpiresAt)",
                DataAccess.Param("@Code", code), DataAccess.Param("@DiscountPercent", discount),
                DataAccess.Param("@MaxUses", maxUses), DataAccess.Param("@ExpiresAt", expiresAt));
            AuditLog.Write("AdminAdd", "Coupons " + code);
            ShowMsg("Đã thêm mã " + code + ".", true);
            Bind();
        }

        protected void gv_RowEditing(object sender, GridViewEditEventArgs e)
        { gv.EditIndex = e.NewEditIndex; Bind(); }

        protected void gv_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        { gv.EditIndex = -1; Bind(); }

        protected void gv_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            string code; int discount, maxUses; DateTime expiresAt;
            if (!TryParseCoupon(e.NewValues["Code"], e.NewValues["DiscountPercent"],
                    e.NewValues["MaxUses"], e.NewValues["ExpiresAt"],
                    out code, out discount, out maxUses, out expiresAt))
            {
                ShowMsg("Mã giảm giá không hợp lệ: cần mã, giảm 1-100%, MaxUses > 0 và ngày hết hạn hợp lệ.", false);
                e.Cancel = true;
                return;
            }

            var couponId = Convert.ToInt32(e.Keys[0]);
            var current = DataAccess.Query(
                "SELECT UsedCount FROM Coupons WHERE CouponId=@id", DataAccess.Param("@id", couponId));
            if (current.Rows.Count == 0)
            { ShowMsg("Mã giảm giá không còn tồn tại.", false); e.Cancel = true; return; }
            if (maxUses < Convert.ToInt32(current.Rows[0]["UsedCount"]))
            {
                ShowMsg("MaxUses không được nhỏ hơn số lượt đã dùng.", false);
                e.Cancel = true;
                return;
            }
            var duplicate = Convert.ToInt32(DataAccess.Scalar(
                "SELECT COUNT(*) FROM Coupons WHERE Code=@code AND CouponId<>@id",
                DataAccess.Param("@code", code), DataAccess.Param("@id", couponId)));
            if (duplicate > 0)
            { ShowMsg("Mã " + code + " đã tồn tại ở bản ghi khác.", false); e.Cancel = true; return; }

            expiresAt = expiresAt.Date.AddDays(1).AddSeconds(-1);
            var isActive = e.NewValues["IsActive"] != null && Convert.ToBoolean(e.NewValues["IsActive"]);
            DataAccess.Execute(
                "UPDATE Coupons SET Code=@Code, DiscountPercent=@DiscountPercent, MaxUses=@MaxUses, " +
                "ExpiresAt=@ExpiresAt, IsActive=@IsActive WHERE CouponId=@id",
                DataAccess.Param("@Code", code), DataAccess.Param("@DiscountPercent", discount),
                DataAccess.Param("@MaxUses", maxUses), DataAccess.Param("@ExpiresAt", expiresAt),
                DataAccess.Param("@IsActive", isActive), DataAccess.Param("@id", couponId));
            AuditLog.Write("AdminUpdate", "Coupons " + couponId);
            gv.EditIndex = -1;
            ShowMsg("Đã cập nhật mã " + code + ".", true);
            Bind();
        }

        protected void gv_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            // Chính sách không xóa cứng: chỉ cập nhật trạng thái IsActive để giữ lịch sử khuyến mãi.
            int couponId = Convert.ToInt32(e.Keys[0]);
            DataAccess.Execute("UPDATE Coupons SET IsActive = CASE WHEN IsActive=1 THEN 0 ELSE 1 END WHERE CouponId=@id",
                DataAccess.Param("@id", couponId));
            string code = EntityCode.CouponCode(couponId);
            AuditLog.Write("ToggleCouponStatus", code);
            ShowMsg("Đã cập nhật trạng thái mã " + code + " (lưu trữ an toàn, không xóa dữ liệu).", true);
            Bind();
        }
    }
}
