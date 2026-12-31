<%@ Page Title="Kiểm tra đơn hàng & Hoàn tiền" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Orders.aspx.cs" Inherits="CloudCampus.TechOrders" %>
<%@ Register Src="~/Tech/TechNav.ascx" TagPrefix="uc" TagName="TechNav" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Đơn hàng &amp; Hoàn tiền - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<uc:TechNav runat="server" />
<div class="page-head"><h2>Đơn hàng &amp; Xử lý hoàn tiền</h2></div>
<asp:Label ID="lblMsg" runat="server" Visible="false" />

<div class="filter-bar">
    <div class="field" style="flex:2;min-width:220px">
        <label>Tìm kiếm (Mã ĐH, Email, Mã máy VM)</label>
        <asp:TextBox ID="txtSearch" runat="server" placeholder="VD: DH-, user@cloudcampus.local, VM-" />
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
        OnRowCommand="gvOrders_RowCommand" EmptyDataText="Không tìm thấy đơn hàng nào.">
        <Columns>
            <asp:TemplateField HeaderText="Mã đơn hàng">
                <ItemTemplate><code class="mono"><%# CloudCampus.EntityCode.OrderCode(Eval("InvoiceId"), Eval("CreatedAt")) %></code></ItemTemplate>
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
</asp:Content>
