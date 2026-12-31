using System;
using System.Data.SqlClient;

namespace CloudCampus
{
    /// <summary>
    /// Ví nội bộ: nạp tiền mô phỏng, trừ tiền thuê máy, hoàn tiền.
    /// Mọi thay đổi số dư đều ghi Transactions và chạy trong transaction SQL
    /// để tránh trừ tiền hai lần khi người dùng bấm đúp.
    /// </summary>
    public static class WalletService
    {
        public static decimal GetBalance(int userId)
        {
            var v = DataAccess.Scalar("SELECT Balance FROM Wallets WHERE UserId=@uid",
                DataAccess.Param("@uid", userId));
            return v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v);
        }

        public static void EnsureWallet(int userId)
        {
            // UPDLOCK+HOLDLOCK trong một batch: hai request đồng thời không
            // cùng chèn hai dòng ví (UserId UNIQUE) làm một request văng lỗi.
            DataAccess.Execute(
                "BEGIN TRANSACTION; " +
                "IF NOT EXISTS(SELECT 1 FROM Wallets WITH (UPDLOCK, HOLDLOCK) WHERE UserId=@uid) " +
                "INSERT INTO Wallets(UserId,Balance) VALUES(@uid,0); COMMIT TRANSACTION;",
                DataAccess.Param("@uid", userId));
        }

        /// <summary>Nạp tiền mô phỏng (không cổng thanh toán thật).
        /// Trả null nếu thành công, thông báo nếu request đã được xử lý.</summary>
        public static string Deposit(int userId, decimal amount, string note,
            string idempotencyKey)
        {
            if (amount <= 0) throw new ArgumentException("Số tiền nạp phải dương.");
            if (amount != decimal.Truncate(amount))
                throw new ArgumentException("Số tiền nạp phải là số nguyên VND.");
            return ChangeBalance(userId, amount, "Deposit", note, idempotencyKey);
        }

        public static string NormalizeKey(string idempotencyKey)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey)) return null;
            var key = idempotencyKey.Trim();
            return key.Length <= 64 ? key : EntityCode.HashSha256(key);
        }

        /// <summary>Request token đã ghi giao dịch chưa (kiểm tra trong
        /// transaction của thao tác tiền, khóa theo index unique).</summary>
        public static bool HasProcessedRequest(SqlConnection conn,
            SqlTransaction tx, int userId, string idempotencyKey)
        {
            var key = NormalizeKey(idempotencyKey);
            if (key == null) return false;
            using (var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM Transactions WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE UserId=@uid AND IdempotencyKey=@key", conn, tx))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@key", key);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        public static bool IsUniqueViolation(SqlException ex)
        {
            return ex.Number == 2601 || ex.Number == 2627;
        }

        /// <summary>Trừ tiền; trả false nếu số dư không đủ hoặc chưa có ví, không trừ âm.</summary>
        public static bool TryCharge(int userId, decimal amount, string type, string note)
        {
            if (amount < 0) throw new ArgumentException("Số tiền trừ không được âm.");
            if (amount != decimal.Truncate(amount))
                throw new ArgumentException("Số tiền trừ phải là số nguyên VND.");
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    // Khóa dòng ví trong transaction để tránh race condition.
                    using (var cmd = new SqlCommand(
                        "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        var balanceObj = cmd.ExecuteScalar();
                        if (balanceObj == null || balanceObj == DBNull.Value)
                        {
                            tx.Rollback();
                            return false;
                        }
                        var balance = Convert.ToDecimal(balanceObj);
                        if (balance < amount) { tx.Rollback(); return false; }
                    }
                    int updated;
                    using (var cmd = new SqlCommand(
                        "UPDATE Wallets SET Balance=Balance-@amt WHERE UserId=@uid AND Balance>=@amt",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@amt", amount);
                        updated = cmd.ExecuteNonQuery();
                    }
                    if (updated != 1)
                    {
                        tx.Rollback();
                        return false;
                    }
                    using (var cmd = new SqlCommand(
                        "INSERT INTO Transactions(UserId,Type,Amount,Note) VALUES(@uid,@type,-@amt,@note)",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@type", type);
                        cmd.Parameters.AddWithValue("@amt", amount);
                        cmd.Parameters.AddWithValue("@note", (object)note ?? DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }
                    tx.Commit();
                    return true;
                }
            }
        }

        public static void Refund(int userId, decimal amount, string note)
        {
            if (amount < 0) throw new ArgumentException("Số tiền hoàn không được âm.");
            if (amount != decimal.Truncate(amount))
                throw new ArgumentException("Số tiền hoàn phải là số nguyên VND.");
            if (amount > 0) ChangeBalance(userId, amount, "Refund", note, null);
        }

        private static string ChangeBalance(int userId, decimal delta, string type,
            string note, string idempotencyKey)
        {
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                  try
                  {
                    if (HasProcessedRequest(conn, tx, userId, idempotencyKey))
                    {
                        tx.Rollback();
                        return "Yêu cầu này đã được xử lý trước đó, số dư không bị cộng/trừ lại.";
                    }
                    // Tạo ví nếu chưa có ngay trong transaction; trước đây ví
                    // thiếu dòng thì UPDATE trúng 0 dòng nhưng vẫn ghi giao
                    // dịch, tiền nạp "bốc hơi" khỏi số dư.
                    using (var cmd = new SqlCommand(
                        "IF NOT EXISTS(SELECT 1 FROM Wallets WITH (UPDLOCK, HOLDLOCK) WHERE UserId=@uid) " +
                        "INSERT INTO Wallets(UserId,Balance) VALUES(@uid,0);",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SqlCommand(
                        "UPDATE Wallets SET Balance=Balance+@delta WHERE UserId=@uid;" +
                        "INSERT INTO Transactions(UserId,Type,Amount,Note,IdempotencyKey) " +
                        "VALUES(@uid,@type,@delta,@note,@key);",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@delta", delta);
                        cmd.Parameters.AddWithValue("@type", type);
                        cmd.Parameters.AddWithValue("@note", (object)note ?? DBNull.Value);
                        var key = NormalizeKey(idempotencyKey);
                        cmd.Parameters.AddWithValue("@key", (object)key ?? DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }
                    tx.Commit();
                    return null;
                  }
                  catch (SqlException ex)
                  {
                    try { tx.Rollback(); } catch { }
                    if (IsUniqueViolation(ex))
                        return "Yêu cầu này đã được xử lý trước đó, số dư không bị cộng/trừ lại.";
                    throw;
                  }
                }
            }
        }

    }
}
