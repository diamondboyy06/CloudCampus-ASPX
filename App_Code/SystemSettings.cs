using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web;
using System.Web.Caching;

namespace CloudCampus
{
    /// <summary>
    /// Cài đặt hệ thống mô phỏng lưu ở bảng Settings([Key], [Value]),
    /// Admin sửa tại Admin/SystemSettings.aspx.
    /// Đọc (Get*) là fail-safe: database cũ chưa có bảng Settings hoặc
    /// lỗi kết nối thì trả giá trị mặc định, trang công khai không sập.
    /// Ghi (Set) ném exception để trang Admin báo rõ cần chạy migration.
    /// </summary>
    public static class SystemSettings
    {
        public const string MaintenanceMode = "maintenance_mode";
        public const string MaintenanceMessage = "maintenance_message";
        public const string TermDiscount3M = "term_discount_3m";
        public const string TermDiscount6M = "term_discount_6m";
        public const string TermDiscount12M = "term_discount_12m";
        public const string ReferralReward = "referral_reward";

        private const string CachePrefix = "CC_SETTING_";
        private const int CacheSeconds = 30;
        private static readonly object MissingSentinel = new object();

        public const string DefaultMaintenanceMessage =
            "Hệ thống đang bảo trì theo kế hoạch. Máy ảo hiện tại vẫn hoạt động; " +
            "vui lòng quay lại sau ít phút.";

        public static string Get(string key, string defaultValue)
        {
            if (string.IsNullOrEmpty(key)) return defaultValue;
            string cacheKey = CachePrefix + key;
            var cached = HttpRuntime.Cache.Get(cacheKey);
            if (cached != null)
            {
                if (ReferenceEquals(cached, MissingSentinel)) return defaultValue;
                var cachedText = cached as string;
                return string.IsNullOrWhiteSpace(cachedText) ? defaultValue : cachedText;
            }
            try
            {
                var v = DataAccess.Scalar(
                    "SELECT [Value] FROM Settings WHERE [Key]=@key",
                    DataAccess.Param("@key", key));
                object toCache = (v == null || v == DBNull.Value)
                    ? MissingSentinel
                    : Convert.ToString(v);
                HttpRuntime.Cache.Insert(cacheKey, toCache, null,
                    DateTime.UtcNow.AddSeconds(CacheSeconds), Cache.NoSlidingExpiration);
                if (ReferenceEquals(toCache, MissingSentinel)) return defaultValue;
                var text = (string)toCache;
                return string.IsNullOrWhiteSpace(text) ? defaultValue : text;
            }
            catch
            {
                // Bảng Settings chưa có (DB cũ) hoặc DB chưa sẵn sàng:
                // dùng mặc định thay vì làm sập trang đang đọc cài đặt.
                return defaultValue;
            }
        }

        public static bool GetBool(string key, bool defaultValue)
        {
            var text = Get(key, defaultValue ? "1" : "0").Trim();
            if (text == "1" || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
                return true;
            if (text == "0" || string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
                return false;
            return defaultValue;
        }

        public static int GetInt(string key, int defaultValue)
        {
            int value;
            return int.TryParse(Get(key, defaultValue.ToString(CultureInfo.InvariantCulture)),
                       NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value
                : defaultValue;
        }

        public static decimal GetDecimal(string key, decimal defaultValue)
        {
            decimal value;
            return decimal.TryParse(Get(key, defaultValue.ToString(CultureInfo.InvariantCulture)),
                       NumberStyles.Number, CultureInfo.InvariantCulture, out value)
                ? value
                : defaultValue;
        }

        /// <summary>Bảng Settings tồn tại và đọc được hay không (trang Admin kiểm tra trước khi cho lưu).</summary>
        public static bool IsAvailable()
        {
            try
            {
                var v = DataAccess.Scalar("SELECT OBJECT_ID('Settings')");
                return v != null && v != DBNull.Value;
            }
            catch
            {
                return false;
            }
        }

        public static void Invalidate(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            HttpRuntime.Cache.Remove(CachePrefix + key);
        }

        public static void InvalidateAll()
        {
            var keysToRemove = new List<string>();
            var enumerator = HttpRuntime.Cache.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var cacheKey = enumerator.Key as string;
                if (cacheKey != null && cacheKey.StartsWith(CachePrefix, StringComparison.Ordinal))
                {
                    keysToRemove.Add(cacheKey);
                }
            }
            foreach (var cacheKey in keysToRemove)
            {
                HttpRuntime.Cache.Remove(cacheKey);
            }
            Invalidate(MaintenanceMode);
            Invalidate(MaintenanceMessage);
            Invalidate(TermDiscount3M);
            Invalidate(TermDiscount6M);
            Invalidate(TermDiscount12M);
            Invalidate(ReferralReward);
        }

        /// <summary>Upsert một khóa. Ném exception nếu bảng chưa có để nơi gọi báo migration.</summary>
        public static void Set(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Khóa cài đặt không được để trống.");
            var safeValue = value ?? string.Empty;
            if (safeValue.Length > 500)
                throw new ArgumentException("Giá trị cài đặt không được vượt quá 500 ký tự.");
            DataAccess.Execute(
                "MERGE Settings WITH (HOLDLOCK) AS target " +
                "USING (SELECT @key AS [Key]) AS source ON target.[Key] = source.[Key] " +
                "WHEN MATCHED THEN UPDATE SET [Value]=@value " +
                "WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (@key, @value);",
                DataAccess.Param("@key", key),
                DataAccess.Param("@value", safeValue));
            Invalidate(key);
        }
    }
}
