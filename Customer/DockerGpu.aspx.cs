using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    /// <summary>
    /// Thuê Docker GPU theo giờ (mô phỏng): chọn image trong whitelist cố định,
    /// gói GPU và số giờ; toàn bộ việc kiểm tra gói/ví/node, trừ tiền, cấp máy
    /// và ghi log chạy trong MỘT SqlTransaction để không trừ tiền khi hết GPU
    /// và không cấp máy khi số dư không đủ. Không chạy Docker thật.
    /// Hết giờ máy không tự xóa — khách hủy máy để trả tài nguyên về node.
    /// </summary>
    public partial class CustomerDockerGpu : Page
    {
        // Whitelist image cố định trong code: khóa gửi từ trình duyệt chỉ dùng
        // để tra cứu tại đây, không đưa thẳng vào SQL hay tên máy.
        private static readonly Dictionary<string, string> Images =
            new Dictionary<string, string>
            {
                { "pytorch", "PyTorch 2.x (CUDA)" },
                { "tensorflow", "TensorFlow 2.x (GPU)" },
                { "jupyter", "JupyterLab (CUDA)" },
                { "ollama", "Ollama (LLM)" },
            };

        // Whitelist số giờ thuê; giá trị ngoài danh sách bị từ chối ở server.
        private static readonly int[] AllowedHours = { 1, 2, 4, 8, 12, 24, 48, 72 };

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            if (!IsPostBack) { RequestToken.Get(ViewState); /* seed token ở GET: bấm đúp dùng chung token */ Bind(); }
        }

        private static string Money(decimal value)
        {
            return value.ToString("N0") + " đ";
        }

        private static string Truncate(string text, int maxLength)
        {
            if (text == null) return string.Empty;
            return text.Length <= maxLength ? text : text.Substring(0, maxLength);
        }

        private void ShowMsg(string text, bool ok, int? vmId)
        {
            pnlMsg.Visible = true;
            pnlMsg.CssClass = ok ? "msg-ok" : "msg-error";
            lblMsg.Text = HttpUtility.HtmlEncode(text);
            hlMyMachines.Visible = vmId.HasValue;
            hlConsole.Visible = vmId.HasValue;
            if (vmId.HasValue)
                hlConsole.NavigateUrl = "Console.aspx?id=" + vmId.Value;
        }

        private void Bind()
        {
            var uid = AuthHelper.CurrentUserId.Value;
            WalletService.EnsureWallet(uid);
            lblBalance.Text = HttpUtility.HtmlEncode(Money(WalletService.GetBalance(uid)));

            // Chỉ gói GPU đang bán; giá/giờ phải dương mới thuê được.
            var plans = DataAccess.Query(
                "SELECT PlanId, Name, CpuCores, RamGb, SsdGb, GpuCount, PricePerHour, SalePercent, Description " +
                "FROM Plans WHERE Category='GPU' AND IsActive=1 AND PlanStatus='Active' AND PricePerHour>0 " +
                "ORDER BY PricePerHour, PlanId");
            foreach (DataRow p in plans.Rows)
            {
                decimal rawHourly = Convert.ToDecimal(p["PricePerHour"]);
                int salePct = PlanPricing.ClampSale(p["SalePercent"]);
                p["PricePerHour"] = PlanPricing.EffectivePrice(rawHourly, salePct);
            }
            gvPlans.DataSource = plans;
            gvPlans.DataBind();

            var selectedPlan = ddlPlan.SelectedValue;
            ddlPlan.Items.Clear();
            foreach (DataRow p in plans.Rows)
            {
                ddlPlan.Items.Add(new ListItem(
                    Convert.ToString(p["Name"]) + " — " +
                    Money(Convert.ToDecimal(p["PricePerHour"])) + "/giờ (" +
                    Convert.ToInt32(p["CpuCores"]) + " CPU, " +
                    Convert.ToInt32(p["RamGb"]) + " GB RAM, " +
                    Convert.ToInt32(p["SsdGb"]) + " GB SSD, " +
                    Convert.ToInt32(p["GpuCount"]) + " GPU)",
                    Convert.ToInt32(p["PlanId"]).ToString()));
            }
            if (selectedPlan.Length > 0 && ddlPlan.Items.FindByValue(selectedPlan) != null)
                ddlPlan.SelectedValue = selectedPlan;
            btnRent.Enabled = ddlPlan.Items.Count > 0;

            var selectedImage = ddlImage.SelectedValue;
            ddlImage.Items.Clear();
            foreach (var image in Images)
                ddlImage.Items.Add(new ListItem(image.Value, image.Key));
            if (selectedImage.Length > 0 && ddlImage.Items.FindByValue(selectedImage) != null)
                ddlImage.SelectedValue = selectedImage;

            var selectedHours = ddlHours.SelectedValue;
            ddlHours.Items.Clear();
            foreach (var h in AllowedHours)
                ddlHours.Items.Add(new ListItem(h + " giờ", h.ToString()));
            if (selectedHours.Length > 0 && ddlHours.Items.FindByValue(selectedHours) != null)
                ddlHours.SelectedValue = selectedHours;

            // Lịch sử thuê Docker GPU của chính người dùng.
            gvHistory.DataSource = DataAccess.Query(
                "SELECT TOP 10 Note, Amount, CreatedAt FROM Transactions " +
                "WHERE Type='DockerGpu' AND UserId=@uid " +
                "ORDER BY CreatedAt DESC, TransactionId DESC",
                DataAccess.Param("@uid", uid));
            gvHistory.DataBind();
        }

        private static int CryptoRandomInt(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive) throw new ArgumentOutOfRangeException("minInclusive");
            long range = (long)maxExclusive - minInclusive;
            var bytes = new byte[4];
            using (var rng = new RNGCryptoServiceProvider())
            {
                long maxUnbiased = (uint.MaxValue + 1L) - ((uint.MaxValue + 1L) % range);
                while (true)
                {
                    rng.GetBytes(bytes);
                    uint val = BitConverter.ToUInt32(bytes, 0);
                    if (val < maxUnbiased)
                        return minInclusive + (int)(val % range);
                }
            }
        }

        private static string AllocateUniqueIp(SqlConnection conn, SqlTransaction tx, int nodeId)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = new SqlCommand(
                "SELECT IpAddress FROM VirtualMachines WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE NodeId=@node AND Status<>'Cancelled' AND IpAddress IS NOT NULL",
                conn, tx))
            {
                cmd.Parameters.AddWithValue("@node", nodeId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        used.Add(Convert.ToString(reader["IpAddress"]));
                }
            }

            string prefix = "10.20." + (nodeId % 250 + 1) + ".";
            for (int attempt = 0; attempt < 20; attempt++)
            {
                string candidate = prefix + CryptoRandomInt(2, 250);
                if (!used.Contains(candidate)) return candidate;
            }
            for (int last = 2; last < 250; last++)
            {
                string candidate = prefix + last;
                if (!used.Contains(candidate)) return candidate;
            }
            return null;
        }

        private static int Exec(SqlConnection conn, SqlTransaction tx, string sql,
            params SqlParameter[] parameters)
        {
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        protected void btnRent_Click(object sender, EventArgs e)
        {
            // Kiểm tra quyền lại trong handler, không chỉ ở Page_Load.
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            var uid = AuthHelper.CurrentUserId.Value;

            // Validate server-side cả 3 đầu vào, không tin postback.
            var imageKey = ddlImage.SelectedValue;
            string imageLabel;
            if (string.IsNullOrEmpty(imageKey) || !Images.TryGetValue(imageKey, out imageLabel))
            { ShowMsg("Image không nằm trong danh mục cho phép.", false, null); Bind(); return; }

            int hours;
            if (!int.TryParse(ddlHours.SelectedValue, out hours) ||
                Array.IndexOf(AllowedHours, hours) < 0)
            { ShowMsg("Số giờ thuê không hợp lệ.", false, null); Bind(); return; }

            int planId;
            if (!int.TryParse(ddlPlan.SelectedValue, out planId) || planId <= 0)
            { ShowMsg("Hãy chọn một gói GPU đang bán.", false, null); Bind(); return; }

            WalletService.EnsureWallet(uid);

            string error = null;
            var vmId = 0;
            var price = 0m;
            var expireAt = DateTime.MinValue;

            const int maxAttempts = 2;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                error = null;
                vmId = 0;
                price = 0m;
                expireAt = DateTime.MinValue;

                using (var conn = DataAccess.CreateConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            if (WalletService.HasProcessedRequest(conn, tx, uid,
                                    RequestToken.Get(ViewState)))
                            {
                                tx.Rollback();
                                RequestToken.Rotate(ViewState);
                                ShowMsg("Yêu cầu thuê Docker GPU này đã được xử lý trước đó, ví không bị trừ lại.",
                                    false, null);
                                Bind();
                                return;
                            }
                            var nowDb = Convert.ToDateTime(
                                new SqlCommand("SELECT GETDATE()", conn, tx).ExecuteScalar());
                            // (1) Khóa dòng gói và đọc lại giá/cấu hình trong transaction:
                            // gói bị tắt bán hoặc đổi giá giữa lúc xem và lúc thuê đều
                            // được chốt theo dữ liệu tại thời điểm thuê.
                            string planName = null;
                            int cpu = 0, ram = 0, ssd = 0, gpu = 0;
                            decimal effectiveHourly = 0m;
                            using (var cmd = new SqlCommand(
                                "SELECT Name, CpuCores, RamGb, SsdGb, GpuCount, PricePerHour, SalePercent " +
                                "FROM Plans WITH (UPDLOCK) " +
                                "WHERE PlanId=@plan AND Category='GPU' AND IsActive=1 AND PlanStatus='Active' AND PricePerHour>0",
                                conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@plan", planId);
                                using (var reader = cmd.ExecuteReader())
                                {
                                    if (reader.Read())
                                    {
                                        planName = Convert.ToString(reader["Name"]);
                                        cpu = Convert.ToInt32(reader["CpuCores"]);
                                        ram = Convert.ToInt32(reader["RamGb"]);
                                        ssd = Convert.ToInt32(reader["SsdGb"]);
                                        gpu = Convert.ToInt32(reader["GpuCount"]);
                                        decimal rawHourly = Convert.ToDecimal(reader["PricePerHour"]);
                                        int salePct = PlanPricing.ClampSale(reader["SalePercent"]);
                                        effectiveHourly = PlanPricing.EffectivePrice(rawHourly, salePct);
                                        price = effectiveHourly * hours;
                                    }
                                }
                            }
                            if (planName == null)
                                error = "Gói GPU không tồn tại, đã ngừng bán hoặc chưa có giá/giờ.";
                            else if (effectiveHourly <= 0m)
                                error = "Gói GPU chưa có giá/giờ hợp lệ.";

                            // (2) Khóa dòng ví, kiểm tra số dư trước khi trừ bất cứ thứ gì.
                            if (error == null)
                            {
                                object balanceValue;
                                using (var cmd = new SqlCommand(
                                    "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid",
                                    conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@uid", uid);
                                    balanceValue = cmd.ExecuteScalar();
                                }
                                if (balanceValue == null || balanceValue == DBNull.Value)
                                {
                                    error = "Không tìm thấy ví của bạn. Cần " + Money(price) +
                                            " để thuê " + hours + " giờ; hãy nạp tiền rồi thử lại.";
                                }
                                else
                                {
                                    var balance = Convert.ToDecimal(balanceValue);
                                    if (balance < price)
                                        error = "Số dư ví không đủ: cần " + Money(price) +
                                                " cho " + hours + " giờ, số dư hiện tại " +
                                                Money(balance) + ". Chưa trừ đồng nào; " +
                                                "hãy nạp thêm hoặc chọn ít giờ hơn.";
                                }
                            }

                            // (3) Khóa node đầu tiên còn đủ CPU/RAM/SSD/GPU cho gói.
                            int? nodeId = null;
                            if (error == null)
                            {
                                using (var cmd = new SqlCommand(
                                    "SELECT TOP 1 NodeId FROM Nodes WITH (UPDLOCK) " +
                                    "WHERE IsActive=1 AND CpuTotal-CpuUsed>=@cpu " +
                                    "AND RamTotalGb-RamUsedGb>=@ram " +
                                    "AND SsdTotalGb-SsdUsedGb>=@ssd " +
                                    "AND GpuTotal-GpuUsed>=@gpu ORDER BY NodeId",
                                    conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@cpu", cpu);
                                    cmd.Parameters.AddWithValue("@ram", ram);
                                    cmd.Parameters.AddWithValue("@ssd", ssd);
                                    cmd.Parameters.AddWithValue("@gpu", gpu);
                                    var v = cmd.ExecuteScalar();
                                    if (v != null && v != DBNull.Value) nodeId = Convert.ToInt32(v);
                                }
                                if (!nodeId.HasValue)
                                    error = "Hết GPU trống cho gói này. Chưa trừ đồng nào; " +
                                            "hãy chọn gói nhỏ hơn hoặc thử lại sau.";
                            }

                            string ip = null;
                            if (error == null)
                            {
                                ip = AllocateUniqueIp(conn, tx, nodeId.Value);
                                if (ip == null)
                                    error = "Node đã hết địa chỉ IP khả dụng. Chưa trừ đồng nào; hãy thử lại sau.";
                            }

                            if (error != null)
                            {
                                tx.Rollback();
                                ShowMsg(error, false, null);
                                Bind();
                                return;
                            }

                            // (4) Trừ ví + ghi giao dịch + giữ tài nguyên node + cấp máy
                            // + log sử dụng + audit, tất cả trong cùng transaction.
                            var charged = Exec(conn, tx,
                                "UPDATE Wallets SET Balance=Balance-@price " +
                                "WHERE UserId=@uid AND Balance>=@price",
                                DataAccess.Param("@price", price),
                                DataAccess.Param("@uid", uid));
                            if (charged != 1)
                                throw new InvalidOperationException("Không trừ được ví.");

                            Exec(conn, tx,
                                "INSERT INTO Transactions(UserId, Type, Amount, Note, IdempotencyKey) " +
                                "VALUES(@uid, 'DockerGpu', -@price, @note, @key)",
                                DataAccess.Param("@uid", uid),
                                DataAccess.Param("@price", price),
                                DataAccess.Param("@note", Truncate(
                                    "Thuê Docker GPU mô phỏng: " + imageLabel +
                                    ", gói " + planName + ", " + hours + " giờ", 300)),
                                DataAccess.Param("@key",
                                    (object)WalletService.NormalizeKey(
                                        RequestToken.Get(ViewState)) ?? DBNull.Value));

                            Exec(conn, tx,
                                "UPDATE Nodes SET CpuUsed=CpuUsed+@cpu, RamUsedGb=RamUsedGb+@ram, " +
                                "SsdUsedGb=SsdUsedGb+@ssd, GpuUsed=GpuUsed+@gpu WHERE NodeId=@node",
                                DataAccess.Param("@cpu", cpu),
                                DataAccess.Param("@ram", ram),
                                DataAccess.Param("@ssd", ssd),
                                DataAccess.Param("@gpu", gpu),
                                DataAccess.Param("@node", nodeId.Value));

                            using (var cmd = new SqlCommand(
                                "INSERT INTO VirtualMachines(UserId, PlanId, NodeId, OsName, " +
                                "IpAddress, Status, StartAt, ExpireAt) " +
                                "OUTPUT INSERTED.VmId, INSERTED.ExpireAt " +
                                "VALUES(@uid, @plan, @node, @os, @ip, 'Running', @start, @expire)",
                                conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@uid", uid);
                                cmd.Parameters.AddWithValue("@plan", planId);
                                cmd.Parameters.AddWithValue("@node", nodeId.Value);
                                // OsName NVARCHAR(50): "Docker: " + nhãn image, cắt tối đa 50.
                                cmd.Parameters.AddWithValue("@os",
                                    Truncate("Docker: " + imageLabel, 50));
                                cmd.Parameters.AddWithValue("@ip", ip);
                                cmd.Parameters.AddWithValue("@start", nowDb);
                                cmd.Parameters.AddWithValue("@expire", nowDb.AddHours(hours));
                                using (var reader = cmd.ExecuteReader())
                                {
                                    reader.Read();
                                    vmId = Convert.ToInt32(reader["VmId"]);
                                    expireAt = Convert.ToDateTime(reader["ExpireAt"]);
                                }
                            }

                            // Hóa đơn cùng transaction: doanh thu và hoàn tiền
                            // khi hủy máy đối chiếu theo số đã trả thật.
                            Exec(conn, tx,
                                "INSERT INTO Invoices(UserId, VmId, Amount, DiscountPercent, Status, PeriodStart, PeriodEnd) " +
                                "VALUES(@uid, @vm, @price, 0, 'Paid', @pstart, @pend)",
                                DataAccess.Param("@uid", uid),
                                DataAccess.Param("@vm", vmId),
                                DataAccess.Param("@price", price),
                                DataAccess.Param("@pstart", nowDb),
                                DataAccess.Param("@pend", nowDb.AddHours(hours)));

                            Exec(conn, tx,
                                "INSERT INTO UsageLogs(VmId, CpuPercent, RamPercent, BandwidthMb) " +
                                "VALUES(@vm, 5, 10, 0)",
                                DataAccess.Param("@vm", vmId));

                            Exec(conn, tx,
                                "INSERT INTO AuditLogs(UserId, Action, Detail, IpAddress) " +
                                "VALUES(@uid, 'RentDockerGpu', @detail, @ip)",
                                DataAccess.Param("@uid", uid),
                                DataAccess.Param("@detail", Truncate(
                                    "VmId=" + vmId + " Image=" + imageKey +
                                    " (" + imageLabel + ") PlanId=" + planId +
                                    " Hours=" + hours + " Price=" + price, 500)),
                                DataAccess.Param("@ip",
                                    (object)Request.UserHostAddress ?? DBNull.Value));

                            tx.Commit();
                            RequestToken.Rotate(ViewState);
                            break;
                        }
                        catch (SqlException ex)
                        {
                            try { tx.Rollback(); } catch { /* đã rollback/commit trước đó */ }
                            if (ex.Number == 1205 && attempt < maxAttempts)
                            {
                                System.Threading.Thread.Sleep(50);
                                continue;
                            }
                            if (WalletService.IsUniqueViolation(ex))
                            {
                                RequestToken.Rotate(ViewState);
                                ShowMsg("Yêu cầu thuê Docker GPU này đã được xử lý trước đó, ví không bị trừ lại.",
                                    false, null);
                            }
                            else
                            {
                                ShowMsg("Không thuê được Docker GPU do lỗi hệ thống. " +
                                        "Giao dịch đã hủy toàn bộ, ví không bị trừ; hãy thử lại sau.",
                                        false, null);
                            }
                            Bind();
                            return;
                        }
                        catch (Exception)
                        {
                            try { tx.Rollback(); } catch { /* đã rollback/commit trước đó */ }
                            ShowMsg("Không thuê được Docker GPU do lỗi hệ thống. " +
                                    "Giao dịch đã hủy toàn bộ, ví không bị trừ; hãy thử lại sau.",
                                    false, null);
                            Bind();
                            return;
                        }
                    }
                }
            }

            Bind();
            ShowMsg("Đã thuê Docker GPU mô phỏng: máy #" + vmId + ", image " + imageLabel +
                    ", " + hours + " giờ, đã trừ " + Money(price) +
                    ", hết hạn lúc " + expireAt.ToString("dd/MM/yyyy HH:mm") +
                    ". Hết giờ máy không tự xóa — hủy máy ở Máy của tôi để trả tài nguyên.",
                    true, vmId);
        }
    }
}
