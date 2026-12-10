# [FE-ROUTES] Khung route React và các màn đã chuyển từ Razor

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-04 · **Tài liệu:** SDS IV.5 (Route-to-screen mapping), SDS III.1.1 (JWT + refresh token), SRS G-01..G-04, M-01..M-06, M-13, A-01..A-18, C-01..C-03, C-09..C-11, GBR-01, GBR-02, GBR-11, GBR-12, GBR-15, MSG01..MSG07, MSG14, MSG24

## Chức năng này làm gì
Giao diện mới viết bằng React, chạy tại cùng địa chỉ với API. URL đặt theo nghĩa của trang (`/admin/dashboard`, `/manager/projects/WED-2026-014/specification`) thay cho mã màn (`/A01`, `/M05?id=`). Mỗi vai trò có một khu vực riêng, có menu riêng, và bị chặn khi vào khu vực của vai trò khác. Các màn đã có API được chuyển từ Razor sang. Các màn chưa có API thì có sẵn đường dẫn và trang giữ chỗ.

## Luồng xử lý
```text
Trình duyệt -> React (src/Client) -> axiosClient (Bearer access token) -> API /api/wpsm/* -> Repository -> SQL Server
F5:          App -> POST /auth/token/refresh (cookie HttpOnly WPSM.Refresh) -> access token mới trong Redux
401:         axiosClient -> refresh một lần -> gửi lại request; refresh hỏng -> sessionExpired -> /login
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Client/src/routes/paths.js` | Nơi duy nhất chứa URL | Hàm tạo URL tự `encodeURIComponent`; comment ghi mã màn để đối chiếu SRS |
| `src/Client/src/routes/AppRoutes.jsx` | Cây route | Mỗi role một nhánh `RequireRole` + layout; `/profile`, `/notifications` dùng `RoleLayout` |
| `src/Client/src/routes/RequireRole.jsx` | Chặn route | Chưa đăng nhập -> `/login`; mật khẩu tạm -> `/change-password`; sai role -> `/403`. Chỉ là UX, API vẫn kiểm tra quyền |
| `src/Client/src/store/authSlice.js` | Phiên đăng nhập | Access token chỉ ở bộ nhớ; `refreshSession` có `condition` để StrictMode không xoay refresh token hai lần |
| `src/Client/src/store/index.js` | Store | Nối `axiosClient` với store; đăng xuất hoặc hết phiên thì xóa dữ liệu dự án đã tải |
| `src/Client/src/layouts/PortalShell.jsx` | Khung chung | Menu trái, thanh trên, menu tài khoản; dùng cho Admin/Manager/Customer layout |
| `src/Client/src/layouts/ProjectLayout.jsx` | Layout con trong Manager | Đọc `:projectCode` một lần, tải snapshot vào `projectSlice`, vẽ header và thanh tab |
| `src/Client/src/layouts/CustomerLayout.jsx` | Layout Customer | Tải dự án của chính khách một lần (`customerSlice`), URL không có `:projectCode` (GBR-12) |
| `src/Client/src/hooks/useAsync.js` | Tải dữ liệu một màn | Bỏ kết quả cũ khi gọi chồng; `silent` cho polling 30 giây |
| `src/Client/src/pages/<role>/<Trang>/index.jsx` | Màn hình | `index.jsx` lắp các phần trong `components/` |
| `src/Client/src/pages/manager/Specification/rules.js` | Luật M-05 | Kiểm tra khung giá (MSG06), Core Combo, dựng body từ các dòng đang sửa |
| `src/Client/src/pages/manager/CreateProject/validation.js` | Luật M-03 | Trường bắt buộc, SĐT 9–11 số, NRD ≥ tỷ lệ chính sách (MSG14), file ≤ 10 MB |
| `tools/e2e/react.js` | Test Chrome | Bấm form thật trên bản build React do API test phục vụ |

**Vì sao access token không lưu `localStorage`?** SDS III.1.1 yêu cầu JavaScript không đọc được token lâu dài. Access token chỉ nằm trong Redux. Refresh token là cookie HttpOnly, path `/api/wpsm/auth/token`. F5 làm mất access token, nên `App` gọi refresh trước khi vẽ route.

**Vì sao ảnh dùng `imageUrl`?** Thẻ `<img>` không gửi được header Bearer. API trả URL đã ký, có hạn ngắn (`PhotoLinks`). Biên nhận NRD thì tải bằng axios dạng blob, rồi lưu qua link tải, vì `window.open` sau `await` bị chặn như pop-up.

**Vì sao M-03 tách lỗi tải biên nhận?** Tạo dự án và tải biên nhận là hai lần gọi. Nếu biên nhận lỗi, dự án đã tồn tại, nên nút đổi thành "Tải lên biên nhận" và chỉ gửi lại file, không tạo dự án lần hai.

**Vì sao ô tìm kiếm M-02 có state riêng?** Bộ lọc nằm trên query string. React Router cập nhật URL trong một transition, nên nếu ô nhập lấy giá trị thẳng từ URL thì gõ nhanh sẽ mất ký tự (I-017). Ô tìm kiếm giữ chữ đang gõ trong state và đẩy lên URL. Ô chọn (select) và ô ngày không bị lỗi này.

**Vì sao M-05 giữ các dòng trong state?** Các dòng đang sửa là dữ liệu đúng (L-13). Thêm hoặc xóa dòng không làm mất phần chưa lưu. Nút chốt lưu chính các dòng này trước rồi mới gọi freeze, sau đó tải lại snapshot để có lộ trình mới.

## Quy tắc nghiệp vụ và quyền
- Chặn theo role ở client chỉ để điều hướng. API kiểm tra role ở mọi endpoint (GBR-12).
- Đăng nhập lỗi chỉ báo một câu chung (GBR-11). Tài khoản có mật khẩu tạm phải đổi trước khi vào màn khác (G-03).
- Mật khẩu mới: 8–64 ký tự, có chữ và số, khác mật khẩu cũ (SRS 1.2). API hiện chỉ kiểm tra độ dài ≥ 8.
- Đơn giá ngoài khung giá thì không chốt được (GBR-02, MSG06). Thiếu Core Combo thì không chốt được (GBR-15). Tổng đặc tả lệch giá trị hợp đồng chỉ hiển thị, không chặn (UC-20).
- Bộ lọc báo cáo, luồng ảnh và danh sách dự án nằm trên query string.

## Lệch so với tài liệu (đã nêu với người dùng)
| Tài liệu | Code | Lý do |
|---|---|---|
| SDS IV.5: `/customer`, `/manager`, `/admin` là trang chủ | `/customer/overview`, `/manager/dashboard`, `/admin/dashboard`; gốc role chuyển hướng | Người dùng chốt bảng URL theo nghĩa |
| SDS: `/customer/baseline`, `/rate`, `…/cost`, `beo/sheets`, `payments/receipt`, `cr-statistics`, `/admin/exceptions` | `/customer/contract`, `/post-event/ratings`, `cost-impact`, `department-sheets`, `settlement-receipt`, `reports/change-requests`, `exception-requests` | Như trên |
| SRS M-03: biên nhận NRD luôn bắt buộc | Bắt buộc khi chuyển khoản, tùy chọn khi tiền mặt | Giữ theo API hiện tại |
| SRS A-02: sửa, bật/tắt dịch vụ; A-04 lịch sử; A-08 bảng phạt theo khoảng T-day | Chỉ thêm dịch vụ, sửa khung giá, một mốc phạt | API chưa có |

## Cách kiểm tra
`powershell -File tools/e2e/run.ps1`, phần "React client". Suite build React vào API test ở cổng 5300, rồi bấm form thật trên Chrome. Khi chọn option của select MUI, test đợi menu đóng hẳn (`chooseOption`), vì click lúc menu đang đóng sẽ trúng lớp phủ. `run.ps1` đặt `Auth__SignInPermitLimit` vì mọi suite đăng nhập từ cùng một IP. Các mục được kiểm tra:
- Không đăng nhập thì bị chuyển về `/login`; URL lạ thì ra trang 404; form trống báo MSG02; sai mật khẩu báo câu chung.
- Admin: vào `/admin/dashboard`; F5 ở link sâu vẫn giữ phiên và bộ lọc; đổi tab báo cáo vẫn giữ khoảng ngày; A-03 kiểm tra trường bắt buộc; vào URL của Manager thì ra `/403`.
- Manager: vào `/manager/dashboard`; M-03 chặn form trống và NRD thấp (MSG14), tạo dự án thật; M-02 tìm và giữ `q` trên URL; M-04 và M-05 mở theo `:projectCode`, lưu nháp; mã dự án không tồn tại thì báo lỗi; đăng xuất xong F5 không khôi phục được phiên.
- Customer: mật khẩu tạm bị ép đổi; G-03 kiểm tra chữ và số; vào được C-01, C-02, C-09, C-03; trang giữ chỗ vẫn có route; vào URL của Admin thì ra `/403`.
- Không có lỗi JavaScript nào chưa bắt.

## Hạn chế và việc còn lại
- Màn chỉ có trang giữ chỗ vì chưa có API: G-04, M-07..M-12, M-14..M-23, C-05..C-08, C-12..C-16.
- M-01 chưa có "Việc của tôi" và cảnh báo nhiệm vụ quá hạn (cần API task của Manager). M-06 và M-13 chỉ đọc. C-11 mới hiển thị ảnh mới nhất.
- Chưa test bằng e2e: chốt baseline qua React, A-05/A-07/A-08 lưu thật, A-17, A-18, C-04 hoàn thành task, tải biên nhận NRD và phụ lục.
- Bundle 858 KB chưa tách code theo role (Vite cảnh báo).
