# I-001: Người đăng nhập sau đè phiên của mọi người

**Phát hiện:** 2026-10-30 · **Xử lý xong:** 2026-10-30 · **Task:** API-02, C-02 · **Mức độ:** Cao · **Trạng thái:** ✅ Đã giải quyết

## Hiện tượng
Manager gọi API lưu đặc tả nhận 403 ngay sau khi một Customer đăng nhập ở trình duyệt khác.

## Nguyên nhân gốc
`WPSM.Web` proxy gọi API bằng client tạo từ `IHttpClientFactory`. Handler mặc định bật cookie và được dùng chung cho mọi người dùng, nên `Set-Cookie` của lần đăng nhập gần nhất được gửi kèm các yêu cầu sau. Mọi trình duyệt có thể chạy dưới phiên của người vừa đăng nhập.

## Giải pháp
Không dựng cơ chế riêng cho từng người mà tắt cookie ở handler, vì proxy đã tự chép header `Cookie` của từng trình duyệt.

## Thay đổi
- `WPSM.Web/Program.cs`: `ConfigurePrimaryHttpMessageHandler` với `UseCookies = false`, `AllowAutoRedirect = false`.

## Kiểm tra
`tools/e2e/integration.js` dùng nhiều browser context cho Manager, Customer, Admin và ẩn danh trong cùng lần chạy.

## Bài học
L-06.
