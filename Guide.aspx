<%@ Page Title="Hướng dẫn sử dụng" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" %>
<asp:Content ID="c1" ContentPlaceHolderID="TitleContent" runat="server">Hướng dẫn sử dụng - CloudCampus</asp:Content>
<asp:Content ID="c2" ContentPlaceHolderID="MainContent" runat="server">
<div class="page-head"><h2>Hướng dẫn sử dụng CloudCampus</h2>
<p>Kết nối máy ảo qua RDP/SSH, lưu trữ NAS, nạp ví và các lưu ý quan trọng
trước khi hủy máy. Bản demo cấp máy mô phỏng nên thông tin kết nối dưới đây
là quy trình mẫu khi triển khai thật.</p></div>

<div class="grid">
<div class="card"><h3>1. Kết nối Windows qua RDP</h3>
<p>Máy Windows kết nối bằng <strong>Remote Desktop</strong>: mở ứng dụng
Remote Desktop Connection (mstsc) trên máy của bạn, nhập địa chỉ IP và cổng
hiển thị ở trang chi tiết máy, đăng nhập bằng tài khoản được cấp kèm máy.
Khi chơi game hoặc render, có thể dùng thêm Parsec/Moonlight để hình ảnh
mượt hơn RDP. Hãy đổi mật khẩu máy ngay lần đăng nhập đầu tiên và không
chia sẻ thông tin đăng nhập cho người khác.</p></div>

<div class="card"><h3>2. Kết nối Linux qua SSH</h3>
<p>Máy Ubuntu kết nối bằng <strong>SSH</strong> từ terminal:</p>
<p><code>ssh cloudcampus@&lt;IP-máy-của-bạn&gt;</code></p>
<p>Ưu tiên đăng nhập bằng khóa SSH thay cho mật khẩu: tạo cặp khóa trên máy
cá nhân, thêm khóa công khai vào <code>~/.ssh/authorized_keys</code> trên
máy ảo, rồi tắt đăng nhập mật khẩu nếu không cần. Vào
<a href="/Customer/MyMachines.aspx">Máy của tôi</a> rồi mở Console của từng
máy để xem thông tin và lệnh mẫu (bản mô phỏng, không thay thế SSH thật).</p></div>

<div class="card"><h3>3. Lưu trữ bền vững NAS</h3>
<p>Dữ liệu trên đĩa máy ảo sẽ mất khi hủy/xóa máy. Hãy lưu dataset, mã nguồn
và kết quả quan trọng vào <strong>NAS</strong> — vùng lưu trữ bền vững tách
khỏi vòng đời máy: trên Windows NAS được gắn sẵn thành ổ <strong>Z:</strong>,
trên Ubuntu gắn tại <code>/mnt/nas</code>. Thuê máy mới vẫn truy cập lại
được dữ liệu trên NAS của bạn. Gói lưu trữ riêng xem tại
<a href="/Default.aspx#bang-gia">Bảng giá</a>.</p></div>

<div class="card"><h3>4. Nạp ví và gia hạn</h3>
<p>Vào <a href="/Customer/Wallet.aspx">Ví</a> để nạp tiền (bản demo là nạp mô
phỏng, có nút nạp nhanh theo mệnh giá) và xem lịch sử giao dịch. Tiền thuê
và gia hạn máy trừ vào ví; hệ thống <strong>không tự động gia hạn</strong>,
bạn cần chủ động gia hạn tại trang <a href="/Customer/MyMachines.aspx">Máy của tôi</a>
trước khi hết hạn để tránh gián đoạn. Hủy máy được hoàn phần thời gian chưa sử dụng vào ví.</p></div>

<div class="card"><h3>5. Snapshot và ứng dụng một chạm</h3>
<p>Trước khi cài đặt lớn hoặc nộp đồ án, tạo
<a href="/Customer/Snapshots.aspx">snapshot</a> để có điểm khôi phục trạng
thái máy (bản demo là mô phỏng siêu dữ liệu). Cần WordPress, JupyterLab,
Ollama, n8n, MySQL hay Redis, vào
<a href="/Customer/Marketplace.aspx">Marketplace</a> chọn máy đang chạy rồi
cài một chạm.</p></div>

<div class="card"><h3>6. Giới thiệu bạn bè</h3>
<p>Vào <a href="/Customer/Referral.aspx">Giới thiệu bạn bè</a> lấy link giới
thiệu của riêng bạn. Bạn bè đăng ký qua link sẽ được ghi nhận vào thống kê
của bạn; bản demo chưa cộng thưởng vào ví thật.</p></div>
</div>

<div class="warn-box"><strong>⚠ Cảnh báo xóa dữ liệu:</strong>
<strong>Hủy/xóa máy là mất dữ liệu trên máy vĩnh viễn</strong> và không khôi
phục được, kể cả khi bạn còn snapshot mô phỏng. Trước khi hủy máy, hãy sao
lưu dữ liệu quan trọng lên NAS hoặc tải về máy cá nhân, kiểm tra lại lần
cuối rồi mới bấm hủy. Máy Ubuntu không phù hợp cho game/render đồ họa
Windows — hãy chọn đúng hệ điều hành khi thuê để tránh thuê nhầm.</div>

<p class="muted">Cần thêm trợ giúp? Xem <a href="/Help.aspx">Câu hỏi thường gặp</a>,
kiểm tra <a href="/Status.aspx">Trạng thái hệ thống</a> hoặc gửi yêu cầu ở
<a href="/Customer/Support.aspx">Hỗ trợ</a>.</p>
</asp:Content>
