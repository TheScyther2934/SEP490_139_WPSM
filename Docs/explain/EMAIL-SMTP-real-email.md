# [EMAIL-SMTP] Gửi email thật qua SMTP (Brevo)

**Trạng thái:** ✅ Xong code · **Ngày:** 2026-11-16 · **Tài liệu:** SDS API-03 (send), API-04 (delivery webhook), JOB-07, outbox pattern

## Chức năng này làm gì
Mọi email của hệ thống được gửi thật tới địa chỉ người nhận qua SMTP relay của Brevo. Danh sách email:
- thông tin đăng nhập (M-03, gửi lại, A-19);
- chốt baseline;
- nhắc việc;
- yêu cầu thanh toán;
- cảnh báo quá hạn.

Khi chưa cấu hình SMTP, môi trường Development vẫn ghi email ra file `.eml` trong `src/API/App_Data/mail` như trước.

## Luồng xử lý
```text
Nghiệp vụ (M-03, A-19, job...) -> IEmailOutbox.Enqueue (cùng transaction) -> bảng EmailOutbox (Queued)
-> JOB-07 EmailDispatchJob (Hangfire, mỗi phút) -> SmtpEmailSender -> smtp-relay.brevo.com:587 (STARTTLS) -> hộp thư người nhận
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Infrastructure/Email/SmtpEmailSender.cs` | API-03, dùng **MailKit 4.18.2** | Có `Smtp:Host` thì gửi SMTP thật: STARTTLS ở cổng 587, SSL ngay từ đầu ở cổng 465, đăng nhập bằng `Smtp:User`/`Smtp:Password`. Không có thì ghi file `.eml` vào thư mục pickup. Bỏ `System.Net.Mail.SmtpClient` vì nó không gửi lệnh AUTH tới Brevo (lỗi `5.7.0 Please authenticate first`) và Microsoft không khuyến nghị dùng cho code mới. Không dùng MailKit 4.8.0 vì có lỗ hổng GHSA-9j88-vvj5-vhgr |
| `src/Infrastructure/Jobs/EmailDispatchJob.cs` | JOB-07 | Gửi tối đa 3 lần, cách 5 phút; quá hạn thì `Failed`; sau khi gửi xong hoặc thất bại hẳn thì xóa nội dung email (vì có mật khẩu tạm) |
| `src/API/Program.cs` | Cấu hình `EmailOptions` | `From` lấy `Smtp:From` (với Brevo phải là sender đã xác minh), thiếu thì mới dùng `Smtp:User`; `PublicBaseUrl` mặc định `http://localhost:5128` |
| `src/Infrastructure/Email/EmailTemplates.cs` | Nội dung email | Link trỏ trang React: `/login`, `/customer/contract`, `/customer/roadmap` |
| `src/API/Endpoints/ProjectEndpoints.cs` | M-03 | Chỉ trả `temporaryPassword` khi `ShowsPasswordOnScreen` (Development và không có SMTP); có SMTP thì mật khẩu chỉ nằm trong email |
| `src/Infrastructure/Persistence/ProjectReadModel.cs` | Trạng thái email tài khoản ở M-04 | Đọc từ `EmailOutbox` (`Queued` hiển thị là "Đang chờ gửi") |
| Đã xóa `src/API/CredentialEmailDispatcher.cs`, `CredentialEmailSender.cs` | Đường gửi cũ | Đọc cấu hình riêng `Wpsm:Email:*`, gửi email mật khẩu lần thứ hai nếu cấu hình cả hai. Bảng `EmailDeliveries` vẫn giữ trong schema (không DROP dữ liệu) nhưng không còn được ghi |

**Log cấu hình lúc khởi động.** `Program.cs` ghi một dòng `Email: SMTP host:port SSL user password=set from=...` (hoặc thư mục pickup khi chưa có SMTP). Không ghi giá trị password; dùng để kiểm tra nhanh API đã đọc đúng User Secrets chưa.

**Vì sao chỉ giữ outbox.** SDS chọn outbox pattern: email được lưu trong cùng transaction với thay đổi nghiệp vụ, nên không có chuyện tạo dự án thất bại mà email vẫn gửi đi, hay ngược lại. Đường cũ ghi `EmailDeliveries` sau khi đã lưu outbox, dùng hai bộ cấu hình khác nhau, và không có trong SDS.

## Cấu hình Brevo SMTP relay (mỗi máy tự đặt, không commit)
Nhóm dùng **Brevo** (gói miễn phí 300 email/ngày). Code không phụ thuộc nhà cung cấp; Gmail App Password hay SMTP khác chỉ cần đổi các giá trị bên dưới.
1. Tạo tài khoản tại <https://www.brevo.com>.
2. **Senders, Domains & Dedicated IPs → Senders → Add a sender**: thêm email người gửi (ví dụ email nhóm) và bấm link xác minh Brevo gửi tới email đó.
3. **SMTP & API → tab SMTP**: ghi lại **Login** (dạng `xxxxxx@smtp-brevo.com`) và bấm **Generate a new SMTP key**.
4. Đặt User Secrets cho API:
```powershell
cd src/API
dotnet user-secrets set "Smtp:Host" "smtp-relay.brevo.com"
dotnet user-secrets set "Smtp:Port" "587"
dotnet user-secrets set "Smtp:EnableSsl" "true"
dotnet user-secrets set "Smtp:User" "<login>@smtp-brevo.com"
dotnet user-secrets set "Smtp:Password" "<smtp-key>"
dotnet user-secrets set "Smtp:From" "WPSM <email-da-xac-minh@domain>"
dotnet user-secrets set "Wpsm:PublicBaseUrl" "http://localhost:5128"
```
5. Khởi động lại API.
- `Smtp:From` bắt buộc với Brevo và phải là sender đã xác minh; nếu không, Brevo từ chối email.
- Theo dõi: bảng `EmailOutbox` (`Status`, `LastError`) và Brevo → **Transactional → Logs**.

## Quy tắc nghiệp vụ và quyền
- Mật khẩu tạm chỉ hiện trên màn hình khi chạy Development và chưa có SMTP. Production và mọi máy đã cấu hình SMTP chỉ gửi qua email.
- Email gửi lỗi được thử lại 3 lần, cách 5 phút (SDS JOB-07).

## Cách kiểm tra
**Test không bao giờ gửi email thật.** API của e2e chạy Development nên nạp cả User Secrets của máy; `run.ps1` ghi đè `Smtp__Host/User/Password` bằng khoảng trắng và `Smtp__From` giả cho mọi API test (I-021, L-22).

Đã gửi thật thành công qua Brevo ngày 2026-11-16 (email thử EmailId 23).

`tools/e2e/run.ps1`, bộ "SMTP configured" (API 5302 với `Smtp:Host` trỏ tới cổng không mở) kiểm tra:
- M-03 không trả mật khẩu;
- `emailStatus = Pending`;
- có đúng một email `Credentials` trong outbox, link `/login`, không còn `/G01`;
- không có dòng nào trong `EmailDeliveries`.

## Hạn chế và việc còn lại
- E2e không gửi tới Brevo thật (không có SMTP key trong test). Gửi thật phải thử tay sau khi người dùng đặt User Secrets.
- Gói miễn phí Brevo giới hạn 300 email/ngày; sender chưa xác thực domain (SPF/DKIM) dễ vào Spam.
- API-04 (webhook trạng thái giao) chưa nối với Brevo: Brevo webhook không gửi chữ ký HMAC như endpoint hiện có mong đợi; trạng thái dừng ở `Sent`.
