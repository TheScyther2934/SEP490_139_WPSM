# [REPORT5-IT] Integration test qua API (Report 5)

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-27 · **Tài liệu:** UC-10, UC-11, UC-12, UC-27, UC-28, UC-30, UC-38, UC-39, GBR-12, GBR-15, GBR-16, GBR-17, MSG08, MSG25, MSG26

## Chức năng này làm gì
Script `tools/e2e/integration-api.js` kiểm tra endpoint, use case, store và PostgreSQL chạy cùng nhau, không cần trình duyệt. Nó dùng cho mức Integration test của Report 5: mỗi ca in một dòng `PASS|FAIL <mã ca> <tên> <chi tiết>` để chép vào `Report5_Test Report.xlsx`.

## Luồng xử lý
```text
integration-api.js (fetch + JWT) -> API /api/wpsm/* -> use case -> Domain rule -> store -> PostgreSQL (database tạm wpsm_verify)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `tools/e2e/integration-api.js` | 30 ca IT | Đăng nhập lấy token bằng `POST /auth/token` cho Manager, Admin và 3 khách mẫu; gọi API theo đúng thứ tự nghiệp vụ |

- Phần tài nguyên lấy ngày tiệc của `WPSM-DEMO-02` (tiệc đã khóa) rồi đặt khung 10:00–13:00 giờ Việt Nam, để không phụ thuộc ngày chạy.
- Các ca nối tiếp nhau: yêu cầu ngoại lệ ở IT-UC28-02 là yêu cầu Admin duyệt ở IT-UC39; khiếu nại tạo ở IT-UC11-02 được Manager chuyển lên và Admin giải quyết. Vì vậy phải chạy cả file, không chạy lẻ một ca.
- Ba khách mẫu tương ứng ba trạng thái: đã diễn ra chưa tất toán (DEMO-03), đã khóa chưa diễn ra (DEMO-02), đã tất toán (2025-011) để kiểm tra GBR-16 và GBR-17.

## Quy tắc nghiệp vụ và quyền
- GBR-15: cấp phát vượt sức chứa trả 409 kèm MSG08; phần đang chờ Admin không tính vào sức chứa.
- GBR-16: chỉ đánh giá sau tất toán, một lần (MSG26). GBR-17: khiếu nại sau khi tiệc diễn ra, phải có mô tả (MSG25).
- Quyền: endpoint tài nguyên chỉ cho Manager (Admin nhận 403); khách không đọc được khiếu nại của khách khác (404, GBR-12).

## Cách kiểm tra
1. Tạo database tạm `wpsm_verify`, `dotnet ef database update --connection ...`, thêm một tài nguyên Audio số lượng 10 (id 1).
2. Chạy API Development cổng 5300 với `Wpsm__SeedDevelopmentData=true`, `Smtp__Host=" "`, `Cloudinary__CloudName=" "`, `Auth__SignInPermitLimit=1000`.
3. `TEST_PW=... node tools/e2e/integration-api.js` (thêm `CUSTOMER_PW` nếu mật khẩu khách mẫu khác mặc định). Kết quả 27/11/2026: 30/30 đạt. Xóa database tạm sau khi chạy.

## Hạn chế và việc còn lại
- Cần dữ liệu mẫu của seed và tài nguyên Audio id 1; chạy lần hai trên cùng database sẽ thất bại vì đánh giá và quyết định chỉ làm được một lần.
- Chưa gắn vào `run.ps1` (còn dùng SQL Server, lỗi D-06).
