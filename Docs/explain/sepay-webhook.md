# [SEPAY-WEBHOOK] Webhook SePay: tự nhận tiền chuyển khoản vào phiếu cọc

**Trạng thái:** ✅ Phần webhook, khớp giao dịch và SignalR đã xong và đã test; còn đối soát mỗi giờ và link gửi khách. · **Ngày:** 2026-12-03 · **Tài liệu:** ngoài SRS; luồng thanh toán bước 3. Liên quan [payment-data-model.md](payment-data-model.md), [sepay-connection.md](sepay-connection.md), [deposit-flow.md](deposit-flow.md).

## Chức năng này làm gì
- **Endpoint `POST /api/wpsm/webhooks/sepay`**: SePay gọi vào mỗi khi tài khoản nhận tiền có giao dịch.
  1. **Kiểm tra lời gọi:** chữ ký HMAC-SHA256 (`X-SePay-Signature` = `sha256=` + hex(HMAC(khóa, "{timestamp}.{body gốc}")), `X-SePay-Timestamp` lệch tối đa 5 phút), hoặc kiểu API Key (`Authorization: Apikey {khóa}`). Chưa có khóa, hoặc sai khóa: trả 401 và ghi nhật ký kèm body.
  2. **Chặn trùng:** SePay gửi lại tới 8 lần với cùng `id`. Lần sau chỉ ghi "trùng" rồi trả `{"success": true}`.
  3. **Lưu nguyên văn** vào `BankTransactions` trước khi xử lý, rồi trả `{"success": true}`. Nếu bước khớp lỗi, giao dịch vẫn còn ở trạng thái "Pending" và SePay không gửi lại.
- **Khớp giao dịch vào phiếu (`MatchBankTransaction`):** chỉ tự xử lý trường hợp an toàn.
  - Tiền ra, hoặc tài khoản không phải tài khoản nhận của hệ thống: bỏ qua và ghi nhật ký.
  - Không có mã, có nhiều mã, hoặc mã không có phiếu nào: **vấn đề thanh toán "Tiền chưa khớp"**.
  - Phiếu cọc đang chờ, nhận **đủ tiền**: phiếu chuyển "Đã thanh toán" (ghi đã khớp SePay). **Thừa tiền** thì ghi thêm vấn đề "Thừa tiền" và cờ chờ hoàn.
  - **Thiếu tiền:** vấn đề "Khách chuyển thiếu" (không nhận trả nhiều lần).
  - Phiếu đã thanh toán: vấn đề "Thu trùng". Phiếu đã hủy hoặc hết hạn: vấn đề nghiêm trọng "Tiền vào phiếu đã hủy".
  - Phiếu đã được xác nhận tay trước đó: tiền về đúng số thì chuyển sang "đã khớp SePay"; lệch số thì vấn đề nghiêm trọng "Lệch số tiền".
- **Sau khi SePay xác nhận đủ tiền:** Kế toán chỉ cần **tải ảnh hợp đồng đã ký** là sự kiện được tạo (không phải chọn cách trả). Phiếu không còn bị hủy vì hết hạn giữ sảnh, và hợp đồng không hủy được nữa.
- **SignalR (`/hubs/payments`, chỉ Admin):** mỗi khi phiếu được thanh toán hoặc có vấn đề, máy chủ đẩy sự kiện `paymentChanged` tới các màn của Kế toán. Không gọi API lặp lại từ giao diện.
- **Sau ngrok:** `UseForwardedHeaders` đọc IP thật từ `X-Forwarded-For` và chỉ tin proxy trên chính máy (loopback). Nhờ vậy nhật ký ghi đúng IP của SePay.

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/SepayPolicy.cs` | Quy tắc | `IsValidHmac` (so sánh thời gian cố định, chặn gửi lại sau 5 phút), `IsValidApiKey`, `TransactionDateUtc` (giờ ngân hàng Việt Nam sang UTC) |
| `src/Application/UseCases/Payments/BankWebhookUseCases.cs` | Use case | `ReceiveSepayWebhook` (kiểm tra, chặn trùng, lưu, ghi nhật ký), `MatchBankTransaction` (các trường hợp ở trên), cổng `IPaymentNotifier` |
| `src/Application/UseCases/ContractDrafts/ContractDraftUseCases.cs` | Use case | `ConfirmDeposit` nhận phiếu đã được SePay xác nhận (chỉ cần ảnh hợp đồng); `CancelContractDraft` từ chối khi tiền đã về |
| `src/Infrastructure/UseCases/BankTransactionStore.cs`, `ContractDraftStore.cs` | Hạ tầng | Tài khoản nhận gồm tài khoản đang dùng và tài khoản trên các phiếu 60 ngày gần đây. Job hết hạn bỏ qua phiếu đã nhận tiền |
| `src/API/Endpoints/SepayWebhookEndpoints.cs` | Endpoint | Không cần đăng nhập (chỉ tin chữ ký). Body tối đa 64 KB. Khớp lỗi thì vẫn trả thành công |
| `src/Client/src/hooks/usePaymentEvents.js` | Giao diện | Một kết nối SignalR dùng chung (`@microsoft/signalr`), token lấy lại mỗi lần kết nối; tự kết nối lại và tải lại dữ liệu một lần sau khi kết nối lại. Màn Chi tiết hợp đồng tự đổi trạng thái và hiện thông báo; màn Danh sách tự tải lại. Vite chuyển tiếp `/hubs` (WebSocket) |
| `src/Client/src/pages/admin/ContractDetail/` | Giao diện | SePay đã xác nhận tiền thì nút thành "Tải ảnh hợp đồng & tạo sự kiện"; hộp thoại chỉ hỏi ảnh hợp đồng |
| `tools/sepay/simulate-webhook.js` | Công cụ | Gửi webhook ký HMAC giống SePay (hoặc kiểu API Key) để thử khi không chuyển tiền thật |
| `src/API/Hubs/PaymentHub.cs` | SignalR | Hub và `SignalRPaymentNotifier` (đẩy lỗi thì chỉ ghi log, không làm hỏng thanh toán). Token đi qua query string `access_token`, chỉ cho đường dẫn `/hubs` |

Không cần migration: dùng các bảng `BankTransactions`, `PaymentIssues`, `PaymentLogs` đã tạo ở PAYMENT-DATA.

## Cấu hình phía SePay
- URL: `https://<tên miền ngrok>/api/wpsm/webhooks/sepay`; sự kiện: Có tiền vào; tài khoản: tài khoản nhận tiền; "Bỏ qua nếu không có mã thanh toán": Không.
- Kiểu chứng thực: **HMAC-SHA256** hoặc **API Key**. Khóa nhập cả bên SePay và ở màn Kết nối SePay. Để "Không chứng thực" thì WPSM luôn trả 401.

## Cách kiểm tra
- Unit `tests/Tests/SepayWebhookTests.cs` (10 ca): chữ ký đúng theo SePay (quá 5 phút, khóa khác, body bị sửa đều bị từ chối; API Key); lời gọi bị từ chối được ghi chẩn đoán mà không lộ khóa; đúng tiền thì thanh toán một lần, gửi lại không cộng thêm; thừa tiền thì gắn cờ hoàn; thiếu tiền, không có mã, nhiều mã, mã lạ đều thành vấn đề; phiếu đã thanh toán hoặc đã hủy thành vấn đề; tiền ra hoặc tài khoản khác bị bỏ qua; phiếu đã nhận tiền không hết hạn và không hủy được. Toàn bộ: 311/311.
- E2E `tools/e2e/webhook.js` (21 kiểm tra) trên database tạm, React build, Chrome, gửi bằng script giả lập: 401 khi không ký, sai khóa, quá thời gian; nhật ký chẩn đoán không lộ khóa; QR trên phiếu; đúng tiền gửi 2 lần chỉ tính 1; **màn hình tự đổi sang "SePay đã xác nhận" mà không tải lại trang** (SignalR); phiếu đã nhận tiền không hủy được; hộp thoại chỉ hỏi ảnh hợp đồng rồi tạo sự kiện; thiếu tiền và không có mã thành vấn đề; xác nhận tay chuyển khoản tạo sự kiện rồi SePay đối chiếu. `deposit-flow.js` chạy lại 33/33.
- Webhook thật từ SePay qua ngrok: đến được WPSM, IP thật được ghi (45.57.137.67). Hai lần đầu 401 vì chưa có khóa; lần gửi lại lúc 15:25 bị từ chối "sai chữ ký hoặc quá thời gian" (có thể do gửi lại giao dịch cũ giữ dấu thời gian 13:03, hoặc khóa/kiểu chứng thực bên SePay khác). Đã thêm ghi chẩn đoán để biết chắc ở lần sau.

## Hạn chế và việc còn lại
- Chưa có đối soát mỗi giờ với API SePay (bù webhook bị mất) và link xem phiếu gửi khách (có nút "Tôi đã chuyển khoản").
- Lỗi I-034 (xác nhận chuyển khoản trả 409 trên PostgreSQL) tìm ra trong lúc làm, đã sửa và có bài học L-31.
- Màn danh sách "Vấn đề thanh toán" là bước 4. Tạm thời xem các vấn đề trong Nhật ký thanh toán.
- Tất toán chưa tự khớp: giao dịch mang mã `MSKTT…` sẽ thành vấn đề "chưa tự khớp được".
