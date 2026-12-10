# [SUPER-ADMIN] Super Admin, Kế toán và tài khoản nhận tiền

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Trung bình |
| Trạng thái | ✅ Xong, đã lên database chính |
| Tiến độ | 100% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-03 01:50 / 2026-12-03 02:15 |
| Thời gian thực tế | khoảng 0.4 giờ, lấy từ nhật ký |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS chỉ có Admin quản lý tài khoản (A-19); thiết kế Super Admin/Kế toán chốt với người dùng ngày 2026-12-03
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 284/284 (6 ca mới), e2e `super-admin.js` 39/39
- [x] Chạy với phụ thuộc thật: `wpsm_verify` (PostgreSQL), API Development, React build, Chrome; đã xóa database
- [x] Có file giải thích: [super-admin.md](../explain/super-admin.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-03 01:50 | Bắt đầu bước 1 của kế hoạch thanh toán | Rà các chỗ kiểm tra vai trò: hàng chục `RequireRole("Admin")` và `FindFirstValue(ClaimTypes.Role)` |
| 2026-12-03 01:55 | Chọn cờ `IsSuperAdmin` + role claim thứ hai thay vì vai trò mới; Domain, use case, token, endpoint, bootstrap | Build 0 lỗi |
| 2026-12-03 02:00 | Tài khoản nhận tiền (`SetPaymentAccount`, nhật ký, email), nhật ký thanh toán (đọc) | Email dùng loại `PaymentRequest` vì `CK_EmailOutbox_Kind` (L-30) |
| 2026-12-03 02:02 | Migration `SuperAdminFlag`; unit test | 284/284 |
| 2026-12-03 02:05 | React: nhãn Kế toán/Super Admin, chặn route, 2 màn mới | `vite build` sạch |
| 2026-12-03 02:08 | E2E trên `wpsm_verify` | 4 lỗi: đọc menu trước khi hiển thị; ảnh chụp cho thấy 15 nút chồng chữ (I-033) → gom menu theo nhóm |
| 2026-12-03 02:11 | Chạy lại e2e và các bộ liên quan | 39/39; admin-dashboard, combos, customer-revenue, price-frame-sync, halls đạt; react.js sửa theo menu mới |
| 2026-12-03 02:12 | Xóa `wpsm_verify` | Xong |
| 2026-12-03 02:21 | Người dùng yêu cầu: áp `SuperAdminFlag` lên database chính; tạo tài khoản Super Admin `superadmin@gmail.com` (UserId 125, mật khẩu do người dùng chọn, băm bằng `PasswordHasher<User>` như API, kèm một dòng nhật ký hệ thống); khởi động lại API 5128 | Đăng nhập được, `isSuperAdmin: true`; tài khoản, nhật ký hệ thống, tài khoản nhận tiền, nhật ký thanh toán, dashboard đều 200 |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Biểu diễn Super Admin | Vai trò mới `SuperAdmin` trong `Users.Role` / cờ trên tài khoản Admin | Cờ: mọi kiểm tra `"Admin"` cũ giữ nguyên, Super Admin tự có mọi quyền Admin; chỉ màn riêng kiểm tra thêm |
| Kiểm tra quyền ở API | Truy vấn database mỗi request / claim trong JWT | Claim `sa` thành role claim thứ hai; thu quyền thì đăng xuất mọi thiết bị nên không còn token cũ |
| Super Admin đầu tiên | Seed mật khẩu trong code / migration theo email / nâng quyền theo `.env` lúc khởi động | `.env` lúc khởi động, chỉ khi chưa có ai: không ghi mật khẩu vào code, không tạo thêm Super Admin ngầm |
| Đổi tài khoản nhận tiền | Sửa dòng đang có / thêm dòng mới, giữ dòng cũ | Thêm dòng mới, giữ lịch sử; gõ lại số để xác nhận; ghi nhật ký và gửi email |
| Menu quá dài | Thu nhỏ chữ / bỏ bớt mục / nhóm thả xuống | Nhóm thả xuống (Giám sát, Thanh toán, Hệ thống), nút không co |

## Vấn đề gặp phải
- [I-033](../issues/ISSUE_TRACKER.md): thanh menu Admin chồng chữ khi có 15 mục, phát hiện nhờ chụp màn hình lúc chạy e2e.
- Lỗi thao tác lặp lại: `$$` trong chuỗi thay thế của `String.replace` (script node) bị đổi thành `$`, làm `$$eval` thành `$eval` trong e2e. Đã sửa bằng `sed` theo số dòng. Lần sau dùng `split/join` khi thay chuỗi có `$`.
- Bash làm hỏng lệnh có dấu nháy đơn trong chú thích tiếng Anh (`account's`); chuyển sang dùng công cụ Edit.

## Kết quả kiểm tra
- Unit 284/284. E2E `super-admin.js` 39/39 trên PostgreSQL thật, React build, Chrome.
- Chạy lại `admin-dashboard`, `combos`, `customer-revenue`, `price-frame-sync`, `halls` đạt. `react.js`: phần Admin và A-19 đạt; còn 2 lỗi A-06 có từ trước (bộ test viết theo luồng cũ).
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26).

## Việc còn lại
- Nên đổi mật khẩu của `superadmin@gmail.com` sau lần đăng nhập đầu (mật khẩu đã được gửi qua chat).
- Bước tiếp theo: kế toán lập hợp đồng và phiếu cọc.
