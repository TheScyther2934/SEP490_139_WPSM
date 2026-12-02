# Giải thích code theo chức năng

Mỗi chức năng có một file, viết theo `_TEMPLATE.md`.

| Mã | Chức năng | File |
|---|---|---|
| M-05 | Đặc tả và chốt baseline | [m05-specification-freeze.md](m05-specification-freeze.md) |
| C-02 | Hợp đồng và đặc tả của khách | [c02-customer-baseline.md](c02-customer-baseline.md) |
| C-09 | Phụ lục hợp đồng | [c09-contract-addendum.md](c09-contract-addendum.md) |
| API-01, API-02 | Lưu và tải file | [api01-02-file-service.md](api01-02-file-service.md) |
| API-03, API-04, JOB-07 | Gửi email | [api03-04-job07-email.md](api03-04-job07-email.md) |
| G-01 | Đăng nhập qua form | [g01-login-form.md](g01-login-form.md) |
| A-01, A-09..A-18 | Màn hình Admin | [a-admin-screens.md](a-admin-screens.md) |
| API | Cấu trúc endpoint (`src/API/Endpoints/`) | [api-endpoints-structure.md](api-endpoints-structure.md) |
| FE-ROUTES | Khung route React, layout theo role, các màn đã chuyển từ Razor | [fe-routes-react-client.md](fe-routes-react-client.md) |
| SDS-GAPS | CR, BEO, ngày cưới, thanh toán, đánh giá/khiếu nại, tài nguyên, thông báo, cấu hình Admin, JOB-01..06 | [sds-gaps.md](sds-gaps.md) |
| ADMIN-UI | Giao diện Admin: thanh điều hướng ngang, theme riêng, A-01/A-02/A-03/A-04/A-06 theo mockup | [admin-ui.md](admin-ui.md) |
| SEED-EXTRA | Dữ liệu mẫu bổ sung: phụ phí CR, sảnh, dịch vụ, tài nguyên, 6 dự án mẫu | [seed-extra-data.md](seed-extra-data.md) |
| A-19 | Admin quản lý tài khoản: danh sách, tạo Manager/Admin, sửa, khóa/mở khóa, cấp lại mật khẩu | [A-19-account-management.md](A-19-account-management.md) |
| EMAIL-SMTP | Gửi email thật qua SMTP (Brevo relay): một đường gửi qua outbox, không lộ mật khẩu khi có SMTP, link trỏ React | [EMAIL-SMTP-real-email.md](EMAIL-SMTP-real-email.md) |
| CLEAN-ARCH | Clean Architecture: entity ở Domain, quy tắc ở `Domain/Rules`, use case cho mọi luồng ghi (12 khu vực, trừ JOB-04/05); bảng đã chuyển / chưa chuyển, hành vi đã đổi | [clean-architecture.md](clean-architecture.md) |
| BUG-DISCORD-1125 | Sửa lỗi đợt test 22–24/11: cờ "cần nhà cung cấp", xóa minh chứng, mở lại nhiệm vụ, lịch sử phiếu, PDF bộ phận có nhiệm vụ, quy tắc số điện thoại | [bug-discord-1125.md](bug-discord-1125.md) |
| EVENT-TERMS | Chính sách mới chỉ áp dụng cho hợp đồng ký sau: bảng EventTerms chép chính sách lúc ký, job và màn hình tính mốc theo điều khoản của từng tiệc | [event-terms.md](event-terms.md) |
| REPORT5-IT | Integration test qua API cho Report 5: tài nguyên, ngoại lệ, đánh giá, khiếu nại, phạm vi dữ liệu (30 ca, chạy trên database tạm) | [integration-test-api.md](integration-test-api.md) |
| BUG-HALL-PRICE-1130 | Tiền sảnh tự thành dòng đầu của hợp đồng mới (giá `Halls.BasePrice`), cộng vào giá trị, đặt cọc, tất toán; chặn thêm tay dịch vụ loại Sảnh | [hall-price-contract.md](hall-price-contract.md) |
| A-20 | Quản lý sảnh tiệc (Admin, ngoài SRS): thêm, sửa tên/sức chứa/giá, ca Trưa/Tối giờ chuẩn, ngừng/mở lại sảnh; chặn khi còn sự kiện | [A-20-hall-management.md](A-20-hall-management.md) |
| CATALOG-PRICE-FRAME-1202 | Giá mặc định dịch vụ luôn trong khung giá: thêm dịch vụ tạo khung ±20% từ hôm nay; sửa giá ngoài khung thì nới giá sàn/giá trần (phiên bản từ hôm nay và khung tương lai) sau khi xác nhận; trang Khung giá chặn khung không chứa giá mặc định | [catalog-price-frame-sync.md](catalog-price-frame-sync.md) |
| A-11-CUSTOMER-REVENUE | Doanh thu theo khách hàng ở A-11: gom tiệc có ngày cưới trong khoảng theo khách, đã thu gồm mọi khoản của tiệc, còn phải thu, chi tiết tiệc và khoản thu; dùng chung điều kiện lọc với bảng tháng | [A-11-customer-revenue.md](A-11-customer-revenue.md) |
| HALL-PACKAGES | Gói dịch vụ theo sảnh: bảng ServicePackages/ServicePackageItems, số bàn theo sức chứa (10 khách/bàn), gói gắn sảnh và lấy giá mặc định, chọn gói ở M-03 với chế độ chỉ xem/Chỉnh sửa, Admin sửa 3 gói trong A-20 | [hall-packages.md](hall-packages.md) |
| COMBOS-CATEGORIES | Combo dùng chung thay gói theo sảnh: ngưỡng gợi ý theo sức chứa, tick/bỏ tick ở M-03; bảng ServiceCategories thay danh sách viết cứng, danh mục Sảnh khóa; migration viết tay giữ dữ liệu cũ và nạp dữ liệu mẫu | [combos-categories.md](combos-categories.md) |
