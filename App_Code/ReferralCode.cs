using System;
using System.Globalization;

namespace CloudCampus
{
    /// <summary>
    /// Mã giới thiệu suy ra từ UserId, dạng CC-000123-45 (45 là số kiểm tra).
    /// Không cần cột lưu mã riêng; số kiểm tra chỉ chống gõ nhầm/sửa bừa,
    /// không phải bí mật — trang đăng ký vẫn kiểm tra người giới thiệu
    /// tồn tại và đang hoạt động trong database trước khi lưu.
    /// </summary>
    public static class ReferralCode
    {
        public static string ForUser(int userId)
        {
            if (userId <= 0)
                throw new ArgumentOutOfRangeException("userId", "UserId phải lớn hơn 0.");
            return "CC-" + userId.ToString("D6") + "-" + Checksum(userId).ToString("D2");
        }

        /// <summary>Giải mã ?ref= thành UserId; sai định dạng/số kiểm tra thì false.</summary>
        public static bool TryParseUserId(string code, out int userId)
        {
            userId = 0;
            if (string.IsNullOrWhiteSpace(code)) return false;
            var parts = code.Trim().ToUpperInvariant().Split('-');
            if (parts.Length != 3 || parts[0] != "CC") return false;
            if (parts[1].Length != 6 || parts[2].Length != 2) return false;
            int id, check;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0)
                return false;
            if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out check))
                return false;
            if (check != Checksum(id)) return false;
            userId = id;
            return true;
        }

        private static int Checksum(int userId)
        {
            return (int)((userId * 37L + 11) % 97);
        }
    }
}
