# [SUPER-ADMIN] Super Admin, Kế toán và tài khoản nhận tiền

**Trạng thái:** ✅ Xong (bước 1 của luồng thanh toán mới) · **Ngày:** 2026-12-03 · **Tài liệu:** ngoài SRS. SRS chỉ có Admin quản lý tài khoản (A-19); thiết kế này chốt với người dùng ngày 2026-12-03. Liên quan GBR-12 (quyền theo vai trò), L-19, L-24, L-27, L-30.

## Chức năng này làm gì
- **Super Admin** là tài khoản Admin có thêm quyền:
  - quản lý tài khoản (A-19);
  - xem nhật ký hệ thống (audit log);
  - đổi tài khoản ngân hàng nhận tiền.

  Ngoài ra Super Admin làm được mọi việc của Admin.
- **Admin hiển thị là "Kế toán"**. Kế toán không còn vào được màn tài khoản và nhật ký hệ thống. Kế toán xem được nhật ký thanh toán và tài khoản nhận tiền (chỉ xem).
- **Super Admin đầu tiên:** khi khởi động, nếu chưa có Super Admin nào đang hoạt động, API nâng quyền cho tài khoản Admin có email ghi trong `Wpsm__SuperAdminEmail` (file `.env`). Đã có Super Admin rồi thì biến này không còn tác dụng. Các Super Admin sau được cấp ở màn Tài khoản.
- **Không khóa hoặc hạ quyền Super Admin cuối cùng**, và không ai tự đổi quyền Super Admin của chính mình.
- **Đổi vai trò hoặc quyền Super Admin là đăng xuất tài khoản đó trên mọi thiết bị**, để quyền cũ không còn trong phiên đang mở.
- **Tài khoản nhận tiền:**
  - Ngân hàng chọn từ danh sách có sẵn mã BIN của NAPAS, nên mã in vào QR không phải gõ tay.
  - Khi lưu phải gõ lại số tài khoản để xác nhận.
  - Tài khoản cũ được giữ trong lịch sử.
  - Mỗi lần đổi ghi một dòng vào nhật ký thanh toán (giá trị cũ → mới, người làm, IP), và mọi Super Admin nhận email.
- **Nhật ký thanh toán:** màn danh sách có tìm kiếm, lọc theo hoạt động và khoảng ngày, xem chi tiết từng dòng.
- **Menu Admin** gom thành nhóm có menu thả xuống: Giám sát, Thanh toán, Hệ thống (nhóm Hệ thống chỉ Super Admin thấy). Trước đây 15 nút trên một thanh bị chồng chữ (I-033).

## Luồng xử lý
```text
Đăng nhập -> AccountView.IsSuperAdmin -> JWT có claim "sa"="true"
          -> OnTokenValidated thêm role claim thứ hai "SuperAdmin"
          -> RequireRole("Admin") vẫn đúng; RequireRole("SuperAdmin") chỉ đúng với Super Admin
          -> FindFirstValue(ClaimTypes.Role) vẫn là "Admin" ở mọi chỗ cũ (lọc phạm vi dữ liệu)

PUT /admin/payment-account (SuperAdmin) -> SetPaymentAccount -> PaymentAccountPolicy
    -> thôi dùng tài khoản cũ (lưu trước) -> thêm tài khoản mới -> PaymentLogWriter -> PaymentMessages (email)
    -> một transaction
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/User*.cs` | Entity | Cột `IsSuperAdmin`. `SetSuperAdmin` chỉ cho tài khoản Admin; `EditDetails` sang vai trò khác tự bỏ cờ |
| `src/Domain/Rules/AccountPolicy.cs` | Quy tắc | Lựa chọn vai trò trên form: `Manager`, `Admin`, `SuperAdmin`. `ParseStaffRole` tách thành vai trò lưu trong database và cờ. `EnsureCanChangeSuperAdmin`, `EnsureNotLastSuperAdmin` |
| `src/Application/UseCases/Accounts/AccountUseCases.cs` | Use case | Tạo, sửa, khóa tài khoản áp các quy tắc trên. Đổi quyền thì `StageEndSessionsAsync(..., RoleChanged)` |
| `src/Infrastructure/Identity/SuperAdminBootstrap.cs` | Khởi động | Nâng Super Admin đầu tiên. Chạy lại nhiều lần không sao; lỗi thì chỉ ghi log, không làm API dừng (L-19) |
| `src/Infrastructure/Identity/JwtTokenService.cs`, `src/API/Program.cs` | Xác thực | Claim `sa`, rồi thành role claim thứ hai `SuperAdmin` |
| `src/API/Endpoints/AdminEndpoints.cs` | Endpoint | `/admin/accounts*` và `/admin/audit-logs*` chuyển sang nhóm `RequireRole("SuperAdmin")` |
| `src/Domain/Rules/PaymentAccountPolicy.cs` | Quy tắc | Danh sách 20 ngân hàng (BIN), kiểm tra số tài khoản, tên chủ tài khoản đổi sang chữ in hoa không dấu, `Masked` (`MB Bank · ****6789`) |
| `src/Application/UseCases/Payments/PaymentAccountUseCases.cs` | Use case | `IPaymentLog` dùng chung cho mọi bước thanh toán về sau. `SetPaymentAccount` lưu hai lần trong một transaction, vì chỉ được một tài khoản đang dùng (`UQ_PaymentAccounts_Active`) |
| `src/Infrastructure/UseCases/PaymentStores.cs` | Hạ tầng | `PaymentLogWriter` lấy người làm và IP từ `IAuditActor`. Email dùng loại `PaymentRequest`, vì `CK_EmailOutbox_Kind` chỉ cho 4 loại (L-30) |
| `src/API/Endpoints/PaymentAdminEndpoints.cs` | Endpoint | `GET /admin/payment-accounts`, `GET /admin/payment-logs` (Admin); `PUT /admin/payment-account` (SuperAdmin) |
| `src/API/HttpAuditActor.cs`, `AuditSaveChangesInterceptor.cs` | Nhật ký hệ thống | Vai trò ghi vào nhật ký là `SuperAdmin`. Hai bảng `PaymentLog` và `BankTransaction` không ghi vào nhật ký hệ thống, vì đã có nhật ký riêng |
| `src/Client/src/layouts/TopNavShell.jsx`, `AdminLayout.jsx` | Giao diện | Nhóm menu thả xuống; nút không co lại. Mục `superAdmin: true` ẩn với Kế toán |
| `src/Client/src/routes/RequireRole.jsx`, `AppRoutes.jsx` | Giao diện | `<RequireRole superAdmin>` cho `/admin/accounts` và `/admin/audit-logs` |
| `src/Client/src/pages/admin/PaymentAccount/`, `PaymentLogs/` | Màn mới | Tài khoản nhận tiền (form chỉ hiện với Super Admin) và nhật ký thanh toán |
| `src/Client/src/utils/format.js` | Giao diện | `roleLabel`: Admin → "Kế toán", SuperAdmin → "Super Admin". `roleOption(user)` |
| `Migrations/20261202185823_SuperAdminFlag.cs` | Migration | Cột `Users.IsSuperAdmin` và `CK_Users_SuperAdmin` (chỉ Admin được có cờ) |

**Vì sao là cờ trên tài khoản Admin chứ không phải vai trò mới:** code hiện có hàng chục chỗ kiểm tra `"Admin"`, cả trong endpoint lẫn trong phần lọc phạm vi dữ liệu. Super Admin vẫn là Admin, nên mọi chỗ đó giữ nguyên. Chỉ những màn cần Super Admin mới kiểm tra thêm `SuperAdmin`.

## Quy tắc nghiệp vụ và quyền
| Màn / API | Super Admin | Kế toán (Admin) | Quản lý |
|---|---|---|---|
| Tài khoản (A-19), nhật ký hệ thống | ✅ | ❌ 403 | ❌ |
| Tài khoản nhận tiền: xem | ✅ | ✅ | ❌ |
| Tài khoản nhận tiền: đổi | ✅ | ❌ 403 | ❌ |
| Nhật ký thanh toán | ✅ | ✅ | ❌ 403 |
| Các màn Admin còn lại | ✅ | ✅ | ❌ |

## Cách kiểm tra
- Unit `tests/Tests/SuperAdminTests.cs` (6 ca):
  - lựa chọn vai trò và các quy tắc;
  - tạo tài khoản Super Admin;
  - cấp quyền thì đăng xuất mọi thiết bị;
  - không hạ quyền hay khóa được Super Admin cuối cùng;
  - Super Admin đổi sang Quản lý thì mất cờ;
  - Super Admin đầu tiên lấy từ cấu hình, chỉ khi chưa có ai;
  - đổi tài khoản nhận tiền: lịch sử, nhật ký, email, các trường hợp bị từ chối.
- Toàn bộ unit test: 284/284.
- E2E `tools/e2e/super-admin.js` (39 kiểm tra) trên database tạm `wpsm_verify`, bản build React thật, Chrome. Gồm:
  - quyền của Kế toán và Quản lý (403);
  - Super Admin không tự hạ quyền hay tự khóa được;
  - ngân hàng ngoài danh sách bị từ chối;
  - menu theo nhóm và các nút không chồng nhau;
  - nhãn "Super Admin" và "Kế toán";
  - đổi tài khoản bằng form (gõ lại số);
  - nhật ký hiện dòng đổi kèm IP;
  - form tài khoản có lựa chọn Super Admin;
  - Kế toán mở URL tài khoản thì về trang 403;
  - cấp rồi thu lại quyền Super Admin.
- Chạy lại: `admin-dashboard`, `combos`, `customer-revenue`, `price-frame-sync`, `halls` đạt. `react.js` đã sửa theo menu mới: các kiểm tra Admin và A-19 đạt; hai kiểm tra A-06 (màn chính sách) lỗi từ trước, do bộ test này còn viết theo luồng cũ.

## Hạn chế và việc còn lại
- Quyền Super Admin nằm trong JWT. Thu quyền thì đăng xuất ngay; nhưng cấp quyền thì người được cấp phải đăng nhập lại mới có.
- Danh sách ngân hàng viết sẵn trong code: 20 ngân hàng phổ biến. Ngân hàng khác phải thêm vào `PaymentAccountPolicy.Banks`. Mã BIN sẽ được kiểm tra bằng app ngân hàng thật ở bước tạo QR.
- Đối chiếu tài khoản nhận tiền với SePay: xem [sepay-connection.md](sepay-connection.md).
- QR của phiếu dùng ảnh QR của SePay (`qr.sepay.vn/img`, người dùng chốt 2026-12-03), không tự sinh. Tham số `bank` phải là tên ngắn theo SePay (`MBBank`, `LienVietPostBank`…), khác tên đang hiện trong danh sách: bước QR sẽ thêm mã SePay cho từng ngân hàng. SePay ghi Nam A Bank và SHB là chưa hỗ trợ (`banks.json`): sẽ bỏ khỏi danh sách chọn.
- Email báo đổi tài khoản tạm dùng loại `PaymentRequest`. Nếu muốn có loại riêng thì phải sửa `CK_EmailOutbox_Kind` bằng migration.
