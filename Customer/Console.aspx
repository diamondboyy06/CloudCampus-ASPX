<%@ Page Title="Console máy" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Console.aspx.cs" Inherits="CloudCampus.MachineConsole" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Console máy - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Console máy ảo #<asp:Label ID="lblVmId" runat="server" /></h2>
        <p>Giám sát thông số, theo dõi nhật ký sử dụng và điều khiển nguồn / gia hạn tức thì.</p>
    </div>
    <div class="page-actions">
        <a class="btn ghost btn-sm" href="MyMachines.aspx">← Máy của tôi</a>
        <asp:HyperLink ID="hlDetail" runat="server" Text="Xem chi tiết máy" CssClass="btn secondary btn-sm" />
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<asp:Panel ID="pnlDetail" runat="server">
<div class="grid" style="margin-bottom:22px">
    <div class="card">
        <h3>Thông tin máy ảo</h3>
        <div class="kv-list">
            <div class="kv-item"><span>Trạng thái</span><strong><asp:Label ID="lblStatus" runat="server" /></strong></div>
            <div class="kv-item"><span>Hệ điều hành</span><strong><asp:Label ID="lblOs" runat="server" /></strong></div>
            <div class="kv-item"><span>IP nội bộ</span><strong class="mono"><asp:Label ID="lblIp" runat="server" /></strong></div>
            <div class="kv-item"><span>Node vật lý</span><strong><asp:Label ID="lblNode" runat="server" /></strong></div>
            <div class="kv-item"><span>Ngày tạo</span><strong><asp:Label ID="lblStartAt" runat="server" /></strong></div>
            <div class="kv-item"><span>Hết hạn</span><strong><asp:Label ID="lblExpireAt" runat="server" /> (<asp:Label ID="lblDaysLeft" runat="server" />)</strong></div>
        </div>
    </div>

    <div class="card">
        <h3>Cấu hình gói dịch vụ</h3>
        <p class="price" style="margin:6px 0 12px"><asp:Label ID="lblPlanName" runat="server" /></p>
        <div class="spec-chips">
            <span><asp:Label ID="lblCategory" runat="server" /></span>
            <span><asp:Label ID="lblCpu" runat="server" /> vCPU</span>
            <span><asp:Label ID="lblRam" runat="server" /> GB RAM</span>
            <span><asp:Label ID="lblSsd" runat="server" /> GB SSD</span>
            <span><asp:Label ID="lblGpu" runat="server" /> GPU</span>
        </div>
        <p class="term-prices" style="margin-top:14px">
            Giá thuê: <b><asp:Label ID="lblPriceMonth" runat="server" /> <asp:Label ID="lblPriceUnit" runat="server" Text="đ/tháng" /></b> · <b><asp:Label ID="lblPriceHour" runat="server" /> đ/giờ</b>
        </p>
    </div>
</div>

<div class="card">
    <div style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;margin-bottom:8px">
        <h3 style="margin:0">Phiên Console (mô phỏng)</h3>
        <span class="badge running">Mô phỏng an toàn · Chỉ đọc</span>
    </div>
    <p class="muted" style="margin:0">Đây là khối console <strong>mô phỏng</strong> minh họa giao diện: trang này không kết nối SSH/RDP thật tới máy và không nhận mật khẩu/khóa đăng nhập.</p>

    <div class="terminal-frame">
        <div class="terminal-frame-bar">
            <div class="hero-console-dots">
                <span class="t-dot r"></span><span class="t-dot y"></span><span class="t-dot g"></span>
                <span style="margin-left:8px">cloudcampus-ssh — readonly session</span>
            </div>
            <span>UTF-8 · bash</span>
        </div>
        <div class="console-box">
            <asp:Literal ID="litConsole" runat="server" />
        </div>
    </div>

    <h3>Lệnh kiểm tra nhanh (tham khảo)</h3>
    <p class="muted" style="margin:0 0 10px">Các lệnh chỉ-đọc an toàn theo hệ điều hành để kiểm tra nhanh tình trạng máy khi kết nối thật.</p>
    <div class="console-commands">
        <asp:Literal ID="litCommands" runat="server" />
    </div>
</div>

<div class="warn-box">
    <strong>⚠ Lưu ý vận hành:</strong>
    Máy được <strong>tự động gia hạn trừ vào ví</strong> khi tới hạn cho tới khi bạn hủy/xóa máy; hãy giữ đủ số dư hoặc hủy máy nếu không còn dùng.
    <strong>Hủy/xóa máy là mất dữ liệu vĩnh viễn</strong> — hãy sao lưu dữ liệu quan trọng trước khi hủy.
</div>

<div class="card">
    <h3>Điều khiển nguồn &amp; Gia hạn</h3>
    <div style="display:flex;flex-wrap:wrap;gap:10px;align-items:center;margin:14px 0 10px">
        <asp:Button ID="btnStart" runat="server" Text="Bật máy" CssClass="btn secondary" OnClick="btnStart_Click" />
        <asp:Button ID="btnStop" runat="server" Text="Tắt máy" CssClass="btn secondary" OnClick="btnStop_Click" />
        <label for="ddlMonths" style="margin:0 0 0 8px">Gia hạn:</label>
        <asp:DropDownList ID="ddlMonths" runat="server" style="width:auto;margin:0">
            <asp:ListItem Value="1" Text="1 tháng" />
            <asp:ListItem Value="3" Text="3 tháng" />
            <asp:ListItem Value="6" Text="6 tháng" />
            <asp:ListItem Value="12" Text="12 tháng" />
        </asp:DropDownList>
        <asp:Button ID="btnRenew" runat="server" Text="Gia hạn (trừ ví)" CssClass="btn" OnClick="btnRenew_Click" />
    </div>
    <p class="muted" style="margin:0">Gia hạn trừ tiền từ ví nội bộ; không đủ số dư máy sẽ bị tạm dừng (Suspended). Máy đã hủy (Cancelled) không thể bật/tắt/gia hạn lại.</p>
</div>

<h3>Nhật ký sử dụng gần nhất (tối đa 20 dòng)</h3>
<div class="table-wrap">
    <asp:GridView ID="gvUsage" runat="server" CssClass="data" AutoGenerateColumns="false" EmptyDataText="Chưa có nhật ký sử dụng cho máy này.">
        <Columns>
            <asp:BoundField DataField="UsageId" HeaderText="#" />
            <asp:BoundField DataField="CpuPercent" HeaderText="CPU (%)" DataFormatString="{0}%" />
            <asp:BoundField DataField="RamPercent" HeaderText="RAM (%)" DataFormatString="{0}%" />
            <asp:BoundField DataField="BandwidthMb" HeaderText="Băng thông (MB)" DataFormatString="{0:N0}" />
            <asp:BoundField DataField="RecordedAt" HeaderText="Ghi nhận lúc" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
        </Columns>
    </asp:GridView>
</div>
</asp:Panel>
</asp:Content>
