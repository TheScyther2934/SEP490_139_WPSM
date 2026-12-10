# [A-19] Quản lý tài khoản (Admin)

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-16 · **Tài liệu:** ngoài SRS (SDS IV ghi "Report 3 defines no user-management use case"); áp dụng các luật SRS "Unique email", "Customer accounts are system-created", "Accounts are never deleted", SDS III.1 "Deactivated users", "Password policy"

## Chức năng này làm gì
Admin mở menu **Tài khoản** để xem mọi tài khoản. Từ đây Admin có thể:
- tạo tài khoản **Manager** hoặc **Admin**;
- sửa họ tên, email, số điện thoại, vai trò;
- **khóa** hoặc **mở khóa** tài khoản;
- **cấp lại mật khẩu**.

Không có nút xóa: theo SRS, tài khoản chỉ bị khóa, dữ liệu liên quan vẫn còn. Tài khoản Customer vẫn chỉ sinh ra khi Manager khởi tạo dự án (M-03). Admin xem, sửa thông tin, khóa và cấp lại mật khẩu được cho Customer.

## Luồng xử lý
```text
React /admin/accounts (pages/admin/Accounts) -> adminService -> /api/wpsm/admin/accounts* (AdminEndpoints, role Admin)
-> UserAccountRepository -> Users, RefreshTokens, EmailOutbox (cùng một SaveChanges)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Application/Persistence/IUserAccountRepository.cs` | Interface + DTO | `OpenProjects` đếm dự án chưa Settled/Closed mà người dùng là khách hoặc Manager |
| `src/Infrastructure/Persistence/Repositories/UserAccountRepository.cs` | Luật nghiệp vụ | Kiểm tra dữ liệu, email trùng, vai trò, khóa, thu hồi token, đưa email vào outbox |
| `src/Infrastructure/Email/EmailTemplates.cs` | `AccountCredentials` | Một mẫu email dùng cho cả tạo mới và cấp lại mật khẩu |
| `src/API/Endpoints/AdminEndpoints.cs` | 5 endpoint dưới `/admin/accounts` | Mật khẩu tạm sinh ở API (giống M-03) rồi hash bằng `IPasswordHasher<User>` |
| `src/API/Endpoints/Requests.cs` | `AccountRequest`, `AccountStatusRequest`, `AccountCredentialResponse` | |
| `src/API/Program.cs` | Đăng ký DI | |
| `src/Client/src/pages/admin/Accounts/` | Màn A-19 | `index.jsx` lắp ghép: bộ lọc, bảng, dialog thêm/sửa, dialog xác nhận, dialog mật khẩu tạm |
| `src/Client/src/routes/paths.js`, `AppRoutes.jsx`, `layouts/AdminLayout.jsx`, `api/endpoints.js`, `services/adminService.js` | Route, menu, gọi API | |

| Endpoint | Ý nghĩa |
|---|---|
| `GET /admin/accounts` | Danh sách tài khoản |
| `POST /admin/accounts` | Tạo Manager/Admin → 201, kèm `temporaryPassword` (chỉ có khi Development và chưa cấu hình SMTP) |
| `PUT /admin/accounts/{id}` | Sửa họ tên, email, số điện thoại, vai trò |
| `POST /admin/accounts/{id}/status` `{active}` | Khóa hoặc mở khóa |
| `POST /admin/accounts/{id}/reset-password` | Cấp lại mật khẩu tạm |

Các đoạn cần hiểu:
- **Vì sao khóa mà không xóa:** luật SRS "Accounts are never deleted". Dữ liệu dự án, CR, thanh toán đều trỏ tới `Users`, nên xóa sẽ làm mất lịch sử.
- **Khóa = `Status='Inactive'` + thu hồi mọi refresh token** (SDS "deactivation revokes all refresh tokens"). Đăng nhập và refresh đã sẵn kiểm tra `Status`. Access token cũ vẫn dùng được tối đa 15 phút, đúng như SDS chấp nhận.
- **Cấp lại mật khẩu** đặt `MustChangePassword = 1`, thu hồi refresh token và gửi email qua outbox trong cùng transaction (L-09). Mật khẩu cũ hết hiệu lực ngay.
- **Các chặn để không làm hỏng dữ liệu đang chạy:**
  - Admin không tự khóa mình, không tự đổi vai trò của mình (tránh hệ thống không còn Admin).
  - Không khóa, cũng không chuyển sang Admin, một Manager còn dự án chưa đóng. Nếu cho làm, các dự án đó sẽ không còn ai phụ trách, vì chưa có chức năng chuyển dự án.
  - Chỉ đổi vai trò giữa Manager và Admin; Customer giữ nguyên vai trò.
- **Hiện mật khẩu tạm trên màn hình** chỉ khi `ShowsPasswordOnScreen` (Development và không có SMTP Host), giống M-03. Production chỉ gửi qua email.

## Quy tắc nghiệp vụ và quyền
- Chỉ role Admin gọi được (`RequireRole("Admin")`); Manager gọi API bị 403, mở URL bị chuyển sang `/403`.
- Họ tên 1–100 ký tự; email hợp lệ, tối đa 100 ký tự, không trùng; số điện thoại không bắt buộc, 9–11 chữ số (khớp `CK_Users_Phone`).
- Thông báo lỗi (tiếng Việt, 400): "Email đã được dùng cho tài khoản khác.", "Bạn không thể tự khóa tài khoản của chính mình.", "Manager đang phụ trách N dự án chưa đóng…", "Admin chỉ tạo được tài khoản Manager hoặc Admin…".

## Cách kiểm tra
`powershell -File tools/e2e/run.ps1`, bộ "React client" (`tools/e2e/react.js`) có các bước sau:
- Qua form thật:
  - mở A-19 từ thanh menu; dòng của chính Admin có nút Khóa bị tắt;
  - kiểm tra trường bắt buộc;
  - tạo Manager, thấy mật khẩu tạm, dòng mới hiện "Chờ đổi mật khẩu", số điện thoại đã chuẩn hóa;
  - tạo lại với email đó thì bị từ chối;
  - sửa tên;
  - khóa, rồi thấy tài khoản không đăng nhập được;
  - mở khóa;
  - cấp lại mật khẩu: mật khẩu cũ hỏng, mật khẩu mới đăng nhập được và bị bắt đổi mật khẩu.
- Qua API:
  - Admin tự khóa mình → 400;
  - tạo Customer → 400;
  - email sai → 400;
  - id không tồn tại → 404;
  - khóa Manager còn dự án mở → 400;
  - Manager gọi API → 403.
- Manager mở `/admin/accounts` → `/403`.

## Hạn chế và việc còn lại
- Chưa có chức năng chuyển dự án sang Manager khác, nên chưa khóa được Manager còn dự án mở.
- Email mời dùng link `/login` của React; chưa kiểm tra gửi qua SMTP thật (e2e dùng thư mục pickup).
- SDS không có màn A-19; mã A-19 do nhóm tự đặt, cần bổ sung vào tài liệu thiết kế nếu giữ chức năng.
