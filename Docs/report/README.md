# Báo cáo tiến độ

Bảng tổng và mỗi task một file, viết theo `_TEMPLATE.md`. Nguồn phân công: Report-2_Project_Tracking.xlsx, sheet WBS.

Tiến độ tính theo 5 mốc, mỗi mốc 20%: đối chiếu tài liệu, code, test tự động, chạy với phụ thuộc thật, file giải thích.

Trạng thái: ⏳ Chưa làm · 🔄 Đang làm · ⚠️ Xong code, còn điều kiện · ✅ Xong

| Mã | Task | Trạng thái | Tiến độ | Ước lượng (PD) | Kết thúc | Báo cáo |
|---|---|---|---:|---:|---|---|
| ACC-CATALOG-ACCESS | Cho Kế toán xem Catalog/Packages/PriceFrames | ⚠️ Xong code, chờ test thật | 60% | 1 | | [ACC-CATALOG-ACCESS.md](ACC-CATALOG-ACCESS.md) |
| HALLS-ACCOUNTANT-ACCESS | Bỏ cột "Sự kiện sắp tới"; Kế toán xem được Sảnh tiệc (chỉ đọc) | ⚠️ Xong code, chờ test thật | 80% | 0.5 | 2026-12-10 | [HALLS-ACCOUNTANT-ACCESS.md](HALLS-ACCOUNTANT-ACCESS.md) |
| RESOURCE-STATUS | Trạng thái thiết bị/tài nguyên + quản lý CRUD | ⚠️ Xong code, chờ migration | 60% | 2 | | [RESOURCE-STATUS.md](RESOURCE-STATUS.md) |
| RESOURCE-GRID | Dựng lại lưới Lịch tài nguyên (M-21/M-22) theo SDS | ⚠️ Xong code, chưa test tay | 60% | | 2026-12-10 | [RESOURCE-GRID.md](RESOURCE-GRID.md) |
| ACC-POLICIES-SUPPLIERS-ACCESS | Cho Kế toán xem Policies/Suppliers/Loại dịch vụ/Tài nguyên (chỉ đọc); gọn menu, logo | ⚠️ Xong code, chưa test tay | 80% | | 2026-12-12 | [ACC-POLICIES-SUPPLIERS-ACCESS.md](ACC-POLICIES-SUPPLIERS-ACCESS.md) |
| REPORT3-4-REFRESH | Làm lại Report 3 (SRS)/Report 4 (SDS) + diagram draw.io khớp hệ thống hiện tại; Report 3 dùng ảnh chụp màn hình thật | ⚠️ Xong code, còn điều kiện (Report 3: đã chụp ảnh thật 70/75 màn — 93% — còn 5 màn M-19/M-20/M-22/C-16/C-19 giữ mockup vì không tạo được dữ liệu thật an toàn; đã rà hết 42/42 dòng Permission Matrix + GBR-01..20 + MSG01..28 với code, sửa 4 lỗi văn bản (1 số UC + 3 quyền), file mới `v11.docx`; phát hiện phụ ngoài docx: 26 dòng comment GBR lỗi thời trong code (`.cs`/`.jsx`) đã sửa, 1 lỗi tag MSG trong `PostEventPolicy.cs` đã sửa; Report 4: xong hoàn toàn — sửa lỗi Word không mở được file (nguyên nhân trong `document.xml`, sửa bằng LibreOffice round-trip), sửa 26+1 chỗ văn bản lệch số UC, rà sâu field-level sửa thêm 2 lỗi (bảng `Complaints` thừa 3 cột ảo, thiếu vai trò Accountant ở mục Roles), file chính thức `v9.docx`, chỉ còn TOC cần Word F9 tay) | 99% | | 2026-12-14 | [REPORT3-4-REFRESH.md](REPORT3-4-REFRESH.md) |
| M-05 | Specification Editor & Freeze Baseline | ✅ Xong | 100% | 4 | 2026-10-30 | [M-05.md](M-05.md) |
| C-02 | Baseline & Detailed Specification - Customer | ✅ Xong | 100% | 1 | 2026-10-31 | [C-02.md](C-02.md) |
| C-09 | Contract Addendum (làm thêm theo yêu cầu) | ⚠️ Xong màn hình | 80% | 2 | 2026-10-31 | [C-09.md](C-09.md) |
| API-01 | Upload file | ⚠️ Xong trên ổ local | 80% | 1 | 2026-10-30 | [API-01.md](API-01.md) |
| API-02 | Get file URL | ✅ Xong | 100% | 1 | 2026-10-30 | [API-02.md](API-02.md) |
| API-03 | Send email | ⚠️ Xong code | 80% | 0.5 | 2026-10-30 | [API-03.md](API-03.md) |
| API-04 | Delivery status | ⚠️ Xong phía WPSM | 80% | 1 | 2026-10-30 | [API-04.md](API-04.md) |
| JOB-07 | Dispatch notification emails | ✅ Xong | 100% | 1 | 2026-10-30 | [JOB-07.md](JOB-07.md) |
| Repo | Dọn cấu trúc dự án | ⚠️ Chờ quyết định | 60% | — | 2026-11-03 | [structure-cleanup.md](structure-cleanup.md) |
| API | Tách endpoint khỏi Program.cs | ✅ Xong | 100% | — | 2026-11-03 | [API-endpoints-refactor.md](API-endpoints-refactor.md) |
| SDS-GAPS | Hoàn thiện chức năng còn thiếu theo Report 4 | ⚠️ Xong code và test, còn 4 suite Razor cũ lỗi | 100% | — | 2026-11-05 | [SDS-GAPS.md](SDS-GAPS.md) |
| ADMIN-UI | Thiết kế lại giao diện Admin: thanh điều hướng ngang, A-01..A-18 | ✅ Xong | 100% | — | 2026-11-06 | [ADMIN-UI.md](ADMIN-UI.md) |
| A-01, A-09..A-18 | Màn hình Admin còn thiếu | ✅ Xong, đã áp WPSM_DB | 100% | — | 2026-11-03 | [A-admin-screens.md](A-admin-screens.md) |
| FE-ROUTES | Khung route React và chuyển các màn đã có API | ⚠️ Xong code, suite Razor cũ lỗi từ trước | 100% | - | 2026-11-04 | [FE-ROUTES.md](FE-ROUTES.md) |
| G-01 | Sửa lỗi đăng nhập qua form sau merge | ⚠️ Xong code, còn 4 bộ test lỗi | 80% | 0 | 2026-11-02 | [G-01-login-fix.md](G-01-login-fix.md) |
| SEED-EXTRA | Thêm dữ liệu mẫu vào WPSM_DB | ✅ Xong | 100% | - | 2026-11-16 | [SEED-EXTRA.md](SEED-EXTRA.md) |
| SEED-REVIEW | Dữ liệu review cho 3 vai trò (@yopmail.com) + sửa I-030 (điều chỉnh bị chặn vì dòng sảnh); code seeder đã gỡ 01/12 | ✅ Xong | 100% | - | 2026-11-30 | [SEED-REVIEW.md](SEED-REVIEW.md) |
| BUG-A01-UPCOMING-1201 | Admin dashboard: thẻ "Sự kiện sắp tới" mở danh sách sự kiện đã lọc (I-031) | ✅ Xong | 100% | - | 2026-12-01 | [BUG-A01-UPCOMING-1201.md](BUG-A01-UPCOMING-1201.md) |
| A-19 | Admin quản lý tài khoản (ngoài SRS) | ✅ Xong | 100% | - | 2026-11-16 | [A-19.md](A-19.md) |
| DB-LOCALHOST | Chuyển API sang SQL Server đầy đủ (localhost) | ✅ Xong | 100% | - | 2026-11-16 | [DB-LOCALHOST.md](DB-LOCALHOST.md) |
| EMAIL-SMTP | Gửi email thật qua SMTP (Brevo relay) | ⚠️ Xong code, chờ SMTP key Brevo | 80% | - | 2026-11-16 | [EMAIL-SMTP.md](EMAIL-SMTP.md) |
| CLEAN-ARCH | Đưa backend về đúng Clean Architecture (mọi luồng ghi qua use case, trừ JOB-04/05) | ⚠️ Xong code, đã commit/push; chưa chạy e2e, 6 cụm chưa chạy thật | 80% | - | 2026-11-23 | [CLEAN-ARCH.md](CLEAN-ARCH.md) |
| BUG-DISCORD-1125 | Sửa 8 lỗi nhóm báo trên Discord #sep-code (22–24/11) | ⚠️ Xong code và test, chưa commit | 80% | - | 2026-11-25 | [BUG-DISCORD-1125.md](BUG-DISCORD-1125.md) |
| EVENT-TERMS | Điều khoản chính sách chỉ áp dụng cho hợp đồng ký sau ngày hiệu lực | ⚠️ Xong code và test, đã chạy migration trên DB chính (28/11), chưa commit | 90% | 2 | 2026-11-26 | [EVENT-TERMS.md](EVENT-TERMS.md) |
| DOC-REPORT3-4-1126 | Report 3: sơ đồ cho tính năng mới; Report 4: 15 class diagram theo feature, activation bar, rà nội dung (v3) | ⚠️ Report 3 v6 và Report 4 v4 khớp code (Word và sơ đồ), Context Diagram tách theo nhóm dữ liệu; chờ mở bằng Word kiểm tra | 90% | 1.5 | 2026-11-27 | [DOC-REPORT3-4-1126.md](DOC-REPORT3-4-1126.md) |
| REPORT5-TEST-1127 | Report 5: kế hoạch kiểm thử, ca kiểm thử (Excel), kết quả vòng 1–2, danh sách lỗi | ⚠️ 14/12 đã cập nhật khớp code (45 UC, vai trò Accountant, JOB-01..12, 353 unit test thật, Excel 5.1–5.5 + Word v3); còn vòng 3 hệ thống/chấp nhận chưa chạy lại | 80% | 2.5 | 2026-11-27 | [REPORT5-TEST-1127.md](REPORT5-TEST-1127.md) |
| BUG-HALL-PRICE-1130 | Sửa lỗi: tiền sảnh không cộng vào hợp đồng khi tạo sự kiện | ✅ Xong (unit 229/229, e2e hall-price 13/13 trên database tạm) | 100% | 0.5 | 2026-11-30 | [BUG-HALL-PRICE-1130.md](BUG-HALL-PRICE-1130.md) |
| A-20 | Quản lý sảnh tiệc (Admin): thêm, sửa, giá, ngừng hoạt động, ca Trưa/Tối | ✅ Xong (unit 240/240, e2e halls 24/24 trên database tạm) | 100% | 2.5 | 2026-11-30 | [A-20.md](A-20.md) |
| CATALOG-PRICE-FRAME-1202 | Giá mặc định dịch vụ luôn nằm trong khung giá: tự tạo khung ±20%, tự nới khung khi sửa giá, chặn khung không chứa giá mặc định | ✅ Xong (unit 250/250, e2e price-frame-sync 24/24 trên database tạm) | 100% | 1 | 2026-12-02 | [CATALOG-PRICE-FRAME-1202.md](CATALOG-PRICE-FRAME-1202.md) |
| A-11-CUSTOMER-REVENUE | Doanh thu thuần: bảng theo khách hàng (đã thu, còn phải thu, chi tiết tiệc và khoản thu), dòng tổng cho bảng tháng | ✅ Xong (unit 253/253, e2e customer-revenue 18/18 trên database tạm) | 100% | 1 | 2026-12-02 | [A-11-CUSTOMER-REVENUE.md](A-11-CUSTOMER-REVENUE.md) |
| HALL-PACKAGES | Gói dịch vụ theo sảnh: 3 gói mỗi sảnh (Tiêu chuẩn/Cao cấp/Thượng hạng), Admin sửa trong Sảnh tiệc, Manager nhập số bàn, chọn gói rồi Chỉnh sửa; migration HallPackages | ✅ Xong (unit 259/259, e2e hall-packages 32/32; database chính đã migrate, chưa có gói mẫu) | 100% | 3 | 2026-12-02 | [HALL-PACKAGES.md](HALL-PACKAGES.md) |
| COMBOS-CATEGORIES | Combo dùng chung (A-21, gợi ý theo cỡ sảnh), quản lý danh mục dịch vụ (A-22), tạo hợp đồng chọn combo rồi bỏ tick/thêm dịch vụ; migration và dữ liệu mẫu lên database chính | ✅ Xong (unit 263/263, e2e combos 35/35) | 100% | 3 | 2026-12-02 | [COMBOS-CATEGORIES.md](COMBOS-CATEGORIES.md) |
| PAYMENT-DATA | Bảng dữ liệu thanh toán (phiếu, giao dịch SePay, nhật ký, vấn đề, chứng từ, tài khoản nhận) và mã chuyển khoản theo mẫu SePay | ✅ Dữ liệu xong, đã lên database chính (unit 278/278, ràng buộc 34/34) | 100% | 1 | 2026-12-03 | [PAYMENT-DATA.md](PAYMENT-DATA.md) |
| SUPER-ADMIN | Super Admin và Kế toán, tài khoản nhận tiền, nhật ký thanh toán, menu Admin theo nhóm (bước 1 luồng thanh toán) | ✅ Xong, chờ áp migration lên database chính (unit 284/284, e2e 39/39) | 100% | 2 | 2026-12-03 | [SUPER-ADMIN.md](SUPER-ADMIN.md) |
| SEPAY-CONNECTION | Kết nối SePay (token mã hóa, thử trước khi lưu) và đối chiếu tài khoản nhận tiền với SePay | ✅ Xong, chờ áp migration lên database chính (unit 289/289, e2e 21/21 với SePay thật) | 100% | 1.5 | 2026-12-03 | [SEPAY-CONNECTION.md](SEPAY-CONNECTION.md) |
| DEPOSIT-FLOW | Kế toán lập hợp đồng (bản nháp), phiếu cọc giữ sảnh 3 ngày, xác nhận cọc rồi mới tạo sự kiện và tài khoản khách (bước 2 luồng thanh toán) | ✅ Xong, đã lên database chính (unit 296/296, e2e 33/33 + 5 bộ cũ) | 100% | 4 | 2026-12-03 | [DEPOSIT-FLOW.md](DEPOSIT-FLOW.md) |
| SEPAY-WEBHOOK | Mã QR SePay trên phiếu, webhook SePay tự nhận tiền, SignalR (bước 3 luồng thanh toán) | 🔄 Đang làm (QR, webhook, SignalR xong và đã test; còn đối soát, link khách) | 80% | 3 | 2026-12-03 | [SEPAY-WEBHOOK.md](SEPAY-WEBHOOK.md) |
| DEPOSIT-OPTIONS | Ba cách đặt cọc: tiền mặt tại quầy, chuyển khoản tại quầy, về nhà chuyển khoản (tạo tài khoản khách trước, hạn giữ sảnh theo chính sách Admin) | ✅ Xong, đã lên database chính 04/12 14:39 (unit 319/319, e2e `deposit-options.js` + 6 bộ cũ) | 100% | 4 | 2026-12-04 | [DEPOSIT-OPTIONS.md](DEPOSIT-OPTIONS.md) |
| ROLES-PAYMENT | Tách 4 vai trò (Admin, Kế toán, Quản lý, Khách hàng) và hoàn thiện luồng thanh toán: tất toán kế toán duyệt, vấn đề thanh toán, điều chỉnh khách xác nhận, Quản lý nhận/chuyển giao, đối soát SePay | 🔄 Test thủ công Luồng 1–9 xong trên database chính; còn cập nhật SRS/SDS, SePay thật, xoá dữ liệu test | 99% | 17 | 3 giờ 32 phút (code) | [ROLES-PAYMENT.md](ROLES-PAYMENT.md) |
| MANUAL-CHROME-TEST | Test thủ công 9 luồng trên Chrome (database chính), báo cáo Excel ở `tools/e2e/chrome-devtools-report/`; luồng 1–3 xong (9+9+4 bước), phát hiện và sửa I-039, I-042 | 🔄 Đang làm | 40% | 2 | đang đo | [MANUAL-CHROME-TEST.md](MANUAL-CHROME-TEST.md) |
| COORD-RULES | Admin cấu hình quy tắc sinh nhiệm vụ điều phối theo danh mục dịch vụ (thay fix cứng), yêu cầu qua Discord #sep-code 09/12 | ✅ Xong, đã migrate database chính 09/12 14:29 | 100% | 2 | 37 phút | [COORD-RULES.md](COORD-RULES.md) |
| SUPPLIER-PAYMENT | Danh mục nhà cung cấp, chi phí trả nhà cung cấp theo dòng dịch vụ, lợi nhuận dự kiến (bỏ đánh giá nhà cung cấp khỏi scope); mở rộng: gắn nhà cung cấp mặc định vào danh mục dịch vụ (CATALOG-SUPPLIER-LINK); 2026-12-12: trang "Chi phí nhà cung cấp" tổng hợp mọi sự kiện, Admin chỉ xem, Kế toán xác nhận chi; 2026-12-13: sửa lỗi pay-bank thật + "Lợi nhuận dự kiến" trong báo cáo A-11 | ⚠️ Xong code, đã migrate database chính, chưa test thật trên trình duyệt | 90% | 2 | 2 giờ 15 phút | [SUPPLIER-PAYMENT.md](SUPPLIER-PAYMENT.md) |
| REPORT6-USER-GUIDE-1214 | Report 6: Software User Guides (tiếng Anh, khớp template) cho 4 vai trò + Getting Started/Installation, lấy nội dung từ code hiện tại | ✅ Xong bản v1 (18 trang, đã verify mở bằng Word thật) | 100% | 1 | 2026-12-14 21:10 | [REPORT6-USER-GUIDE-1214.md](REPORT6-USER-GUIDE-1214.md) |
| REPORT7-FINAL-DOCUMENT-1214 | Report 7: Final Project Document, gộp Report 3–6 + 3 chương mới (Introduction, Project Management Plan, Conclusion); phát hiện GBR/BF trong SRS.txt còn mô tả thiết kế thanh toán cũ (CR/NRD) chưa khớp code | ⚠️ Xong bản v1 (40 trang, verify Word thật), còn thiếu tên/mã SV thật, RACI, pilot thật | 85% | 1.5 | 2026-12-14 21:49 | [REPORT7-FINAL-DOCUMENT-1214.md](REPORT7-FINAL-DOCUMENT-1214.md) |

**Tổng ước lượng phần được giao:** 9.5 PD. C-09 làm thêm, không tính vào tổng.

Các task đến 2026-10-31 chưa đo giờ thật. Từ nay Claude ghi giờ bắt đầu và kết thúc vào báo cáo.
