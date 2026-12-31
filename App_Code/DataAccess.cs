using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace CloudCampus
{
    /// <summary>
    /// Truy cập dữ liệu duy nhất của hệ thống.
    /// Mọi câu lệnh đều dùng SqlParameter — tuyệt đối không nối chuỗi SQL
    /// với dữ liệu người dùng để chống SQL Injection.
    /// </summary>
    public static class DataAccess
    {
        private static string ConnectionString
        {
            get
            {
                // Ưu tiên biến môi trường khi chạy Docker/production:
                // container Windows không dùng được Integrated Security của
                // máy host, nên compose truyền CLOUDCAMPUS_DB_CONNECTION
                // (SQL authentication, Data Source=host.docker.internal,...).
                // Dev/IIS Express không đặt biến này thì dùng Web.config.
                string fromEnv = Environment.GetEnvironmentVariable("CLOUDCAMPUS_DB_CONNECTION");
                if (!string.IsNullOrWhiteSpace(fromEnv))
                {
                    return fromEnv.Trim();
                }
                var setting = ConfigurationManager.ConnectionStrings["CloudCampusDb"];
                if (setting == null || string.IsNullOrWhiteSpace(setting.ConnectionString))
                {
                    throw new InvalidOperationException(
                        "Thiếu chuỗi kết nối: đặt biến môi trường CLOUDCAMPUS_DB_CONNECTION " +
                        "hoặc khai báo connectionStrings/CloudCampusDb trong Web.config.");
                }
                return setting.ConnectionString;
            }
        }

        public static SqlConnection CreateConnection()
        {
            return new SqlConnection(ConnectionString);
        }

        public static DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (var conn = CreateConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                using (var adapter = new SqlDataAdapter(cmd))
                {
                    var table = new DataTable();
                    adapter.Fill(table);
                    return table;
                }
            }
        }

        public static object Scalar(string sql, params SqlParameter[] parameters)
        {
            using (var conn = CreateConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                conn.Open();
                return cmd.ExecuteScalar();
            }
        }

        public static int Execute(string sql, params SqlParameter[] parameters)
        {
            using (var conn = CreateConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                conn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        public static SqlParameter Param(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }
    }
}
