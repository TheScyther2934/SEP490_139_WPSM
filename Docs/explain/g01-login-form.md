# [G-01] Đăng nhập qua form

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-02 · **Tài liệu:** G-01, I-013, L-15. Sửa lỗi sau merge, không đổi nghiệp vụ nên không tra thêm SRS/SDS.

## Chức năng này làm gì
Người dùng nhập email và mật khẩu ở `/G01`. Đăng nhập đúng thì được chuyển về trang chính theo role: Admin tới `/A02`, Manager tới `/M02`, Customer tới `/C01`.

## Luồng xử lý
```text
Form #loginForm -> wpsm-api.js (listener submit) -> Web proxy /api/wpsm/auth/login -> API /auth/login -> Users
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `WPSM.Web/wwwroot/js/wpsm-api.js` | Bắt submit, gọi API, chuyển trang | Là file dùng chung: một lỗi cú pháp làm mọi màn hình ngừng chạy |
| `src/API/Program.cs` | `/auth/login`, `/auth/me` | `/auth/login` trả phẳng, `/auth/me` lồng trong `user`; đừng đọc lẫn hai dạng |
| `tools/e2e/login.js` | Test bấm form thật | Các bộ test khác gọi API trực tiếp nên không phát hiện lỗi form |

Hai đoạn bị bỏ khỏi `wpsm-api.js`: mẩu `hydrateTables` cụt phía trên (bản đầy đủ nằm ngay sau `wireProjectFilters`) và đuôi hydrate cũ sau `staleBanner`. `displayValues` trong đuôi đó không được dùng ở đâu, còn liên kết `/M04`, `/M05` đã được gắn `?id=` ở phần hydrate profile.

## Quy tắc nghiệp vụ và quyền
Không đổi. Tài khoản phải `Active` và đúng mật khẩu, nếu không API trả 401.

## Cách kiểm tra
```powershell
node --check WPSM.Web/wwwroot/js/wpsm-api.js
$env:Hangfire__Enabled='false'; powershell -File tools/e2e/run.ps1
```
`login.js` thử Admin và Manager, mỗi role một lần sai mật khẩu và một lần đúng.

## Hạn chế và việc còn lại
- `login.js` chưa thử Customer.
- Sai mật khẩu đang hiện `API trả về 401` vì API không trả `message`.
- Các việc còn lại của bộ e2e nằm trong `docs/report/G-01-login-fix.md`.
