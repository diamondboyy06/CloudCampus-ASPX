<%@ Page Title="Ví" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Wallet.aspx.cs" Inherits="CloudCampus.CustomerWallet" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Ví - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Ví của tôi</h2>
        <p>Thanh toán thuê máy, gia hạn và nhận hoàn tiền tức thì trong SQL Transaction nguyên tử.</p>
    </div>
    <div class="page-actions">
        <a class="btn ghost btn-sm" href="Invoices.aspx">Xem hóa đơn</a>
        <a class="btn secondary btn-sm" href="Reports.aspx">Báo cáo chi tiêu</a>
    </div>
</div>

<div class="wallet-card-v5">
    <div>
        <span class="wc-chip">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="5" width="20" height="14" rx="2"/><line x1="2" y1="10" x2="22" y2="10"/></svg>
            CLOUDCAMPUS WALLET · ATOMIC LEDGER
        </span>
        <p class="wc-balance"><asp:Label ID="lblBalance" runat="server" /></p>
        <p class="wc-sub">Thuê và gia hạn trừ trực tiếp vào số dư ví. Hủy máy bất cứ lúc nào để tự động hoàn tiền phần thời gian chưa sử dụng.</p>
    </div>
    <div class="wc-actions">
        <a class="wc-btn-light" href="Plans.aspx">Thuê VPS / GPU ngay</a>
        <a class="wc-btn-glass" href="DockerGpu.aspx">Thuê Docker GPU theo giờ</a>
    </div>
</div>

<div class="card form-card">
    <h3>Nạp tiền mô phỏng vào ví</h3>
    <p><asp:Label ID="lblMsg" runat="server" Visible="false" /></p>
    <p class="muted" style="margin-bottom:8px">Chọn nhanh mệnh giá để nạp trong 1 chạm:</p>
    <div class="denom-row">
        <asp:Button ID="btnDenom50k" runat="server" Text="+ 50.000 đ" CssClass="btn secondary btn-sm" CommandName="Denom" CommandArgument="50000" OnCommand="btnDenom_Command" />
        <asp:Button ID="btnDenom100k" runat="server" Text="+ 100.000 đ" CssClass="btn secondary btn-sm" CommandName="Denom" CommandArgument="100000" OnCommand="btnDenom_Command" />
        <asp:Button ID="btnDenom200k" runat="server" Text="+ 200.000 đ" CssClass="btn secondary btn-sm" CommandName="Denom" CommandArgument="200000" OnCommand="btnDenom_Command" />
        <asp:Button ID="btnDenom500k" runat="server" Text="+ 500.000 đ" CssClass="btn secondary btn-sm" CommandName="Denom" CommandArgument="500000" OnCommand="btnDenom_Command" />
        <asp:Button ID="btnDenom1tr" runat="server" Text="+ 1.000.000 đ" CssClass="btn secondary btn-sm" CommandName="Denom" CommandArgument="1000000" OnCommand="btnDenom_Command" />
    </div>
    <label>Hoặc nhập số tiền tùy chọn (VNĐ)</label>
    <asp:TextBox ID="txtAmount" runat="server" TextMode="Number" placeholder="Ví dụ: 150000" />
    <asp:Button ID="btnDeposit" runat="server" Text="Nạp tiền vào ví" CssClass="btn" OnClick="btnDeposit_Click" />
</div>

<h3>Lịch sử giao dịch ví</h3>
<div class="table-wrap">
    <asp:GridView ID="gv" runat="server" CssClass="data" AutoGenerateColumns="false">
        <Columns>
            <asp:TemplateField HeaderText="Mã giao dịch">
                <ItemTemplate>
                    <code class="mono"><%# FormatTxCode(Eval("TransactionId"), Eval("CreatedAt")) %></code>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="CreatedAt" HeaderText="Thời gian" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
            <asp:BoundField DataField="Type" HeaderText="Loại" />
            <asp:BoundField DataField="Amount" HeaderText="Số tiền" DataFormatString="{0:N0} đ" />
            <asp:BoundField DataField="Note" HeaderText="Ghi chú" HtmlEncode="true" />
        </Columns>
    </asp:GridView>
</div>
</asp:Content>
