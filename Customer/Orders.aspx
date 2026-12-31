<%@ Page Title="Đơn hàng &amp; Hoàn tiền của tôi" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Orders.aspx.cs" Inherits="CloudCampus.CustomerOrders" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Đơn hàng &amp; Hoàn tiền của tôi - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Đơn hàng &amp; Hoàn tiền của tôi</h2>
        <p>Theo dõi tiến độ duyệt đơn mua dịch vụ, tự hủy đơn chờ duyệt hoặc gửi yêu cầu hoàn hàng/hoàn tiền.</p>
    </div>
    <div class="page-actions">
        <a class="btn btn-sm" href="Plans.aspx">+ Mua thêm gói</a>
        <a class="btn secondary btn-sm" href="MyMachines.aspx">Máy của tôi</a>
        <a class="btn ghost btn-sm" href="Wallet.aspx">Ví của tôi</a>
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<h3 style="margin:12px 0 8px">Danh sách đơn hàng đã đặt</h3>
<div class="table-wrap">
    <asp:GridView ID="gvOrders" runat="server" CssClass="data" AutoGenerateColumns="false"
        OnRowCommand="gvOrders_RowCommand" EmptyDataText="Bạn chưa đặt đơn hàng nào.">
        <Columns>
            <asp:TemplateField HeaderText="Mã đơn">
                <ItemTemplate><code class="mono"><%# CloudCampus.EntityCode.OrderCode(Eval("OrderId"), Eval("CreatedAt")) %></code></ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Chi tiết gói">
                <ItemTemplate><%#: Eval("ItemSummary") %></ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Thanh toán">
                <ItemTemplate>
                    <%#: CloudCampus.OrderService.PaymentMethodLabel(Eval("PaymentMethod")) %>
                    <%# Eval("PaymentRef") == DBNull.Value ? "" : "<div class=\"muted\" style=\"font-size:11.5px\">Ref: " + HttpUtility.HtmlEncode(Eval("PaymentRef")) + "</div>" %>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="TotalAmount" HeaderText="Tổng tiền (đ)" DataFormatString="{0:N0}" />
            <asp:TemplateField HeaderText="Trạng thái">
                <ItemTemplate>
                    <span class="badge <%# StatusBadgeCss(Eval("Status")) %>"><%#: CloudCampus.OrderService.OrderStatusLabel(Eval("Status")) %></span>
                    <%# Eval("ApproverNote") == DBNull.Value || string.IsNullOrEmpty(Convert.ToString(Eval("ApproverNote"))) ? "" : "<div class=\"muted\" style=\"font-size:11.5px;margin-top:3px\">Ghi chú duyệt: " + HttpUtility.HtmlEncode(Eval("ApproverNote")) + "</div>" %>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="CreatedAt" HeaderText="Ngày đặt" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
            <asp:TemplateField HeaderText="Thao tác">
                <ItemTemplate>
                    <asp:Button runat="server" Text="Hủy đơn" CssClass="btn danger btn-sm"
                        CommandName="CancelOrder" CommandArgument='<%# Eval("OrderId") %>'
                        Visible='<%# Convert.ToString(Eval("Status")) == "PendingApproval" %>'
                        OnClientClick="return confirm('Xác nhận hủy đơn hàng đang chờ duyệt này? (Tiền ví tạm giữ sẽ được hoàn lại ngay.)');" />
                    <asp:Literal runat="server" Visible='<%# Convert.ToString(Eval("Status")) != "PendingApproval" %>' Text="<span class='muted'>—</span>" />
                </ItemTemplate>
            </asp:TemplateField>
        </Columns>
    </asp:GridView>
</div>

<div class="card" style="margin-top:20px">
    <h3 style="margin:0 0 8px">Gửi yêu cầu hoàn hàng / hoàn tiền</h3>
    <p class="muted" style="margin:0 0 12px;font-size:13px">Chọn máy ảo đã được cấp phát bạn muốn hoàn trả. Người duyệt sẽ kiểm tra và hoàn lại số tiền theo tỷ lệ thời gian chưa sử dụng vào ví CloudCampus.</p>
    <asp:Panel ID="pnlRefundForm" runat="server">
        <div class="filter-bar" style="align-items:flex-end">
            <div class="field" style="flex:1.4;min-width:240px">
                <label for="<%= ddlVmRefund.ClientID %>">Chọn máy ảo muốn hoàn</label>
                <asp:DropDownList ID="ddlVmRefund" runat="server" AutoPostBack="true" OnSelectedIndexChanged="ddlVmRefund_SelectedIndexChanged" />
            </div>
            <div class="field" style="min-width:160px">
                <label>Hoàn ước tính</label>
                <div style="padding:8px 0;font-weight:700;color:#059669"><asp:Label ID="lblEstRefund" runat="server" Text="0 đ" /></div>
            </div>
        </div>
        <div class="field">
            <label for="<%= txtRefundReason.ClientID %>">Lý do hoàn hàng / hoàn tiền (*)</label>
            <asp:TextBox ID="txtRefundReason" runat="server" TextMode="MultiLine" Rows="2" MaxLength="500" placeholder="VD: Đã hoàn thành đồ án, không còn nhu cầu sử dụng / muốn đổi sang gói lớn hơn..." />
        </div>
        <asp:Button ID="btnSubmitRefund" runat="server" Text="Gửi yêu cầu hoàn tiền" CssClass="btn danger" OnClick="btnSubmitRefund_Click"
            OnClientClick="var r=document.getElementById('MainContent_txtRefundReason'); if(!r || r.value.trim().length<5){alert('Vui lòng nhập lý do hoàn tiền (tối thiểu 5 ký tự).'); return false;} return confirm('Gửi yêu cầu hoàn trả máy ảo này tới bộ phận duyệt?');" />
    </asp:Panel>
    <asp:Label ID="lblNoVm" runat="server" Visible="false" CssClass="muted" Text="Hiện không có máy ảo nào đủ điều kiện gửi yêu cầu hoàn tiền." />
</div>

<h3 style="margin:20px 0 8px">Lịch sử yêu cầu hoàn tiền</h3>
<div class="table-wrap">
    <asp:GridView ID="gvRefunds" runat="server" CssClass="data" AutoGenerateColumns="false"
        EmptyDataText="Bạn chưa gửi yêu cầu hoàn tiền nào.">
        <Columns>
            <asp:BoundField DataField="RefundRequestId" HeaderText="Mã YC" DataFormatString="#{0}" />
            <asp:TemplateField HeaderText="Máy ảo">
                <ItemTemplate><%#: Eval("VmId") == DBNull.Value ? "—" : "#" + Eval("VmId") + " — " + Eval("PlanName") %></ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="Reason" HeaderText="Lý do" HtmlEncode="true" />
            <asp:BoundField DataField="RequestedAmount" HeaderText="Ước tính (đ)" DataFormatString="{0:N0}" />
            <asp:BoundField DataField="ApprovedAmount" HeaderText="Đã hoàn (đ)" DataFormatString="{0:N0}" />
            <asp:TemplateField HeaderText="Trạng thái">
                <ItemTemplate>
                    <span class="badge <%# RefundBadgeCss(Eval("Status")) %>"><%#: CloudCampus.OrderService.RefundStatusLabel(Eval("Status")) %></span>
                    <%# Eval("ReviewNote") == DBNull.Value || string.IsNullOrEmpty(Convert.ToString(Eval("ReviewNote"))) ? "" : "<div class=\"muted\" style=\"font-size:11.5px;margin-top:3px\">Phản hồi: " + HttpUtility.HtmlEncode(Eval("ReviewNote")) + "</div>" %>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="CreatedAt" HeaderText="Ngày gửi" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
        </Columns>
    </asp:GridView>
</div>
</asp:Content>
