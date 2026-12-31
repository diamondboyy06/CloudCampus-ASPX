using System;
using System.Globalization;
using System.Security.Cryptography;

namespace CloudCampus
{
    /// <summary>
    /// Băm mật khẩu bằng PBKDF2 (Rfc2898DeriveBytes) với salt ngẫu nhiên.
    /// Định dạng lưu: iterations.saltBase64.hashBase64
    /// Không bao giờ lưu mật khẩu dạng plain text.
    /// </summary>
    public static class PasswordHasher
    {
        private const int Iterations = 100000;
        private const int MinIterations = 10000;
        private const int MaxIterations = 1000000;
        private const int MinSaltBytes = 8;
        private const int SaltBytes = 16;
        private const int HashBytes = 32;

        public static string Hash(string password)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Mật khẩu trống.");
            var salt = new byte[SaltBytes];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            var hash = Derive(password, salt, Iterations);
            return Iterations + "." + Convert.ToBase64String(salt) + "." + Convert.ToBase64String(hash);
        }

        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(stored)) return false;
            var parts = stored.Split('.');
            if (parts.Length != 3) return false;
            int iterations;
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out iterations)
                || iterations < MinIterations || iterations > MaxIterations)
                return false;
            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[1]);
                expected = Convert.FromBase64String(parts[2]);
            }
            catch (FormatException) { return false; }
            if (salt.Length < MinSaltBytes || expected.Length != HashBytes) return false;
            var actual = Derive(password, salt, iterations);
            return FixedTimeEquals(actual, expected);
        }

        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                return pbkdf2.GetBytes(HashBytes);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
