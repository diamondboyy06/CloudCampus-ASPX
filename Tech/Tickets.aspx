<%@ Page Title="Ticket sự cố" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Tickets.aspx.cs" Inherits="CloudCampus.TechTickets" %>
<%@ Register Src="~/Tech/TechNav.ascx" TagPrefix="uc" TagName="TechNav" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Ticket sự cố - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<uc:TechNav runat="server" />
<div class="page-head"><h2>Ticket hỗ trợ</h2></div>
<asp:Label ID="lblMsg" runat="server" Visible="false" />
<div class="table-wrap"><asp:GridView ID="gv" runat="server" CssClass="data" AutoGenerateColumns="false"
 OnRowCommand="gv_RowCommand"><Columns>
<asp:BoundField DataField="TicketId" HeaderText="#" />
<asp:BoundField DataField="Title" HeaderText="Tiêu đề" HtmlEncode="true" />
<asp:BoundField DataField="Content" HeaderText="Nội dung" HtmlEncode="true" />
<asp:TemplateField HeaderText="Trạng thái"><ItemTemplate>
<span class="badge <%# HttpUtility.HtmlAttributeEncode(Convert.ToString(Eval("Status")).ToLower()) %>"><%# HttpUtility.HtmlEncode(Eval("Status")) %></span>
</ItemTemplate></asp:TemplateField>
<asp:TemplateField HeaderText="Thao tác"><ItemTemplate>
<asp:Button runat="server" Text="Nhận xử lý" CssClass="btn secondary btn-sm" CommandName="Take" CommandArgument='<%# Eval("TicketId") %>'
 Enabled='<%# Convert.ToString(Eval("Status")) == "Open" %>' />
<asp:Button runat="server" Text="Đã xong" CssClass="btn btn-sm" CommandName="Resolve" CommandArgument='<%# Eval("TicketId") %>'
 Enabled='<%# Convert.ToString(Eval("Status")) == "Open" || Convert.ToString(Eval("Status")) == "InProgress" %>' />
</ItemTemplate></asp:TemplateField></Columns></asp:GridView></div>
</asp:Content>
