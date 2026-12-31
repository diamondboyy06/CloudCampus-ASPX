using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web;

namespace CloudCampus
{
    /// <summary>
    /// Xuất CSV dùng chung (Admin/ExportCsv, Customer/Reports):
    /// quote chuẩn CSV + chống CSV injection + BOM UTF-8 cho Excel.
    /// </summary>
    public static class CsvExport
    {
        public static string BuildCsv(DataTable table)
        {
            if (table == null) return string.Empty;
            var sb = new StringBuilder();

            for (int i = 0; i < table.Columns.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(EscapeCsv(table.Columns[i].ColumnName, true));
            }
            sb.Append("\r\n");

            foreach (DataRow row in table.Rows)
            {
                for (int i = 0; i < table.Columns.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(FormatCell(row[i]));
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Gửi file CSV về trình duyệt. Response.End() kết thúc response
        /// (ném ThreadAbortException theo thiết kế ASP.NET) nên nơi gọi
        /// không đặt code nào sau lời gọi này.
        /// Tên file do server tạo cố định, không chứa input người dùng.
        /// </summary>
        public static void Download(string fileName, string csv)
        {
            var ctx = HttpContext.Current;
            if (ctx == null) return;
            string safeName = string.IsNullOrWhiteSpace(fileName)
                ? "export.csv"
                : Path.GetFileName(fileName).Replace("\"", "").Replace("\r", "").Replace("\n", "");
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "export.csv";

            var response = ctx.Response;
            response.Clear();
            response.ClearHeaders();
            response.BufferOutput = true;
            response.ContentType = "text/csv; charset=utf-8";
            response.ContentEncoding = Encoding.UTF8;
            response.AddHeader("X-Content-Type-Options", "nosniff");
            response.AddHeader("Content-Disposition",
                "attachment; filename=\"" + safeName + "\"");
            // BOM UTF-8 để Excel nhận diện đúng tiếng Việt.
            response.BinaryWrite(Encoding.UTF8.GetPreamble());
            response.Write(csv ?? string.Empty);
            response.Flush();
            response.End();
        }

        /// <summary>Định dạng một ô theo culture invariant để Excel/máy khác đọc ổn định.</summary>
        private static string FormatCell(object value)
        {
            if (value == null || value == DBNull.Value) return string.Empty;

            // Ô chữ: phải qua chống CSV injection.
            string text = value as string;
            if (text != null) return EscapeCsv(text, true);

            // Ô có kiểu rõ ràng (số/ngày/bool) do server định dạng nên không thể
            // chứa công thức; giữ nguyên số âm thay vì biến thành chữ.
            if (value is DateTime)
                return EscapeCsv(((DateTime)value).ToString(
                    "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), false);
            if (value is decimal)
                return EscapeCsv(((decimal)value).ToString(
                    "0.##", CultureInfo.InvariantCulture), false);
            if (value is double)
                return EscapeCsv(((double)value).ToString(
                    "0.##", CultureInfo.InvariantCulture), false);
            if (value is float)
                return EscapeCsv(((float)value).ToString(
                    "0.##", CultureInfo.InvariantCulture), false);
            if (value is bool)
                return EscapeCsv((bool)value ? "True" : "False", false);

            return EscapeCsv(Convert.ToString(value, CultureInfo.InvariantCulture), false);
        }

        private static bool IsLeadingIgnored(char c)
        {
            return char.IsWhiteSpace(c)
                || c == '\uFEFF'
                || c == '\u200B'
                || c == '\u200C'
                || c == '\u200D';
        }

        private static string TrimLeadingWhitespaceAndZeroWidth(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            int i = 0;
            while (i < value.Length && IsLeadingIgnored(value[i]))
            {
                i++;
            }
            return i == 0 ? value : value.Substring(i);
        }

        private static bool IsFormulaTrigger(char c)
        {
            return c == '=' || c == '+' || c == '-' || c == '@'
                || c == '\t' || c == '\r' || c == '\n' || c == '|'
                || c == '＝' || c == '＋' || c == '－' || c == '＠' || c == '｜';
        }

        /// <summary>
        /// Chống CSV injection + quote chuẩn CSV.
        /// Ô chữ bắt đầu (hoặc sau khoảng trắng đầu / ký tự zero-width) bằng = + - @ \t \r \n |
        /// hoặc dạng toàn chiều rộng ＝＋－＠｜ được tiền tố dấu nháy đơn mà vẫn
        /// giữ nguyên khoảng trắng gốc để Excel/Sheets hiểu là chữ.
        /// Ô chứa dấu phẩy, dấu ngoặc kép, tab hoặc xuống dòng được bọc ngoặc kép,
        /// ngoặc kép bên trong nhân đôi.
        /// </summary>
        private static string EscapeCsv(string value, bool isText)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;

            if (isText)
            {
                char first = value[0];
                string trimmed = TrimLeadingWhitespaceAndZeroWidth(value);
                if (IsFormulaTrigger(first) || (trimmed.Length > 0 && IsFormulaTrigger(trimmed[0])))
                {
                    value = "'" + value;
                }
            }

            bool needsQuote = value.IndexOfAny(new[] { ',', '"', '\r', '\n', '\t' }) >= 0
                              || value != value.Trim();
            if (!needsQuote) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
