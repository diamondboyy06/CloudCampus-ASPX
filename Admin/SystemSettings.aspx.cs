using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.UI;

namespace CloudCampus
{
    /// <summary>
    /// Cài đặt hệ thống cho Admin: bảo trì (chỉ hiện banner trên Status.aspx,
    /// không khóa đăng nhập/thuê máy), % giảm theo kỳ thuê (áp vào hiển thị
    /// giá ở thẻ gói qua PlanPricing) và thưởng giới thiệu (áp vào con số mô
    /// phỏng ở trang Referral, chưa cộng ví thật). Đây là cài đặt mô phỏng
    /// cho demo. Giá trị lưu ở bảng Settings qua helper SystemSettings.
    /// </summary>
    public partial class AdminSystemSettings : Page
    {
        // Trùng nội dung mặc định của helper SystemSettings để form và
        // banner trên Status.aspx không lệch nhau.
        private const string DefaultMaintenanceMessage =
            "Hệ thống đang bảo trì theo kế hoạch. Máy ảo hiện tại vẫn hoạt động; " +
            "vui lòng quay lại sau ít phút.";
        private const int DefaultDiscount3 = 5;
        private const int DefaultDiscount6 = 10;
        private const int DefaultDiscount12 = 15;
        private const int DefaultReferralReward = 20000;

        private const int MaxDiscountPercent = 90;
        private const int MaxReferralReward = 10000000;
        private const int MaxMessageLength = 300;

        private const string MigrationHint =
            "Bảng Settings chưa sẵn sàng nên chưa lưu được cài đặt. " +
            "Hãy chạy migration tạo bảng Settings theo hướng dẫn trong README " +
            "rồi tải lại trang.";

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Admin);
            if (!IsPostBack) LoadSettings();
            if (!SystemSettings.IsAvailable())
            {
                btnSave.Enabled = false;
                ShowMessage("msg-error", MigrationHint);
            }
        }

        private void LoadSettings()
        {
            // Get* fail-safe: DB/bảng chưa sẵn sàng thì trả giá trị mặc định.
            // Message gán thẳng vào TextBox.Text (Web Forms tự encode khi render).
            chkMaintenance.Checked =
                SystemSettings.GetBool(SystemSettings.MaintenanceMode, false);
            txtMaintenanceMessage.Text = SystemSettings.Get(
                SystemSettings.MaintenanceMessage, DefaultMaintenanceMessage);
            txtDiscount3.Text = SystemSettings.GetInt(
                SystemSettings.TermDiscount3M, DefaultDiscount3)
                .ToString(CultureInfo.InvariantCulture);
            txtDiscount6.Text = SystemSettings.GetInt(
                SystemSettings.TermDiscount6M, DefaultDiscount6)
                .ToString(CultureInfo.InvariantCulture);
            txtDiscount12.Text = SystemSettings.GetInt(
                SystemSettings.TermDiscount12M, DefaultDiscount12)
                .ToString(CultureInfo.InvariantCulture);
            txtReferralReward.Text = SystemSettings.GetInt(
                SystemSettings.ReferralReward, DefaultReferralReward)
                .ToString(CultureInfo.InvariantCulture);
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            // Kiểm tra lại quyền trong handler, không chỉ dựa vào Page_Load.
            AuthHelper.RequireRole(Roles.Admin);

            if (!SystemSettings.IsAvailable())
            {
                btnSave.Enabled = false;
                ShowMessage("msg-error", MigrationHint);
                return;
            }

            // Validate toàn bộ ở server trước khi ghi bất cứ khóa nào.
            var errors = new List<string>();
            int discount3, discount6, discount12, referralReward;
            var ok3 = TryParseDiscount(txtDiscount3.Text, "kỳ 3 tháng",
                                       out discount3, errors);
            var ok6 = TryParseDiscount(txtDiscount6.Text, "kỳ 6 tháng",
                                       out discount6, errors);
            var ok12 = TryParseDiscount(txtDiscount12.Text, "kỳ 12 tháng",
                                        out discount12, errors);
            if (ok3 && ok6 && ok12 && !(discount3 <= discount6 && discount6 <= discount12))
                errors.Add("Mức giảm không được giảm dần theo kỳ dài hơn: " +
                           "cần giảm kỳ 3 tháng ≤ kỳ 6 tháng ≤ kỳ 12 tháng " +
                           "(đang nhập " + discount3 + "% / " + discount6 +
                           "% / " + discount12 + "%).");

            if (!int.TryParse((txtReferralReward.Text ?? "").Trim(),
                              NumberStyles.Integer, CultureInfo.InvariantCulture,
                              out referralReward)
                || referralReward < 0 || referralReward > MaxReferralReward)
                errors.Add("Thưởng giới thiệu phải là số nguyên từ 0 đến " +
                           MaxReferralReward.ToString("N0", CultureInfo.InvariantCulture) +
                           " đ/người.");

            var maintenance = chkMaintenance.Checked;
            var message = (txtMaintenanceMessage.Text ?? "").Trim();
            if (message.Length > MaxMessageLength)
                message = message.Substring(0, MaxMessageLength);
            if (maintenance && message.Length == 0)
                message = DefaultMaintenanceMessage;

            if (errors.Count > 0)
            {
                ShowMessage("msg-error", string.Join(" ", errors.ToArray()));
                return;
            }

            try
            {
                var pairs = new KeyValuePair<string, string>[]
                {
                    new KeyValuePair<string, string>(SystemSettings.MaintenanceMode, maintenance ? "1" : "0"),
                    new KeyValuePair<string, string>(SystemSettings.MaintenanceMessage, message),
                    new KeyValuePair<string, string>(SystemSettings.TermDiscount3M, discount3.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>(SystemSettings.TermDiscount6M, discount6.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>(SystemSettings.TermDiscount12M, discount12.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>(SystemSettings.ReferralReward, referralReward.ToString(CultureInfo.InvariantCulture))
                };

                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            foreach (var kv in pairs)
                            {
                                using (var cmd = new System.Data.SqlClient.SqlCommand(
                                    "MERGE Settings WITH (HOLDLOCK) AS target " +
                                    "USING (SELECT @key AS [Key]) AS source ON target.[Key] = source.[Key] " +
                                    "WHEN MATCHED THEN UPDATE SET [Value]=@value " +
                                    "WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (@key, @value);",
                                    conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@key", kv.Key);
                                    cmd.Parameters.AddWithValue("@value", kv.Value ?? string.Empty);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            tx.Commit();
                            foreach (var kv in pairs)
                            {
                                System.Web.HttpRuntime.Cache.Remove("CC_SETTING_" + kv.Key);
                            }
                        }
                        catch
                        {
                            try { tx.Rollback(); } catch { }
                            throw;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Không lộ chi tiết lỗi database ra giao diện.
                ShowMessage("msg-error", MigrationHint);
                return;
            }

            AuditLog.Write("UpdateSystemSettings",
                "maintenance=" + (maintenance ? "1" : "0") +
                " discount3=" + discount3 + "% discount6=" + discount6 +
                "% discount12=" + discount12 + "% referralReward=" +
                referralReward + " message=\"" + message + "\"");

            // Đồng bộ form với giá trị đã lưu (message mặc định/cắt 300 ký tự).
            txtMaintenanceMessage.Text = message;
            ShowMessage("msg-ok", "Đã lưu cài đặt hệ thống.");
        }

        private static bool TryParseDiscount(string raw, string termLabel,
                                             out int value, List<string> errors)
        {
            if (!int.TryParse((raw ?? "").Trim(), NumberStyles.Integer,
                              CultureInfo.InvariantCulture, out value)
                || value < 0 || value > MaxDiscountPercent)
            {
                errors.Add("Giảm " + termLabel + " phải là số nguyên từ 0 đến " +
                           MaxDiscountPercent + "%.");
                value = 0;
                return false;
            }
            return true;
        }

        protected void btnLogout_Click(object sender, EventArgs e)
        {
            AuditLog.Write("Logout", AuthHelper.CurrentUserName);
            AuthHelper.SignOut();
            Response.Redirect("~/Default.aspx");
        }

        private void ShowMessage(string cssClass, string text)
        {
            lblMsg.Visible = true;
            lblMsg.CssClass = cssClass;
            // Text của Label không tự encode: encode mọi chuỗi (kể cả chuỗi
            // chứa giá trị người dùng nhập) trước khi hiển thị.
            lblMsg.Text = Server.HtmlEncode(text);
        }
    }
}
