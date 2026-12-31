<%@ Page Title="Thanh toán đơn hàng" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Checkout.aspx.cs" Inherits="CloudCampus.CustomerCheckout" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Thanh toán đơn hàng - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head-row">
    <div class="page-head">
        <h2>Thanh toán đơn hàng</h2>
        <p>Kiểm tra lại chi tiết gói, chọn phương thức thanh toán và gửi đơn tới bộ phận duyệt &amp; cấp phát máy ảo.</p>
    </div>
    <div class="page-actions">
        <a class="btn secondary btn-sm" href="Cart.aspx">← Quay lại giỏ hàng</a>
        <a class="btn ghost btn-sm" href="Orders.aspx">Đơn hàng của tôi</a>
    </div>
</div>

<asp:Label ID="lblMsg" runat="server" Visible="false" />

<asp:Panel ID="pnlEmpty" runat="server" Visible="false" CssClass="vm-empty">
    <h3>Chưa có sản phẩm nào để thanh toán</h3>
    <p>Hãy chọn gói VPS, GPU, Lưu trữ hoặc API từ danh mục dịch vụ trước khi thanh toán.</p>
    <a class="btn" href="Plans.aspx">Xem các gói dịch vụ</a>
</asp:Panel>

<asp:Panel ID="pnlCheckout" runat="server" Visible="false">
    <div class="ck-grid">
        <div class="ck-main">
            <div class="card" style="margin-bottom:16px">
                <h3 style="margin:0 0 12px">1. Danh sách gói trong đơn</h3>
                <div class="table-wrap">
                    <asp:GridView ID="gvQuote" runat="server" CssClass="data" AutoGenerateColumns="false">
                        <Columns>
                            <asp:TemplateField HeaderText="Gói dịch vụ">
                                <ItemTemplate>
                                    <strong><%#: Eval("PlanName") %></strong>
                                    <span class="vm-cat" style="margin-left:6px"><%#: Eval("Category") %></span>
                                    <div class="muted" style="font-size:12px"><%#: Eval("OsName") %></div>
                                    <asp:Literal runat="server" Visible='<%# !string.IsNullOrEmpty(Convert.ToString(Eval("StatusNote"))) %>'
                                        Text='<%# "<div class=\"msg-error\" style=\"margin-top:4px;padding:4px 8px;font-size:12px\">" + HttpUtility.HtmlEncode(Eval("StatusNote")) + "</div>" %>' />
                                </ItemTemplate>
                            </asp:TemplateField>
                            <asp:TemplateField HeaderText="Kỳ hạn">
                                <ItemTemplate><%# Eval("Months") %> <%# Convert.ToString(Eval("BillingCycle")) == "Yearly" ? "năm" : "tháng" %></ItemTemplate>
                            </asp:TemplateField>
                            <asp:TemplateField HeaderText="Đơn giá (sau Sale)">
                                <ItemTemplate>
                                    <%# string.Format("{0:N0} đ", Eval("UnitPrice")) %>
                                    <%# Convert.ToInt32(Eval("SalePercent")) > 0 ? "<div class=\"muted\" style=\"font-size:11.5px\">Sale -" + Eval("SalePercent") + "%</div>" : "" %>
                                </ItemTemplate>
                            </asp:TemplateField>
                            <asp:TemplateField HeaderText="Giảm thêm">
                                <ItemTemplate>
                                    <%# Math.Max(Convert.ToInt32(Eval("TermDiscountPercent")), Convert.ToInt32(Eval("CouponDiscountPercent"))) > 0
                                        ? "-" + Math.Max(Convert.ToInt32(Eval("TermDiscountPercent")), Convert.ToInt32(Eval("CouponDiscountPercent"))) + "%" +
                                          (Convert.ToInt32(Eval("CouponDiscountPercent")) >= Convert.ToInt32(Eval("TermDiscountPercent")) && !string.IsNullOrEmpty(Convert.ToString(Eval("CouponCode")))
                                            ? " (" + HttpUtility.HtmlEncode(Eval("CouponCode")) + ")" : " (kỳ dài)")
                                        : "—" %>
                                </ItemTemplate>
                            </asp:TemplateField>
                            <asp:TemplateField HeaderText="Thành tiền">
                                <ItemTemplate><strong><%# string.Format("{0:N0} đ", Eval("LineTotal")) %></strong></ItemTemplate>
                            </asp:TemplateField>
                        </Columns>
                    </asp:GridView>
                </div>

                <div class="ck-coupon-row">
                    <div class="field" style="flex:1;margin:0">
                        <label for="<%= txtCoupon.ClientID %>">Mã giảm giá áp chung cho đơn (tùy chọn)</label>
                        <asp:TextBox ID="txtCoupon" runat="server" MaxLength="50" placeholder="VD: SINHVIEN20 hoặc GPU10" />
                    </div>
                    <asp:Button ID="btnApplyCoupon" runat="server" Text="Áp dụng mã" CssClass="btn secondary" OnClick="btnApplyCoupon_Click" />
                </div>
            </div>

            <div class="card">
                <h3 style="margin:0 0 12px">2. Chọn phương thức thanh toán</h3>
                <asp:RadioButtonList ID="rblPayment" runat="server" CssClass="ck-pay-list" AutoPostBack="true" OnSelectedIndexChanged="rblPayment_SelectedIndexChanged" RepeatLayout="Flow">
                    <asp:ListItem Value="Wallet" Selected="True">Ví nội bộ CloudCampus — Tạm giữ tức thì, tự động hoàn ví nếu đơn bị từ chối/hủy</asp:ListItem>
                    <asp:ListItem Value="BankTransfer">Chuyển khoản ngân hàng / VietQR (mô phỏng) — Người duyệt đối soát mã giao dịch</asp:ListItem>
                    <asp:ListItem Value="VNPaySim">Cổng thanh toán VNPay / MoMo (mô phỏng) — Xác nhận tức thì, chờ duyệt cấp máy</asp:ListItem>
                </asp:RadioButtonList>

                <asp:Panel ID="pnlWalletInfo" runat="server" CssClass="ck-pay-box">
                    <div class="cart-sum-row"><span>Số dư ví hiện tại</span><strong><asp:Label ID="lblWalletBalance" runat="server" /></strong></div>
                    <div class="cart-sum-row"><span>Sau khi tạm giữ đơn này</span><strong><asp:Label ID="lblWalletAfter" runat="server" /></strong></div>
                    <a class="btn ghost btn-sm" href="Wallet.aspx" style="margin-top:8px">+ Nạp thêm tiền vào ví</a>
                </asp:Panel>

                <asp:Panel ID="pnlBankInfo" runat="server" Visible="false" CssClass="ck-pay-box">
                    <div class="ck-bank-grid">
                        <div>
                            <p style="margin:0 0 6px"><strong>Ngân hàng:</strong> MB Bank (Mô phỏng học phần)</p>
                            <p style="margin:0 0 6px"><strong>Số tài khoản:</strong> <code class="mono">0900 1234 5678</code></p>
                            <p style="margin:0 0 6px"><strong>Chủ tài khoản:</strong> CLOUDCAMPUS DEMO LAB</p>
                            <p style="margin:0 0 10px"><strong>Nội dung chuyển khoản:</strong> <code class="mono"><asp:Label ID="lblTransferContent" runat="server" /></code></p>
                        </div>
                    </div>
                    <div class="field" style="margin:6px 0 0">
                        <label for="<%= txtPaymentRef.ClientID %>">Mã giao dịch / tham chiếu chuyển khoản (*)</label>
                        <asp:TextBox ID="txtPaymentRef" runat="server" MaxLength="64" placeholder="VD: MB20261231-987654" />
                    </div>
                </asp:Panel>

                <asp:Panel ID="pnlVnPayInfo" runat="server" Visible="false" CssClass="ck-pay-box">
                    <p style="margin:0;font-size:13.5px">Hệ thống sẽ mô phỏng xác nhận thanh toán qua cổng <strong>VNPay/MoMo</strong>, tự sinh mã giao dịch <code class="mono">VNP-...</code> và chuyển đơn sang trạng thái <strong>Chờ duyệt cấp máy</strong>.</p>
                </asp:Panel>

                <div class="field" style="margin-top:14px">
                    <label for="<%= txtBuyerNote.ClientID %>">Ghi chú cho người duyệt (tùy chọn)</label>
                    <asp:TextBox ID="txtBuyerNote" runat="server" TextMode="MultiLine" Rows="2" MaxLength="500" placeholder="VD: Cần máy cho đồ án AI học kỳ 1, ưu tiên node GPU..." />
                </div>
            </div>
        </div>

        <aside class="ck-side">
            <div class="card cart-summary" style="position:sticky;top:84px;margin-top:0">
                <h3 style="margin:0 0 12px">Tóm tắt đơn hàng</h3>
                <div class="cart-sum-row"><span>Tạm tính (sau Sale)</span><strong><asp:Label ID="lblSubtotal" runat="server" /></strong></div>
                <div class="cart-sum-row"><span>Giảm kỳ / Coupon</span><strong style="color:#059669">-<asp:Label ID="lblDiscount" runat="server" /></strong></div>
                <div class="cart-sum-row total"><span>Tổng thanh toán</span><strong><asp:Label ID="lblTotal" runat="server" /></strong></div>
                <p class="muted" style="margin:8px 0 14px;font-size:12px">
                    Sau khi bấm xác nhận, đơn hàng sẽ ở trạng thái <strong>Chờ duyệt</strong>. Bộ phận Kỹ thuật / Quản trị sẽ duyệt và cấp phát VM nguyên tử.
                </p>
                <asp:Button ID="btnSubmitOrder" runat="server" Text="Xác nhận &amp; Thanh toán đơn" CssClass="btn btn-block" OnClick="btnSubmitOrder_Click" />
                <a class="btn ghost btn-block btn-sm" href="Cart.aspx" style="margin-top:8px;text-align:center">Chỉnh sửa giỏ hàng</a>
            </div>
        </aside>
    </div>
</asp:Panel>

<style>
.ck-grid { display: grid; grid-template-columns: minmax(0, 1fr) 320px; gap: 18px; align-items: start; }
@media (max-width: 900px) { .ck-grid { grid-template-columns: 1fr; } }
.ck-coupon-row { display: flex; gap: 10px; align-items: flex-end; margin-top: 14px; }
.ck-pay-list label { display: block; padding: 10px 12px; margin: 0 0 8px; border: 1px solid var(--outline-variant, #cbd5e1); border-radius: 10px; cursor: pointer; font-weight: 500; font-size: 13.5px; }
.ck-pay-list input[type="radio"] { margin-right: 8px; accent-color: var(--primary, #3D60BF); }
.ck-pay-box { margin-top: 10px; padding: 12px 14px; border-radius: 10px; background: var(--surface-low, rgba(61,96,191,0.06)); border: 1px dashed var(--outline-variant, #cbd5e1); }
</style>
</asp:Content>
