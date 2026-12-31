<%@ Page Title="Duyệt đơn hàng &amp; Hoàn tiền" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Orders.aspx.cs" Inherits="CloudCampus.TechOrders" %>
<%@ Register Src="~/Tech/TechNav.ascx" TagPrefix="uc" TagName="TechNav" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Duyệt đơn hàng &amp; Hoàn tiền - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<uc:TechNav runat="server" />
<div class="page-head-row">
    <div class="page-head">
        <h2>Trung tâm duyệt đơn &amp; hoàn tiền</h2>
        <p>Xác nhận thanh toán, cấp phát máy ảo nguyên tử và xử lý yêu cầu hoàn hàng/hoàn tiền.</p>
    </div>
    <div class="page-actions">
        <a class="btn secondary btn-sm" href="/Customer/Plans.aspx">+ Mua gói (tài khoản cá nhân)</a>
        <a class="btn ghost btn-sm" href="/Customer/Orders.aspx">Đơn tôi đã mua</a>
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<div class="cycle-tabs" style="margin:10px 0 14px">
    <asp:LinkButton ID="tabOrders" runat="server" CssClass="cycle-tab active" CommandArgument="orders" OnClick="Tab_Click">
        Đơn hàng chờ duyệt <asp:Label ID="lblPendingOrderCount" runat="server" />
    </asp:LinkButton>
    <asp:LinkButton ID="tabRefunds" runat="server" CssClass="cycle-tab" CommandArgument="refunds" OnClick="Tab_Click">
        Yêu cầu hoàn tiền <asp:Label ID="lblPendingRefundCount" runat="server" />
    </asp:LinkButton>
    <asp:LinkButton ID="tabInvoices" runat="server" CssClass="cycle-tab" CommandArgument="invoices" OnClick="Tab_Click">
        Hóa đơn &amp; Hoàn trực tiếp
    </asp:LinkButton>
</div>

<!-- TAB 1: ĐƠN HÀNG MUA & THANH TOÁN -->
<asp:Panel ID="pnlOrdersTab" runat="server">
    <div class="filter-bar">
        <div class="field" style="flex:2;min-width:220px">
            <label>Tìm đơn (Mã DH-, Email người mua, Ref thanh toán)</label>
            <asp:TextBox ID="txtOrderSearch" runat="server" placeholder="VD: DH-, user@cloudcampus.local, VNP-" />
        </div>
        <div class="field">
            <label>Trạng thái đơn</label>
            <asp:DropDownList ID="ddlOrderStatus" runat="server">
                <asp:ListItem Value="PendingApproval" Selected="True">Chờ duyệt</asp:ListItem>
                <asp:ListItem Value="Approved">Đã duyệt</asp:ListItem>
                <asp:ListItem Value="Rejected">Từ chối</asp:ListItem>
                <asp:ListItem Value="Cancelled">Đã hủy</asp:ListItem>
                <asp:ListItem Value="">Tất cả</asp:ListItem>
            </asp:DropDownList>
        </div>
        <asp:Button ID="btnFilterOrders" runat="server" Text="Tìm &amp; Lọc" CssClass="btn secondary" OnClick="btnFilterOrders_Click" />
    </div>

    <div class="card" style="margin-bottom:14px">
        <div class="field" style="margin:0">
            <label for="<%= txtApproverNote.ClientID %>">Ghi chú duyệt / Lý do từ chối (bắt buộc khi Từ chối)</label>
            <asp:TextBox ID="txtApproverNote" runat="server" MaxLength="500" placeholder="VD: Đã đối soát sao kê ngân hàng / Hết slot GPU tạm thời..." />
        </div>
    </div>

    <div class="table-wrap">
        <asp:GridView ID="gvApprovalOrders" runat="server" CssClass="data" AutoGenerateColumns="false"
            OnRowCommand="gvApprovalOrders_RowCommand" EmptyDataText="Không có đơn hàng nào khớp bộ lọc.">
            <Columns>
                <asp:TemplateField HeaderText="Mã đơn">
                    <ItemTemplate><code class="mono"><%# CloudCampus.EntityCode.OrderCode(Eval("OrderId"), Eval("CreatedAt")) %></code></ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Người mua">
                    <ItemTemplate>
                        <div><strong><%#: Eval("BuyerEmail") %></strong></div>
                        <div class="muted" style="font-size:11.5px"><%#: Eval("BuyerRole") %></div>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Gói đặt mua">
                    <ItemTemplate>
                        <%#: Eval("ItemSummary") %>
                        <%# Eval("BuyerNote") == DBNull.Value || string.IsNullOrEmpty(Convert.ToString(Eval("BuyerNote"))) ? "" : "<div class=\"muted\" style=\"font-size:11.5px\">Ghi chú: " + HttpUtility.HtmlEncode(Eval("BuyerNote")) + "</div>" %>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Thanh toán">
                    <ItemTemplate>
                        <%#: CloudCampus.OrderService.PaymentMethodLabel(Eval("PaymentMethod")) %>
                        <%# Eval("PaymentRef") == DBNull.Value ? "" : "<div class=\"muted\" style=\"font-size:11.5px\">Ref: " + HttpUtility.HtmlEncode(Eval("PaymentRef")) + "</div>" %>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="TotalAmount" HeaderText="Tổng (đ)" DataFormatString="{0:N0}" />
                <asp:TemplateField HeaderText="Trạng thái">
                    <ItemTemplate>
                        <span class="badge <%# OrderBadgeCss(Eval("Status")) %>"><%#: CloudCampus.OrderService.OrderStatusLabel(Eval("Status")) %></span>
                        <%# Eval("ApproverNote") == DBNull.Value || string.IsNullOrEmpty(Convert.ToString(Eval("ApproverNote"))) ? "" : "<div class=\"muted\" style=\"font-size:11.5px;margin-top:2px\">" + HttpUtility.HtmlEncode(Eval("ApproverNote")) + "</div>" %>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="CreatedAt" HeaderText="Ngày đặt" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
                <asp:TemplateField HeaderText="Duyệt">
                    <ItemTemplate>
                        <div style="display:flex;gap:6px;flex-wrap:wrap">
                            <asp:Button runat="server" Text="Duyệt &amp; Cấp máy" CssClass="btn btn-sm"
                                CommandName="ApproveOrder" CommandArgument='<%# Eval("OrderId") %>'
                                Enabled='<%# Convert.ToString(Eval("Status")) == "PendingApproval" %>'
                                OnClientClick="return confirm('Xác nhận duyệt đơn và cấp phát máy ảo ngay?');" />
                            <asp:Button runat="server" Text="Từ chối" CssClass="btn danger btn-sm"
                                CommandName="RejectOrder" CommandArgument='<%# Eval("OrderId") %>'
                                Enabled='<%# Convert.ToString(Eval("Status")) == "PendingApproval" %>'
                                OnClientClick="return confirm('Xác nhận từ chối đơn (và hoàn ví nếu thanh toán bằng Ví)?');" />
                        </div>
                    </ItemTemplate>
                </asp:TemplateField>
            </Columns>
        </asp:GridView>
    </div>
</asp:Panel>

<!-- TAB 2: YÊU CẦU HOÀN HÀNG / HOÀN TIỀN -->
<asp:Panel ID="pnlRefundsTab" runat="server" Visible="false">
    <div class="filter-bar">
        <div class="field">
            <label>Trạng thái yêu cầu</label>
            <asp:DropDownList ID="ddlRefundStatus" runat="server">
                <asp:ListItem Value="Pending" Selected="True">Chờ duyệt</asp:ListItem>
                <asp:ListItem Value="Approved">Đã hoàn tiền</asp:ListItem>
                <asp:ListItem Value="Rejected">Từ chối</asp:ListItem>
                <asp:ListItem Value="">Tất cả</asp:ListItem>
            </asp:DropDownList>
        </div>
        <asp:Button ID="btnFilterRefunds" runat="server" Text="Lọc" CssClass="btn secondary" OnClick="btnFilterRefunds_Click" />
    </div>

    <div class="card" style="margin-bottom:14px">
        <div class="field" style="margin:0">
            <label for="<%= txtRefundNote.ClientID %>">Phản hồi / Lý do xử lý hoàn tiền (bắt buộc khi Từ chối)</label>
            <asp:TextBox ID="txtRefundNote" runat="server" MaxLength="500" placeholder="VD: Đã duyệt hoàn tiền theo tỷ lệ / Không đủ điều kiện hoàn..." />
        </div>
    </div>

    <div class="table-wrap">
        <asp:GridView ID="gvRefundQueue" runat="server" CssClass="data" AutoGenerateColumns="false"
            OnRowCommand="gvRefundQueue_RowCommand" EmptyDataText="Không có yêu cầu hoàn tiền nào.">
            <Columns>
                <asp:BoundField DataField="RefundRequestId" HeaderText="Mã YC" DataFormatString="#{0}" />
                <asp:BoundField DataField="BuyerEmail" HeaderText="Người mua" HtmlEncode="true" />
                <asp:TemplateField HeaderText="Máy ảo">
                    <ItemTemplate><%#: Eval("VmId") == DBNull.Value ? "—" : "#" + Eval("VmId") + " — " + Eval("PlanName") %></ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="Reason" HeaderText="Lý do người mua" HtmlEncode="true" />
                <asp:BoundField DataField="RequestedAmount" HeaderText="Ước tính (đ)" DataFormatString="{0:N0}" />
                <asp:BoundField DataField="ApprovedAmount" HeaderText="Thực hoàn (đ)" DataFormatString="{0:N0}" />
                <asp:TemplateField HeaderText="Trạng thái">
                    <ItemTemplate>
                        <span class="badge <%# RefundBadgeCss(Eval("Status")) %>"><%#: CloudCampus.OrderService.RefundStatusLabel(Eval("Status")) %></span>
                        <%# Eval("ReviewNote") == DBNull.Value || string.IsNullOrEmpty(Convert.ToString(Eval("ReviewNote"))) ? "" : "<div class=\"muted\" style=\"font-size:11.5px;margin-top:2px\">" + HttpUtility.HtmlEncode(Eval("ReviewNote")) + "</div>" %>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="CreatedAt" HeaderText="Ngày gửi" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
                <asp:TemplateField HeaderText="Xử lý">
                    <ItemTemplate>
                        <div style="display:flex;gap:6px;flex-wrap:wrap">
                            <asp:Button runat="server" Text="Duyệt hoàn tiền" CssClass="btn btn-sm"
                                CommandName="ApproveRefund" CommandArgument='<%# Eval("RefundRequestId") %>'
                                Enabled='<%# Convert.ToString(Eval("Status")) == "Pending" %>'
                                OnClientClick="return confirm('Xác nhận hủy VM và hoàn tiền tỷ lệ vào ví khách hàng?');" />
                            <asp:Button runat="server" Text="Từ chối" CssClass="btn danger btn-sm"
                                CommandName="RejectRefund" CommandArgument='<%# Eval("RefundRequestId") %>'
                                Enabled='<%# Convert.ToString(Eval("Status")) == "Pending" %>'
                                OnClientClick="return confirm('Từ chối yêu cầu hoàn tiền và giữ máy tiếp tục hoạt động?');" />
                        </div>
                    </ItemTemplate>
                </asp:TemplateField>
            </Columns>
        </asp:GridView>
    </div>
</asp:Panel>

<!-- TAB 3: HÓA ĐƠN & HOÀN TRỰC TIẾP (LEGACY) -->
<asp:Panel ID="pnlInvoicesTab" runat="server" Visible="false">
    <div class="filter-bar">
        <div class="field" style="flex:2;min-width:220px">
            <label>Tìm kiếm (Mã HĐ, Email, Mã máy VM)</label>
            <asp:TextBox ID="txtSearch" runat="server" placeholder="VD: HD-, user@cloudcampus.local, VM-" />
        </div>
        <div class="field">
            <label>Trạng thái máy</label>
            <asp:DropDownList ID="ddlVmStatus" runat="server">
                <asp:ListItem Value="">Tất cả</asp:ListItem>
                <asp:ListItem Value="Running">Running</asp:ListItem>
                <asp:ListItem Value="Stopped">Stopped</asp:ListItem>
                <asp:ListItem Value="Suspended">Suspended</asp:ListItem>
                <asp:ListItem Value="Cancelled">Cancelled</asp:ListItem>
            </asp:DropDownList>
        </div>
        <asp:Button ID="btnFilter" runat="server" Text="Tìm &amp; Lọc" CssClass="btn secondary" OnClick="btnFilter_Click" />
    </div>

    <div class="table-wrap">
        <asp:GridView ID="gvOrders" runat="server" CssClass="data" AutoGenerateColumns="false"
            OnRowCommand="gvOrders_RowCommand" EmptyDataText="Không tìm thấy hóa đơn nào.">
            <Columns>
                <asp:TemplateField HeaderText="Mã hóa đơn">
                    <ItemTemplate><code class="mono"><%# CloudCampus.EntityCode.InvoiceCode(Eval("InvoiceId"), Eval("CreatedAt")) %></code></ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="CustomerEmail" HeaderText="Khách hàng" HtmlEncode="true" />
                <asp:TemplateField HeaderText="Mã máy">
                    <ItemTemplate><code class="mono"><%# Eval("VmId") == DBNull.Value ? "—" : CloudCampus.EntityCode.MachineCode(Eval("VmId"), Eval("VmStartAt")) %></code></ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="PlanName" HeaderText="Gói dịch vụ" HtmlEncode="true" />
                <asp:BoundField DataField="Amount" HeaderText="Số tiền (đ)" DataFormatString="{0:N0}" />
                <asp:BoundField DataField="DiscountPercent" HeaderText="Giảm %" />
                <asp:TemplateField HeaderText="Hóa đơn">
                    <ItemTemplate><span class="badge <%# Convert.ToString(Eval("InvoiceStatus")).ToLower() %>"><%# HttpUtility.HtmlEncode(Eval("InvoiceStatus")) %></span></ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Trạng thái máy">
                    <ItemTemplate><span class="badge <%# Convert.ToString(Eval("VmStatus")).ToLower() %>"><%# HttpUtility.HtmlEncode(Eval("VmStatus")) %></span></ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="CreatedAt" HeaderText="Ngày tạo" DataFormatString="{0:dd/MM/yyyy HH:mm}" />
                <asp:TemplateField HeaderText="Thao tác">
                    <ItemTemplate>
                        <asp:Button runat="server" Text="Trả hàng / Hoàn tiền" CssClass="btn danger btn-sm"
                            CommandName="RefundVm"
                            CommandArgument='<%# Eval("UserId") + "|" + Eval("VmId") + "|" + Eval("InvoiceId") %>'
                            Enabled='<%# Eval("VmId") != DBNull.Value && Convert.ToString(Eval("InvoiceStatus")) == "Paid" && Convert.ToString(Eval("VmStatus")) != "Cancelled" %>'
                            OnClientClick="return confirm('Xác nhận hủy máy và hoàn tiền phần chưa dùng vào ví khách hàng?');" />
                    </ItemTemplate>
                </asp:TemplateField>
            </Columns>
        </asp:GridView>
    </div>
</asp:Panel>
</asp:Content>
