# [SEPAY-WEBHOOK] Webhook SePay và mã QR (bước 3 luồng thanh toán)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | 🔄 Đang làm |
| Tiến độ | 80% |
| Ước lượng WBS | 3 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-03 12:50 / |
| Thời gian thực tế | |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: ngoài SRS; tài liệu SePay (webhook, xác thực HMAC/API Key, gửi lại 8 lần, ảnh QR `qr.sepay.vn`); nghiệp vụ chốt với người dùng ngày 2026-12-03
- [x] Code xong, build 0 lỗi (phần QR, webhook, khớp giao dịch, SignalR phía máy chủ)
- [x] Test tự động đạt: unit 311/311 (10 ca webhook), e2e `webhook.js` 21/21, `deposit-flow.js` 33/33
- [ ] Chạy với phụ thuộc thật: SePay đã gọi được webhook qua ngrok (401 khi chưa có khóa, đúng thiết kế); chưa thấy lần gọi thành công
- [ ] Có file giải thích: [sepay-webhook.md](../explain/sepay-webhook.md) (bản đang làm)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-03 12:50 | Ảnh QR SePay trên phiếu cọc (`PaymentQrPolicy`, `QrUrl`) | Unit 301/301; ảnh tải thử từ qr.sepay.vn đúng VietQR của MB |
| 2026-12-03 12:57 | Webhook: kiểm tra HMAC hoặc API Key, chặn trùng, lưu nguyên văn, khớp theo mã, các trường hợp vấn đề, xác nhận cọc khi tiền đã về chỉ cần ảnh hợp đồng, SignalR, header chuyển tiếp | Build 0 lỗi; unit 301/301 |
| 2026-12-03 (sau 13:00) | Người dùng cấu hình webhook SePay, chạy ngrok; SePay gọi thật giao dịch 3.600đ mã MSKDC00000001U9JW | WPSM trả 401 "chưa cấu hình khóa bí mật webhook" (đúng); nhập khóa qua API Super Admin; chờ SePay gửi lại |
| 2026-12-03 15:16 | Viết tài liệu | Xong bản đầu |
| 2026-12-03 15:25 | SePay gửi lại giao dịch cũ | Bị từ chối "sai chữ ký hoặc quá thời gian"; thêm ghi chẩn đoán (tên header, kiểu xác thực, độ lệch giờ, dạng chữ ký; không ghi khóa); đối chiếu tài liệu SePay: cách kiểm tra đúng chuẩn |
| (15:25–2026-12-03 15:42) | Unit test webhook, script giả lập, `webhook.js`, SignalR phía giao diện, chế độ "chỉ tải ảnh hợp đồng" | E2E phát hiện I-034: xác nhận chuyển khoản lỗi 409 vì `CK_Payment_Paid`; sửa thứ tự lưu; thêm L-31 |
| 2026-12-03 15:42 | Chạy lại | Unit 311/311, `webhook` 21/21, `deposit-flow` 33/33; đã xóa database tạm |

| 2026-12-03 15:57 | Chuyển thật 3.600đ (MoMo, mã MSKDC00000003FKLK) lúc 15:53; đọc ghi chẩn đoán | SePay dùng kiểu API Key (`Authorization: Apikey`), khóa khác khóa đã lưu (tôi đã hiểu nhầm chuỗi khóa người dùng đưa, lưu thiếu phần đầu); không phải lỗi code; nhờ người dùng nhập lại đúng khóa; mã vẫn tách đúng trong nội dung MoMo dài |
| 2026-12-03 16:05 | Đổi khóa webhook trong WPSM theo chuỗi người dùng đưa (giá trị không ghi vào tài liệu) | Chờ SePay gửi lại |
| 2026-12-03 22:38 | Kiểm tra nhật ký | SePay dừng gửi lại sau 15:57 (lỗi 401 chỉ được gửi lại khi bật tùy chọn gửi lại khi server lỗi); khóa mới chưa được thử; nhờ người dùng bấm Gửi lại hoặc chuyển lại |
## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Tiền về nhưng chưa có ảnh hợp đồng | Tạo sự kiện ngay / chờ ảnh | Phiếu chuyển "Đã thanh toán", sự kiện tạo khi Kế toán tải ảnh hợp đồng (người dùng yêu cầu xác nhận cọc phải có ảnh hợp đồng); phiếu không còn hết hạn |
| Khớp khi thiếu, thừa, sai mã | Tự đoán / ghi vấn đề | Chỉ tự xử lý khi đủ tiền đúng mã; còn lại ghi vấn đề kèm giao dịch gốc |
| Xử lý lâu làm SePay gửi lại | Hàng đợi Hangfire / lưu trước rồi khớp ngay | Lưu trước, khớp trong cùng lời gọi nhưng lỗi khớp không làm hỏng phản hồi (Hangfire có thể tắt trong môi trường thử) |
| Kiểu xác thực | Chỉ HMAC / HMAC + API Key | Nhận cả hai, vì người dùng có thể cấu hình kiểu API Key trên SePay |

## Vấn đề gặp phải
- [I-034](../issues/ISSUE_TRACKER.md): xác nhận cọc chuyển khoản trả 409 trên PostgreSQL (`CK_Payment_Paid` cần tệp chứng từ khi lưu lần đầu). Unit InMemory không bắt được, e2e bước 2 chỉ thử tiền mặt. Bài học L-31.
- Webhook thật bị từ chối vì khóa API Key giữa SePay và WPSM khác nhau (ghi chẩn đoán cho thấy kiểu Apikey, không có HMAC). Do tôi hiểu nhầm khóa người dùng đưa, không phải lỗi code.
- Lần gọi thật đầu tiên bị 401 vì WPSM chưa có khóa bí mật webhook. Đây không phải lỗi code; đã hướng dẫn người dùng và nhập khóa.

## Kết quả kiểm tra
- Unit 311/311. E2E `webhook.js` 21/21, `deposit-flow.js` 33/33 (database tạm, PostgreSQL, Chrome).
- Chưa thấy một lần webhook thật từ SePay được chấp nhận.

## Việc còn lại
- Xác nhận với SePay thật (khởi động lại API rồi chuyển 3.600đ vào phiếu MSKDC00000002TAKB).
- Đối soát mỗi giờ; link xem phiếu gửi khách.
