# Giải thích code theo chức năng

Mỗi chức năng có một file, viết theo `_TEMPLATE.md`.

| Mã | Chức năng | File |
|---|---|---|
| SUPPLIER-PAYMENT | Danh mục nhà cung cấp, chi phí trả nhà cung cấp theo dòng dịch vụ, lợi nhuận dự kiến; trang tổng hợp mọi sự kiện (Admin chỉ xem, Kế toán xác nhận chi); sửa lỗi pay-bank thật ("Loại tệp không hợp lệ" + độ dài cột); thêm "Chi phí nhà cung cấp"/"Lợi nhuận dự kiến" vào báo cáo A-11 | [SUPPLIER-PAYMENT.md](SUPPLIER-PAYMENT.md) |
| CATALOG-SUPPLIER-LINK | Gắn nhà cung cấp mặc định cho dịch vụ trong danh mục chuẩn | [CATALOG-SUPPLIER-LINK.md](CATALOG-SUPPLIER-LINK.md) |
| HALLS-ACCOUNTANT-ACCESS | Bỏ cột "Sự kiện sắp tới" ở Quản lý sảnh tiệc; Kế toán xem được Sảnh tiệc (chỉ đọc) | [HALLS-ACCOUNTANT-ACCESS.md](HALLS-ACCOUNTANT-ACCESS.md) |
| ACC-CATALOG-ACCESS | Cho Kế toán xem Catalog/Packages/PriceFrames | [ACC-CATALOG-ACCESS.md](ACC-CATALOG-ACCESS.md) |
| ACC-POLICIES-SUPPLIERS-ACCESS | Kế toán xem được Chính sách (A-06..08), Nhà cung cấp, Loại dịch vụ (A-22), Tài nguyên chỉ đọc; menu/logo Kế toán đồng bộ Admin | [ACC-POLICIES-SUPPLIERS-ACCESS.md](ACC-POLICIES-SUPPLIERS-ACCESS.md) |
| RESOURCE-STATUS | Trạng thái thiết bị/tài nguyên + quản lý CRUD | [RESOURCE-STATUS.md](RESOURCE-STATUS.md) |
| RESOURCE-GRID | Lưới Lịch tài nguyên theo Day/Week/Month (sảnh×ca×ngày, tài nguyên×ngày tô đỏ/vàng) | [RESOURCE-GRID.md](RESOURCE-GRID.md) |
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
| PAYMENT-DATA | Nền dữ liệu thanh toán thật: phiếu đề nghị thanh toán (cọc/tất toán), giao dịch SePay lưu nguyên văn, nhật ký chỉ ghi thêm, vấn đề thanh toán, chứng từ, tài khoản nhận; mã chuyển khoản MSK + DC/TT + 8 số + 4 ký tự kiểm tra | [payment-data-model.md](payment-data-model.md) |
| SUPER-ADMIN | Super Admin = Admin có cờ IsSuperAdmin (quản lý tài khoản, nhật ký hệ thống, tài khoản nhận tiền); Admin hiển thị là Kế toán; Super Admin đầu tiên từ Wpsm__SuperAdminEmail; tài khoản nhận tiền có lịch sử, nhật ký, email; màn nhật ký thanh toán; menu Admin theo nhóm | [super-admin.md](super-admin.md) |
| SEPAY-CONNECTION | Màn Kết nối SePay (Super Admin): token và khóa webhook mã hóa AES-GCM với khóa chủ chung, thử token trước khi lưu; tài khoản nhận tiền phải là tài khoản SePay theo dõi được, tên chủ lấy từ SePay; khung Theo dõi tiền về | [sepay-connection.md](sepay-connection.md) |
| DEPOSIT-FLOW | Kế toán lập hợp đồng (bảng ContractDrafts, chưa tạo sự kiện), phiếu cọc MSKDC giữ sảnh 3 ngày, xác nhận tiền mặt/chuyển khoản kèm ảnh hợp đồng ký rồi mới tạo sự kiện và tài khoản khách; job hết hạn; Quản lý không còn tạo sự kiện mới | [deposit-flow.md](deposit-flow.md) |
| DEPOSIT-OPTIONS | Ba cách đặt cọc: tiền mặt / chuyển khoản tại quầy (giữ sảnh đến hết ngày), về nhà chuyển khoản (ảnh hợp đồng lúc tạo phiếu, tài khoản khách ngay, giữ sảnh theo chính sách `DEPOSIT_TRANSFER_DAYS`, SePay báo tiền thì tự tạo sự kiện); đổi cách có lý do; nhắc trước 24 giờ; màn khách và thẻ Quản lý | [deposit-options.md](deposit-options.md) |
| SEPAY-WEBHOOK | Webhook SePay: kiểm tra HMAC/API Key, chặn trùng, lưu giao dịch nguyên văn, khớp mã MSKDC vào phiếu (đủ tiền thì tự thanh toán, còn lại ghi vấn đề), SignalR đẩy sự kiện, IP thật qua ngrok (đang làm) | [sepay-webhook.md](sepay-webhook.md) |
| ROLES-PAYMENT | Bốn vai trò Admin / Kế toán / Quản lý / Khách (bỏ Super Admin, khu `/accountant`, migration RolesSplit); phiếu tất toán MSKTT: Quản lý báo đã điều hành xong → Kế toán duyệt (gửi QR) hoặc trả lại → SePay khớp hoặc Kế toán thu tiền mặt → Đã tất toán; bỏ JOB-06 và việc Quản lý ghi tiền; vấn đề thanh toán; khách xác nhận điều chỉnh giai đoạn 2; Quản lý nhận sự kiện trong 24 giờ và bàn giao; đối soát SePay mỗi giờ | [roles-and-settlement.md](roles-and-settlement.md) |
| COORD-RULES | Admin cấu hình quy tắc sinh nhiệm vụ điều phối theo danh mục dịch vụ (bảng `CoordinationTaskRules` thay `CoordinationPlan.Rules` viết cứng): tên, sinh theo từng dịch vụ hay chung danh mục, bộ phận, hạn (ngày trước + giờ hoặc phút trước giờ bắt đầu), cần minh chứng không; màn Admin CRUD, danh mục chưa có quy tắc không tự sinh | [coord-rules-admin-config.md](coord-rules-admin-config.md) |
