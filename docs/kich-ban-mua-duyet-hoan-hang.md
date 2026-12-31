# Kịch bản & Quy trình Mua hàng — Duyệt đơn — Hoàn hàng/Hoàn tiền

Hệ thống **CloudCampus-ASPX** hỗ trợ đầy đủ quy trình thương mại điện tử hạ tầng cloud cho cả **Người mua (`Customer` / `Technician` / `Admin`)** và **Người duyệt (`Technician` / `Admin`)**.

---

## 1. Sơ đồ trạng thái nghiệp vụ

```mermaid
stateDiagram-v2
    [*] --> PendingApproval: Đặt hàng & Thanh toán (Wallet / BankTransfer / VNPaySim)
    PendingApproval --> Approved: Người duyệt Duyệt & Cấp máy
    PendingApproval --> Rejected: Người duyệt Từ chối (Hoàn ví nếu Wallet)
    PendingApproval --> Cancelled: Người mua tự Hủy (Hoàn ví nếu Wallet)
    Approved --> RefundRequested: Người mua gửi yêu cầu hoàn tiền
    RefundRequested --> Refunded: Người duyệt Duyệt hoàn tiền (Hủy VM + Hoàn tỷ lệ)
    RefundRequested --> Approved: Người duyệt Từ chối hoàn (Giữ nguyên VM)
```

## 2. Kịch bản Người mua (`Customer`, `Technician`, `Admin` đều mua được)

| Mã KB | Kịch bản | Các bước | Kết quả mong đợi |
| :--- | :--- | :--- | :--- |
| **BUY-01** | Mua & thanh toán bằng **Ví CloudCampus** | Chọn gói → Thêm vào giỏ → `Checkout.aspx` → chọn *Ví CloudCampus* → Xác nhận | Tạo đơn `PendingApproval`, **tạm giữ (trừ) tiền ví** qua `Transactions(Type='OrderHold')`, xóa giỏ hàng. |
| **BUY-02** | Mua & thanh toán bằng **Chuyển khoản / VietQR** | Giỏ hàng → `Checkout.aspx` → chọn *Chuyển khoản / VietQR* → nhập mã đối soát (`PaymentRef`) → Gửi đơn | Tạo đơn `PendingApproval`, **không trừ ví**, lưu mã đối soát chờ người duyệt xác minh. |
| **BUY-03** | Mua & thanh toán bằng **VNPay (Mô phỏng)** | Giỏ hàng → `Checkout.aspx` → chọn *VNPay* → Xác nhận mô phỏng | Tự sinh mã `VNP-...`, ghi nhận `PaidAt`, tạo đơn `PendingApproval`. |
| **BUY-04** | Người bán (`Technician` / `Admin`) tự mua hàng | Đăng nhập `tech`/`admin` → *Mua gói dịch vụ* → *Ví của tôi* → *Giỏ hàng* → *Checkout* | Được phép nạp ví cá nhân, tạo đơn, thanh toán và quản lý máy ảo riêng của mình. |
| **BUY-05** | Ví không đủ tiền | Chọn *Ví CloudCampus* khi số dư < tổng tiền | Báo lỗi rõ số tiền thiếu, rollback không tạo đơn, không mất giỏ hàng. |
| **BUY-06** | Chống bấm đúp / F5 khi đặt hàng | Bấm gửi đơn 2 lần liên tiếp | `Orders.IdempotencyKey` chặn đơn thứ 2, không trừ ví 2 lần. |
| **BUY-07** | Áp dụng Coupon / Sale / Giảm kỳ | Áp mã `SINHVIEN20` ở Checkout | Áp `MAX(Giảm kỳ, Coupon)` (không cộng dồn vượt 90% / tạo đơn 0 đ). |
| **BUY-08** | Tự hủy đơn khi đang `PendingApproval` | Vào `Customer/Orders.aspx` → bấm *Hủy đơn* | Đơn chuyển `Cancelled`; nếu thanh toán bằng *Ví* sẽ **tự động hoàn lại tiền tạm giữ**. |
| **BUY-09** | Gửi yêu cầu hoàn hàng / hoàn tiền | Vào `Customer/Orders.aspx` → chọn VM đã duyệt → nhập lý do → *Gửi yêu cầu* | Tạo `RefundRequests(Status='Pending')` kèm ước tính hoàn theo tỷ lệ thời gian chưa dùng. |
| **BUY-10** | Gửi trùng yêu cầu hoàn tiền cho 1 VM | Cố gửi yêu cầu thứ 2 khi VM đang có yêu cầu `Pending` | Bị chặn bởi cả kiểm tra logic lẫn unique filtered index `UX_RefundRequests_Pending_Vm`. |

## 3. Kịch bản Người duyệt (`Technician` / `Admin`)

| Mã KB | Kịch bản | Các bước | Kết quả mong đợi |
| :--- | :--- | :--- | :--- |
| **APP-01** | Duyệt đơn hợp lệ & cấp phát VM | `Tech/Orders.aspx` → Tab *Đơn chờ duyệt* → nhập ghi chú → *Duyệt & Cấp máy* | Transaction nguyên tử: kiểm tra Node, cấp VM + IP CSPRNG duy nhất, tạo `Invoices(Status='Paid')`, trừ lượt Coupon, đổi đơn sang `Approved`. |
| **APP-02** | Từ chối đơn (bắt buộc nhập lý do) | Nhập lý do từ chối → *Từ chối* | Đơn chuyển `Rejected`; nếu đơn *Ví* tự động hoàn tiền tạm giữ về ví người mua; nếu không nhập lý do sẽ báo lỗi. |
| **APP-03** | **Phân tách nhiệm vụ (SoD)** | `Technician` tự mua đơn rồi vào `Tech/Orders.aspx` tự duyệt | Bị chặn! Kỹ thuật viên không được tự duyệt đơn / hoàn tiền của chính mình (cần Kỹ thuật viên khác hoặc `Admin` duyệt). |
| **APP-04** | Duyệt đơn khi Node hết tài nguyên / gói ngừng bán | Duyệt đơn nhưng Node đã đầy | Rollback toàn bộ, đơn giữ nguyên `PendingApproval` và hiện thông báo rõ ràng. |
| **APP-05** | Duyệt yêu cầu hoàn hàng / hoàn tiền | Tab *Yêu cầu hoàn tiền* → *Duyệt hoàn tiền* | Gọi `ProvisioningService.CancelMachine` hủy VM, trả tài nguyên Node, hoàn đúng tỷ lệ thời gian chưa dùng vào ví người mua, cập nhật `OrderItems='Refunded'` và `RefundRequests='Approved'`. |
| **APP-06** | Từ chối yêu cầu hoàn tiền | Tab *Yêu cầu hoàn tiền* → nhập lý do → *Từ chối* | Yêu cầu chuyển `Rejected`, máy ảo **vẫn tiếp tục hoạt động**, `OrderItems` quay về `Provisioned`. |
| **APP-07** | Hoàn tiền trực tiếp từ hóa đơn (legacy) | Tab *Hóa đơn trực tiếp* → *Trả hàng / Hoàn tiền* | Giữ nguyên tương thích ngược, xác thực `InvoiceStatus='Paid'` phía server và chống hoàn trùng. |
