<%@ Page Title="Quản lý node" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Nodes.aspx.cs" Inherits="CloudCampus.AdminNodes" %>
<%@ Register Src="~/Admin/AdminNav.ascx" TagPrefix="uc" TagName="AdminNav" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Quản lý node - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<uc:AdminNav runat="server" />
<div class="page-head-row">
    <div class="page-head">
        <h2>Quản lý Node vật lý</h2>
    </div>
    <div class="page-actions">
        <a class="btn" href="NodeAdd.aspx">+ Thêm node mới</a>
    </div>
</div>
<asp:Label ID="lblMsg" runat="server" Visible="false" />

<div style="display:flex;justify-content:flex-end;align-items:center;gap:8px;margin-bottom:10px;flex-wrap:wrap">
    <asp:Button ID="btnEditMode" runat="server" Text="Chỉnh sửa" CssClass="btn secondary btn-sm" OnClick="btnEditMode_Click" CausesValidation="false" />
    <asp:Button ID="btnCancelAll" runat="server" Text="Hủy thay đổi" CssClass="btn secondary btn-sm" Visible="false" OnClick="btnCancelAll_Click" CausesValidation="false" />
    <asp:Button ID="btnSaveAll" runat="server" Text="Lưu tất cả" CssClass="btn btn-sm" Visible="false" OnClick="btnSaveAll_Click" />
</div>

<div class="table-wrap"><asp:GridView ID="gv" runat="server" CssClass="data" AutoGenerateColumns="false"
 DataKeyNames="NodeId" OnRowDeleting="gv_RowDeleting"><Columns>
<asp:TemplateField HeaderText="Mã Node">
    <ItemTemplate>
        <code class="mono"><%# CloudCampus.EntityCode.NodeCode(Eval("NodeId")) %></code>
    </ItemTemplate>
</asp:TemplateField>
<asp:TemplateField HeaderText="Tên node">
    <ItemTemplate>
        <asp:TextBox ID="txtName" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("Name") %>'
            style="min-width:145px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:TemplateField HeaderText="Vị trí">
    <ItemTemplate>
        <asp:TextBox ID="txtLocation" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("Location") %>'
            style="min-width:135px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:TemplateField HeaderText="CPU tổng">
    <ItemTemplate>
        <asp:TextBox ID="txtCpuTotal" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("CpuTotal") %>' TextMode="Number"
            style="width:74px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:BoundField DataField="CpuUsed" HeaderText="CPU dùng" ReadOnly="true" />
<asp:TemplateField HeaderText="RAM tổng">
    <ItemTemplate>
        <asp:TextBox ID="txtRamTotal" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("RamTotalGb") %>' TextMode="Number"
            style="width:78px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:BoundField DataField="RamUsedGb" HeaderText="RAM dùng" ReadOnly="true" />
<asp:TemplateField HeaderText="SSD tổng">
    <ItemTemplate>
        <asp:TextBox ID="txtSsdTotal" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("SsdTotalGb") %>' TextMode="Number"
            style="width:86px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:BoundField DataField="SsdUsedGb" HeaderText="SSD dùng" ReadOnly="true" />
<asp:TemplateField HeaderText="GPU tổng">
    <ItemTemplate>
        <asp:TextBox ID="txtGpuTotal" runat="server" Enabled='<%# IsEditMode %>' Text='<%# Eval("GpuTotal") %>' TextMode="Number"
            style="width:68px;margin:0;padding:5px 8px;font-size:13px" />
    </ItemTemplate>
</asp:TemplateField>
<asp:BoundField DataField="GpuUsed" HeaderText="GPU dùng" ReadOnly="true" />
<asp:TemplateField HeaderText="Trạng thái">
    <ItemTemplate>
        <asp:CheckBox ID="chkActive" runat="server" Enabled='<%# IsEditMode %>' Checked='<%# Convert.ToBoolean(Eval("IsActive")) %>' />
        <span class="badge <%# Convert.ToBoolean(Eval("IsActive")) ? "running" : "stopped" %>" style="margin-left:4px">
            <%# Convert.ToBoolean(Eval("IsActive")) ? "Hoạt động" : "Tạm ngừng" %>
        </span>
    </ItemTemplate>
</asp:TemplateField>
<asp:TemplateField HeaderText="Thao tác"><ItemTemplate>
    <asp:Button runat="server" Text='<%# Convert.ToBoolean(Eval("IsActive")) ? "Tạm ngừng" : "Kích hoạt" %>'
        CssClass='<%# Convert.ToBoolean(Eval("IsActive")) ? "btn ghost btn-sm" : "btn secondary btn-sm" %>'
        CommandName="Delete"
        OnClientClick='<%# Convert.ToBoolean(Eval("IsActive")) ? "return confirm(\"Xác nhận tạm ngừng node này?\");" : "return confirm(\"Xác nhận kích hoạt lại node này?\");" %>' />
</ItemTemplate></asp:TemplateField>
</Columns></asp:GridView></div>
</asp:Content>
