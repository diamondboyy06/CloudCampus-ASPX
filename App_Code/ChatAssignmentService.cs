using System;
using System.Data;

namespace CloudCampus
{
    public class AgentCandidate
    {
        public int UserId { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string RoleName { get; set; }
        public bool IsOnline { get; set; }
        public int ActiveChats { get; set; }
        public int OpenTickets { get; set; }
        public DateTime LastAssignedAt { get; set; }
        public int Score { get; set; }
    }

    /// <summary>
    /// Thuật toán phân công người tiếp nhận chat hỗ trợ tối ưu công việc:
    ///   Weighted Least-Load + Online-Priority + Round-Robin Tie-Break.
    /// Điểm tải = (ActiveChats * 10) + (OpenTickets * 2) - (IsOnline ? 100 : 0)
    /// Điểm càng THẤP càng ưu tiên; hòa điểm thì chọn người được giao lâu nhất (fairness).
    /// Ưu tiên vai trò Technician đang hoạt động; nếu không có KTV nào thì fallback sang Admin.
    /// </summary>
    public static class ChatAssignmentService
    {
        public static DataTable GetAgentWorkloadTable()
        {
            return DataAccess.Query(
                "SELECT u.UserId, u.FullName, u.Email, r.Name AS RoleName, " +
                "CASE WHEN u.LastSeenAt >= DATEADD(MINUTE, -5, GETDATE()) THEN 1 ELSE 0 END AS IsOnline, " +
                "(SELECT COUNT(*) FROM ChatThreads ct WHERE ct.AssignedTechUserId=u.UserId AND ct.Status IN ('Open','InProgress')) AS ActiveChats, " +
                "(SELECT COUNT(*) FROM SupportTickets st WHERE st.AssignedTo=u.UserId AND st.Status IN ('Open','InProgress')) AS OpenTickets, " +
                "ISNULL((SELECT MAX(ct2.CreatedAt) FROM ChatThreads ct2 WHERE ct2.AssignedTechUserId=u.UserId), '1900-01-01') AS LastAssignedAt " +
                "FROM Users u JOIN Roles r ON r.RoleId=u.RoleId " +
                "WHERE u.IsActive=1 AND (u.LockedUntil IS NULL OR u.LockedUntil <= GETDATE()) " +
                "AND r.Name IN ('Technician','Admin') " +
                "ORDER BY CASE r.Name WHEN 'Technician' THEN 0 ELSE 1 END, u.UserId");
        }

        public static AgentCandidate PickOptimalAgent(int excludeUserId = 0)
        {
            var dt = GetAgentWorkloadTable();
            if (dt.Rows.Count == 0) return null;

            AgentCandidate bestOnlineTech = null;
            AgentCandidate bestAny = null;

            foreach (DataRow row in dt.Rows)
            {
                int uid = Convert.ToInt32(row["UserId"]);
                if (excludeUserId > 0 && uid == excludeUserId && dt.Rows.Count > 1) continue;

                bool online = Convert.ToInt32(row["IsOnline"]) == 1;
                int chats = Convert.ToInt32(row["ActiveChats"]);
                int tickets = Convert.ToInt32(row["OpenTickets"]);
                string role = Convert.ToString(row["RoleName"]);
                DateTime lastAssigned = Convert.ToDateTime(row["LastAssignedAt"]);

                int score = CalculateScore(online, chats, tickets);

                var cand = new AgentCandidate
                {
                    UserId = uid,
                    FullName = Convert.ToString(row["FullName"]),
                    Email = Convert.ToString(row["Email"]),
                    RoleName = role,
                    IsOnline = online,
                    ActiveChats = chats,
                    OpenTickets = tickets,
                    LastAssignedAt = lastAssigned,
                    Score = score
                };

                if (IsBetter(cand, bestAny)) bestAny = cand;
                if (role == "Technician" && online && IsBetter(cand, bestOnlineTech)) bestOnlineTech = cand;
            }

            return bestOnlineTech ?? bestAny;
        }

        private static bool IsBetter(AgentCandidate a, AgentCandidate b)
        {
            if (b == null) return true;
            if (a.Score != b.Score) return a.Score < b.Score;
            if (a.LastAssignedAt != b.LastAssignedAt) return a.LastAssignedAt < b.LastAssignedAt;
            return a.UserId < b.UserId;
        }

        public static int CalculateScore(bool isOnline, int activeChats, int openTickets)
        {
            return (activeChats * 10) + (openTickets * 2) - (isOnline ? 100 : 0);
        }
    }
}
