# [API-03, API-04, JOB-07] Gửi email

**Trạng thái:** ✅ Code xong; chưa test SMTP thật · **Ngày:** 2026-10-30 · **Tài liệu:** API-03, API-04, JOB-07, UC-19, MSG27, SDS 3.28

## Chức năng này làm gì
Email được lưu vào hàng đợi cùng giao dịch nghiệp vụ. Mỗi phút Hangfire gửi các email đến hạn, lỗi thì thử lại 3 lần cách nhau 5 phút. Nhà cung cấp email báo kết quả qua webhook có chữ ký.

## Luồng xử lý
```text
Nghiệp vụ -> IEmailOutbox.Enqueue -> bảng EmailOutbox (Queued)
Hangfire mỗi phút -> EmailDispatchJob -> SmtpEmailSender -> Sent / thử lại / Failed
Nhà cung cấp -> POST /notifications/email-status -> EmailDeliveryService
Failed credentials -> banner MSG27 ở M-04 -> POST /projects/{id}/resend-credentials
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Infrastructure/Email/EmailOutbox.cs` | Thêm vào hàng đợi | Chỉ `Add`, để lưu cùng giao dịch |
| `src/Infrastructure/Jobs/EmailDispatchJob.cs` | JOB-07 | Tự quản lý thử lại nên `AutomaticRetry` = 0 |
| `src/Infrastructure/Email/SmtpEmailSender.cs` | Gửi SMTP | Dev không có `Smtp:Host` thì ghi `.eml` |
| `src/Infrastructure/Email/EmailDeliveryService.cs` | API-04 | So chữ ký bằng hàm thời gian không đổi |
| `src/API/Program.cs` | Đăng ký Hangfire, webhook, resend | Mật khẩu tạm chỉ hiện khi dev chưa có SMTP |

**Vì sao dùng outbox?** Nếu gửi email trực tiếp mà transaction lỗi, khách nhận email của dự án không tồn tại. Outbox bảo đảm email và dữ liệu cùng thành công hoặc cùng thất bại.

**Vì sao xóa nội dung email credentials?** Mật khẩu tạm không nên nằm lâu trong database, nên nội dung bị xóa ngay khi email xử lý xong.

## Quy tắc nghiệp vụ và quyền
- Gửi 1 lần và thử lại tối đa 3 lần, sau đó `Failed`.
- Webhook xác thực HMAC-SHA256 qua `X-Wpsm-Signature`; chưa đặt `Smtp:WebhookSecret` thì trả 503.
- Chỉ gửi lại credentials khi khách chưa kích hoạt tài khoản.

## Cách kiểm tra
`tools/e2e/integration.js` và `smtp.js`: gửi qua `.eml`, lịch thử lại, bỏ cuộc sau 3 lần, sai chữ ký, gửi lại MSG27, ẩn mật khẩu khi có SMTP.

## Hạn chế và việc còn lại
Chưa test với SMTP thật. Webhook chỉ có tác dụng nếu nhà cung cấp hỗ trợ gọi URL. JOB-01 đến JOB-06 chưa làm.
