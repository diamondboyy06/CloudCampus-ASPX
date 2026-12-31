<%@ Page Title="Chi tiết máy" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="MachineDetail.aspx.cs" Inherits="CloudCampus.MachineDetail" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Chi tiết máy - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <p style="margin-bottom:8px"><a class="btn ghost btn-sm" href="MyMachines.aspx">← Quay lại Máy của tôi</a></p>
        <h2>
            Chi tiết máy ảo <asp:Label ID="lblVmId" runat="server" />
            <asp:Label ID="lblMachineCode" runat="server" />
        </h2>
        <p>Theo dõi thông số phần cứng, biểu đồ CPU/RAM, gia hạn và lịch sử hóa đơn của máy.</p>
    </div>
    <div class="page-actions">
        <asp:HyperLink ID="lnkConsole" runat="server" Text="Console" CssClass="btn secondary btn-sm" />
        <asp:HyperLink ID="lnkSnapshots" runat="server" Text="Snapshot" CssClass="btn ghost btn-sm" />
        <asp:HyperLink ID="lnkFirewall" runat="server" Text="Tường lửa" CssClass="btn ghost btn-sm" />
    </div>
</div>
<asp:Label ID="lblMsg" runat="server" Visible="false" />
<asp:Panel ID="pnlDetail" runat="server">
<div class="md-grid">
    <!-- Gói dịch vụ -->
    <div class="card md-card">
        <div class="md-card-head">
            <span class="md-head-ico md-ico-blue" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                    <polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/>
                </svg>
            </span>
            <h3>Gói dịch vụ</h3>
        </div>
        <p class="price md-plan-name"><asp:Label ID="lblPlanName" runat="server" /></p>
        <div class="md-price-chips">
            <span class="md-chip"><asp:Label ID="lblPriceMonth" runat="server" /> <asp:Label ID="lblPriceUnit" runat="server" Text="đ/tháng" /></span>
            <span class="md-chip muted"><asp:Label ID="lblPriceHour" runat="server" /> đ/giờ</span>
        </div>
        <div class="md-kv-list">
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z"/><line x1="7" y1="7" x2="7.01" y2="7"/></svg>Loại</span>
                <span class="md-kv-v"><asp:Label ID="lblCategory" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="4" y="4" width="16" height="16" rx="2"/><rect x="9" y="9" width="6" height="6"/><path d="M9 1v3M15 1v3M9 20v3M15 20v3M20 9h3M20 14h3M1 9h3M1 14h3"/></svg>CPU</span>
                <span class="md-kv-v"><asp:Label ID="lblCpu" runat="server" /> core</span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="6" width="20" height="12" rx="2"/><path d="M6 10v4M10 10v4M14 10v4M18 10v4"/></svg>RAM</span>
                <span class="md-kv-v"><asp:Label ID="lblRam" runat="server" /> GB</span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M21 12c0 1.66-4 3-9 3s-9-1.34-9-3"/><path d="M3 5v14c0 1.66 4 3 9 3s9-1.34 9-3V5"/></svg>SSD</span>
                <span class="md-kv-v"><asp:Label ID="lblSsd" runat="server" /> GB</span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg>GPU</span>
                <span class="md-kv-v"><asp:Label ID="lblGpu" runat="server" /></span>
            </div>
        </div>
    </div>

    <!-- Máy ảo -->
    <div class="card md-card">
        <div class="md-card-head">
            <span class="md-head-ico md-ico-emerald" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                    <rect x="2" y="3" width="20" height="7" rx="2"/><rect x="2" y="14" width="20" height="7" rx="2"/>
                    <line x1="6" y1="6.5" x2="6.01" y2="6.5"/><line x1="6" y1="17.5" x2="6.01" y2="17.5"/>
                </svg>
            </span>
            <h3>Máy ảo</h3>
        </div>
        <div class="md-kv-list md-kv-tall">
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>Trạng thái</span>
                <span class="md-kv-v"><asp:Label ID="lblStatus" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="3" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="17" x2="12" y2="21"/></svg>Hệ điều hành</span>
                <span class="md-kv-v"><asp:Label ID="lblOs" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><line x1="2" y1="12" x2="22" y2="12"/><path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z"/></svg>IP nội bộ</span>
                <span class="md-kv-v"><code class="mono md-ip"><asp:Label ID="lblIp" runat="server" /></code></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"/><circle cx="12" cy="10" r="3"/></svg>Node</span>
                <span class="md-kv-v"><asp:Label ID="lblNode" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="4" width="18" height="18" rx="2"/><line x1="16" y1="2" x2="16" y2="6"/><line x1="8" y1="2" x2="8" y2="6"/><line x1="3" y1="10" x2="21" y2="10"/></svg>Ngày tạo</span>
                <span class="md-kv-v"><asp:Label ID="lblStartAt" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M5 22h14M5 2h14M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2"/></svg>Hết hạn</span>
                <span class="md-kv-v"><asp:Label ID="lblExpireAt" runat="server" /> <span class="md-days">(<asp:Label ID="lblDaysLeft" runat="server" />)</span></span>
            </div>
        </div>
    </div>

    <!-- Sử dụng gần nhất -->
    <div class="card md-card">
        <div class="md-card-head">
            <span class="md-head-ico md-ico-amber" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                    <polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>
                </svg>
            </span>
            <h3>Sử dụng gần nhất</h3>
        </div>
        <div class="md-meters">
            <div class="md-meter">
                <div class="md-meter-top">
                    <span><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="4" y="4" width="16" height="16" rx="2"/><rect x="9" y="9" width="6" height="6"/></svg> CPU</span>
                    <strong><asp:Label ID="lblUsageCpu" runat="server" /></strong>
                </div>
                <div class="md-meter-track"><div id="barCpu" runat="server" class="md-meter-fill cpu"></div></div>
            </div>
            <div class="md-meter">
                <div class="md-meter-top">
                    <span><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="6" width="20" height="12" rx="2"/><path d="M6 10v4M10 10v4M14 10v4M18 10v4"/></svg> RAM</span>
                    <strong><asp:Label ID="lblUsageRam" runat="server" /></strong>
                </div>
                <div class="md-meter-track"><div id="barRam" runat="server" class="md-meter-fill ram"></div></div>
            </div>
        </div>
        <div class="md-kv-list">
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 20V10M18 20V4M6 20v-4"/></svg>Băng thông</span>
                <span class="md-kv-v"><asp:Label ID="lblBandwidth" runat="server" /></span>
            </div>
            <div class="md-kv">
                <span class="md-kv-k"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>Ghi nhận</span>
                <span class="md-kv-v"><asp:Label ID="lblUsageAt" runat="server" /></span>
            </div>
        </div>
    </div>
</div>

<!-- Biểu đồ đường CPU & RAM -->
<div class="card md-chart-card">
    <div class="md-chart-head">
        <div class="md-card-head" style="margin:0">
            <span class="md-head-ico md-ico-blue" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                    <path d="M3 3v18h18"/><path d="m19 9-5 5-4-4-3 3"/>
                </svg>
            </span>
            <div>
                <h3>Biểu đồ sử dụng CPU &amp; RAM</h3>
                <p class="md-chart-sub"><asp:Label ID="lblChartNote" runat="server" /></p>
            </div>
        </div>
        <div class="md-chart-legend">
            <span><i class="lg-dot cpu"></i>CPU (%)</span>
            <span><i class="lg-dot ram"></i>RAM (%)</span>
        </div>
    </div>
    <asp:Literal ID="litCpuChart" runat="server" />
</div>

<div class="warn-box"><strong>⚠ Lưu ý vận hành:</strong>
Máy được <strong>tự động gia hạn trừ vào ví</strong> khi tới hạn cho tới khi bạn hủy/xóa máy;
hãy giữ đủ số dư hoặc hủy máy nếu không còn dùng.
<strong>Hủy/xóa máy là mất dữ liệu vĩnh viễn</strong> — hãy sao lưu dữ liệu quan trọng
trước khi hủy, thao tác này không khôi phục được.</div>

<div class="card md-actions-card">
    <h3>Thao tác</h3>
    <div class="md-actions-bar">
        <div class="md-act-group">
            <asp:Button ID="btnStart" runat="server" Text="Bật máy" CssClass="btn secondary" OnClick="btnStart_Click" />
            <asp:Button ID="btnStop" runat="server" Text="Tắt máy" CssClass="btn secondary" OnClick="btnStop_Click" />
        </div>
        <div class="md-act-group md-renew-group">
            <label for="ddlMonths" class="md-inline-lbl">Gia hạn</label>
            <asp:DropDownList ID="ddlMonths" runat="server" CssClass="md-select">
                <asp:ListItem Value="1" Text="1 tháng" />
                <asp:ListItem Value="3" Text="3 tháng" />
                <asp:ListItem Value="6" Text="6 tháng" />
                <asp:ListItem Value="12" Text="12 tháng" />
            </asp:DropDownList>
            <asp:Button ID="btnRenew" runat="server" Text="Gia hạn (trừ ví)" CssClass="btn" OnClick="btnRenew_Click" />
        </div>
        <div class="md-act-group">
            <asp:Button ID="btnCancel" runat="server" Text="Hủy máy + hoàn tiền phần chưa dùng" CssClass="btn danger"
                OnClick="btnCancel_Click" OnClientClick="return confirm('Hủy máy sẽ XÓA VĨNH VIỄN dữ liệu trên máy và hoàn tiền phần chưa dùng. Tiếp tục?');" />
        </div>
    </div>
    <p class="md-actions-hint">Gia hạn trừ tiền từ ví nội bộ; không đủ số dư máy sẽ bị tạm dừng (Suspended). Máy đã hủy không thể bật/gia hạn lại.</p>
</div>
<h3>Hóa đơn của máy này</h3>
<div class="table-wrap"><asp:GridView ID="gvInvoices" runat="server" CssClass="data" AutoGenerateColumns="false"
 EmptyDataText="Chưa có hóa đơn."><Columns>
<asp:BoundField DataField="InvoiceId" HeaderText="#" />
<asp:TemplateField HeaderText="Mã đơn hàng"><ItemTemplate>
    <code class="mono"><%# HttpUtility.HtmlEncode(CloudCampus.EntityCode.OrderCode(Eval("InvoiceId"), Eval("CreatedAt"))) %></code>
</ItemTemplate></asp:TemplateField>
<asp:BoundField DataField="Amount" HeaderText="Số tiền (đ)" DataFormatString="{0:N0}" />
<asp:BoundField DataField="DiscountPercent" HeaderText="Giảm (%)" />
<asp:TemplateField HeaderText="Trạng thái"><ItemTemplate>
    <span class="badge <%# HttpUtility.HtmlAttributeEncode(Convert.ToString(Eval("Status")).ToLower()) %>"><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("Status"))) %></span>
</ItemTemplate></asp:TemplateField>
<asp:BoundField DataField="CreatedAt" HeaderText="Ngày" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
</Columns></asp:GridView></div>
</asp:Panel>
</asp:Content>
