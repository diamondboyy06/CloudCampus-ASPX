<%@ Page Title="Trang chủ" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeFile="Default.aspx.cs" Inherits="CloudCampus.Default" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">CloudCampus — Nền tảng GPU Cloud &amp; VPS cho Sinh viên</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">

<!-- ===== WORKSPACE DASHBOARD (CHỈ HIỆN KHI ĐÃ ĐĂNG NHẬP) ===== -->
<asp:PlaceHolder ID="phWorkspace" runat="server" Visible="false">
<asp:Label ID="lblForbiddenWs" runat="server" Visible="false" CssClass="msg-error" />
<div class="ws-home">
    <div class="ws-hero-row">
        <div>
            <span class="ws-badge"><asp:Label ID="lblWsRole" runat="server" /> Workspace</span>
            <h1 class="ws-greeting">Chào mừng trở lại, <asp:Label ID="lblWsName" runat="server" />!</h1>
        </div>
        <div class="ws-activity" aria-hidden="true">
            <span class="ws-activity-label">Hoạt động gần đây</span>
            <div class="ws-dots">
                <span class="wd-day">T2</span><span class="wd-day">T3</span><span class="wd-day">T4</span><span class="wd-day">T5</span><span class="wd-day">T6</span><span class="wd-day">T7</span><span class="wd-day">CN</span>
                <i></i><i></i><i></i><i></i><i></i><i></i><i></i>
                <i></i><i></i><i></i><i></i><i></i><i></i><i></i>
                <i></i><i></i><i></i><i></i><i class="on"></i><i class="on"></i><i></i>
                <i></i><i class="on"></i><i></i><i class="on"></i><i class="on"></i><i class="on"></i><i></i>
            </div>
        </div>
    </div>

    <div class="ws-kpi-grid">
        <asp:HyperLink ID="lnkKpi1" runat="server" CssClass="ws-kpi-card ws-kpi-link">
            <span class="ws-kpi-label"><asp:Label ID="lblKpi1Label" runat="server" /></span>
            <strong class="ws-kpi-value"><asp:Label ID="lblKpi1Value" runat="server" Text="0" /></strong>
            <span class="ws-kpi-cta"><asp:Label ID="lblKpi1Cta" runat="server" /></span>
        </asp:HyperLink>
        <asp:HyperLink ID="lnkKpi2" runat="server" CssClass="ws-kpi-card ws-kpi-link">
            <span class="ws-kpi-label"><asp:Label ID="lblKpi2Label" runat="server" /></span>
            <strong class="ws-kpi-value"><asp:Label ID="lblKpi2Value" runat="server" Text="0" /></strong>
            <span class="ws-kpi-cta"><asp:Label ID="lblKpi2Cta" runat="server" /></span>
        </asp:HyperLink>
        <asp:HyperLink ID="lnkKpi3" runat="server" CssClass="ws-kpi-card ws-kpi-link">
            <span class="ws-kpi-label"><asp:Label ID="lblKpi3Label" runat="server" /></span>
            <strong class="ws-kpi-value"><asp:Label ID="lblKpi3Value" runat="server" Text="0" /></strong>
            <span class="ws-kpi-cta"><asp:Label ID="lblKpi3Cta" runat="server" /></span>
        </asp:HyperLink>
    </div>

    <div class="ws-actions-grid">
        <asp:HyperLink ID="lnkAct1" runat="server" CssClass="ws-action-card ws-grad-1">
            <h3><asp:Label ID="lblAct1Title" runat="server" /></h3>
            <p><asp:Label ID="lblAct1Desc" runat="server" /></p>
        </asp:HyperLink>
        <asp:HyperLink ID="lnkAct2" runat="server" CssClass="ws-action-card ws-grad-2">
            <h3><asp:Label ID="lblAct2Title" runat="server" /></h3>
            <p><asp:Label ID="lblAct2Desc" runat="server" /></p>
        </asp:HyperLink>
        <asp:HyperLink ID="lnkAct3" runat="server" CssClass="ws-action-card ws-grad-3">
            <h3><asp:Label ID="lblAct3Title" runat="server" /></h3>
            <p><asp:Label ID="lblAct3Desc" runat="server" /></p>
        </asp:HyperLink>
    </div>
</div>
</asp:PlaceHolder>

<!-- ===== LANDING PAGE (CHỈ HIỆN KHI CHƯA ĐĂNG NHẬP) ===== -->
<asp:PlaceHolder ID="phLanding" runat="server">
<asp:Label ID="lblForbiddenLanding" runat="server" Visible="false" CssClass="msg-error" />

<!-- ===== 1. HERO CĂN GIỮA + ICON BADGE ĐỘNG + CỬA SỔ PREVIEW MACOS ===== -->
<section class="vc-hero" id="top">
    <div class="vc-hero-glow" aria-hidden="true"></div>

    <h1 class="vc-hero-title">
        <span class="logo-cloud">Cl</span>
        <span class="vc-hero-logo" aria-hidden="true">
            <img src="/Content/images/logo-icon.png?v=1" alt="" class="vc-hero-logo-img" />
        </span>
        <span class="logo-cloud">ud</span><span class="logo-accent">Campus</span>
    </h1>

    <p class="vc-hero-sub">Hạ tầng GPU Cloud &amp; VPS cho sinh viên.</p>
    <p class="vc-hero-desc">Thuê VPS, container GPU theo giờ, lưu trữ NAS và gói API qua ví nội bộ — không cần thẻ ngân hàng.</p>

    <div class="vc-hero-actions">
        <a class="btn btn-lg" href="/Customer/Plans.aspx">
            Bắt đầu miễn phí
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><line x1="5" y1="12" x2="19" y2="12"/><polyline points="12 5 19 12 12 19"/></svg>
        </a>
        <a class="vc-hero-link" href="/Account/Login.aspx">Đăng nhập tài khoản Demo</a>
    </div>

    <!-- Cửa sổ preview phong cách macOS nhúng Console tương tác -->
    <div class="vc-window vc-reveal">
        <div class="vc-window-bar">
            <div class="vc-window-dots">
                <span class="vc-dot r"></span>
                <span class="vc-dot y"></span>
                <span class="vc-dot g"></span>
                <span class="vc-window-title" style="margin-left:8px">CloudCampus Workspace — Atomic Provisioning</span>
            </div>
            <div class="hero-console-tabs" role="tablist">
                <button type="button" class="hc-tab active" data-hc="gpu">GPU PyTorch</button>
                <button type="button" class="hc-tab" data-hc="vps">VPS Ubuntu</button>
                <button type="button" class="hc-tab" data-hc="ollama">Docker LLM</button>
            </div>
        </div>
        <div class="vc-window-grid">
            <aside class="vc-window-side" aria-hidden="true">
                <div class="vc-window-brand">
                    <img src="/Content/images/logo-icon.png?v=1" alt="CloudCampus" style="width:22px;height:22px;object-fit:contain;flex-shrink:0" />
                    <span><span class="logo-cloud">Cloud</span><span class="logo-accent">Campus</span></span>
                </div>
                <div class="vc-window-menu">
                    <span class="active">Máy của tôi</span>
                    <span>Thuê gói dịch vụ</span>
                    <span>Docker GPU theo giờ</span>
                    <span>Ví sinh viên</span>
                    <span>Tường lửa &amp; Snapshot</span>
                </div>
            </aside>
            <div class="vc-window-main">
                <div class="hero-console" aria-label="Bảng điều khiển mẫu CloudCampus">
                    <div class="hero-console-body" id="hcBody">
                        <div><span class="t-dim">$</span> <span class="t-cmd">cc deploy --image pytorch-2.5-cuda12 --plan gpu-t4 --coupon GPU10</span></div>
                        <div><span class="t-ok">✓</span> Khớp tài nguyên Node <b>HN-GPU-01</b> (1x NVIDIA T4 16GB VRAM)</div>
                        <div><span class="t-ok">✓</span> Khấu trừ ví sinh viên &amp; sinh khóa Idempotency thành công</div>
                        <div><span class="t-ok">✓</span> Sẵn sàng kết nối: <span class="t-cmd">ssh student@10.24.0.18</span> · JupyterLab :8888</div>
                        <div><span class="t-warn">⚡</span> Trạng thái: <b>RUNNING</b> · Firewall + Snapshot đã bật</div>
                    </div>
                    <div class="hero-console-metrics">
                        <div class="hcm-item">
                            <span>GPU VRAM</span>
                            <strong id="hcM1">12.4 / 16 GB</strong>
                            <div class="hcm-bar"><i id="hcB1" style="width:77%"></i></div>
                        </div>
                        <div class="hcm-item">
                            <span>CPU Node</span>
                            <strong id="hcM2">4 vCPU · 38%</strong>
                            <div class="hcm-bar"><i id="hcB2" style="width:38%"></i></div>
                        </div>
                        <div class="hcm-item">
                            <span>Độ trễ cụm</span>
                            <strong id="hcM3">4.2 ms · HN</strong>
                            <div class="hcm-bar"><i id="hcB3" style="width:18%"></i></div>
                        </div>
                    </div>
                </div>
            </div>
        </div>
    </div>
</section>

<!-- ===== 2. QUY TRÌNH DẠNG PILL TABS ===== -->
<section class="vc-section vc-reveal" id="workflows">
    <div class="vc-split-head">
        <div>
            <span class="vc-kicker">Quy trình vận hành</span>
            <h2>Quản lý hạ tầng gọn trong một nơi</h2>
        </div>
        <p>Chọn gói, kiểm tra tài nguyên, cấp máy và đối soát hóa đơn tự động.</p>
    </div>

    <div class="vc-pill-tabs" role="tablist" aria-label="Quy trình CloudCampus">
        <button type="button" class="vc-pill-tab active" data-wf="provision">Cấp phát VPS &amp; GPU</button>
        <button type="button" class="vc-pill-tab" data-wf="monitor">Giám sát &amp; Firewall</button>
        <button type="button" class="vc-pill-tab" data-wf="billing">Ví nguyên tử &amp; Hoàn tiền</button>
    </div>

    <div class="vc-wf-card">
        <div>
            <h3 id="wfHeading">Kiểm tra tài nguyên Node thật trước khi cấp</h3>
            <p class="vc-wf-sub" id="wfSub">Không bao giờ cấp quá tải CPU, RAM, SSD hoặc GPU.</p>
            <p class="vc-wf-body" id="wfBody">Mỗi lệnh thuê VPS hoặc Docker GPU theo giờ đều khóa bản ghi gói, ví, node và mã giảm giá trong một SQL Transaction duy nhất để chống race condition khi nhiều người thuê đồng thời.</p>
            <ul class="vc-bullets" id="wfBullets">
                <li><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg>Áp mã giảm giá <code>SINHVIEN20</code> &amp; <code>GPU10</code> hợp lệ</li>
                <li><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg>Hỗ trợ Docker GPU theo giờ (1–72 giờ)</li>
                <li><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg>Kho ứng dụng 1 chạm: PyTorch, JupyterLab, Ollama</li>
            </ul>
            <a class="btn btn-dark" href="/Customer/Plans.aspx">Dùng thử ngay →</a>
        </div>
        <div class="vc-wf-preview">
            <div class="vc-wf-icon" id="wfIcon">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="3" width="20" height="7" rx="2"/><rect x="2" y="14" width="20" height="7" rx="2"/><line x1="6" y1="6.5" x2="6.01" y2="6.5"/><line x1="6" y1="17.5" x2="6.01" y2="17.5"/></svg>
            </div>
            <strong id="wfPreviewTitle" style="font-size:17px">Cấp phát VPS &amp; GPU</strong>
            <p class="muted" id="wfPreviewDesc" style="margin:6px 0 0;font-size:13px;max-width:290px">Tự động chọn node đủ tài nguyên, xuất hóa đơn điện tử và cập nhật trạng thái ngay trên Máy của tôi.</p>
        </div>
    </div>
</section>

<!-- ===== 3. MARQUEE HỆ SINH THÁI CÔNG NGHỆ ===== -->
<section class="vc-marquee-section vc-reveal" id="integrations">
    <div class="vc-marquee-head">
        <h2>Hệ sinh thái tích hợp sẵn</h2>
    </div>
    <div class="vc-marquee-mask">
        <div class="vc-marquee-track">
            <div class="vc-marquee-group">
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>PyTorch CUDA</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>JupyterLab</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Ollama LLM</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>TensorFlow</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Ubuntu 24.04</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Docker GPU</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>WordPress</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>n8n Workflow</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>MySQL &amp; Redis</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>SQL Server</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>ASP.NET Web Forms</span>
            </div>
            <div class="vc-marquee-group" aria-hidden="true">
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>PyTorch CUDA</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>JupyterLab</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Ollama LLM</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>TensorFlow</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Ubuntu 24.04</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>Docker GPU</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>WordPress</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>n8n Workflow</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>MySQL &amp; Redis</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>SQL Server</span>
                <span class="vc-marquee-chip"><i class="vc-marquee-dot"></i>ASP.NET Web Forms</span>
            </div>
        </div>
    </div>
</section>

<!-- ===== 4. BỘ ƯỚC TÍNH CHI PHÍ TƯƠNG TÁC ===== -->
<section class="bento-section vc-reveal" aria-label="Ước tính chi phí">
    <div class="bento-grid">
        <div class="bento-tile bento-lead">
            <div>
                <span class="vc-kicker">Ước tính chi phí</span>
                <h3>Tính nhanh giá thuê</h3>
                <p class="muted" style="margin:0">Áp thử mã <code>SINHVIEN20</code> hoặc <code>GPU10</code>.</p>
                <div class="est-controls">
                    <div>
                        <label for="estPlan">Cấu hình dịch vụ</label>
                        <select id="estPlan">
                            <option value="99000|month">VPS Sinh viên (2 vCPU · 4GB RAM · 40GB SSD)</option>
                            <option value="249000|month">VPS Đồ án Pro (4 vCPU · 8GB RAM · 80GB SSD)</option>
                            <option value="12000|hour">GPU AI T4 16GB (Tính theo giờ)</option>
                            <option value="28000|hour">GPU AI RTX/A100 Lab (Tính theo giờ)</option>
                            <option value="59000|month">Storage NAS Dataset (200GB bền vững)</option>
                        </select>
                    </div>
                    <div>
                        <label for="estTerm">Kỳ hạn / Thời lượng</label>
                        <select id="estTerm">
                            <option value="1|0">1 tháng (hoặc 10 giờ GPU)</option>
                            <option value="3|5">3 tháng (Giảm 5% kỳ hạn)</option>
                            <option value="6|10">6 tháng (Giảm 10% kỳ hạn)</option>
                            <option value="12|20">12 tháng (Giảm 20% kỳ hạn)</option>
                        </select>
                    </div>
                </div>
                <div class="est-coupons" aria-label="Chọn nhanh mã giảm giá">
                    <button type="button" class="coupon-pill active" data-disc="0">Không dùng mã</button>
                    <button type="button" class="coupon-pill" data-disc="20">SINHVIEN20 (-20%)</button>
                    <button type="button" class="coupon-pill" data-disc="10">GPU10 (-10%)</button>
                </div>
            </div>
            <div class="est-result">
                <div>
                    <small id="estNote">Tổng ước tính sau ưu đãi kỳ hạn &amp; mã giảm giá</small>
                    <div class="est-price" id="estTotal">99.000 đ</div>
                </div>
                <a class="btn" href="/Customer/Plans.aspx">Thuê ngay với giá này</a>
            </div>
        </div>

        <div class="bento-tile bento-sm">
            <span class="vc-kicker">Nền tảng</span>
            <h3>Thông số vận hành</h3>
            <p class="muted" style="margin:0 0 12px">CSDL quan hệ chuẩn hóa, phân quyền 3 vai trò.</p>
            <div class="stack-pills">
                <span>16 Bảng</span>
                <span>&lt; 30s</span>
                <span>0đ Phí ẩn</span>
                <span>RBAC</span>
            </div>
        </div>

        <div class="bento-tile bento-sm">
            <span class="vc-kicker">Giao diện</span>
            <h3>Gọn &amp; nhanh</h3>
            <p class="muted" style="margin:0 0 12px">Hỗ trợ Sáng/Tối, responsive và tìm nhanh <code>Ctrl+K</code>.</p>
            <div class="spec-chips">
                <span>Dark Mode</span>
                <span>Responsive</span>
                <span>Fast Search</span>
                <span>Clean UI</span>
            </div>
        </div>
    </div>
</section>

<!-- ===== 5. BẢNG GIÁ LẤY TRỰC TIẾP TỪ SQL SERVER ===== -->
<section id="bang-gia" class="vc-section vc-reveal">
    <div class="section-head">
        <h2>Bảng giá dịch vụ</h2>
    </div>

    <div class="tabs-wrap">
        <div class="tabs" role="tablist">
            <button type="button" class="tab active" data-filter="all">Tất cả gói</button>
            <button type="button" class="tab" data-filter="VPS">VPS</button>
            <button type="button" class="tab" data-filter="GPU">GPU AI</button>
            <button type="button" class="tab" data-filter="Storage">Storage</button>
            <button type="button" class="tab" data-filter="API">API</button>
        </div>
    </div>

    <asp:Label ID="lblMsg" runat="server" Visible="false" CssClass="msg-error" />
    <div class="grid" id="planGrid">
        <asp:Repeater ID="rptPlans" runat="server"><ItemTemplate>
            <div class="card plan-card<%# Container.ItemIndex == 1 ? " featured" : "" %>"
                 data-cat="<%# HttpUtility.HtmlEncode(Eval("Category")) %>">
                <%# Container.ItemIndex == 1 ? "<span class=\"flag\">Phổ biến nhất</span>" : "" %>
                <div class="plan-top">
                    <span class="badge cat"><%# HttpUtility.HtmlEncode(Eval("Category")) %></span>
                    <%# SlotBadge(Container.DataItem) %>
                </div>
                <h3><%# HttpUtility.HtmlEncode(Eval("Name")) %></h3>
                <p><%# HttpUtility.HtmlEncode(Eval("Description")) %></p>
                <p class="spec"><%# SpecText(Container.DataItem) %></p>
                <p class="price"><%# PriceText(Container.DataItem) %></p>
                <p class="term-prices"><%# TermPrices(Container.DataItem) %></p>
                <a class="btn" href="/Customer/Plans.aspx">Chọn gói này</a>
            </div>
        </ItemTemplate></asp:Repeater>
    </div>
    <p class="muted" id="planEmpty" style="display:none;text-align:center;padding:24px 0">
        Chưa có gói nào trong nhóm này.</p>
</section>

<!-- ===== 6. BẢO MẬT (2 THẺ PHONG CÁCH VISIONCLEANSE) ===== -->
<section class="vc-section vc-reveal" id="security">
    <div class="vc-split-head">
        <div>
            <span class="vc-kicker">Bảo mật</span>
            <h2>An toàn dữ liệu &amp; giao dịch</h2>
        </div>
        <p>Truy vấn tham số hóa, phân quyền phía server và giao dịch ví nguyên tử.</p>
    </div>

    <div class="vc-sec-box">
        <div class="vc-sec-card">
            <span class="vc-sec-ico" aria-hidden="true">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/></svg>
            </span>
            <h3>Chống SQL Injection &amp; XSS</h3>
            <p>100% truy vấn qua <code>DataAccess</code> dùng <code>SqlParameter</code>. Mã hóa <code>HtmlEncode</code> cho mọi dữ liệu người dùng nhập và chống CSV Injection khi xuất báo cáo.</p>
        </div>
        <div class="vc-sec-card">
            <span class="vc-sec-ico" aria-hidden="true">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/></svg>
            </span>
            <h3>Xác thực PBKDF2 &amp; Phân quyền RBAC</h3>
            <p>Mật khẩu băm PBKDF2-SHA256 100.000 vòng + salt ngẫu nhiên, khóa tài khoản 15 phút sau 5 lần sai. Kiểm tra vai trò <code>Admin/Tech/Customer</code> ở server trên từng trang.</p>
        </div>
    </div>
</section>

<!-- ===== 7. CTA CUỐI TRANG ===== -->
<section class="vc-cta vc-reveal">
    <h2>Sẵn sàng bắt đầu?</h2>
    <div class="vc-cta-btns">
        <a class="btn" href="/Account/Register.aspx" style="padding:12px 30px">Tạo tài khoản</a>
        <a class="btn ghost" href="/Account/Login.aspx" style="padding:12px 30px">Đăng nhập</a>
    </div>
</section>

<script>
(function () {
    // 1. Pill-Tab Workflow switcher
    var wfData = {
        provision: {
            heading: 'Kiểm tra tài nguyên Node thật trước khi cấp',
            sub: 'Không bao giờ cấp quá tải CPU, RAM, SSD hoặc GPU.',
            body: 'Mỗi lệnh thuê VPS hoặc Docker GPU theo giờ đều khóa bản ghi gói, ví, node và mã giảm giá trong một SQL Transaction duy nhất để chống race condition khi nhiều người thuê đồng thời.',
            bullets: [
                'Áp mã giảm giá SINHVIEN20 & GPU10 hợp lệ',
                'Hỗ trợ Docker GPU theo giờ (1–72 giờ)',
                'Kho ứng dụng 1 chạm: PyTorch, JupyterLab, Ollama'
            ],
            title: 'Cấp phát VPS & GPU',
            desc: 'Tự động chọn node đủ tài nguyên, xuất hóa đơn điện tử và cập nhật trạng thái ngay trên Máy của tôi.',
            icon: '<rect x="2" y="3" width="20" height="7" rx="2"/><rect x="2" y="14" width="20" height="7" rx="2"/><line x1="6" y1="6.5" x2="6.01" y2="6.5"/><line x1="6" y1="17.5" x2="6.01" y2="17.5"/>'
        },
        monitor: {
            heading: 'Giám sát Node & Tường lửa theo từng máy ảo',
            sub: 'Cảnh báo tự động khi tải tài nguyên chạm ngưỡng 85%.',
            body: 'Quản trị viên theo dõi tải CPU/RAM/SSD/GPU theo thời gian thực trên Monitoring. Khách hàng quản lý quy tắc tường lửa IPv4/CIDR, cảnh báo mở cổng 22/3389 ra 0.0.0.0/0 và ảnh chụp Snapshot.',
            bullets: [
                'Trang Status công khai hiển thị mức dùng từng cụm Node',
                'Tối đa 50 quy tắc Firewall & 10 Snapshot mỗi máy',
                'Ghi nhận AuditLog kèm địa chỉ IP cho mọi thao tác'
            ],
            title: 'Giám sát & Firewall',
            desc: 'Phát hiện sớm node quá tải, máy tạm ngưng hoặc sắp hết hạn trong vòng 7 ngày.',
            icon: '<polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>'
        },
        billing: {
            heading: 'Giao dịch nguyên tử & Hoàn tiền theo từng kỳ',
            sub: 'Bấm đúp hay F5 gửi lại không bao giờ trừ tiền hai lần.',
            body: 'Biểu mẫu thuê, nạp ví, gia hạn và Docker GPU sử dụng token IdempotencyKey lưu unique theo người dùng. Khi hủy máy, hệ thống hoàn tiền theo từng kỳ hóa đơn và trả tài nguyên về node.',
            bullets: [
                'Khóa IdempotencyKey chống trừ/cộng tiền trùng lặp',
                'Gia hạn sớm thất bại không làm tạm dừng máy còn hạn',
                'Xuất báo cáo CSV cá nhân & quản trị chuẩn UTF-8 BOM'
            ],
            title: 'Ví nguyên tử & Hoàn tiền',
            desc: 'Mọi biến động ví được ghi vào Transactions và đối soát minh bạch với hóa đơn.',
            icon: '<rect x="2" y="5" width="20" height="14" rx="2"/><line x1="2" y1="10" x2="22" y2="10"/>'
        }
    };
    var checkSvg = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg>';
    document.querySelectorAll('.vc-pill-tab').forEach(function (tab) {
        tab.addEventListener('click', function () {
            document.querySelectorAll('.vc-pill-tab').forEach(function (t) { t.classList.remove('active'); });
            tab.classList.add('active');
            var d = wfData[tab.getAttribute('data-wf')];
            if (!d) return;
            document.getElementById('wfHeading').textContent = d.heading;
            document.getElementById('wfSub').textContent = d.sub;
            document.getElementById('wfBody').textContent = d.body;
            document.getElementById('wfBullets').innerHTML = d.bullets.map(function (b) { return '<li>' + checkSvg + b + '</li>'; }).join('');
            document.getElementById('wfPreviewTitle').textContent = d.title;
            document.getElementById('wfPreviewDesc').textContent = d.desc;
            document.getElementById('wfIcon').innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">' + d.icon + '</svg>';
        });
    });

    // 3. Lọc bảng giá theo danh mục
    var tabs = document.querySelectorAll('.tab[data-filter]');
    var cards = document.querySelectorAll('#planGrid .plan-card');
    var empty = document.getElementById('planEmpty');
    tabs.forEach(function (tab) {
        tab.addEventListener('click', function () {
            tabs.forEach(function (t) { t.classList.remove('active'); });
            tab.classList.add('active');
            var f = tab.getAttribute('data-filter'), shown = 0;
            cards.forEach(function (c) {
                var ok = f === 'all' || c.getAttribute('data-cat') === f;
                c.style.display = ok ? '' : 'none';
                if (ok) shown++;
            });
            if (empty) empty.style.display = shown ? 'none' : '';
        });
    });

    // 4. Interactive Hero Console Switcher
    var presets = {
        gpu: {
            lines: [
                '<span class="t-dim">$</span> <span class="t-cmd">cc deploy --image pytorch-2.5-cuda12 --plan gpu-t4 --coupon GPU10</span>',
                '<span class="t-ok">✓</span> Khớp tài nguyên Node <b>HN-GPU-01</b> (1x NVIDIA T4 16GB VRAM)',
                '<span class="t-ok">✓</span> Khấu trừ ví sinh viên &amp; sinh khóa Idempotency thành công',
                '<span class="t-ok">✓</span> Sẵn sàng kết nối: <span class="t-cmd">ssh student@10.24.0.18</span> · JupyterLab :8888',
                '<span class="t-warn">⚡</span> Trạng thái: <b>RUNNING</b> · Firewall + Snapshot đã bật'
            ],
            m1: ['12.4 / 16 GB', 77], m2: ['4 vCPU · 38%', 38], m3: ['4.2 ms · HN', 18]
        },
        vps: {
            lines: [
                '<span class="t-dim">$</span> <span class="t-cmd">cc vm create --os ubuntu-24.04 --plan vps-pro --months 3 --coupon SINHVIEN20</span>',
                '<span class="t-ok">✓</span> Cấp phát IP tĩnh <b>10.24.1.42</b> tại cụm <b>HCM-VPS-02</b>',
                '<span class="t-ok">✓</span> Gắn ổ NAS bền vững tại <b>/mnt/nas</b> (tách khỏi vòng đời VM)',
                '<span class="t-ok">✓</span> Mở cổng tường lửa: 22 (SSH), 80 (HTTP), 443 (HTTPS)',
                '<span class="t-warn">⚡</span> Trạng thái: <b>RUNNING</b> · Sẵn sàng triển khai web/API'
            ],
            m1: ['0 GB (CPU)', 10], m2: ['4 vCPU · 22%', 22], m3: ['3.1 ms · HCM', 14]
        },
        ollama: {
            lines: [
                '<span class="t-dim">$</span> <span class="t-cmd">cc docker-gpu run --image ollama-llama3 --hours 4</span>',
                '<span class="t-ok">✓</span> Nạp mô hình <b>Llama-3.1-8B-Instruct</b> vào VRAM GPU thành công',
                '<span class="t-ok">✓</span> Sinh API Key cục bộ &amp; ghi nhật ký kiểm toán AuditLog',
                '<span class="t-ok">✓</span> Endpoint sẵn sàng: <span class="t-cmd">https://api.cloudcampus.local/v1/chat</span>',
                '<span class="t-warn">⚡</span> Tốc độ suy luận: <b>94 tokens/giây</b> · Thời lượng còn 3h 59m'
            ],
            m1: ['14.8 / 16 GB', 92], m2: ['6 vCPU · 51%', 51], m3: ['5.0 ms · GPU', 22]
        }
    };
    var hcTabs = document.querySelectorAll('.hc-tab');
    var hcBody = document.getElementById('hcBody');
    hcTabs.forEach(function (btn) {
        btn.addEventListener('click', function () {
            hcTabs.forEach(function (b) { b.classList.remove('active'); });
            btn.classList.add('active');
            var p = presets[btn.getAttribute('data-hc')];
            if (!p || !hcBody) return;
            hcBody.innerHTML = p.lines.map(function (l) { return '<div>' + l + '</div>'; }).join('');
            document.getElementById('hcM1').textContent = p.m1[0];
            document.getElementById('hcB1').style.width = p.m1[1] + '%';
            document.getElementById('hcM2').textContent = p.m2[0];
            document.getElementById('hcB2').style.width = p.m2[1] + '%';
            document.getElementById('hcM3').textContent = p.m3[0];
            document.getElementById('hcB3').style.width = p.m3[1] + '%';
        });
    });

    // 5. Interactive Cost Estimator
    var selPlan = document.getElementById('estPlan');
    var selTerm = document.getElementById('estTerm');
    var couponBtns = document.querySelectorAll('.coupon-pill');
    var outTotal = document.getElementById('estTotal');
    var outNote = document.getElementById('estNote');
    var couponPct = 0;

    function recalc() {
        if (!selPlan || !selTerm || !outTotal) return;
        var pParts = selPlan.value.split('|');
        var base = parseInt(pParts[0], 10);
        var unit = pParts[1];
        var tParts = selTerm.value.split('|');
        var mult = parseInt(tParts[0], 10);
        var termDisc = parseInt(tParts[1], 10);
        var raw, label;
        if (unit === 'hour') {
            var hours = mult * 10;
            raw = base * hours;
            label = hours + ' giờ GPU · mã giảm ' + couponPct + '%';
        } else {
            raw = base * mult * (1 - termDisc / 100);
            label = mult + ' tháng (giảm kỳ ' + termDisc + '% + mã ' + couponPct + '%)';
        }
        var finalVal = Math.round(raw * (1 - couponPct / 100));
        outTotal.textContent = finalVal.toLocaleString('vi-VN') + ' đ';
        if (outNote) outNote.textContent = label;
    }

    if (selPlan) selPlan.addEventListener('change', recalc);
    if (selTerm) selTerm.addEventListener('change', recalc);
    couponBtns.forEach(function (b) {
        b.addEventListener('click', function () {
            couponBtns.forEach(function (x) { x.classList.remove('active'); });
            b.classList.add('active');
            couponPct = parseInt(b.getAttribute('data-disc'), 10) || 0;
            recalc();
        });
    });
    recalc();
})();
</script>
</asp:PlaceHolder>
</asp:Content>
