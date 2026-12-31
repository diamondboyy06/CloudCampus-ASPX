<%@ Page Title="Đăng nhập" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Login.aspx.cs" Inherits="CloudCampus.Login" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Đăng nhập - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="vc-auth-wrap">
    <div class="vc-auth-glow g1" aria-hidden="true"></div>
    <div class="vc-auth-glow g2" aria-hidden="true"></div>

    <div class="vc-auth-box">
        <!-- Logo chính thức CloudCampus -->
        <div class="vc-auth-brand">
            <img src="/Content/images/logo-full.png?v=1" alt="CloudCampus" class="vc-auth-logo-full" />
        </div>

        <!-- Underline tabs Đăng ký / Đăng nhập -->
        <div class="vc-auth-tabs" role="tablist">
            <a href="Register.aspx" class="vc-auth-tab">Đăng ký</a>
            <a href="Login.aspx" class="vc-auth-tab active" aria-current="page">Đăng nhập</a>
        </div>

        <asp:Label ID="lblError" runat="server" CssClass="msg-error" Visible="false" />

        <div class="vc-auth-fields">
            <div class="vc-input-icon">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="4" width="20" height="16" rx="2"/><path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7"/></svg>
                <asp:TextBox ID="txtEmail" runat="server" TextMode="Email" placeholder="Email đăng nhập" />
            </div>
            <div class="vc-input-icon">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/></svg>
                <asp:TextBox ID="txtPassword" runat="server" TextMode="Password" placeholder="Mật khẩu" />
            </div>
            <asp:Button ID="btnLogin" runat="server" Text="Đăng nhập" CssClass="btn btn-block" OnClick="btnLogin_Click" />
        </div>

        <% if (!string.Equals(Environment.GetEnvironmentVariable("CLOUDCAMPUS_ENV"), "Production", StringComparison.OrdinalIgnoreCase)) { %>
        <div class="vc-auth-divider"><span>hoặc chọn nhanh Demo</span></div>

        <div class="vc-demo-row">
            <button type="button" class="vc-demo-chip" onclick="ccFillDemo('user@cloudcampus.local','User@123')">Sinh viên</button>
            <button type="button" class="vc-demo-chip" onclick="ccFillDemo('admin@cloudcampus.local','Admin@123')">Quản trị</button>
            <button type="button" class="vc-demo-chip" onclick="ccFillDemo('tech@cloudcampus.local','Tech@123')">Kỹ thuật</button>
        </div>
        <% } %>

        <p class="vc-auth-foot">
            <a href="ForgotPassword.aspx">Quên mật khẩu?</a>
        </p>
    </div>
</div>
</asp:Content>
