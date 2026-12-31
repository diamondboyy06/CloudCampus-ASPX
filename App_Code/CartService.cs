using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace CloudCampus
{
    [Serializable]
    public class CartItem
    {
        public string ItemId { get; set; }
        public int PlanId { get; set; }
        public string PlanName { get; set; }
        public string Category { get; set; }
        public string BillingCycle { get; set; }
        public int SalePercent { get; set; }
        public int Months { get; set; }
        public decimal PricePerMonth { get; set; }
        public string CouponCode { get; set; }
        public string OsName { get; set; }
        public DateTime AddedAt { get; set; }

        public decimal EstimatedSubtotal
        {
            get { return PricePerMonth * Months; }
        }
    }

    /// <summary>
    /// Quản lý giỏ hàng thuê dịch vụ lưu theo Session (không cần thay đổi schema DB).
    /// Giá thực tế và coupon luôn được kiểm chứng lại ở server khi thanh toán
    /// qua ProvisioningService.RentMachine.
    /// </summary>
    public static class CartService
    {
        private const string SessionKey = "CC_CART_ITEMS";
        private const int MaxCartItems = 50;

        public static List<CartItem> GetItems()
        {
            var ctx = HttpContext.Current;
            if (ctx == null || ctx.Session == null) return new List<CartItem>();
            var list = ctx.Session[SessionKey] as List<CartItem>;
            if (list == null)
            {
                list = new List<CartItem>();
                ctx.Session[SessionKey] = list;
            }
            return list;
        }

        public static int Count
        {
            get { return GetItems().Count; }
        }

        public static void Add(CartItem item)
        {
            if (item == null || item.PlanId <= 0 || item.PricePerMonth < 0) return;
            var list = GetItems();
            var normCoupon = (item.CouponCode ?? "").Trim().ToUpperInvariant();
            var normOs = string.IsNullOrWhiteSpace(item.OsName) ? "Ubuntu 22.04" : item.OsName.Trim();
            if (normOs.Length > 50) normOs = normOs.Substring(0, 50);
            var normCycle = PlanPricing.NormalizeCycle(item.BillingCycle);
            var normMonths = (item.Months < 1 || item.Months > 12) ? 1 : item.Months;

            var existing = list.FirstOrDefault(x =>
                x.PlanId == item.PlanId &&
                string.Equals(PlanPricing.NormalizeCycle(x.BillingCycle), normCycle, StringComparison.OrdinalIgnoreCase) &&
                string.Equals((x.CouponCode ?? "").Trim(), normCoupon, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.OsName ?? "", normOs, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.Months = (int)Math.Min(12L, (long)existing.Months + normMonths);
                existing.AddedAt = DateTime.Now;
                return;
            }

            if (list.Count >= MaxCartItems) return;

            var clone = new CartItem
            {
                ItemId = Guid.NewGuid().ToString("N"),
                PlanId = item.PlanId,
                PlanName = item.PlanName,
                Category = item.Category,
                BillingCycle = normCycle,
                SalePercent = PlanPricing.ClampSale(item.SalePercent),
                Months = normMonths,
                PricePerMonth = item.PricePerMonth,
                CouponCode = normCoupon,
                OsName = normOs,
                AddedAt = DateTime.Now
            };
            list.Add(clone);
        }

        public static void Remove(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return;
            var list = GetItems();
            list.RemoveAll(x => x.ItemId == itemId);
        }

        public static void Clear()
        {
            GetItems().Clear();
        }
    }
}
