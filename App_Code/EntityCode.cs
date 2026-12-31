using System;
using System.Security.Cryptography;
using System.Text;

namespace CloudCampus
{
    /// <summary>
    /// Quy tắc định danh tập trung cho toàn hệ thống CloudCampus (không trùng lặp,
    /// có số kiểm tra mod-97 chống gõ nhầm, không cần thêm cột DB riêng):
    ///   - Mã khách hàng: KH-{UserId:D6}-{Checksum:D2}
    ///   - Mã gói:        GOI-{PlanId:D6}-{Checksum:D2}
    ///   - Mã Node:       ND-{NodeId:D6}-{Checksum:D2}
    ///   - Mã khuyến mãi: KM-{CouponId:D6}-{Checksum:D2}
    ///   - Mã ticket:     TK-{TicketId:D6}-{Checksum:D2}
    ///   - Mã máy ảo:     VM-{yyyyMMdd}-{VmId:D6}-{Checksum:D2}
    ///   - Mã đơn hàng:   DH-{yyyyMMdd}-{InvoiceId:D6}-{Checksum:D2}
    ///   - Mã giao dịch:  GD-{yyyyMMdd}-{TransactionId:D6}-{Checksum:D2}
    ///   - API Key:       cc_live_{256-bit CSPRNG base64url} (chỉ lưu hash SHA-256)
    /// </summary>
    public static class EntityCode
    {
        public const string ApiKeyPrefix = "cc_live_";

        public static string CustomerCode(int userId)
        {
            if (userId <= 0) return string.Empty;
            return string.Format("KH-{0:D6}-{1:D2}", userId, Checksum(userId, 31L, 17L));
        }

        public static string PlanCode(object planIdObj)
        {
            int id;
            if (!TryToPositiveInt(planIdObj, out id)) return string.Empty;
            return string.Format("GOI-{0:D6}-{1:D2}", id, Checksum(id, 37L, 13L));
        }

        public static string NodeCode(object nodeIdObj)
        {
            int id;
            if (!TryToPositiveInt(nodeIdObj, out id)) return string.Empty;
            return string.Format("ND-{0:D6}-{1:D2}", id, Checksum(id, 43L, 11L));
        }

        public static string CouponCode(object couponIdObj)
        {
            int id;
            if (!TryToPositiveInt(couponIdObj, out id)) return string.Empty;
            return string.Format("KM-{0:D6}-{1:D2}", id, Checksum(id, 47L, 29L));
        }

        public static string TicketCode(object ticketIdObj)
        {
            int id;
            if (!TryToPositiveInt(ticketIdObj, out id)) return string.Empty;
            return string.Format("TK-{0:D6}-{1:D2}", id, Checksum(id, 59L, 31L));
        }

        public static string MachineCode(object vmIdObj, object startAtObj)
        {
            int id;
            DateTime dt;
            if (!TryToPositiveInt(vmIdObj, out id) || !TryToDate(startAtObj, out dt))
                return string.Empty;
            return string.Format("VM-{0:yyyyMMdd}-{1:D6}-{2:D2}", dt, id, Checksum(id, 41L, 23L));
        }

        public static string OrderCode(object invoiceIdObj, object createdAtObj)
        {
            int id;
            DateTime dt;
            if (!TryToPositiveInt(invoiceIdObj, out id) || !TryToDate(createdAtObj, out dt))
                return string.Empty;
            return string.Format("DH-{0:yyyyMMdd}-{1:D6}-{2:D2}", dt, id, Checksum(id, 53L, 29L));
        }

        public static string InvoiceCode(object invoiceIdObj, object createdAtObj)
        {
            int id;
            DateTime dt;
            if (!TryToPositiveInt(invoiceIdObj, out id) || !TryToDate(createdAtObj, out dt))
                return string.Empty;
            return string.Format("HD-{0:yyyyMMdd}-{1:D6}-{2:D2}", dt, id, Checksum(id, 67L, 37L));
        }

        public static string TransactionCode(object txIdObj, object createdAtObj)
        {
            int id;
            DateTime dt;
            if (!TryToPositiveInt(txIdObj, out id) || !TryToDate(createdAtObj, out dt))
                return string.Empty;
            return string.Format("GD-{0:yyyyMMdd}-{1:D6}-{2:D2}", dt, id, Checksum(id, 61L, 19L));
        }

        /// <summary>
        /// Sinh API key không thể đoán bằng bộ sinh ngẫu nhiên mật mã học
        /// (32 byte = 256 bit entropy, base64url 43 ký tự).
        /// Database chỉ lưu SHA-256 hex (64 ký tự) của key gốc.
        /// </summary>
        public static void GenerateApiKey(out string rawKey, out string displayPrefix, out string sha256Hash)
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);

            rawKey = ApiKeyPrefix + Convert.ToBase64String(bytes)
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            displayPrefix = rawKey.Substring(0, ApiKeyPrefix.Length + 6) + "…";
            sha256Hash = HashSha256(rawKey);
        }

        public static string HashSha256(string input)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? "")))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static int Checksum(int id, long multiplier, long offset)
        {
            return (int)((Math.Abs((long)id) * multiplier + offset) % 97L);
        }

        private static bool TryToPositiveInt(object val, out int id)
        {
            id = 0;
            if (val == null || val == DBNull.Value) return false;
            int parsed;
            if (!int.TryParse(Convert.ToString(val), out parsed) || parsed <= 0) return false;
            id = parsed;
            return true;
        }

        private static bool TryToDate(object val, out DateTime dt)
        {
            dt = DateTime.MinValue;
            if (val == null || val == DBNull.Value) return false;
            if (val is DateTime)
            {
                dt = (DateTime)val;
                return true;
            }
            return DateTime.TryParse(Convert.ToString(val), out dt);
        }
    }
}
