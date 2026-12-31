using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;

namespace CloudCampus
{
    /// <summary>
    /// Cấp phát máy mô phỏng: kiểm tra tài nguyên node còn trống trước khi cấp,
    /// tính giá theo giờ/tháng, trừ ví, ghi hóa đơn và log sử dụng.
    /// Thuê/gia hạn/hủy đều chạy trong MỘT SqlTransaction (khóa dòng ví, node,
    /// máy, coupon) nên bấm đúp/request đồng thời không trừ tiền hai lần,
    /// không cấp vượt tài nguyên node, không hoàn tiền hai lần.
    /// Gia hạn thiếu số dư chỉ tạm dừng máy ĐÃ quá hạn; máy còn hạn đã trả
    /// không bị suspend vì một lần gia hạn sớm thất bại.
    /// </summary>
    public static class ProvisioningService
    {
        private const int DeadlockErrorNumber = 1205;
        private static readonly RNGCryptoServiceProvider Rng = new RNGCryptoServiceProvider();

        public static decimal PriceFor(DataRow plan, int months, int discountPercent)
        {
            if (months < 1) months = 1;
            discountPercent = Math.Max(0, Math.Min(100, discountPercent));
            var original = Convert.ToDecimal(plan["PricePerMonth"]);
            var sale = plan.Table.Columns.Contains("SalePercent") ? PlanPricing.ClampSale(plan["SalePercent"]) : 0;
            var monthly = PlanPricing.EffectivePrice(original, sale);
            var total = monthly * months;
            return Math.Round(total * (100 - discountPercent) / 100m, 0);
        }

        private static int NextSecureInt(int minInclusive, int maxExclusive)
        {
            int range = maxExclusive - minInclusive;
            var bytes = new byte[4];
            Rng.GetBytes(bytes);
            uint val = BitConverter.ToUInt32(bytes, 0);
            return minInclusive + (int)(val % (uint)range);
        }

        private static string GenerateUniqueIp(SqlConnection conn, SqlTransaction tx, int nodeId)
        {
            string prefix = "10.10." + (nodeId % 250 + 1) + ".";
            for (int attempt = 0; attempt < 20; attempt++)
            {
                string candidate = prefix + NextSecureInt(2, 250);
                var exists = ScalarTx(conn, tx,
                    "SELECT TOP 1 1 FROM VirtualMachines WHERE NodeId=@node AND Status<>'Cancelled' AND IpAddress=@ip",
                    DataAccess.Param("@node", nodeId),
                    DataAccess.Param("@ip", candidate));
                if (exists == null || exists == DBNull.Value)
                    return candidate;
            }
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = new SqlCommand(
                "SELECT IpAddress FROM VirtualMachines WHERE NodeId=@node AND Status<>'Cancelled'", conn, tx))
            {
                cmd.Parameters.AddWithValue("@node", nodeId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var ip = Convert.ToString(reader["IpAddress"]);
                        if (!string.IsNullOrEmpty(ip)) used.Add(ip);
                    }
                }
            }
            for (int host = 2; host < 250; host++)
            {
                string candidate = prefix + host;
                if (!used.Contains(candidate)) return candidate;
            }
            return prefix + NextSecureInt(2, 250);
        }

        private static string RunWithDeadlockRetry(Func<string> action)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    return action();
                }
                catch (SqlException ex)
                {
                    if (ex.Number != DeadlockErrorNumber) throw;
                    if (attempt == 1)
                        return "Hệ thống đang xử lý đồng thời, vui lòng thử lại sau giây lát.";
                }
            }
            return "Hệ thống đang xử lý đồng thời, vui lòng thử lại sau giây lát.";
        }

        public static decimal HourlyPrice(DataRow plan)
        {
            return Convert.ToDecimal(plan["PricePerHour"]);
        }

        /// <summary>Tìm node còn đủ CPU/RAM/SSD/GPU cho gói; null nếu hết tài nguyên.
        /// Chỉ để hiển thị/kiểm tra nhanh — cấp máy thật khóa lại trong transaction.</summary>
        public static int? FindNodeForPlan(DataRow plan)
        {
            var v = DataAccess.Scalar(
                "SELECT TOP 1 NodeId FROM Nodes WHERE IsActive=1 " +
                "AND CpuTotal-CpuUsed>=@cpu AND RamTotalGb-RamUsedGb>=@ram " +
                "AND SsdTotalGb-SsdUsedGb>=@ssd AND GpuTotal-GpuUsed>=@gpu ORDER BY NodeId",
                DataAccess.Param("@cpu", Convert.ToInt32(plan["CpuCores"])),
                DataAccess.Param("@ram", Convert.ToInt32(plan["RamGb"])),
                DataAccess.Param("@ssd", Convert.ToInt32(plan["SsdGb"])),
                DataAccess.Param("@gpu", Convert.ToInt32(plan["GpuCount"])));
            return v == null || v == DBNull.Value ? (int?)null : Convert.ToInt32(v);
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

        private static object ScalarTx(SqlConnection conn, SqlTransaction tx, string sql,
            params SqlParameter[] parameters)
        {
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteScalar();
            }
        }

        private static void AuditTx(SqlConnection conn, SqlTransaction tx, int userId,
            string action, string detail)
        {
            var safeDetail = detail ?? string.Empty;
            Exec(conn, tx,
                "INSERT INTO AuditLogs(UserId, Action, Detail) VALUES(@uid,@action,@detail)",
                DataAccess.Param("@uid", userId),
                DataAccess.Param("@action", action),
                DataAccess.Param("@detail",
                    safeDetail.Length <= 500 ? safeDetail : safeDetail.Substring(0, 500)));
        }

        /// <summary>
        /// Thuê máy nguyên tử: khóa gói + ví + node, kiểm tra số dư và tài
        /// nguyên TRƯỚC khi tiêu lượt coupon, rồi trừ ví/cấp máy/ghi hóa đơn
        /// trong cùng transaction. Bản cũ tiêu coupon trước khi trừ tiền
        /// (thiếu số dư vẫn mất lượt) và trừ tiền xong mới cấp máy ở kết nối
        /// khác (lỗi giữa chừng là mất tiền không có máy, hai request đồng
        /// thời cấp vượt tài nguyên node).
        /// Trả thông báo lỗi hoặc null nếu thành công.
        /// </summary>
        public static string RentMachine(int userId, int planId, int months, string osName,
            string couponCode, string idempotencyKey)
        {
            if (months < 1 || months > 120)
                return "Số tháng thuê không hợp lệ (1–120).";
            osName = string.IsNullOrWhiteSpace(osName) ? "Ubuntu 22.04" : osName.Trim();
            if (osName.Length > 50) osName = osName.Substring(0, 50);

            return RunWithDeadlockRetry(() =>
                RentMachineCore(userId, planId, months, osName, couponCode, idempotencyKey));
        }

        private static string RentMachineCore(int userId, int planId, int months, string osName,
            string couponCode, string idempotencyKey)
        {
            WalletService.EnsureWallet(userId);
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        if (WalletService.HasProcessedRequest(conn, tx, userId, idempotencyKey))
                        {
                            tx.Rollback();
                            return "Yêu cầu thuê này đã được xử lý trước đó, ví không bị trừ lại.";
                        }
                        var nowDb = Convert.ToDateTime(ScalarTx(conn, tx, "SELECT GETDATE()"));
                        string planName = null;
                        int cpu = 0, ram = 0, ssd = 0, gpu = 0, salePct = 0;
                        decimal monthly = 0m;
                        string billingCycle = "Monthly";
                        using (var cmd = new SqlCommand(
                            "SELECT Name, CpuCores, RamGb, SsdGb, GpuCount, PricePerMonth, BillingCycle, SalePercent " +
                            "FROM Plans WITH (UPDLOCK) WHERE PlanId=@plan AND IsActive=1 AND PlanStatus='Active'", conn, tx))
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
                                    monthly = Convert.ToDecimal(reader["PricePerMonth"]);
                                    billingCycle = PlanPricing.NormalizeCycle(reader["BillingCycle"]);
                                    salePct = PlanPricing.ClampSale(reader["SalePercent"]);
                                }
                            }
                        }
                        if (planName == null)
                        { tx.Rollback(); return "Gói không tồn tại hoặc đã ngừng bán."; }
                        if (billingCycle == "Yearly" && months > 10)
                        { tx.Rollback(); return "Số năm thuê không hợp lệ (1–10 năm, tối đa 120 tháng)."; }
                        int durationMonths = billingCycle == "Yearly" ? checked(months * 12) : months;
                        if (durationMonths > 120)
                        { tx.Rollback(); return "Tổng thời hạn thuê không hợp lệ (tối đa 120 tháng)."; }
                        monthly = PlanPricing.EffectivePrice(monthly, salePct);

                        // Xem trước % giảm để tính giá/kiểm tra số dư; lượt coupon
                        // chỉ bị tiêu ở câu UPDATE nguyên tử phía dưới, sau khi
                        // đã chắc chắn đủ tiền và còn node.
                        var discount = 0;
                        var hasCoupon = !string.IsNullOrWhiteSpace(couponCode);
                        var normCoupon = hasCoupon ? couponCode.Trim().ToUpperInvariant() : null;
                        if (hasCoupon)
                        {
                            // Coupon đã nhập mà không hợp lệ thì BÁO LỖI và
                            // không thuê: bản cũ bỏ qua lặng lẽ rồi thuê giá
                            // đầy đủ, khách tưởng được giảm mà bị trừ đủ.
                            string couponError = null;
                            using (var cmd = new SqlCommand(
                                "SELECT DiscountPercent, PlanId, MaxUses, UsedCount, ExpiresAt, IsActive " +
                                "FROM Coupons WITH (UPDLOCK) WHERE Code=@code", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@code", normCoupon);
                                using (var reader = cmd.ExecuteReader())
                                {
                                    if (!reader.Read())
                                        couponError = "Mã giảm giá không tồn tại. Chưa thuê máy và chưa trừ tiền; hãy kiểm tra lại mã hoặc xóa mã để thuê giá thường.";
                                    else if (!Convert.ToBoolean(reader["IsActive"]))
                                        couponError = "Mã giảm giá đã bị vô hiệu hóa. Chưa thuê máy và chưa trừ tiền.";
                                    else if (Convert.ToDateTime(reader["ExpiresAt"]) <= nowDb)
                                        couponError = "Mã giảm giá đã hết hạn. Chưa thuê máy và chưa trừ tiền.";
                                    else if (Convert.ToInt32(reader["UsedCount"]) >= Convert.ToInt32(reader["MaxUses"]))
                                        couponError = "Mã giảm giá đã hết lượt sử dụng. Chưa thuê máy và chưa trừ tiền.";
                                    else if (reader["PlanId"] != DBNull.Value &&
                                             Convert.ToInt32(reader["PlanId"]) != planId)
                                        couponError = "Mã giảm giá không áp dụng cho gói này. Chưa thuê máy và chưa trừ tiền.";
                                    else
                                    {
                                        discount = Convert.ToInt32(reader["DiscountPercent"]);
                                        if (discount <= 0 || discount > 100)
                                            couponError = "Mã giảm giá không hợp lệ. Chưa thuê máy và chưa trừ tiền.";
                                    }
                                }
                            }
                            if (couponError != null)
                            { tx.Rollback(); return couponError; }
                        }
                        int termDiscount = billingCycle == "Yearly" ? 0 : PlanPricing.GetTermDiscountPercent(months);
                        int totalDiscount = Math.Max(termDiscount, discount);
                        totalDiscount = Math.Max(0, Math.Min(90, totalDiscount));
                        var price = Math.Round(monthly * months * (100 - totalDiscount) / 100m, 0);

                        var balanceValue = ScalarTx(conn, tx,
                            "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid",
                            DataAccess.Param("@uid", userId));
                        var balance = balanceValue == null || balanceValue == DBNull.Value
                            ? 0m : Convert.ToDecimal(balanceValue);
                        if (balance < price)
                        {
                            tx.Rollback();
                            return "Số dư ví không đủ. Cần " + price.ToString("N0") + " đ.";
                        }

                        var nodeValue = ScalarTx(conn, tx,
                            "SELECT TOP 1 NodeId FROM Nodes WITH (UPDLOCK) WHERE IsActive=1 " +
                            "AND CpuTotal-CpuUsed>=@cpu AND RamTotalGb-RamUsedGb>=@ram " +
                            "AND SsdTotalGb-SsdUsedGb>=@ssd AND GpuTotal-GpuUsed>=@gpu ORDER BY NodeId",
                            DataAccess.Param("@cpu", cpu), DataAccess.Param("@ram", ram),
                            DataAccess.Param("@ssd", ssd), DataAccess.Param("@gpu", gpu));
                        if (nodeValue == null || nodeValue == DBNull.Value)
                        {
                            tx.Rollback();
                            return "Hết tài nguyên trống cho gói này, vui lòng chọn gói khác.";
                        }
                        var nodeId = Convert.ToInt32(nodeValue);

                        if (hasCoupon)
                        {
                            var used = Exec(conn, tx,
                                "UPDATE Coupons SET UsedCount=UsedCount+1 " +
                                "WHERE Code=@code AND IsActive=1 AND ExpiresAt>@now " +
                                "AND UsedCount<MaxUses AND (PlanId IS NULL OR PlanId=@plan)",
                                DataAccess.Param("@code", normCoupon),
                                DataAccess.Param("@now", nowDb),
                                DataAccess.Param("@plan", planId));
                            if (used != 1)
                            {
                                tx.Rollback();
                                return "Mã giảm giá vừa hết lượt, vui lòng thử lại.";
                            }
                        }

                        var charged = Exec(conn, tx,
                            "UPDATE Wallets SET Balance=Balance-@price " +
                            "WHERE UserId=@uid AND Balance>=@price",
                            DataAccess.Param("@price", price),
                            DataAccess.Param("@uid", userId));
                        if (charged != 1)
                        {
                            tx.Rollback();
                            return "Số dư ví không đủ. Cần " + price.ToString("N0") + " đ.";
                        }
                        string rentUnit = billingCycle == "Yearly" ? "năm" : "tháng";
                        string rentNote = "Thuê gói " + planName + " " + months + " " + rentUnit;
                        if (salePct > 0)
                            rentNote += " (giảm giá gói -" + salePct + "%)";
                        Exec(conn, tx,
                            "INSERT INTO Transactions(UserId,Type,Amount,Note,IdempotencyKey) VALUES(@uid,'Rent',-@price,@note,@key)",
                            DataAccess.Param("@uid", userId),
                            DataAccess.Param("@price", price),
                            DataAccess.Param("@note", rentNote),
                            DataAccess.Param("@key",
                                (object)WalletService.NormalizeKey(idempotencyKey) ?? DBNull.Value));

                        var ip = GenerateUniqueIp(conn, tx, nodeId);
                        var vmId = Convert.ToInt32(ScalarTx(conn, tx,
                            "INSERT INTO VirtualMachines(UserId,PlanId,NodeId,OsName,IpAddress,Status,StartAt,ExpireAt) " +
                            "OUTPUT INSERTED.VmId VALUES(@uid,@plan,@node,@os,@ip,'Running',@start,@expire)",
                            DataAccess.Param("@uid", userId), DataAccess.Param("@plan", planId),
                            DataAccess.Param("@node", nodeId), DataAccess.Param("@os", osName),
                            DataAccess.Param("@ip", ip), DataAccess.Param("@start", nowDb),
                            DataAccess.Param("@expire", nowDb.AddMonths(durationMonths))));

                        Exec(conn, tx,
                            "UPDATE Nodes SET CpuUsed=CpuUsed+@cpu, RamUsedGb=RamUsedGb+@ram, " +
                            "SsdUsedGb=SsdUsedGb+@ssd, GpuUsed=GpuUsed+@gpu WHERE NodeId=@node",
                            DataAccess.Param("@cpu", cpu), DataAccess.Param("@ram", ram),
                            DataAccess.Param("@ssd", ssd), DataAccess.Param("@gpu", gpu),
                            DataAccess.Param("@node", nodeId));
                        Exec(conn, tx,
                            "INSERT INTO Invoices(UserId,VmId,Amount,DiscountPercent,Status,PeriodStart,PeriodEnd) " +
                            "VALUES(@uid,@vm,@amt,@disc,'Paid',@pstart,@pend)",
                            DataAccess.Param("@uid", userId), DataAccess.Param("@vm", vmId),
                            DataAccess.Param("@amt", price), DataAccess.Param("@disc", totalDiscount),
                            DataAccess.Param("@pstart", nowDb),
                            DataAccess.Param("@pend", nowDb.AddMonths(durationMonths)));
                        Exec(conn, tx,
                            "INSERT INTO UsageLogs(VmId,CpuPercent,RamPercent,BandwidthMb) VALUES(@vm,5,10,0)",
                            DataAccess.Param("@vm", vmId));
                        AuditTx(conn, tx, userId, "RentMachine",
                            "VmId=" + vmId + " PlanId=" + planId + " Price=" + price);
                        tx.Commit();
                        return null;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); } catch { }
                        if (WalletService.IsUniqueViolation(ex))
                            return "Yêu cầu thuê này đã được xử lý trước đó, ví không bị trừ lại.";
                        throw;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }

        /// <summary>Gia hạn máy nguyên tử. Thiếu số dư thì không trừ đồng
        /// nào và CHỈ tạm dừng máy đã quá hạn; máy còn hạn đã trả giữ nguyên
        /// trạng thái (gia hạn sớm thất bại không được phạt máy còn hạn).
        /// Kỳ gia hạn bắt đầu từ max(hạn cũ, hiện tại) và được ghi vào hóa
        /// đơn (PeriodStart/PeriodEnd) để hủy máy hoàn đúng phần chưa dùng
        /// kể cả khi gia hạn sớm chồng kỳ.</summary>
        public static string RenewMachine(int userId, int vmId, int months,
            string idempotencyKey)
        {
            if (months < 1 || months > 120)
                return "Số tháng gia hạn không hợp lệ (1–120).";

            return RunWithDeadlockRetry(() =>
                RenewMachineCore(userId, vmId, months, idempotencyKey));
        }

        private static string RenewMachineCore(int userId, int vmId, int months,
            string idempotencyKey)
        {
            WalletService.EnsureWallet(userId);
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        if (WalletService.HasProcessedRequest(conn, tx, userId, idempotencyKey))
                        {
                            tx.Rollback();
                            return "Yêu cầu gia hạn này đã được xử lý trước đó, ví không bị trừ lại.";
                        }
                        // Giữ thứ tự khóa thống nhất: Wallets trước VirtualMachines/Nodes.
                        ScalarTx(conn, tx,
                            "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid",
                            DataAccess.Param("@uid", userId));

                        var nowDb = Convert.ToDateTime(ScalarTx(conn, tx, "SELECT GETDATE()"));
                        decimal price;
                        int termDiscount = 0;
                        int salePct = 0;
                        DateTime expireAt;
                        string status;
                        string renewCycle = "Monthly";
                        using (var cmd = new SqlCommand(
                            "SELECT p.PricePerMonth, p.SalePercent, p.BillingCycle, vm.ExpireAt, vm.Status " +
                            "FROM VirtualMachines vm WITH (UPDLOCK) " +
                            "JOIN Plans p ON p.PlanId=vm.PlanId " +
                            "WHERE vm.VmId=@vm AND vm.UserId=@uid AND vm.Status<>'Cancelled'",
                            conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@vm", vmId);
                            cmd.Parameters.AddWithValue("@uid", userId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    tx.Rollback();
                                    return "Không tìm thấy máy đang hoạt động của bạn (máy đã hủy không gia hạn được).";
                                }
                                decimal basePrice = Convert.ToDecimal(reader["PricePerMonth"]);
                                salePct = PlanPricing.ClampSale(reader["SalePercent"]);
                                renewCycle = PlanPricing.NormalizeCycle(reader["BillingCycle"]);
                                termDiscount = renewCycle == "Yearly" ? 0 : PlanPricing.GetTermDiscountPercent(months);
                                termDiscount = Math.Max(0, Math.Min(90, termDiscount));
                                price = Math.Round(PlanPricing.EffectivePrice(basePrice, salePct) * months * (100 - termDiscount) / 100m, 0);
                                expireAt = Convert.ToDateTime(reader["ExpireAt"]);
                                status = Convert.ToString(reader["Status"]);
                            }
                        }
                        if (renewCycle == "Yearly" && months > 10)
                        {
                            tx.Rollback();
                            return "Số năm gia hạn không hợp lệ (1–10 năm, tối đa 120 tháng).";
                        }
                        int renewDurationMonths = renewCycle == "Yearly" ? checked(months * 12) : months;
                        if (renewDurationMonths > 120)
                        {
                            tx.Rollback();
                            return "Tổng thời hạn gia hạn không hợp lệ (tối đa 120 tháng).";
                        }

                        var charged = Exec(conn, tx,
                            "UPDATE Wallets SET Balance=Balance-@price " +
                            "WHERE UserId=@uid AND Balance>=@price",
                            DataAccess.Param("@price", price),
                            DataAccess.Param("@uid", userId));
                        if (charged != 1)
                        {
                            if (expireAt <= nowDb)
                            {
                                var suspended = Exec(conn, tx,
                                    "UPDATE VirtualMachines SET Status='Suspended' " +
                                    "WHERE VmId=@vm AND UserId=@uid AND Status<>'Cancelled' " +
                                    "AND Status<>'Suspended' AND ExpireAt<=@now",
                                    DataAccess.Param("@vm", vmId),
                                    DataAccess.Param("@uid", userId),
                                    DataAccess.Param("@now", nowDb));
                                if (suspended == 1)
                                {
                                    AuditTx(conn, tx, userId, "SuspendMachine",
                                        "VmId=" + vmId + " đã quá hạn và hết số dư khi gia hạn");
                                }
                                tx.Commit();
                                return "Số dư không đủ và máy đã quá hạn nên đã bị tạm dừng. Nạp thêm tiền rồi gia hạn lại.";
                            }
                            tx.Rollback();
                            return "Số dư không đủ để gia hạn, chưa trừ tiền. Máy vẫn còn hạn tới " +
                                   expireAt.ToString("dd/MM/yyyy HH:mm") +
                                   " và không bị tạm dừng; nạp thêm tiền rồi gia hạn lại.";
                        }

                        var periodStart = expireAt > nowDb ? expireAt : nowDb;
                        var periodEnd = periodStart.AddMonths(renewDurationMonths);
                        string renewUnit = renewCycle == "Yearly" ? "năm" : "tháng";
                        string renewNote = "Gia hạn máy #" + vmId + " " + months + " " + renewUnit;
                        if (salePct > 0)
                            renewNote += " (giảm giá gói -" + salePct + "%)";
                        Exec(conn, tx,
                            "INSERT INTO Transactions(UserId,Type,Amount,Note,IdempotencyKey) VALUES(@uid,'Renew',-@price,@note,@key)",
                            DataAccess.Param("@uid", userId),
                            DataAccess.Param("@price", price),
                            DataAccess.Param("@note", renewNote),
                            DataAccess.Param("@key",
                                (object)WalletService.NormalizeKey(idempotencyKey) ?? DBNull.Value));
                        // Máy đang Stopped còn hạn thì giữ Stopped; máy
                        // Suspended/quá hạn gia hạn thành công mới bật Running.
                        var newStatus = (status == "Suspended" || expireAt <= nowDb)
                            ? "Running" : status;
                        Exec(conn, tx,
                            "UPDATE VirtualMachines SET Status=@status, ExpireAt=@expire " +
                            "WHERE VmId=@vm AND UserId=@uid AND Status<>'Cancelled'",
                            DataAccess.Param("@status", newStatus),
                            DataAccess.Param("@expire", periodEnd),
                            DataAccess.Param("@vm", vmId),
                            DataAccess.Param("@uid", userId));
                        Exec(conn, tx,
                            "INSERT INTO Invoices(UserId,VmId,Amount,DiscountPercent,Status,PeriodStart,PeriodEnd) " +
                            "VALUES(@uid,@vm,@amt,@disc,'Paid',@pstart,@pend)",
                            DataAccess.Param("@uid", userId), DataAccess.Param("@vm", vmId),
                            DataAccess.Param("@amt", price),
                            DataAccess.Param("@disc", termDiscount),
                            DataAccess.Param("@pstart", periodStart),
                            DataAccess.Param("@pend", periodEnd));
                        AuditTx(conn, tx, userId, "RenewMachine",
                            "VmId=" + vmId + " Months=" + months + " Price=" + price);
                        tx.Commit();
                        return null;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); } catch { }
                        if (WalletService.IsUniqueViolation(ex))
                            return "Yêu cầu gia hạn này đã được xử lý trước đó, ví không bị trừ lại.";
                        throw;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Hủy máy nguyên tử: câu UPDATE trạng thái có điều kiện
        /// Status&lt;&gt;'Cancelled' là cổng duy nhất — request thứ hai (bấm đúp/
        /// đồng thời) trúng 0 dòng nên không hoàn tiền/trả tài nguyên lần nữa.
        /// Hoàn tiền cộng theo TỪNG kỳ hóa đơn (PeriodStart/PeriodEnd):
        /// mỗi kỳ hoàn tỉ lệ phần chưa dùng của chính kỳ đó, trần bằng số
        /// đã trả của kỳ — gia hạn sớm chồng kỳ không hoàn trùng phần đã
        /// dùng và không bỏ sót kỳ cũ còn chưa dùng. Hóa đơn cũ chưa có
        /// kỳ (PeriodStart/PeriodEnd NULL, trước bản ghi kỳ) được suy kỳ
        /// [CreatedAt, đầu kỳ hóa đơn có kỳ sớm nhất sau đó hoặc ExpireAt]
        /// rồi hoàn cùng công thức — máy trộn hóa đơn cũ NULL với hóa đơn
        /// mới có kỳ không bị bỏ sót phần hoàn của hóa đơn cũ, và tổng
        /// hoàn không vượt tổng đã trả. Máy không có hóa đơn Paid hoàn 0 đ.
        /// </summary>
        public static string CancelMachine(int userId, int vmId)
        {
            return RunWithDeadlockRetry(() => CancelMachineCore(userId, vmId));
        }

        private static string CancelMachineCore(int userId, int vmId)
        {
            WalletService.EnsureWallet(userId);
            using (var conn = DataAccess.CreateConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        // Giữ thứ tự khóa thống nhất: Wallets trước VirtualMachines/Nodes.
                        ScalarTx(conn, tx,
                            "SELECT Balance FROM Wallets WITH (UPDLOCK) WHERE UserId=@uid",
                            DataAccess.Param("@uid", userId));

                        int nodeId, cpu, ram, ssd, gpu;
                        DateTime expireAt;
                        using (var cmd = new SqlCommand(
                            "SELECT vm.NodeId, vm.ExpireAt, " +
                            "p.CpuCores, p.RamGb, p.SsdGb, p.GpuCount " +
                            "FROM VirtualMachines vm WITH (UPDLOCK) " +
                            "JOIN Plans p ON p.PlanId=vm.PlanId " +
                            "WHERE vm.VmId=@vm AND vm.UserId=@uid AND vm.Status<>'Cancelled'",
                            conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@vm", vmId);
                            cmd.Parameters.AddWithValue("@uid", userId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    tx.Rollback();
                                    return "Không tìm thấy máy đang hoạt động của bạn.";
                                }
                                nodeId = Convert.ToInt32(reader["NodeId"]);
                                expireAt = Convert.ToDateTime(reader["ExpireAt"]);
                                cpu = Convert.ToInt32(reader["CpuCores"]);
                                ram = Convert.ToInt32(reader["RamGb"]);
                                ssd = Convert.ToInt32(reader["SsdGb"]);
                                gpu = Convert.ToInt32(reader["GpuCount"]);
                            }
                        }

                        var cancelled = Exec(conn, tx,
                            "UPDATE VirtualMachines SET Status='Cancelled' " +
                            "WHERE VmId=@vm AND UserId=@uid AND Status<>'Cancelled'",
                            DataAccess.Param("@vm", vmId),
                            DataAccess.Param("@uid", userId));
                        if (cancelled != 1)
                        {
                            tx.Rollback();
                            return "Máy đã được hủy trước đó.";
                        }

                        // Trả tài nguyên, sàn 0 để số liệu lệch cũ không âm thêm.
                        Exec(conn, tx,
                            "UPDATE Nodes SET " +
                            "CpuUsed=CASE WHEN CpuUsed>=@cpu THEN CpuUsed-@cpu ELSE 0 END, " +
                            "RamUsedGb=CASE WHEN RamUsedGb>=@ram THEN RamUsedGb-@ram ELSE 0 END, " +
                            "SsdUsedGb=CASE WHEN SsdUsedGb>=@ssd THEN SsdUsedGb-@ssd ELSE 0 END, " +
                            "GpuUsed=CASE WHEN GpuUsed>=@gpu THEN GpuUsed-@gpu ELSE 0 END " +
                            "WHERE NodeId=@node",
                            DataAccess.Param("@cpu", cpu), DataAccess.Param("@ram", ram),
                            DataAccess.Param("@ssd", ssd), DataAccess.Param("@gpu", gpu),
                            DataAccess.Param("@node", nodeId));

                        var now = Convert.ToDateTime(
                            ScalarTx(conn, tx, "SELECT GETDATE()"));
                        var daysLeft = Math.Max(0.0, (expireAt - now).TotalDays);
                        decimal refund = 0m;
                        // Đọc hết hóa đơn trước rồi mới tính: hóa đơn cũ
                        // NULL kỳ cần biết đầu kỳ của hóa đơn có kỳ đứng
                        // sau để suy điểm kết thúc kỳ của nó.
                        var invoiceIds = new List<int>();
                        var amounts = new List<decimal>();
                        var createdAts = new List<DateTime>();
                        var periodStarts = new List<DateTime?>();
                        var periodEnds = new List<DateTime?>();
                        var invoiceRefunds = new List<decimal>();
                        using (var cmd = new SqlCommand(
                            "SELECT InvoiceId, Amount, CreatedAt, PeriodStart, PeriodEnd " +
                            "FROM Invoices WITH (UPDLOCK) " +
                            "WHERE VmId=@vm AND UserId=@uid AND Status='Paid' " +
                            "ORDER BY InvoiceId", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@vm", vmId);
                            cmd.Parameters.AddWithValue("@uid", userId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    invoiceIds.Add(Convert.ToInt32(reader["InvoiceId"]));
                                    amounts.Add(Convert.ToDecimal(reader["Amount"]));
                                    createdAts.Add(Convert.ToDateTime(reader["CreatedAt"]));
                                    periodStarts.Add(reader["PeriodStart"] == DBNull.Value
                                        ? (DateTime?)null
                                        : Convert.ToDateTime(reader["PeriodStart"]));
                                    periodEnds.Add(reader["PeriodEnd"] == DBNull.Value
                                        ? (DateTime?)null
                                        : Convert.ToDateTime(reader["PeriodEnd"]));
                                    invoiceRefunds.Add(0m);
                                }
                            }
                        }
                        if (amounts.Count > 0)
                        {
                            decimal totalPaid = 0m;
                            for (var i = 0; i < amounts.Count; i++)
                            {
                                var amount = amounts[i];
                                if (amount > 0) totalPaid += amount;
                                DateTime periodStart, periodEnd;
                                if (periodStarts[i].HasValue && periodEnds[i].HasValue)
                                {
                                    periodStart = periodStarts[i].Value;
                                    periodEnd = periodEnds[i].Value;
                                }
                                else
                                {
                                    // Hóa đơn cũ chưa ghi kỳ: suy kỳ nối
                                    // tiếp theo thứ tự hóa đơn — từ lúc tạo
                                    // tới điểm bắt đầu của hóa đơn kế tiếp
                                    // (đầu kỳ nếu có ghi, không thì lúc tạo
                                    // của nó), không có thì tới ExpireAt.
                                    // Hai hóa đơn NULL liên tiếp nhờ vậy
                                    // không suy kỳ chồng nhau hoàn trùng.
                                    periodStart = createdAts[i];
                                    periodEnd = expireAt;
                                    for (var j = i + 1; j < amounts.Count; j++)
                                    {
                                        var nextStart = periodStarts[j].HasValue
                                            ? periodStarts[j].Value
                                            : createdAts[j];
                                        if (nextStart > periodStart &&
                                            nextStart < periodEnd)
                                            periodEnd = nextStart;
                                    }
                                }
                                var periodSeconds = (periodEnd - periodStart).TotalSeconds;
                                if (amount <= 0 || periodSeconds <= 0) continue;
                                // Phần chưa dùng của kỳ: từ max(hiện tại,
                                // đầu kỳ) tới cuối kỳ. Kỳ tương lai do gia
                                // hạn sớm hoàn đủ; kỳ đang dùng hoàn phần
                                // còn lại; kỳ đã qua hoàn 0.
                                var unusedStart = now > periodStart ? now : periodStart;
                                var unusedSeconds = Math.Max(0.0,
                                    (periodEnd - unusedStart).TotalSeconds);
                                var part = Math.Round(amount * (decimal)(unusedSeconds / periodSeconds), 0);
                                if (part > amount) part = amount;
                                if (part < 0) part = 0;
                                invoiceRefunds[i] = part;
                                refund += part;
                            }
                            if (refund > totalPaid) refund = totalPaid;
                        }
                        if (refund < 0) refund = 0;

                        if (refund > 0)
                        {
                            var colLenObj = ScalarTx(conn, tx, "SELECT COL_LENGTH('Invoices', 'RefundedAmount')");
                            bool hasRefundedAmountCol = colLenObj != null && colLenObj != DBNull.Value;
                            for (var i = 0; i < invoiceIds.Count; i++)
                            {
                                var part = invoiceRefunds[i];
                                var origAmount = amounts[i];
                                if (part <= 0) continue;
                                bool isFullRefund = origAmount > 0 && part >= origAmount;
                                if (hasRefundedAmountCol)
                                {
                                    if (isFullRefund)
                                    {
                                        Exec(conn, tx,
                                            "UPDATE Invoices SET Status='Refunded', RefundedAmount=@part " +
                                            "WHERE InvoiceId=@invId AND VmId=@vm AND UserId=@uid AND Status='Paid'",
                                            DataAccess.Param("@part", part),
                                            DataAccess.Param("@invId", invoiceIds[i]),
                                            DataAccess.Param("@vm", vmId),
                                            DataAccess.Param("@uid", userId));
                                    }
                                    else
                                    {
                                        Exec(conn, tx,
                                            "UPDATE Invoices SET RefundedAmount=@part " +
                                            "WHERE InvoiceId=@invId AND VmId=@vm AND UserId=@uid AND Status='Paid'",
                                            DataAccess.Param("@part", part),
                                            DataAccess.Param("@invId", invoiceIds[i]),
                                            DataAccess.Param("@vm", vmId),
                                            DataAccess.Param("@uid", userId));
                                    }
                                }
                                else if (isFullRefund)
                                {
                                    Exec(conn, tx,
                                        "UPDATE Invoices SET Status='Refunded' " +
                                        "WHERE InvoiceId=@invId AND VmId=@vm AND UserId=@uid AND Status='Paid'",
                                        DataAccess.Param("@invId", invoiceIds[i]),
                                        DataAccess.Param("@vm", vmId),
                                        DataAccess.Param("@uid", userId));
                                }
                            }
                            Exec(conn, tx,
                                "UPDATE Wallets SET Balance=Balance+@refund WHERE UserId=@uid",
                                DataAccess.Param("@refund", refund),
                                DataAccess.Param("@uid", userId));
                            Exec(conn, tx,
                                "INSERT INTO Transactions(UserId,Type,Amount,Note) VALUES(@uid,'Refund',@refund,@note)",
                                DataAccess.Param("@uid", userId),
                                DataAccess.Param("@refund", refund),
                                DataAccess.Param("@note",
                                    "Hoàn tiền hủy máy #" + vmId + " (" +
                                    Math.Floor(daysLeft) + " ngày còn lại)"));
                        }
                        AuditTx(conn, tx, userId, "CancelMachine",
                            "VmId=" + vmId + " Refund=" + refund);
                        Exec(conn, tx,
                            "IF OBJECT_ID('dbo.RefundRequests','U') IS NOT NULL " +
                            "UPDATE RefundRequests SET Status='Cancelled', ReviewNote=ISNULL(ReviewNote, N'Tự đóng do máy ảo đã được hủy trực tiếp'), ReviewedAt=GETDATE() " +
                            "WHERE VmId=@vm AND Status='Pending';",
                            DataAccess.Param("@vm", vmId));
                        Exec(conn, tx,
                            "IF OBJECT_ID('dbo.OrderItems','U') IS NOT NULL " +
                            "UPDATE OrderItems SET ItemStatus='Refunded' " +
                            "WHERE ProvisionedVmId=@vm AND ItemStatus IN ('Provisioned','RefundRequested');",
                            DataAccess.Param("@vm", vmId));
                        tx.Commit();
                        return null;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }

        /// <summary>Bật/tắt máy. Chỉ bật Running khi máy không Suspended,
        /// không Cancelled và còn hạn (ExpireAt &gt; hiện tại) — kiểm tra
        /// ngay trong câu UPDATE nguyên tử, không đọc-rồi-ghi. Tắt máy cũng
        /// không được đổi Suspended thành Stopped để lách qua đường bật lại.
        /// Trả null nếu thành công, thông báo tiếng Việt nếu bị chặn.</summary>
        public static string SetStatus(int userId, int vmId, string status)
        {
            if (status != "Running" && status != "Stopped")
                return "Trạng thái máy không hợp lệ.";
            int changed;
            if (status == "Running")
            {
                changed = DataAccess.Execute(
                    "UPDATE VirtualMachines SET Status='Running' " +
                    "WHERE VmId=@vm AND UserId=@uid " +
                    "AND Status IN ('Running','Stopped') AND ExpireAt>GETDATE()",
                    DataAccess.Param("@vm", vmId),
                    DataAccess.Param("@uid", userId));
            }
            else
            {
                changed = DataAccess.Execute(
                    "UPDATE VirtualMachines SET Status='Stopped' " +
                    "WHERE VmId=@vm AND UserId=@uid " +
                    "AND Status IN ('Running','Stopped')",
                    DataAccess.Param("@vm", vmId),
                    DataAccess.Param("@uid", userId));
            }
            if (changed == 1)
            {
                AuditLog.Write("VmStatus", "VmId=" + vmId + " -> " + status);
                return null;
            }

            // Không đổi được: đọc lại để báo đúng lý do (không dùng dữ liệu
            // này để quyết định ghi, quyết định đã nằm ở UPDATE phía trên).
            var rows = DataAccess.Query(
                "SELECT Status, ExpireAt, GETDATE() AS NowDb FROM VirtualMachines " +
                "WHERE VmId=@vm AND UserId=@uid",
                DataAccess.Param("@vm", vmId),
                DataAccess.Param("@uid", userId));
            if (rows.Rows.Count == 0)
                return "Không tìm thấy máy của bạn.";
            var current = Convert.ToString(rows.Rows[0]["Status"]);
            var expireAt = Convert.ToDateTime(rows.Rows[0]["ExpireAt"]);
            var nowDb = Convert.ToDateTime(rows.Rows[0]["NowDb"]);
            if (current == "Cancelled")
                return "Máy đã hủy, không bật/tắt lại được.";
            if (current == "Suspended")
                return "Máy đang bị tạm dừng (Suspended) do quá hạn/thiếu số dư. " +
                       "Hãy nạp tiền và gia hạn để mở lại máy; không bật trực tiếp được.";
            if (status == "Running" && expireAt <= nowDb)
                return "Máy đã hết hạn lúc " + expireAt.ToString("dd/MM/yyyy HH:mm") +
                       ". Hãy gia hạn trước khi bật máy.";
            return "Không đổi được trạng thái máy lúc này, vui lòng tải lại trang và thử lại.";
        }
    }
}
