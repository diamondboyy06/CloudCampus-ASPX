using System;
using System.Data;
using System.Web;

namespace CloudCampus
{
    // Bài học EZYCLOUDX: trạng thái slot + giá theo kỳ dài.
    public static class PlanPricing
    {
        // Cột HasSlot: tồn tại ít nhất một Node đang active có đủ
        // CPU/RAM/SSD/GPU trống cho cấu hình gói hay không (1 = còn slot),
        // khớp với logic cấp phát trên một Node duy nhất.
        public const string SlotColumn =
            ", CASE WHEN EXISTS (" +
            "SELECT 1 FROM Nodes n WHERE n.IsActive=1 " +
            "AND n.CpuTotal-n.CpuUsed>=Plans.CpuCores " +
            "AND n.RamTotalGb-n.RamUsedGb>=Plans.RamGb " +
            "AND n.SsdTotalGb-n.SsdUsedGb>=Plans.SsdGb " +
            "AND n.GpuTotal-n.GpuUsed>=Plans.GpuCount" +
            ") THEN 1 ELSE 0 END AS HasSlot ";

        public static bool HasSlot(object dataItem)
        {
            var row = (DataRowView)dataItem;
            return row.Row.Table.Columns.Contains("HasSlot")
                && Convert.ToInt32(row["HasSlot"]) == 1;
        }

        public static string SlotBadge(object dataItem)
        {
            return HasSlot(dataItem)
                ? "<span class=\"badge slot\">Còn slot</span>"
                : "<span class=\"badge noslot\">Hết slot</span>";
        }

        // Giá kỳ 1/3/6/12 tháng; % giảm kỳ dài đọc từ cài đặt hệ thống
        // (Admin/SystemSettings.aspx), mặc định mô phỏng 0/5/10/15% khi
        // database cũ chưa có bảng Settings. Kẹp 0-90 để giá không âm.
        private static int TermDiscount(string key, int defaultPercent)
        {
            var value = SystemSettings.GetInt(key, defaultPercent);
            return Math.Max(0, Math.Min(90, value));
        }

        public static int GetTermDiscountPercent(int months)
        {
            if (months >= 12) return TermDiscount(SystemSettings.TermDiscount12M, 15);
            if (months >= 6) return TermDiscount(SystemSettings.TermDiscount6M, 10);
            if (months >= 3) return TermDiscount(SystemSettings.TermDiscount3M, 5);
            return 0;
        }

        public static int GetTermDiscountPercent(int months, string billingCycle)
        {
            if (string.Equals(NormalizeCycle(billingCycle), "Yearly", StringComparison.OrdinalIgnoreCase))
                return 0;
            return GetTermDiscountPercent(months);
        }

        public static string NormalizeCycle(object value)
        {
            var s = (Convert.ToString(value) ?? "").Trim();
            return string.Equals(s, "Yearly", StringComparison.OrdinalIgnoreCase) ? "Yearly" : "Monthly";
        }

        public static string NormalizePlanStatus(object statusObj, object isActiveObj)
        {
            var s = (Convert.ToString(statusObj) ?? "").Trim();
            if (s == "Active" || s == "Scheduled" || s == "OutOfStock" || s == "Discontinued")
                return s;
            bool active = isActiveObj != null && isActiveObj != DBNull.Value && Convert.ToBoolean(isActiveObj);
            return active ? "Active" : "Discontinued";
        }

        public static string PlanStatusLabel(string status)
        {
            switch (status)
            {
                case "Active": return "Đang bán";
                case "Scheduled": return "Sắp bán (đã lên lịch)";
                case "OutOfStock": return "Hết hàng (chờ bổ sung)";
                case "Discontinued": return "Ngừng bán";
                default: return "Ngừng bán";
            }
        }

        public static string PlanStatusBadge(string status)
        {
            switch (status)
            {
                case "Active":
                    return "<span class=\"badge slot\">Đang bán</span>";
                case "Scheduled":
                    return "<span class=\"badge suspended\">Sắp bán</span>";
                case "OutOfStock":
                    return "<span class=\"badge noslot\">Hết hàng</span>";
                default:
                    return "<span class=\"badge stopped\">Ngừng bán</span>";
            }
        }

        public static int ClampSale(object value)
        {
            int pct = 0;
            if (value != null && value != DBNull.Value) int.TryParse(Convert.ToString(value), out pct);
            return Math.Max(0, Math.Min(90, pct));
        }

        public static decimal EffectivePrice(decimal originalPrice, int salePercent)
        {
            int pct = Math.Max(0, Math.Min(90, salePercent));
            return Math.Round(originalPrice * (100 - pct) / 100m, 0);
        }

        public static string TermPricesText(object dataItem)
        {
            var row = (DataRowView)dataItem;
            decimal original = Convert.ToDecimal(row["PricePerMonth"]);
            int sale = row.Row.Table.Columns.Contains("SalePercent") ? ClampSale(row["SalePercent"]) : 0;
            string cycle = row.Row.Table.Columns.Contains("BillingCycle") ? NormalizeCycle(row["BillingCycle"]) : "Monthly";
            decimal unitPrice = EffectivePrice(original, sale);

            if (cycle == "Yearly")
            {
                decimal perMonthEq = Math.Round(unitPrice / 12m, 0);
                string txt = "Gói năm (12 tháng): <b>" + unitPrice.ToString("N0") + " đ/năm</b><br />" +
                             "Tương đương khoảng <b>" + perMonthEq.ToString("N0") + " đ/tháng</b>";
                if (sale > 0)
                    txt += "<br />Tiết kiệm: <b>" + (original - unitPrice).ToString("N0") + " đ</b> (-" + sale + "%)";
                return txt;
            }

            int[] months = { 1, 3, 6, 12 };
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < months.Length; i++)
            {
                int disc = GetTermDiscountPercent(months[i], cycle);
                decimal total = Math.Round(unitPrice * months[i] * (100 - disc) / 100m, 0);
                string label = months[i] + " tháng: <b>" + total.ToString("N0") + " đ</b>";
                if (disc > 0) label += " (giảm " + disc + "%)";
                parts.Add(label);
            }
            return (sale > 0 ? "Giá theo kỳ (đã áp Sale -" + sale + "%):<br />" : "Giá theo kỳ (giảm mô phỏng):<br />")
                + string.Join("<br />", parts);
        }
    }
}
