# [EMAIL-SMTP] Gửi email thật qua SMTP (Brevo relay)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude thực hiện) |
| Iteration / Độ khó | Ngoài WBS / Trung bình |
| Trạng thái | ⚠️ Xong code, chờ người dùng đặt SMTP key Brevo để thử gửi thật |
| Tiến độ | 80% |
| Ước lượng WBS | - |
| Bắt đầu / Kết thúc | 2026-11-16 22:50 / 2026-11-16 23:06 |
| Thời gian thực tế | khoảng 0,3 giờ (22:50–23:06) |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SDS API-03, API-04, JOB-07, outbox pattern (SDS "email row is stored in the same transaction ... JOB-07 sends with 3 retries")
- [x] Code xong, build 0 lỗi (WPSM.sln)
- [x] Test tự động đạt: bộ SMTP 4/4 (trước đây luôn lỗi), React đạt
- [x] Chạy với phụ thuộc thật: email thử gửi qua Brevo thành công (EmailId 23, Sent 23:28 giờ VN)
- [x] Có file giải thích: [EMAIL-SMTP-real-email.md](../explain/EMAIL-SMTP-real-email.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 22:50 | Đọc SmtpEmailSender, EmailDispatchJob, CredentialEmailDispatcher, ProjectEndpoints | Hai đường gửi song song; M-03 lộ mật khẩu khi có SMTP; link email trỏ Razor |
| 22:52 | Người dùng chọn Gmail + App Password; sửa cả 3 vấn đề, không cần nút gửi thử | |
| 22:54 | Bỏ CredentialEmailDispatcher/Sender; M-03 chỉ trả mật khẩu khi Development không SMTP; read model đọc trạng thái từ outbox; link email /login, /customer/...; From mặc định = Smtp:User; PublicBaseUrl mặc định 5128; mở rộng smtp.js | Build WPSM.sln 0 lỗi; đang chạy e2e |
| 23:01 | e2e lần 1 | SMTP 4/4 đạt (trước đây bộ này luôn lỗi); React lỗi timeout ở một page.goto, không có FAIL; chạy lại để xác nhận |
| 23:06 | Người dùng đổi sang Brevo, chọn SMTP relay (không viết sender HTTP API) | Không đổi code gửi; sửa comment `From` trong Program.cs; tài liệu cấu hình chuyển sang Brevo |
| 23:06 | e2e lần 2 | SMTP đạt, React đạt; operations lỗi 1 kiểm tra ảnh ngày cưới ("task Done with one photo"), đạt ở 5 lần trước với cùng code; 4 bộ cũ (integration, C-09, M-05 Razor) và operations ngoài phạm vi email |
| 23:08 | Người dùng yêu cầu test gửi thật | Chưa có User Secrets Smtp:*; kết nối tới smtp-relay.brevo.com:587 thành công (banner 220 ESMTP Service Ready); chờ người dùng đặt SMTP key |
| 23:18 | Người dùng đặt User Secrets Brevo | Sửa `Smtp:From` thiếu `< >` thành `WPSM <ng.luongchien356@gmail.com>`; build và chạy lại API; đưa email thử EmailId 23 vào outbox WPSM_DB (localhost), chờ JOB-07 |
| 23:22 | Email 23 lỗi `5.7.0 Please authenticate first` ở lệnh MAIL FROM | Brevo quảng bá `AUTH PLAIN LOGIN CRAM-MD5` sau STARTTLS (TLS 1.3); thêm log cấu hình lúc khởi động (không ghi password): host, port, SSL, user, password đều có. `System.Net.Mail.SmtpClient` không gửi AUTH. Đề xuất chuyển sang MailKit; việc thêm package bị chặn, chờ người dùng đồng ý |
| 23:24 | Người dùng đồng ý thêm MailKit | Thêm MailKit (4.8.0 có lỗ hổng GHSA-9j88-vvj5-vhgr, vá từ 4.16.0, chọn 4.18.2 phát hành 23/10/2026); viết lại SmtpEmailSender (STARTTLS 587 / SSL 465, AUTH, ghi .eml khi không có Host); build 0 lỗi 0 cảnh báo; chạy lại API, đưa lại email 23 vào hàng đợi |
| 23:25 | Email 23 qua MailKit | MailKit có gửi AUTH, Brevo trả `535 5.7.8 Authentication failed`: sai SMTP key (Smtp:Password dài 89 ký tự, khớp độ dài API key `xkeysib-`; SMTP key `xsmtpsib-` dài 90). Chờ người dùng đặt lại; chạy e2e cho sender mới |
| 23:29 | Người dùng đặt lại SMTP key; chạy lại API, đưa lại email 23 | **Email thật gửi thành công qua Brevo**: Sent lúc 16:28 UTC (23:28 giờ VN), Message-ID 5bbf19fa…@wpsm. e2e cùng lúc lộ I-021: API test nạp User Secrets Brevo (ẩn mật khẩu tạm, có thể gửi email thật tới @example.com). Sửa run.ps1 ghi đè Smtp:*; ghi I-021, L-22; chạy lại e2e |
| 23:32 | Người dùng báo resend không thấy email | Outbox: EmailId 24 (tuSB2@yopmail.com) gửi qua Brevo 23:31:04 giờ VN, khoảng 1 phút sau khi bấm (JOB-07 chạy mỗi phút); EmailId 20–22 gửi khi API chưa có cấu hình Brevo nên chỉ ghi .eml. Hướng dẫn người dùng xem Brevo Logs (yopmail có thể bị chặn) |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Hai đường gửi email mật khẩu | Giữ cả hai; gộp cấu hình; bỏ đường cũ | Bỏ đường cũ: SDS chỉ có outbox + JOB-07, tránh khách nhận 2 email |
| Nhà cung cấp | Gmail App Password; Brevo SMTP relay; Brevo HTTP API | Brevo SMTP relay (người dùng chọn, đổi từ Gmail): dùng lại SmtpEmailSender, không thêm code; `Smtp:From` phải là sender đã xác minh |
| Bảng EmailDeliveries cũ | DROP; giữ | Giữ trong schema, không ghi nữa (rule database: không DROP dữ liệu) |
| Lưu App Password | appsettings; User Secrets | User Secrets (rule backend) |
| Thư viện SMTP | System.Net.Mail.SmtpClient; MailKit | MailKit 4.18.2: SmtpClient không gửi AUTH với Brevo, Microsoft khuyến nghị MailKit; bản 4.8.0 có lỗ hổng STARTTLS nên chọn bản đã vá |

## Vấn đề gặp phải
- [I-021](../issues/ISSUE_TRACKER.md): API của e2e nạp User Secrets Brevo của máy (bài học L-22).
- Gửi thật qua Brevo lỗi `5.7.0 Please authenticate first`: `System.Net.Mail.SmtpClient` không đăng nhập dù cấu hình đủ (đã xác minh bằng log khởi động và EHLO của Brevo). Hướng sửa: MailKit (Microsoft khuyến nghị thay SmtpClient). Chờ người dùng đồng ý thêm package.
Không có lỗi mới cần ghi tracker. Hai lần e2e có một kiểm tra chập chờn khác nhau mỗi lần (React timeout ở page.goto; operations ảnh ngày cưới), không liên quan email.

## Kết quả kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi, 0 cảnh báo.
- e2e bộ SMTP (API có Smtp:Host): M-03 không trả mật khẩu, emailStatus = Pending, đúng 1 email Credentials trong outbox có link /login (không còn /G01), không ghi EmailDeliveries.
- Bộ React, Admin, G-01 form, seeder restart đạt. Lỗi có từ trước: integration, C-09, M-05 Razor.
- Chưa thử gửi qua Brevo thật.

## Việc còn lại
- Người dùng tạo tài khoản Brevo, xác minh sender, đặt User Secrets (xem file explain), rồi thử gửi thật bằng A-19 hoặc M-03.
- Nối API-04 với webhook Brevo nếu cần trạng thái Delivered/Bounced.
