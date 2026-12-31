<%@ Page Title="Máy của tôi" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="MyMachines.aspx.cs" Inherits="CloudCampus.MyMachines" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Máy của tôi - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Máy của tôi</h2>
        <p>Điều khiển nguồn, mở Console, cấu hình Tường lửa, gia hạn hoặc hủy máy (tự động hoàn tiền phần chưa dùng).</p>
    </div>
    <div class="page-actions">
        <a class="btn btn-sm" href="Plans.aspx">+ Thuê máy mới</a>
        <a class="btn secondary btn-sm" href="DockerGpu.aspx">Docker GPU</a>
        <a class="btn ghost btn-sm" href="Wallet.aspx">Nạp ví</a>
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<asp:Panel ID="pnlEmpty" runat="server" Visible="false" CssClass="vm-empty">
    <div class="vm-empty-ico" aria-hidden="true">
        <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
            <rect x="2" y="3" width="20" height="7" rx="2"/><rect x="2" y="14" width="20" height="7" rx="2"/>
            <line x1="6" y1="6.5" x2="6.01" y2="6.5"/><line x1="6" y1="17.5" x2="6.01" y2="17.5"/>
        </svg>
    </div>
    <h3>Bạn chưa có máy ảo nào</h3>
    <p>Thuê gói VPS hoặc GPU đầu tiên bằng số dư ví nội bộ để bắt đầu làm bài tập &amp; nghiên cứu.</p>
    <a class="btn" href="Plans.aspx">+ Thuê gói dịch vụ</a>
</asp:Panel>

<div class="vm-list">
    <asp:Repeater ID="rptMachines" runat="server" OnItemCommand="rptMachines_ItemCommand">
        <ItemTemplate>
            <article class="vm-card is-<%# Eval("Status").ToString().ToLower() %>">
                <a class="vm-card-cover"
                   href='<%# "MachineDetail.aspx?id=" + Eval("VmId") %>'
                   aria-label='<%# "Xem chi tiết " + HttpUtility.HtmlAttributeEncode(Convert.ToString(Eval("PlanName"))) + " (" + CloudCampus.EntityCode.MachineCode(Eval("VmId"), Eval("StartAt")) + ")" %>'></a>

                <div class="vm-card-main">
                    <div class="vm-card-icon" aria-hidden="true">
                        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                            <rect x="2" y="3" width="20" height="7" rx="2"/><rect x="2" y="14" width="20" height="7" rx="2"/>
                            <line x1="6" y1="6.5" x2="6.01" y2="6.5"/><line x1="6" y1="17.5" x2="6.01" y2="17.5"/>
                        </svg>
                    </div>

                    <div class="vm-card-info">
                        <div class="vm-card-top">
                            <h3 class="vm-card-title"><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("PlanName"))) %></h3>
                            <span class="badge <%# Eval("Status").ToString().ToLower() %>"><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("Status"))) %></span>
                            <code class="mono vm-code"><%# CloudCampus.EntityCode.MachineCode(Eval("VmId"), Eval("StartAt")) %></code>
                            <span class="vm-cat"><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("Category"))) %></span>
                        </div>

                        <div class="vm-card-specs">
                            <span class="vm-spec"><strong><%# Eval("CpuCores") %></strong> vCPU</span>
                            <span class="vm-spec"><strong><%# Eval("RamGb") %></strong> GB RAM</span>
                            <span class="vm-spec"><strong><%# Eval("SsdGb") %></strong> GB SSD</span>
                            <asp:PlaceHolder runat="server" Visible='<%# Convert.ToInt32(Eval("GpuCount")) > 0 %>'>
                                <span class="vm-spec vm-spec-gpu"><strong><%# Eval("GpuCount") %></strong> GPU</span>
                            </asp:PlaceHolder>
                        </div>

                        <div class="vm-card-meta">
                            <span>HĐH: <strong><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("OsName"))) %></strong></span>
                            <span>IP: <code class="mono"><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("IpAddress"))) %></code></span>
                            <span>Node: <strong><%# HttpUtility.HtmlEncode(Convert.ToString(Eval("NodeName"))) %></strong></span>
                            <span>Hết hạn: <strong><%# Convert.ToDateTime(Eval("ExpireAt")).ToString("dd/MM/yyyy") %></strong> (<%# FormatDaysLeft(Eval("ExpireAt"), Eval("Status")) %>)</span>
                        </div>
                    </div>

                    <div class="vm-card-chevron" aria-hidden="true">
                        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
                            <polyline points="9 18 15 12 9 6"/>
                        </svg>
                    </div>
                </div>

                <div class="vm-card-actions">
                    <div class="vm-action-links">
                        <asp:HyperLink runat="server" Text="Chi tiết" CssClass="btn secondary btn-sm" NavigateUrl='<%# "MachineDetail.aspx?id=" + Eval("VmId") %>' />
                        <asp:HyperLink runat="server" Text="Console" CssClass="btn ghost btn-sm" NavigateUrl='<%# "Console.aspx?id=" + Eval("VmId") %>' />
                        <asp:HyperLink runat="server" Text="Snapshot" CssClass="btn ghost btn-sm" NavigateUrl='<%# "Snapshots.aspx?vm=" + Eval("VmId") %>' />
                        <asp:HyperLink runat="server" Text="Tường lửa" CssClass="btn ghost btn-sm" NavigateUrl='<%# "Firewall.aspx?vm=" + Eval("VmId") %>' />
                    </div>
                    <div class="vm-action-btns">
                        <asp:Button runat="server" Text="Bật" CssClass="btn secondary btn-sm" CommandName="Start" CommandArgument='<%# Eval("VmId") %>'
                            Enabled='<%# Convert.ToString(Eval("Status")) != "Cancelled" && Convert.ToString(Eval("Status")) != "Running" %>' />
                        <asp:Button runat="server" Text="Tắt" CssClass="btn secondary btn-sm" CommandName="Stop" CommandArgument='<%# Eval("VmId") %>'
                            Enabled='<%# Convert.ToString(Eval("Status")) == "Running" %>' />
                        <asp:Button runat="server" Text='<%# FormatRenewButtonText(Eval("BillingCycle")) %>' CssClass="btn btn-sm" CommandName="Renew" CommandArgument='<%# Eval("VmId") %>'
                            Enabled='<%# Convert.ToString(Eval("Status")) != "Cancelled" %>' />
                        <asp:Button runat="server" Text="Hủy" CssClass="btn danger btn-sm" CommandName="Cancel" CommandArgument='<%# Eval("VmId") %>'
                            Enabled='<%# Convert.ToString(Eval("Status")) != "Cancelled" %>'
                            OnClientClick="return confirm('Hủy máy và hoàn tiền phần chưa dùng?');" />
                    </div>
                </div>
            </article>
        </ItemTemplate>
    </asp:Repeater>
</div>
</asp:Content>
