<%@ Page Title="Giỏ hàng" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Cart.aspx.cs" Inherits="CloudCampus.CustomerCart" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Giỏ hàng - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Giỏ hàng của tôi</h2>
        <p>Xem lại các gói VPS, GPU, lưu trữ hoặc API đã chọn trước khi thanh toán qua ví nội bộ, chuyển khoản hoặc cổng VNPay mô phỏng.</p>
    </div>
    <div class="page-actions">
        <a class="btn secondary btn-sm" href="Plans.aspx">← Tiếp tục chọn gói</a>
        <a class="btn ghost btn-sm" href="Wallet.aspx">Kiểm tra ví</a>
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<asp:Panel ID="pnlEmpty" runat="server" Visible="false" CssClass="vm-empty">
    <div class="vm-empty-ico" aria-hidden="true">
        <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">
            <circle cx="9" cy="21" r="1"/><circle cx="20" cy="21" r="1"/>
            <path d="M1 1h4l2.68 13.39a2 2 0 0 0 2 1.61h9.72a2 2 0 0 0 2-1.61L23 6H6"/>
        </svg>
    </div>
    <h3>Giỏ hàng đang trống</h3>
    <p>Chọn gói VPS, GPU hoặc lưu trữ ở trang Gói dịch vụ và bấm "Giỏ hàng" để gom đơn thanh toán một lần.</p>
    <a class="btn" href="Plans.aspx">Xem các gói dịch vụ</a>
</asp:Panel>

<asp:Panel ID="pnlCart" runat="server" Visible="false">
    <div class="table-wrap">
        <asp:GridView ID="gvCart" runat="server" CssClass="data" AutoGenerateColumns="false" OnRowCommand="gvCart_RowCommand">
            <Columns>
                <asp:TemplateField HeaderText="Gói dịch vụ">
                    <ItemTemplate>
                        <strong><%# HttpUtility.HtmlEncode(Eval("PlanName")) %></strong>
                        <span class="vm-cat" style="margin-left:6px"><%# HttpUtility.HtmlEncode(Eval("Category")) %></span>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="OsName" HeaderText="HĐH" />
                <asp:TemplateField HeaderText="Số lượng (kỳ)">
                    <ItemTemplate><%# Eval("Months") %> <%# CloudCampus.PlanPricing.NormalizeCycle(Eval("BillingCycle")) == "Yearly" ? "năm" : "tháng" %></ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Đơn giá / kỳ">
                    <ItemTemplate><%# string.Format("{0:N0} đ", Eval("PricePerMonth")) %> / <%# CloudCampus.PlanPricing.NormalizeCycle(Eval("BillingCycle")) == "Yearly" ? "năm" : "tháng" %></ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Mã giảm giá">
                    <ItemTemplate>
                        <%# string.IsNullOrEmpty(Convert.ToString(Eval("CouponCode"))) ? "<span class=\"muted\">—</span>" : "<code class=\"mono\">" + HttpUtility.HtmlEncode(Eval("CouponCode")) + "</code>" %>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Tạm tính">
                    <ItemTemplate><strong><%# string.Format("{0:N0} đ", Eval("EstimatedSubtotal")) %></strong></ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="Xóa">
                    <ItemTemplate>
                        <asp:Button runat="server" Text="Xóa" CssClass="btn ghost btn-sm" CommandName="Remove" CommandArgument='<%# Eval("ItemId") %>' />
                    </ItemTemplate>
                </asp:TemplateField>
            </Columns>
        </asp:GridView>
    </div>

    <div class="card cart-summary">
        <div class="cart-sum-row">
            <span>Số dư ví hiện tại</span>
            <strong><asp:Label ID="lblBalance" runat="server" /></strong>
        </div>
        <div class="cart-sum-row total">
            <span>Tạm tính (chưa áp coupon)</span>
            <strong><asp:Label ID="lblTotal" runat="server" /></strong>
        </div>
        <p class="muted" style="margin:6px 0 14px;font-size:12.5px">Mã giảm giá (nếu có) và tài nguyên node sẽ được kiểm tra chính thức khi thanh toán từng gói trong transaction nguyên tử.</p>
        <div class="cart-sum-actions">
            <asp:Button ID="btnClear" runat="server" Text="Xóa toàn bộ giỏ" CssClass="btn secondary" OnClick="btnClear_Click"
                OnClientClick="return confirm('Xóa toàn bộ sản phẩm khỏi giỏ hàng?');" />
            <a class="btn secondary" href="Orders.aspx">Đơn hàng của tôi</a>
            <asp:Button ID="btnCheckout" runat="server" Text="Thanh toán nhanh (trừ ví ngay)" CssClass="btn secondary" OnClick="btnCheckout_Click" />
            <a class="btn" href="Checkout.aspx">Tiến hành thanh toán (chọn PT &amp; chờ duyệt) →</a>
        </div>
    </div>
</asp:Panel>
</asp:Content>
