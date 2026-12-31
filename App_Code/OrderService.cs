using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Web;

namespace CloudCampus
{
    public class OrderQuoteLine
    {
        public string ItemId { get; set; }
        public int PlanId { get; set; }
        public string PlanName { get; set; }
        public string Category { get; set; }
        public string BillingCycle { get; set; }
        public string OsName { get; set; }
        public int Months { get; set; }
        public decimal RawPrice { get; set; }
        public int SalePercent { get; set; }
        public decimal UnitPrice { get; set; }
        public int TermDiscountPercent { get; set; }
        public int CouponDiscountPercent { get; set; }
        public string CouponCode { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal LineTotal { get; set; }
        public bool IsAvailable { get; set; }
        public string StatusNote { get; set; }
    }

    public class OrderQuote
    {
        public List<OrderQuoteLine> Lines { get; set; }
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string CouponCode { get; set; }
        public string Error { get; set; }

        public OrderQuote()
        {
            Lines = new List<OrderQuoteLine>();
        }
    }

    public class OrderResult
    {
        public bool Success { get; set; }
        public int OrderId { get; set; }
        public decimal Amount { get; set; }
        public string Message { get; set; }
    }

    public static class OrderService
    {
        public static readonly string[] AllowedPaymentMethods = { "Wallet", "BankTransfer", "VNPaySim" };

        private static string NormalizePaymentMethod(string method)
        {
            string m = (method ?? "").Trim();
            foreach (var a in AllowedPaymentMethods)
            {
                if (string.Equals(a, m, StringComparison.OrdinalIgnoreCase)) return a;
            }
            return null;
        }

        private static string NormalizeOsName(string osName)
        {
            string s = (osName ?? "").Trim();
            if (s.Length == 0) return "Ubuntu 22.04";
            if (s.Length > 50) return s.Substring(0, 50);
            return s;
        }

        private static string Trunc(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length <= max ? s : s.Substring(0, max);
        }

        private static int NextSecureInt(int minInclusive, int maxExclusive)
        {
            int range = maxExclusive - minInclusive;
            if (range <= 1) return minInclusive;
            byte[] buf = new byte[4];
            uint limit = uint.MaxValue - (uint.MaxValue % (uint)range);
            using (var rng = new RNGCryptoServiceProvider())
            {
                uint val;
                do
                {
                    rng.GetBytes(buf);
                    val = BitConverter.ToUInt32(buf, 0);
                } while (val >= limit);
                return minInclusive + (int)(val % (uint)range);
            }
        }

        private static string GenerateUniqueIp(SqlConnection conn, SqlTransaction tx, int nodeId)
        {
            int octet3 = (Math.Abs(nodeId) % 250) + 1;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                string candidate = "10.10." + octet3 + "." + NextSecureInt(2, 250);
                using (var chk = new SqlCommand(
                    "SELECT COUNT(*) FROM VirtualMachines WHERE NodeId=@nid AND Status<>'Cancelled' AND IpAddress=@ip", conn, tx))
                {
                    chk.Parameters.AddWithValue("@nid", nodeId);
                    chk.Parameters.AddWithValue("@ip", candidate);
                    if (Convert.ToInt32(chk.ExecuteScalar()) == 0) return candidate;
                }
            }
            return "10.10." + octet3 + "." + NextSecureInt(2, 250);
        }

        private static void AuditTx(SqlConnection conn, SqlTransaction tx, int? userId, string action, string detail)
        {
            try
            {
                string ip = "";
                var ctx = HttpContext.Current;
                if (ctx != null && ctx.Request != null)
                {
                    ip = ctx.Request.UserHostAddress ?? "";
                }
                using (var cmd = new SqlCommand(
                    "INSERT INTO AuditLogs(UserId, Action, Detail, IpAddress) VALUES(@uid, @act, @det, @ip)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@uid", (object)userId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@act", Trunc(action, 100));
                    cmd.Parameters.AddWithValue("@det", Trunc(detail, 500));
                    cmd.Parameters.AddWithValue("@ip", Trunc(ip, 50));
                    cmd.ExecuteNonQuery();
                }
            }
            catch { }
        }

        private static string NormalizeIdempotencyKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            string k = key.Trim();
            return k.Length <= 64 ? k : EntityCode.HashSha256(k);
        }

        public static string PaymentMethodLabel(object methodObj)
        {
            string m = Convert.ToString(methodObj) ?? "";
            if (m == "Wallet") return "Ví CloudCampus";
            if (m == "BankTransfer") return "Chuyển khoản / VietQR";
            if (m == "VNPaySim") return "VNPay (Mô phỏng)";
            return m;
        }

        public static string OrderStatusLabel(object statusObj)
        {
            string s = Convert.ToString(statusObj) ?? "";
            if (s == "PendingPayment") return "Chờ thanh toán";
            if (s == "PendingApproval") return "Chờ duyệt";
            if (s == "Approved") return "Đã duyệt & Cấp máy";
            if (s == "Rejected") return "Từ chối";
            if (s == "Cancelled") return "Đã hủy";
            return s;
        }

        public static string RefundStatusLabel(object statusObj)
        {
            string s = Convert.ToString(statusObj) ?? "";
            if (s == "Pending") return "Chờ duyệt";
            if (s == "Approved") return "Đã hoàn tiền";
            if (s == "Rejected") return "Từ chối";
            if (s == "Cancelled") return "Đã hủy";
            return s;
        }

        /// <summary>
        /// Tính báo giá thời gian thực từ DB cho các mục trong giỏ hàng (không giữ chỗ, chỉ hiển thị Checkout).
        /// </summary>
        public static OrderQuote BuildLiveQuote(IList<CartItem> items, string globalCouponCode)
        {
            var quote = new OrderQuote();
            quote.CouponCode = (globalCouponCode ?? "").Trim().ToUpperInvariant();
            if (items == null || items.Count == 0)
            {
                quote.Error = "Giỏ hàng đang trống.";
                return quote;
            }

            foreach (var it in items)
            {
                var line = new OrderQuoteLine
                {
                    ItemId = it.ItemId,
                    PlanId = it.PlanId,
                    PlanName = it.PlanName,
                    Category = it.Category,
                    BillingCycle = PlanPricing.NormalizeCycle(it.BillingCycle),
                    OsName = NormalizeOsName(it.OsName),
                    Months = it.Months < 1 ? 1 : (it.Months > 12 ? 12 : it.Months),
                    IsAvailable = false
                };

                var pDt = DataAccess.Query(
                    "SELECT Plans.*" + PlanPricing.SlotColumn + "FROM Plans WHERE Plans.PlanId=@pid",
                    DataAccess.Param("@pid", it.PlanId));
                if (pDt.Rows.Count == 0)
                {
                    line.StatusNote = "Gói không còn tồn tại.";
                    quote.Lines.Add(line);
                    continue;
                }

                var pr = pDt.Rows[0];
                line.PlanName = Convert.ToString(pr["Name"]);
                line.Category = Convert.ToString(pr["Category"]);
                line.BillingCycle = PlanPricing.NormalizeCycle(pr["BillingCycle"]);
                line.RawPrice = Convert.ToDecimal(pr["PricePerMonth"]);
                line.SalePercent = PlanPricing.ClampSale(pr["SalePercent"]);
                line.UnitPrice = PlanPricing.EffectivePrice(line.RawPrice, line.SalePercent);

                string pStatus = PlanPricing.NormalizePlanStatus(pr["PlanStatus"], pr["IsActive"]);
                bool hasSlot = Convert.ToInt32(pr["HasSlot"]) == 1;

                if (pStatus != "Active")
                {
                    line.StatusNote = "Gói hiện không mở bán (" + pStatus + ").";
                }
                else if (!hasSlot)
                {
                    line.StatusNote = "Node hiện đã hết slot cho gói này.";
                }
                else if (line.BillingCycle == "Yearly" && line.Months > 10)
                {
                    line.StatusNote = "Gói năm tối đa 10 năm mỗi đơn.";
                }
                else
                {
                    line.IsAvailable = true;
                }

                line.TermDiscountPercent = line.BillingCycle == "Yearly" ? 0 : PlanPricing.GetTermDiscountPercent(line.Months);
                string itemCoupon = (quote.CouponCode.Length > 0 ? quote.CouponCode : (it.CouponCode ?? "")).Trim().ToUpperInvariant();
                line.CouponCode = itemCoupon;
                line.CouponDiscountPercent = 0;

                if (itemCoupon.Length > 0)
                {
                    var cDt = DataAccess.Query(
                        "SELECT DiscountPercent, PlanId, MaxUses, UsedCount, ExpiresAt FROM Coupons WHERE Code=@code AND IsActive=1",
                        DataAccess.Param("@code", itemCoupon));
                    if (cDt.Rows.Count > 0)
                    {
                        var cr = cDt.Rows[0];
                        bool planOk = cr["PlanId"] == DBNull.Value || Convert.ToInt32(cr["PlanId"]) == line.PlanId;
                        bool notExp = Convert.ToDateTime(cr["ExpiresAt"]) > DateTime.Now;
                        bool hasUses = Convert.ToInt32(cr["UsedCount"]) < Convert.ToInt32(cr["MaxUses"]);
                        if (planOk && notExp && hasUses)
                        {
                            line.CouponDiscountPercent = Convert.ToInt32(cr["DiscountPercent"]);
                        }
                        else if (line.IsAvailable)
                        {
                            line.StatusNote = "Mã " + itemCoupon + " không áp dụng được cho gói này.";
                            line.IsAvailable = false;
                            line.CouponCode = "";
                        }
                    }
                    else if (line.IsAvailable)
                    {
                        line.StatusNote = "Mã " + itemCoupon + " không tồn tại hoặc đã bị vô hiệu hóa.";
                        line.IsAvailable = false;
                        line.CouponCode = "";
                    }
                }

                int bestDisc = Math.Max(0, Math.Min(90, Math.Max(line.TermDiscountPercent, line.CouponDiscountPercent)));
                line.Subtotal = Math.Round(line.UnitPrice * line.Months, 0);
                line.LineTotal = Math.Round(line.UnitPrice * line.Months * (100 - bestDisc) / 100m, 0);
                line.DiscountAmount = line.Subtotal - line.LineTotal;

                quote.Lines.Add(line);
                if (line.IsAvailable)
                {
                    quote.SubtotalAmount += line.Subtotal;
                    quote.DiscountAmount += line.DiscountAmount;
                    quote.TotalAmount += line.LineTotal;
                }
            }

            if (quote.Lines.Exists(x => !x.IsAvailable))
            {
                quote.Error = "Có gói không khả dụng hoặc mã giảm giá không hợp lệ. Vui lòng xóa/chỉnh sửa trước khi thanh toán.";
            }
            return quote;
        }

        private static OrderResult RunWithDeadlockRetry(Func<OrderResult> work)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    return work();
                }
                catch (SqlException ex)
                {
                    if (ex.Number == 1205 && attempt == 0) continue;
                    if (ex.Number == 1205)
                    {
                        return new OrderResult { Success = false, Message = "Hệ thống đang bận xử lý đồng thời, vui lòng thử lại." };
                    }
                    if (ex.Number == 2601 || ex.Number == 2627)
                    {
                        return new OrderResult { Success = false, Message = "Yêu cầu đã được xử lý trước đó (chống gửi trùng)." };
                    }
                    throw;
                }
            }
            return new OrderResult { Success = false, Message = "Không thể hoàn tất thao tác." };
        }

        /// <summary>
        /// Tạo đơn hàng mới ở trạng thái PendingApproval (hỗ trợ cả Customer, Technician và Admin).
        /// Nếu chọn Wallet, hệ thống tạm giữ (trừ) tiền ví nguyên tử ngay khi đặt hàng; từ chối/hủy sẽ hoàn lại.
        /// </summary>
        public static OrderResult PlaceOrder(int buyerUserId, IList<CartItem> items, string paymentMethod,
            string paymentRef, string globalCouponCode, string buyerNote, string idempotencyKey)
        {
            string normMethod = NormalizePaymentMethod(paymentMethod);
            if (normMethod == null)
                return new OrderResult { Success = false, Message = "Phương thức thanh toán không hợp lệ." };
            if (items == null || items.Count == 0)
                return new OrderResult { Success = false, Message = "Giỏ hàng đang trống." };

            string normRef = Trunc(paymentRef, 64);
            string normNote = Trunc(buyerNote, 500);
            string normKey = NormalizeIdempotencyKey(idempotencyKey);
            string normGlobalCoupon = (globalCouponCode ?? "").Trim().ToUpperInvariant();

            if (normMethod == "BankTransfer" && normRef.Length == 0)
                return new OrderResult { Success = false, Message = "Vui lòng nhập mã giao dịch chuyển khoản để người duyệt đối soát." };

            if (normMethod == "VNPaySim" && normRef.Length == 0)
                normRef = "VNP-" + DateTime.Now.ToString("yyyyMMddHHmmss") + "-" + NextSecureInt(1000, 9999);

            return RunWithDeadlockRetry(delegate
            {
                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            // Kiểm tra chống bấm đúp (IdempotencyKey)
                            if (normKey != null)
                            {
                                using (var chk = new SqlCommand(
                                    "SELECT TOP 1 OrderId FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE BuyerUserId=@uid AND IdempotencyKey=@k", conn, tx))
                                {
                                    chk.Parameters.AddWithValue("@uid", buyerUserId);
                                    chk.Parameters.AddWithValue("@k", normKey);
                                    object dup = chk.ExecuteScalar();
                                    if (dup != null && dup != DBNull.Value)
                                    {
                                        tx.Rollback();
                                        return new OrderResult { Success = false, OrderId = Convert.ToInt32(dup), Message = "Đơn hàng đã được xử lý trước đó (chống gửi trùng)." };
                                    }
                                }
                            }

                            DateTime nowDb;
                            using (var nowCmd = new SqlCommand("SELECT GETDATE()", conn, tx))
                                nowDb = Convert.ToDateTime(nowCmd.ExecuteScalar());

                            // Lock order chuẩn: Wallets trước (nếu thanh toán ví)
                            decimal walletBalance = 0m;
                            if (normMethod == "Wallet")
                            {
                                using (var ensure = new SqlCommand(
                                    "IF NOT EXISTS (SELECT 1 FROM Wallets WITH (UPDLOCK, HOLDLOCK) WHERE UserId=@uid) " +
                                    "INSERT INTO Wallets(UserId, Balance) VALUES(@uid, 0);", conn, tx))
                                {
                                    ensure.Parameters.AddWithValue("@uid", buyerUserId);
                                    ensure.ExecuteNonQuery();
                                }
                                using (var balCmd = new SqlCommand(
                                    "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid", conn, tx))
                                {
                                    balCmd.Parameters.AddWithValue("@uid", buyerUserId);
                                    walletBalance = Convert.ToDecimal(balCmd.ExecuteScalar());
                                }
                            }

                            // Kiểm tra lại từng gói, giá và coupon trực tiếp trong DB
                            var lines = new List<OrderQuoteLine>();
                            decimal subtotal = 0m, totalDiscount = 0m, grandTotal = 0m;
                            var couponCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                            foreach (var it in items)
                            {
                                if (it.PlanId <= 0 || it.Months < 1 || it.Months > 12)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Thông tin gói hoặc số kỳ không hợp lệ." };
                                }

                                string planName, category, cycle;
                                decimal rawPrice;
                                int salePct;
                                using (var pCmd = new SqlCommand(
                                    "SELECT Name, Category, BillingCycle, PricePerMonth, SalePercent, IsActive, PlanStatus " +
                                    "FROM Plans WITH (UPDLOCK) WHERE PlanId=@pid", conn, tx))
                                {
                                    pCmd.Parameters.AddWithValue("@pid", it.PlanId);
                                    using (var r = pCmd.ExecuteReader())
                                    {
                                        if (!r.Read())
                                        {
                                            r.Close();
                                            tx.Rollback();
                                            return new OrderResult { Success = false, Message = "Gói dịch vụ không tồn tại." };
                                        }
                                        string pst = PlanPricing.NormalizePlanStatus(r["PlanStatus"], r["IsActive"]);
                                        if (!Convert.ToBoolean(r["IsActive"]) || pst != "Active")
                                        {
                                            string badName = Convert.ToString(r["Name"]);
                                            r.Close();
                                            tx.Rollback();
                                            return new OrderResult { Success = false, Message = "Gói \"" + badName + "\" hiện không mở bán." };
                                        }
                                        planName = Convert.ToString(r["Name"]);
                                        category = Convert.ToString(r["Category"]);
                                        cycle = PlanPricing.NormalizeCycle(r["BillingCycle"]);
                                        rawPrice = Convert.ToDecimal(r["PricePerMonth"]);
                                        salePct = PlanPricing.ClampSale(r["SalePercent"]);
                                    }
                                }

                                if (cycle == "Yearly" && it.Months > 10)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Gói năm \"" + planName + "\" chỉ cho phép tối đa 10 năm mỗi lần." };
                                }

                                decimal unitPrice = PlanPricing.EffectivePrice(rawPrice, salePct);
                                int termDisc = cycle == "Yearly" ? 0 : PlanPricing.GetTermDiscountPercent(it.Months);
                                string itemCoupon = (normGlobalCoupon.Length > 0 ? normGlobalCoupon : (it.CouponCode ?? "")).Trim().ToUpperInvariant();
                                int couponDisc = 0;

                                if (itemCoupon.Length > 0)
                                {
                                    using (var cCmd = new SqlCommand(
                                        "SELECT DiscountPercent, PlanId, MaxUses, UsedCount, ExpiresAt FROM Coupons WITH (UPDLOCK) WHERE Code=@code AND IsActive=1", conn, tx))
                                    {
                                        cCmd.Parameters.AddWithValue("@code", itemCoupon);
                                        using (var cr = cCmd.ExecuteReader())
                                        {
                                            if (!cr.Read())
                                            {
                                                cr.Close();
                                                tx.Rollback();
                                                return new OrderResult { Success = false, Message = "Mã giảm giá \"" + itemCoupon + "\" không tồn tại." };
                                            }
                                            bool planOk = cr["PlanId"] == DBNull.Value || Convert.ToInt32(cr["PlanId"]) == it.PlanId;
                                            bool notExp = Convert.ToDateTime(cr["ExpiresAt"]) > nowDb;
                                            int alreadyQueued = couponCounts.ContainsKey(itemCoupon) ? couponCounts[itemCoupon] : 0;
                                            bool hasUses = (Convert.ToInt32(cr["UsedCount"]) + alreadyQueued) < Convert.ToInt32(cr["MaxUses"]);
                                            if (!planOk)
                                            {
                                                cr.Close();
                                                tx.Rollback();
                                                return new OrderResult { Success = false, Message = "Mã \"" + itemCoupon + "\" không áp dụng cho gói \"" + planName + "\"." };
                                            }
                                            if (!notExp)
                                            {
                                                cr.Close();
                                                tx.Rollback();
                                                return new OrderResult { Success = false, Message = "Mã \"" + itemCoupon + "\" đã hết hạn." };
                                            }
                                            if (!hasUses)
                                            {
                                                cr.Close();
                                                tx.Rollback();
                                                return new OrderResult { Success = false, Message = "Mã \"" + itemCoupon + "\" đã hết lượt sử dụng." };
                                            }
                                            couponDisc = Convert.ToInt32(cr["DiscountPercent"]);
                                        }
                                    }
                                    couponCounts[itemCoupon] = (couponCounts.ContainsKey(itemCoupon) ? couponCounts[itemCoupon] : 0) + 1;
                                }

                                int bestDisc = Math.Max(0, Math.Min(90, Math.Max(termDisc, couponDisc)));
                                decimal lineSub = Math.Round(unitPrice * it.Months, 0);
                                decimal lineTotal = Math.Round(unitPrice * it.Months * (100 - bestDisc) / 100m, 0);
                                decimal lineDisc = lineSub - lineTotal;

                                lines.Add(new OrderQuoteLine
                                {
                                    PlanId = it.PlanId,
                                    PlanName = Trunc(planName, 100),
                                    Category = category,
                                    BillingCycle = cycle,
                                    OsName = NormalizeOsName(it.OsName),
                                    Months = it.Months,
                                    UnitPrice = unitPrice,
                                    SalePercent = salePct,
                                    TermDiscountPercent = termDisc,
                                    CouponDiscountPercent = couponDisc,
                                    CouponCode = itemCoupon.Length > 0 ? itemCoupon : null,
                                    Subtotal = lineSub,
                                    DiscountAmount = lineDisc,
                                    LineTotal = lineTotal
                                });

                                subtotal += lineSub;
                                totalDiscount += lineDisc;
                                grandTotal += lineTotal;
                            }

                            if (normMethod == "Wallet" && walletBalance < grandTotal)
                            {
                                tx.Rollback();
                                return new OrderResult
                                {
                                    Success = false,
                                    Message = "Số dư ví không đủ (cần " + grandTotal.ToString("N0") + " đ, hiện có " + walletBalance.ToString("N0") + " đ). Vui lòng nạp thêm hoặc chọn Chuyển khoản / VNPay."
                                };
                            }

                            object paidAtObj = (normMethod == "Wallet" || normMethod == "VNPaySim") ? (object)nowDb : DBNull.Value;
                            int orderId;
                            using (var insOrd = new SqlCommand(
                                "INSERT INTO Orders(BuyerUserId, Status, PaymentMethod, PaymentRef, SubtotalAmount, DiscountAmount, TotalAmount, CouponCode, BuyerNote, PaidAt, IdempotencyKey, CreatedAt, UpdatedAt) " +
                                "OUTPUT INSERTED.OrderId " +
                                "VALUES(@uid, 'PendingApproval', @pm, @pref, @sub, @disc, @tot, @cp, @note, @paidAt, @ikey, @now, @now)", conn, tx))
                            {
                                insOrd.Parameters.AddWithValue("@uid", buyerUserId);
                                insOrd.Parameters.AddWithValue("@pm", normMethod);
                                insOrd.Parameters.AddWithValue("@pref", normRef.Length > 0 ? (object)normRef : DBNull.Value);
                                insOrd.Parameters.AddWithValue("@sub", subtotal);
                                insOrd.Parameters.AddWithValue("@disc", totalDiscount);
                                insOrd.Parameters.AddWithValue("@tot", grandTotal);
                                insOrd.Parameters.AddWithValue("@cp", normGlobalCoupon.Length > 0 ? (object)normGlobalCoupon : DBNull.Value);
                                insOrd.Parameters.AddWithValue("@note", normNote.Length > 0 ? (object)normNote : DBNull.Value);
                                insOrd.Parameters.AddWithValue("@paidAt", paidAtObj);
                                insOrd.Parameters.AddWithValue("@ikey", normKey != null ? (object)normKey : DBNull.Value);
                                insOrd.Parameters.AddWithValue("@now", nowDb);
                                orderId = Convert.ToInt32(insOrd.ExecuteScalar());
                            }

                            foreach (var ln in lines)
                            {
                                using (var insIt = new SqlCommand(
                                    "INSERT INTO OrderItems(OrderId, PlanId, PlanName, Category, BillingCycle, OsName, Months, UnitPrice, SalePercent, TermDiscountPercent, CouponDiscountPercent, CouponCode, LineTotal, ItemStatus) " +
                                    "VALUES(@oid, @pid, @pname, @cat, @cyc, @os, @m, @up, @sale, @td, @cd, @cp, @lt, 'Pending')", conn, tx))
                                {
                                    insIt.Parameters.AddWithValue("@oid", orderId);
                                    insIt.Parameters.AddWithValue("@pid", ln.PlanId);
                                    insIt.Parameters.AddWithValue("@pname", ln.PlanName);
                                    insIt.Parameters.AddWithValue("@cat", ln.Category);
                                    insIt.Parameters.AddWithValue("@cyc", ln.BillingCycle);
                                    insIt.Parameters.AddWithValue("@os", ln.OsName);
                                    insIt.Parameters.AddWithValue("@m", ln.Months);
                                    insIt.Parameters.AddWithValue("@up", ln.UnitPrice);
                                    insIt.Parameters.AddWithValue("@sale", ln.SalePercent);
                                    insIt.Parameters.AddWithValue("@td", ln.TermDiscountPercent);
                                    insIt.Parameters.AddWithValue("@cd", ln.CouponDiscountPercent);
                                    insIt.Parameters.AddWithValue("@cp", ln.CouponCode != null ? (object)ln.CouponCode : DBNull.Value);
                                    insIt.Parameters.AddWithValue("@lt", ln.LineTotal);
                                    insIt.ExecuteNonQuery();
                                }
                            }

                            // Kiểm tra slot Node còn trống trước khi nhận đơn / tạm giữ tiền ví
                            foreach (var ln in lines)
                            {
                                using (var nChk = new SqlCommand(
                                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM Nodes n JOIN Plans p ON p.PlanId=@pid " +
                                    "WHERE n.IsActive=1 AND n.CpuTotal-n.CpuUsed>=p.CpuCores AND n.RamTotalGb-n.RamUsedGb>=p.RamGb " +
                                    "AND n.SsdTotalGb-n.SsdUsedGb>=p.SsdGb AND n.GpuTotal-n.GpuUsed>=p.GpuCount) THEN 1 ELSE 0 END", conn, tx))
                                {
                                    nChk.Parameters.AddWithValue("@pid", ln.PlanId);
                                    if (Convert.ToInt32(nChk.ExecuteScalar()) != 1)
                                    {
                                        tx.Rollback();
                                        return new OrderResult { Success = false, Message = "Cụm Node hiện đã hết slot cho gói \"" + ln.PlanName + "\". Vui lòng chọn gói khác." };
                                    }
                                }
                            }

                            // Tạm giữ ví nếu thanh toán bằng Wallet
                            if (normMethod == "Wallet" && grandTotal > 0)
                            {
                                using (var deb = new SqlCommand(
                                    "UPDATE Wallets SET Balance=Balance-@amt WHERE UserId=@uid AND Balance>=@amt", conn, tx))
                                {
                                    deb.Parameters.AddWithValue("@amt", grandTotal);
                                    deb.Parameters.AddWithValue("@uid", buyerUserId);
                                    if (deb.ExecuteNonQuery() != 1)
                                    {
                                        tx.Rollback();
                                        return new OrderResult { Success = false, Message = "Không đủ số dư ví để tạm giữ đơn hàng." };
                                    }
                                }
                                string txKey = normKey != null ? NormalizeIdempotencyKey("ord_" + normKey) : null;
                                using (var insTx = new SqlCommand(
                                    "INSERT INTO Transactions(UserId, Amount, Type, Note, IdempotencyKey, CreatedAt) " +
                                    "VALUES(@uid, @amt, 'OrderHold', @note, @ikey, @now)", conn, tx))
                                {
                                    insTx.Parameters.AddWithValue("@uid", buyerUserId);
                                    insTx.Parameters.AddWithValue("@amt", -grandTotal);
                                    insTx.Parameters.AddWithValue("@note", Trunc("Tạm giữ thanh toán đơn " + EntityCode.OrderCode(orderId, nowDb) + " (" + lines.Count + " gói)", 300));
                                    insTx.Parameters.AddWithValue("@ikey", txKey != null ? (object)txKey : DBNull.Value);
                                    insTx.Parameters.AddWithValue("@now", nowDb);
                                    insTx.ExecuteNonQuery();
                                }
                            }

                            AuditTx(conn, tx, buyerUserId, "OrderCreated",
                                "OrderId=" + orderId + "; Method=" + normMethod + "; Items=" + lines.Count + "; Total=" + grandTotal.ToString("0"));
                            tx.Commit();

                            string msg = normMethod == "Wallet"
                                ? "Đã tạo đơn #" + orderId + " và tạm giữ " + grandTotal.ToString("N0") + " đ từ ví. Đơn đang chờ duyệt cấp máy."
                                : "Đã tạo đơn #" + orderId + " (" + PaymentMethodLabel(normMethod) + "). Đơn đang chờ người duyệt xác nhận & cấp máy.";
                            return new OrderResult { Success = true, OrderId = orderId, Amount = grandTotal, Message = msg };
                        }
                        catch
                        {
                            try { tx.Rollback(); } catch { }
                            throw;
                        }
                    }
                }
            });
        }

        /// <summary>
        /// Người duyệt duyệt đơn PendingApproval → cấp phát VM + tạo hóa đơn Paid + trừ lượt coupon nguyên tử.
        /// Kỹ thuật viên không được tự duyệt đơn của chính mình (Admin có quyền duyệt).
        /// </summary>
        public static OrderResult ApproveOrder(int approverUserId, string approverRole, int orderId, string approverNote)
        {
            if (orderId <= 0) return new OrderResult { Success = false, Message = "Mã đơn hàng không hợp lệ." };
            bool isAdmin = string.Equals(approverRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);
            bool isTech = string.Equals(approverRole, Roles.Technician, StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && !isTech) return new OrderResult { Success = false, Message = "Bạn không có quyền duyệt đơn hàng." };

            string normNote = Trunc(approverNote, 500);

            return RunWithDeadlockRetry(delegate
            {
                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            DateTime nowDb;
                            using (var nowCmd = new SqlCommand("SELECT GETDATE()", conn, tx))
                                nowDb = Convert.ToDateTime(nowCmd.ExecuteScalar());

                            int buyerId;
                            string status, payMethod;
                            decimal totalAmt;
                            using (var oCmd = new SqlCommand(
                                "SELECT BuyerUserId, Status, PaymentMethod, TotalAmount FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE OrderId=@oid", conn, tx))
                            {
                                oCmd.Parameters.AddWithValue("@oid", orderId);
                                using (var r = oCmd.ExecuteReader())
                                {
                                    if (!r.Read())
                                    {
                                        r.Close();
                                        tx.Rollback();
                                        return new OrderResult { Success = false, Message = "Không tìm thấy đơn hàng." };
                                    }
                                    buyerId = Convert.ToInt32(r["BuyerUserId"]);
                                    status = Convert.ToString(r["Status"]);
                                    payMethod = Convert.ToString(r["PaymentMethod"]);
                                    totalAmt = Convert.ToDecimal(r["TotalAmount"]);
                                }
                            }

                            if (status != "PendingApproval")
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Đơn hàng không ở trạng thái Chờ duyệt (hiện tại: " + OrderStatusLabel(status) + ")." };
                            }

                            if (buyerId == approverUserId && !isAdmin)
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Kỹ thuật viên không được tự duyệt đơn của chính mình. Vui lòng nhờ Kỹ thuật viên khác hoặc Admin duyệt." };
                            }

                            // Đọc toàn bộ dòng hàng
                            var dtItems = new DataTable();
                            using (var da = new SqlDataAdapter(
                                "SELECT OrderItemId, PlanId, PlanName, BillingCycle, OsName, Months, TermDiscountPercent, CouponDiscountPercent, CouponCode, LineTotal " +
                                "FROM OrderItems WITH (UPDLOCK) WHERE OrderId=@oid ORDER BY OrderItemId ASC", conn))
                            {
                                da.SelectCommand.Transaction = tx;
                                da.SelectCommand.Parameters.AddWithValue("@oid", orderId);
                                da.Fill(dtItems);
                            }

                            if (dtItems.Rows.Count == 0)
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Đơn hàng không có dòng sản phẩm nào." };
                            }

                            foreach (DataRow row in dtItems.Rows)
                            {
                                int itemId = Convert.ToInt32(row["OrderItemId"]);
                                int planId = Convert.ToInt32(row["PlanId"]);
                                string planName = Convert.ToString(row["PlanName"]);
                                string cycle = PlanPricing.NormalizeCycle(row["BillingCycle"]);
                                string osName = NormalizeOsName(Convert.ToString(row["OsName"]));
                                int months = Convert.ToInt32(row["Months"]);
                                int termDisc = Convert.ToInt32(row["TermDiscountPercent"]);
                                int couponDisc = Convert.ToInt32(row["CouponDiscountPercent"]);
                                int appliedDisc = Math.Max(0, Math.Min(90, Math.Max(termDisc, couponDisc)));
                                string couponCode = row["CouponCode"] == DBNull.Value ? null : Convert.ToString(row["CouponCode"]);
                                decimal lineTotal = Convert.ToDecimal(row["LineTotal"]);

                                // Chỉ trừ lượt coupon khi mã thực sự được áp (>= giảm kỳ) và còn hiệu lực + đúng gói
                                if (!string.IsNullOrEmpty(couponCode) && couponDisc > 0 && couponDisc >= termDisc)
                                {
                                    using (var cpUpd = new SqlCommand(
                                        "UPDATE Coupons SET UsedCount=UsedCount+1 WHERE Code=@code AND IsActive=1 " +
                                        "AND (PlanId IS NULL OR PlanId=@pid) AND UsedCount<MaxUses AND ExpiresAt>@now", conn, tx))
                                    {
                                        cpUpd.Parameters.AddWithValue("@code", couponCode);
                                        cpUpd.Parameters.AddWithValue("@pid", planId);
                                        cpUpd.Parameters.AddWithValue("@now", nowDb);
                                        if (cpUpd.ExecuteNonQuery() != 1)
                                        {
                                            tx.Rollback();
                                            return new OrderResult { Success = false, Message = "Mã giảm giá \"" + couponCode + "\" đã hết lượt, hết hạn hoặc bị vô hiệu hóa. Hãy từ chối đơn để hoàn tiền." };
                                        }
                                    }
                                }

                                // Kiểm tra tài nguyên Node và cấp phát
                                int cpu, ram, ssd, gpu;
                                using (var pCmd = new SqlCommand(
                                    "SELECT CpuCores, RamGb, SsdGb, GpuCount, IsActive, PlanStatus FROM Plans WITH (UPDLOCK) WHERE PlanId=@pid", conn, tx))
                                {
                                    pCmd.Parameters.AddWithValue("@pid", planId);
                                    using (var pr = pCmd.ExecuteReader())
                                    {
                                        if (!pr.Read() || !Convert.ToBoolean(pr["IsActive"]) || PlanPricing.NormalizePlanStatus(pr["PlanStatus"], pr["IsActive"]) != "Active")
                                        {
                                            pr.Close();
                                            tx.Rollback();
                                            return new OrderResult { Success = false, Message = "Gói \"" + planName + "\" hiện không còn mở bán. Vui lòng từ chối đơn để hoàn tiền." };
                                        }
                                        cpu = Convert.ToInt32(pr["CpuCores"]);
                                        ram = Convert.ToInt32(pr["RamGb"]);
                                        ssd = Convert.ToInt32(pr["SsdGb"]);
                                        gpu = Convert.ToInt32(pr["GpuCount"]);
                                    }
                                }

                                int? nodeId = null;
                                using (var nCmd = new SqlCommand(
                                    "SELECT TOP 1 NodeId FROM Nodes WITH (UPDLOCK) " +
                                    "WHERE IsActive=1 AND CpuTotal-CpuUsed>=@cpu AND RamTotalGb-RamUsedGb>=@ram " +
                                    "AND SsdTotalGb-SsdUsedGb>=@ssd AND GpuTotal-GpuUsed>=@gpu " +
                                    "ORDER BY (CpuTotal-CpuUsed) DESC", conn, tx))
                                {
                                    nCmd.Parameters.AddWithValue("@cpu", cpu);
                                    nCmd.Parameters.AddWithValue("@ram", ram);
                                    nCmd.Parameters.AddWithValue("@ssd", ssd);
                                    nCmd.Parameters.AddWithValue("@gpu", gpu);
                                    object nObj = nCmd.ExecuteScalar();
                                    if (nObj != null && nObj != DBNull.Value) nodeId = Convert.ToInt32(nObj);
                                }
                                if (!nodeId.HasValue)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Cụm Node hiện không đủ tài nguyên cho gói \"" + planName + "\". Vui lòng bổ sung Node hoặc từ chối đơn." };
                                }

                                using (var updN = new SqlCommand(
                                    "UPDATE Nodes SET CpuUsed=CpuUsed+@cpu, RamUsedGb=RamUsedGb+@ram, SsdUsedGb=SsdUsedGb+@ssd, GpuUsed=GpuUsed+@gpu WHERE NodeId=@nid", conn, tx))
                                {
                                    updN.Parameters.AddWithValue("@cpu", cpu);
                                    updN.Parameters.AddWithValue("@ram", ram);
                                    updN.Parameters.AddWithValue("@ssd", ssd);
                                    updN.Parameters.AddWithValue("@gpu", gpu);
                                    updN.Parameters.AddWithValue("@nid", nodeId.Value);
                                    updN.ExecuteNonQuery();
                                }

                                int durMonths = cycle == "Yearly" ? checked(months * 12) : months;
                                DateTime expireAt = nowDb.AddMonths(durMonths);
                                string ip = GenerateUniqueIp(conn, tx, nodeId.Value);

                                int vmId;
                                using (var insVm = new SqlCommand(
                                    "INSERT INTO VirtualMachines(UserId, PlanId, NodeId, OsName, IpAddress, Status, StartAt, ExpireAt) " +
                                    "OUTPUT INSERTED.VmId VALUES(@uid, @pid, @nid, @os, @ip, 'Running', @st, @ex)", conn, tx))
                                {
                                    insVm.Parameters.AddWithValue("@uid", buyerId);
                                    insVm.Parameters.AddWithValue("@pid", planId);
                                    insVm.Parameters.AddWithValue("@nid", nodeId.Value);
                                    insVm.Parameters.AddWithValue("@os", osName);
                                    insVm.Parameters.AddWithValue("@ip", ip);
                                    insVm.Parameters.AddWithValue("@st", nowDb);
                                    insVm.Parameters.AddWithValue("@ex", expireAt);
                                    vmId = Convert.ToInt32(insVm.ExecuteScalar());
                                }

                                int invId;
                                using (var insInv = new SqlCommand(
                                    "INSERT INTO Invoices(UserId, VmId, Amount, DiscountPercent, Status, PeriodStart, PeriodEnd, CreatedAt) " +
                                    "OUTPUT INSERTED.InvoiceId VALUES(@uid, @vm, @amt, @disc, 'Paid', @ps, @pe, @now)", conn, tx))
                                {
                                    insInv.Parameters.AddWithValue("@uid", buyerId);
                                    insInv.Parameters.AddWithValue("@vm", vmId);
                                    insInv.Parameters.AddWithValue("@amt", lineTotal);
                                    insInv.Parameters.AddWithValue("@disc", appliedDisc);
                                    insInv.Parameters.AddWithValue("@ps", nowDb);
                                    insInv.Parameters.AddWithValue("@pe", expireAt);
                                    insInv.Parameters.AddWithValue("@now", nowDb);
                                    invId = Convert.ToInt32(insInv.ExecuteScalar());
                                }

                                using (var updItem = new SqlCommand(
                                    "UPDATE OrderItems SET ProvisionedVmId=@vm, ProvisionedInvoiceId=@inv, ItemStatus='Provisioned' WHERE OrderItemId=@iid", conn, tx))
                                {
                                    updItem.Parameters.AddWithValue("@vm", vmId);
                                    updItem.Parameters.AddWithValue("@inv", invId);
                                    updItem.Parameters.AddWithValue("@iid", itemId);
                                    updItem.ExecuteNonQuery();
                                }
                            }

                            using (var updOrd = new SqlCommand(
                                "UPDATE Orders SET Status='Approved', ApprovedByUserId=@aid, ApproverNote=@anote, PaidAt=ISNULL(PaidAt, @now), ReviewedAt=@now, UpdatedAt=@now " +
                                "WHERE OrderId=@oid AND Status='PendingApproval'", conn, tx))
                            {
                                updOrd.Parameters.AddWithValue("@aid", approverUserId);
                                updOrd.Parameters.AddWithValue("@anote", normNote.Length > 0 ? (object)normNote : DBNull.Value);
                                updOrd.Parameters.AddWithValue("@now", nowDb);
                                updOrd.Parameters.AddWithValue("@oid", orderId);
                                if (updOrd.ExecuteNonQuery() != 1)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Đơn hàng vừa được xử lý bởi người khác." };
                                }
                            }

                            AuditTx(conn, tx, approverUserId, "OrderApproved",
                                "OrderId=" + orderId + "; Buyer=" + buyerId + "; Method=" + payMethod + "; Items=" + dtItems.Rows.Count + "; Total=" + totalAmt.ToString("0"));
                            tx.Commit();
                            return new OrderResult { Success = true, OrderId = orderId, Amount = totalAmt, Message = "Đã duyệt đơn #" + orderId + " và cấp phát " + dtItems.Rows.Count + " máy ảo thành công!" };
                        }
                        catch
                        {
                            try { tx.Rollback(); } catch { }
                            throw;
                        }
                    }
                }
            });
        }

        /// <summary>
        /// Từ chối đơn PendingApproval (hoặc Người mua tự hủy). Nếu thanh toán bằng Wallet sẽ tự động hoàn lại tiền tạm giữ nguyên tử.
        /// </summary>
        public static OrderResult RejectOrCancelPendingOrder(int actorUserId, string actorRole, int orderId, string note, bool isBuyerCancel)
        {
            if (orderId <= 0) return new OrderResult { Success = false, Message = "Mã đơn hàng không hợp lệ." };
            bool isAdmin = string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);
            bool isTech = string.Equals(actorRole, Roles.Technician, StringComparison.OrdinalIgnoreCase);
            if (!isBuyerCancel && !isAdmin && !isTech)
                return new OrderResult { Success = false, Message = "Bạn không có quyền từ chối đơn hàng." };

            string normNote = Trunc(note, 500);
            if (!isBuyerCancel && normNote.Length == 0)
                return new OrderResult { Success = false, Message = "Vui lòng nhập lý do từ chối đơn hàng." };

            string targetStatus = isBuyerCancel ? "Cancelled" : "Rejected";

            return RunWithDeadlockRetry(delegate
            {
                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            DateTime nowDb;
                            using (var nowCmd = new SqlCommand("SELECT GETDATE()", conn, tx))
                                nowDb = Convert.ToDateTime(nowCmd.ExecuteScalar());

                            int buyerId;
                            string status, payMethod;
                            decimal totalAmt;
                            // Đọc BuyerUserId trước để khóa Wallets trước Orders (đúng thứ tự khóa tránh deadlock)
                            using (var pre = new SqlCommand("SELECT BuyerUserId FROM Orders WHERE OrderId=@oid", conn, tx))
                            {
                                pre.Parameters.AddWithValue("@oid", orderId);
                                object bObj = pre.ExecuteScalar();
                                if (bObj == null || bObj == DBNull.Value)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Không tìm thấy đơn hàng." };
                                }
                                buyerId = Convert.ToInt32(bObj);
                            }

                            if (isBuyerCancel && buyerId != actorUserId)
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Bạn không có quyền hủy đơn hàng của người khác." };
                            }
                            if (!isBuyerCancel && buyerId == actorUserId && !isAdmin)
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Kỹ thuật viên không được tự từ chối đơn của chính mình. Vui lòng nhờ Kỹ thuật viên khác hoặc Admin xử lý." };
                            }

                            // Lock Wallets trước
                            using (var ensureW = new SqlCommand(
                                "IF NOT EXISTS (SELECT 1 FROM Wallets WITH (UPDLOCK, HOLDLOCK) WHERE UserId=@uid) INSERT INTO Wallets(UserId, Balance) VALUES(@uid, 0);", conn, tx))
                            {
                                ensureW.Parameters.AddWithValue("@uid", buyerId);
                                ensureW.ExecuteNonQuery();
                            }

                            using (var oCmd = new SqlCommand(
                                "SELECT Status, PaymentMethod, TotalAmount FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE OrderId=@oid AND BuyerUserId=@uid", conn, tx))
                            {
                                oCmd.Parameters.AddWithValue("@oid", orderId);
                                oCmd.Parameters.AddWithValue("@uid", buyerId);
                                using (var r = oCmd.ExecuteReader())
                                {
                                    if (!r.Read())
                                    {
                                        r.Close();
                                        tx.Rollback();
                                        return new OrderResult { Success = false, Message = "Không tìm thấy đơn hàng." };
                                    }
                                    status = Convert.ToString(r["Status"]);
                                    payMethod = Convert.ToString(r["PaymentMethod"]);
                                    totalAmt = Convert.ToDecimal(r["TotalAmount"]);
                                }
                            }

                            if (status != "PendingApproval")
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Chỉ có thể " + (isBuyerCancel ? "hủy" : "từ chối") + " đơn đang ở trạng thái Chờ duyệt." };
                            }

                            using (var updOrd = new SqlCommand(
                                "UPDATE Orders SET Status=@st, ApprovedByUserId=@aid, ApproverNote=@anote, ReviewedAt=@now, UpdatedAt=@now " +
                                "WHERE OrderId=@oid AND Status='PendingApproval'", conn, tx))
                            {
                                updOrd.Parameters.AddWithValue("@st", targetStatus);
                                updOrd.Parameters.AddWithValue("@aid", isBuyerCancel ? (object)DBNull.Value : actorUserId);
                                updOrd.Parameters.AddWithValue("@anote", normNote.Length > 0 ? (object)normNote : DBNull.Value);
                                updOrd.Parameters.AddWithValue("@now", nowDb);
                                updOrd.Parameters.AddWithValue("@oid", orderId);
                                if (updOrd.ExecuteNonQuery() != 1)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Đơn hàng vừa được cập nhật bởi thao tác khác." };
                                }
                            }

                            using (var updIt = new SqlCommand(
                                "UPDATE OrderItems SET ItemStatus='Cancelled' WHERE OrderId=@oid AND ItemStatus='Pending'", conn, tx))
                            {
                                updIt.Parameters.AddWithValue("@oid", orderId);
                                updIt.ExecuteNonQuery();
                            }

                            decimal refunded = 0m;
                            if (payMethod == "Wallet" && totalAmt > 0)
                            {
                                using (var cred = new SqlCommand(
                                    "UPDATE Wallets SET Balance=Balance+@amt WHERE UserId=@uid", conn, tx))
                                {
                                    cred.Parameters.AddWithValue("@amt", totalAmt);
                                    cred.Parameters.AddWithValue("@uid", buyerId);
                                    cred.ExecuteNonQuery();
                                }
                                string refNote = (isBuyerCancel ? "Hoàn tạm giữ tự hủy đơn " : "Hoàn tạm giữ từ chối đơn ") + EntityCode.OrderCode(orderId, nowDb);
                                using (var insTx = new SqlCommand(
                                    "INSERT INTO Transactions(UserId, Amount, Type, Note, CreatedAt) VALUES(@uid, @amt, 'OrderRelease', @note, @now)", conn, tx))
                                {
                                    insTx.Parameters.AddWithValue("@uid", buyerId);
                                    insTx.Parameters.AddWithValue("@amt", totalAmt);
                                    insTx.Parameters.AddWithValue("@note", Trunc(refNote, 300));
                                    insTx.Parameters.AddWithValue("@now", nowDb);
                                    insTx.ExecuteNonQuery();
                                }
                                refunded = totalAmt;
                            }

                            AuditTx(conn, tx, actorUserId, isBuyerCancel ? "OrderCancelled" : "OrderRejected",
                                "OrderId=" + orderId + "; Buyer=" + buyerId + "; Method=" + payMethod + "; Refunded=" + refunded.ToString("0") + "; Note=" + normNote);
                            tx.Commit();

                            string msg = refunded > 0
                                ? "Đã " + (isBuyerCancel ? "hủy" : "từ chối") + " đơn #" + orderId + " và hoàn " + refunded.ToString("N0") + " đ về ví."
                                : "Đã " + (isBuyerCancel ? "hủy" : "từ chối") + " đơn #" + orderId + " (không trừ ví nội bộ nên không phát sinh hoàn ví).";
                            return new OrderResult { Success = true, OrderId = orderId, Amount = refunded, Message = msg };
                        }
                        catch
                        {
                            try { tx.Rollback(); } catch { }
                            throw;
                        }
                    }
                }
            });
        }

        /// <summary>
        /// Tính ước tính số tiền hoàn lại theo tỷ lệ thời gian chưa dùng cho 1 VM (chỉ đọc).
        /// </summary>
        public static decimal EstimateVmRefund(int ownerUserId, int vmId)
        {
            var dt = DataAccess.Query(
                "SELECT Amount, PeriodStart, PeriodEnd, CreatedAt FROM Invoices " +
                "WHERE VmId=@vm AND UserId=@uid AND Status='Paid'",
                DataAccess.Param("@vm", vmId),
                DataAccess.Param("@uid", ownerUserId));
            decimal total = 0m;
            DateTime now = DateTime.Now;
            foreach (DataRow r in dt.Rows)
            {
                decimal amt = Convert.ToDecimal(r["Amount"]);
                DateTime ps = r["PeriodStart"] != DBNull.Value ? Convert.ToDateTime(r["PeriodStart"]) : Convert.ToDateTime(r["CreatedAt"]);
                DateTime pe = r["PeriodEnd"] != DBNull.Value ? Convert.ToDateTime(r["PeriodEnd"]) : ps.AddMonths(1);
                double span = (pe - ps).TotalSeconds;
                if (span <= 0) continue;
                double left = (pe - now).TotalSeconds;
                if (left <= 0) continue;
                double ratio = Math.Min(1.0, left / span);
                total += Math.Round(amt * (decimal)ratio, 0);
            }
            return total;
        }

        /// <summary>
        /// Người mua gửi yêu cầu hoàn hàng / hoàn tiền cho một máy ảo thuộc đơn đã duyệt (chờ người duyệt xử lý).
        /// </summary>
        public static OrderResult CreateRefundRequest(int buyerUserId, int vmId, string reason)
        {
            string normReason = Trunc(reason, 500);
            if (vmId <= 0) return new OrderResult { Success = false, Message = "Mã máy ảo không hợp lệ." };
            if (normReason.Length < 5) return new OrderResult { Success = false, Message = "Vui lòng nhập lý do hoàn tiền (tối thiểu 5 ký tự)." };

            return RunWithDeadlockRetry(delegate
            {
                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            string vmStatus;
                            using (var vmCmd = new SqlCommand(
                                "SELECT Status FROM VirtualMachines WITH (UPDLOCK) WHERE VmId=@vm AND UserId=@uid", conn, tx))
                            {
                                vmCmd.Parameters.AddWithValue("@vm", vmId);
                                vmCmd.Parameters.AddWithValue("@uid", buyerUserId);
                                object sObj = vmCmd.ExecuteScalar();
                                if (sObj == null || sObj == DBNull.Value)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Không tìm thấy máy ảo thuộc tài khoản của bạn." };
                                }
                                vmStatus = Convert.ToString(sObj);
                            }
                            if (vmStatus == "Cancelled")
                            {
                                tx.Rollback();
                                return new OrderResult { Success = false, Message = "Máy ảo này đã bị hủy trước đó." };
                            }

                            using (var chkPend = new SqlCommand(
                                "SELECT COUNT(*) FROM RefundRequests WITH (UPDLOCK, HOLDLOCK) WHERE VmId=@vm AND Status='Pending'", conn, tx))
                            {
                                chkPend.Parameters.AddWithValue("@vm", vmId);
                                if (Convert.ToInt32(chkPend.ExecuteScalar()) > 0)
                                {
                                    tx.Rollback();
                                    return new OrderResult { Success = false, Message = "Máy ảo này đang có một yêu cầu hoàn tiền chờ duyệt." };
                                }
                            }

                            // Tìm thông tin đơn hàng / hóa đơn gần nhất (nếu có)
                            int? orderId = null, orderItemId = null, invoiceId = null;
                            using (var oiCmd = new SqlCommand(
                                "SELECT TOP 1 OrderId, OrderItemId, ProvisionedInvoiceId FROM OrderItems WHERE ProvisionedVmId=@vm ORDER BY OrderItemId DESC", conn, tx))
                            {
                                oiCmd.Parameters.AddWithValue("@vm", vmId);
                                using (var r = oiCmd.ExecuteReader())
                                {
                                    if (r.Read())
                                    {
                                        orderId = Convert.ToInt32(r["OrderId"]);
                                        orderItemId = Convert.ToInt32(r["OrderItemId"]);
                                        if (r["ProvisionedInvoiceId"] != DBNull.Value) invoiceId = Convert.ToInt32(r["ProvisionedInvoiceId"]);
                                    }
                                }
                            }
                            if (!invoiceId.HasValue)
                            {
                                using (var iCmd = new SqlCommand(
                                    "SELECT TOP 1 InvoiceId FROM Invoices WHERE VmId=@vm AND UserId=@uid AND Status='Paid' ORDER BY InvoiceId DESC", conn, tx))
                                {
                                    iCmd.Parameters.AddWithValue("@vm", vmId);
                                    iCmd.Parameters.AddWithValue("@uid", buyerUserId);
                                    object io = iCmd.ExecuteScalar();
                                    if (io != null && io != DBNull.Value) invoiceId = Convert.ToInt32(io);
                                }
                            }

                            decimal est = EstimateVmRefund(buyerUserId, vmId);
                            int reqId;
                            using (var ins = new SqlCommand(
                                "INSERT INTO RefundRequests(OrderId, OrderItemId, VmId, InvoiceId, BuyerUserId, Reason, RequestedAmount, Status) " +
                                "OUTPUT INSERTED.RefundRequestId " +
                                "VALUES(@oid, @oiid, @vm, @inv, @uid, @rsn, @amt, 'Pending')", conn, tx))
                            {
                                ins.Parameters.AddWithValue("@oid", (object)orderId ?? DBNull.Value);
                                ins.Parameters.AddWithValue("@oiid", (object)orderItemId ?? DBNull.Value);
                                ins.Parameters.AddWithValue("@vm", vmId);
                                ins.Parameters.AddWithValue("@inv", (object)invoiceId ?? DBNull.Value);
                                ins.Parameters.AddWithValue("@uid", buyerUserId);
                                ins.Parameters.AddWithValue("@rsn", normReason);
                                ins.Parameters.AddWithValue("@amt", est);
                                reqId = Convert.ToInt32(ins.ExecuteScalar());
                            }

                            if (orderItemId.HasValue)
                            {
                                using (var uOi = new SqlCommand(
                                    "UPDATE OrderItems SET ItemStatus='RefundRequested' WHERE OrderItemId=@iid AND ItemStatus='Provisioned'", conn, tx))
                                {
                                    uOi.Parameters.AddWithValue("@iid", orderItemId.Value);
                                    uOi.ExecuteNonQuery();
                                }
                            }

                            AuditTx(conn, tx, buyerUserId, "RefundRequested",
                                "ReqId=" + reqId + "; VmId=" + vmId + "; Est=" + est.ToString("0") + "; Reason=" + normReason);
                            tx.Commit();
                            return new OrderResult { Success = true, OrderId = reqId, Amount = est, Message = "Đã gửi yêu cầu hoàn tiền #" + reqId + " (ước tính " + est.ToString("N0") + " đ). Vui lòng chờ người duyệt xử lý." };
                        }
                        catch
                        {
                            try { tx.Rollback(); } catch { }
                            throw;
                        }
                    }
                }
            });
        }

        /// <summary>
        /// Người duyệt duyệt yêu cầu hoàn tiền → gọi CancelMachine nguyên tử + cập nhật RefundRequests & OrderItems.
        /// </summary>
        public static OrderResult ApproveRefundRequest(int approverUserId, string approverRole, int reqId, string reviewNote)
        {
            bool isAdmin = string.Equals(approverRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);
            bool isTech = string.Equals(approverRole, Roles.Technician, StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && !isTech) return new OrderResult { Success = false, Message = "Bạn không có quyền duyệt hoàn tiền." };

            string normNote = Trunc(reviewNote, 500);
            var dt = DataAccess.Query(
                "SELECT RefundRequestId, BuyerUserId, VmId, OrderItemId, Status FROM RefundRequests WHERE RefundRequestId=@rid",
                DataAccess.Param("@rid", reqId));
            if (dt.Rows.Count == 0) return new OrderResult { Success = false, Message = "Không tìm thấy yêu cầu hoàn tiền." };

            var r = dt.Rows[0];
            if (Convert.ToString(r["Status"]) != "Pending")
                return new OrderResult { Success = false, Message = "Yêu cầu này đã được xử lý trước đó." };

            int buyerId = Convert.ToInt32(r["BuyerUserId"]);
            if (buyerId == approverUserId && !isAdmin)
                return new OrderResult { Success = false, Message = "Kỹ thuật viên không được tự duyệt hoàn tiền cho chính mình." };

            if (r["VmId"] == DBNull.Value)
                return new OrderResult { Success = false, Message = "Yêu cầu không gắn với máy ảo hợp lệ." };

            int vmId = Convert.ToInt32(r["VmId"]);
            int? orderItemId = r["OrderItemId"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["OrderItemId"]);

            // Claim nguyên tử Pending -> Approved trước khi gọi CancelMachine để chống race với RejectRefundRequest / double-approve
            int claimed = DataAccess.Execute(
                "UPDATE RefundRequests SET Status='Approved', ReviewedByUserId=@aid, ReviewNote=@note, ReviewedAt=GETDATE() " +
                "WHERE RefundRequestId=@rid AND Status='Pending'",
                DataAccess.Param("@aid", approverUserId),
                DataAccess.Param("@note", normNote.Length > 0 ? (object)normNote : DBNull.Value),
                DataAccess.Param("@rid", reqId));
            if (claimed != 1)
                return new OrderResult { Success = false, Message = "Yêu cầu hoàn tiền này vừa được xử lý bởi người duyệt khác." };

            var prevTxObj = DataAccess.Scalar(
                "SELECT ISNULL(MAX(TransactionId), 0) FROM Transactions WHERE UserId=@uid AND Type='Refund'",
                DataAccess.Param("@uid", buyerId));
            int prevTxId = prevTxObj == null || prevTxObj == DBNull.Value ? 0 : Convert.ToInt32(prevTxObj);

            string cancelErr = ProvisioningService.CancelMachine(buyerId, vmId);
            if (cancelErr != null)
            {
                // Revert trạng thái về Pending nếu CancelMachine thất bại
                DataAccess.Execute(
                    "UPDATE RefundRequests SET Status='Pending', ReviewedByUserId=NULL, ReviewNote=NULL, ReviewedAt=NULL WHERE RefundRequestId=@rid AND Status='Approved' AND ReviewedByUserId=@aid",
                    DataAccess.Param("@rid", reqId),
                    DataAccess.Param("@aid", approverUserId));
                AuditLog.Write("RefundApproveFailed", "Actor=" + approverUserId + "; ReqId=" + reqId + "; VmId=" + vmId + "; Err=" + cancelErr);
                return new OrderResult { Success = false, Message = "Không hoàn tiền được: " + cancelErr };
            }

            string likePrefix = ("Hoàn tiền hủy máy #" + vmId + " (").Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
            var refObj = DataAccess.Scalar(
                "SELECT TOP 1 Amount FROM Transactions WHERE UserId=@uid AND Type='Refund' AND TransactionId>@prev AND Note LIKE @pfx ESCAPE '\\' ORDER BY TransactionId DESC",
                DataAccess.Param("@uid", buyerId),
                DataAccess.Param("@prev", prevTxId),
                DataAccess.Param("@pfx", likePrefix + "%"));
            decimal actualRefund = refObj == null || refObj == DBNull.Value ? 0m : Convert.ToDecimal(refObj);

            DataAccess.Execute(
                "UPDATE RefundRequests SET ApprovedAmount=@amt WHERE RefundRequestId=@rid",
                DataAccess.Param("@amt", actualRefund),
                DataAccess.Param("@rid", reqId));

            if (orderItemId.HasValue)
            {
                DataAccess.Execute(
                    "UPDATE OrderItems SET ItemStatus='Refunded' WHERE OrderItemId=@iid",
                    DataAccess.Param("@iid", orderItemId.Value));
            }

            AuditLog.Write("RefundApproved",
                "Actor=" + approverUserId + "; ReqId=" + reqId + "; Buyer=" + buyerId + "; VmId=" + vmId + "; Amount=" + actualRefund.ToString("0"));
            return new OrderResult { Success = true, OrderId = reqId, Amount = actualRefund, Message = "Đã duyệt yêu cầu hoàn tiền #" + reqId + ", hủy VM #" + vmId + " và hoàn " + actualRefund.ToString("N0") + " đ vào ví khách hàng." };
        }

        /// <summary>
        /// Người duyệt từ chối yêu cầu hoàn tiền (giữ nguyên máy ảo hoạt động).
        /// </summary>
        public static OrderResult RejectRefundRequest(int approverUserId, string approverRole, int reqId, string reviewNote)
        {
            bool isAdmin = string.Equals(approverRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);
            bool isTech = string.Equals(approverRole, Roles.Technician, StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && !isTech) return new OrderResult { Success = false, Message = "Bạn không có quyền từ chối hoàn tiền." };

            string normNote = Trunc(reviewNote, 500);
            if (normNote.Length == 0)
                return new OrderResult { Success = false, Message = "Vui lòng nhập lý do từ chối yêu cầu hoàn tiền." };

            var dt = DataAccess.Query(
                "SELECT BuyerUserId, OrderItemId, Status FROM RefundRequests WHERE RefundRequestId=@rid",
                DataAccess.Param("@rid", reqId));
            if (dt.Rows.Count == 0) return new OrderResult { Success = false, Message = "Không tìm thấy yêu cầu hoàn tiền." };
            if (Convert.ToString(dt.Rows[0]["Status"]) != "Pending")
                return new OrderResult { Success = false, Message = "Yêu cầu này đã được xử lý trước đó." };

            int buyerId = Convert.ToInt32(dt.Rows[0]["BuyerUserId"]);
            if (buyerId == approverUserId && !isAdmin)
                return new OrderResult { Success = false, Message = "Kỹ thuật viên không được tự xử lý yêu cầu hoàn tiền của chính mình." };

            int rows = DataAccess.Execute(
                "UPDATE RefundRequests SET Status='Rejected', ReviewedByUserId=@aid, ReviewNote=@note, ReviewedAt=GETDATE() " +
                "WHERE RefundRequestId=@rid AND Status='Pending'",
                DataAccess.Param("@aid", approverUserId),
                DataAccess.Param("@note", normNote),
                DataAccess.Param("@rid", reqId));
            if (rows != 1) return new OrderResult { Success = false, Message = "Yêu cầu vừa được xử lý bởi người khác." };

            if (dt.Rows[0]["OrderItemId"] != DBNull.Value)
            {
                DataAccess.Execute(
                    "UPDATE OrderItems SET ItemStatus='Provisioned' WHERE OrderItemId=@iid AND ItemStatus='RefundRequested'",
                    DataAccess.Param("@iid", Convert.ToInt32(dt.Rows[0]["OrderItemId"])));
            }

            AuditLog.Write("RefundRejected",
                "Actor=" + approverUserId + "; ReqId=" + reqId + "; Buyer=" + buyerId + "; Reason=" + normNote);
            return new OrderResult { Success = true, OrderId = reqId, Message = "Đã từ chối yêu cầu hoàn tiền #" + reqId + ". Máy ảo vẫn tiếp tục hoạt động." };
        }
    }
}
