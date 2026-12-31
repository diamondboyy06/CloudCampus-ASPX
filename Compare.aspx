<%@ Page Title="So sánh gói" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Compare.aspx.cs" Inherits="CloudCampus.Compare" %>
<script runat="server">
    protected string FormatCyclePrice(object dataItem)
    {
        var row = dataItem as System.Data.DataRowView;
        if (row == null) return "";
        decimal original = Convert.ToDecimal(row["PricePerMonth"]);
        int sale = row.Row.Table.Columns.Contains("SalePercent")
            ? CloudCampus.PlanPricing.ClampSale(row["SalePercent"]) : 0;
        string cycle = row.Row.Table.Columns.Contains("BillingCycle")
            ? CloudCampus.PlanPricing.NormalizeCycle(row["BillingCycle"]) : "Monthly";
        decimal effective = CloudCampus.PlanPricing.EffectivePrice(original, sale);
        string unit = cycle == "Yearly" ? "/năm" : "/tháng";
        string html = string.Format("{0:N0} đ {1}", effective, unit);
        if (sale > 0)
            html += string.Format(" <small class=\"muted\" style=\"text-decoration:line-through\">{0:N0} đ</small> <span class=\"pl-sale-badge\">-{1}%</span>", original, sale);
        return html;
    }
</script>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">So sánh gói - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head"><h2>So sánh gói dịch vụ</h2></div>
<asp:Label ID="lblMsg" runat="server" Visible="false" CssClass="msg-info" />
<div class="filter-bar">
<div class="field"><label>Lọc loại</label>
<asp:DropDownList ID="ddlCategory" runat="server" AutoPostBack="true" OnSelectedIndexChanged="ddlCategory_SelectedIndexChanged">
<asp:ListItem Value="">Tất cả</asp:ListItem><asp:ListItem>VPS</asp:ListItem>
<asp:ListItem>GPU</asp:ListItem><asp:ListItem>Storage</asp:ListItem><asp:ListItem>API</asp:ListItem>
</asp:DropDownList></div>
<a class="btn" href="/Customer/Plans.aspx">Thuê ngay</a>
</div>
<div class="table-wrap"><asp:GridView ID="gv" runat="server" CssClass="data" AutoGenerateColumns="false"
 EmptyDataText="Chưa có gói nào thuộc loại này."><Columns>
<asp:BoundField DataField="Name" HeaderText="Gói" HtmlEncode="true" />
<asp:BoundField DataField="Category" HeaderText="Loại" HtmlEncode="true" />
<asp:BoundField DataField="CpuCores" HeaderText="vCPU" />
<asp:BoundField DataField="RamGb" HeaderText="RAM (GB)" />
<asp:BoundField DataField="SsdGb" HeaderText="SSD (GB)" />
<asp:BoundField DataField="GpuCount" HeaderText="GPU" />
<asp:BoundField DataField="PricePerHour" HeaderText="Giá/giờ" DataFormatString="{0:N0} đ" />
<asp:TemplateField HeaderText="Giá theo kỳ">
    <ItemTemplate><%# FormatCyclePrice(Container.DataItem) %></ItemTemplate>
</asp:TemplateField>
<asp:BoundField DataField="Description" HeaderText="Mô tả" HtmlEncode="true" />
</Columns></asp:GridView></div>
</asp:Content>
