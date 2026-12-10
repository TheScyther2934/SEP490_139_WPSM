# [HALL-PACKAGES] Gói dịch vụ theo sảnh (Tiêu chuẩn / Cao cấp / Thượng hạng)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | ✅ Xong (database chính chưa có gói mẫu vì seed tắt) |
| Tiến độ | 100% |
| Ước lượng WBS | 3 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-02 17:25 / 2026-12-02 20:26 |
| Thời gian thực tế | khoảng 3 giờ, lấy từ nhật ký |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS/SDS không có gói (UC-20 chỉ thêm từng hạng mục). Chức năng mới, người dùng chốt các quyết định ngày 2026-12-02
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 259/259 (6 ca mới), e2e `hall-packages.js` 32/32
- [x] Chạy với phụ thuộc thật: database tạm `wpsm_verify` trên Supabase, API Development, React build, Chrome; migration đã chạy lên database chính khi người dùng đồng ý
- [x] Có file giải thích: [hall-packages.md](../explain/hall-packages.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-02 17:25 | Người dùng chốt: 3 gói mỗi sảnh, tên Tiêu chuẩn/Cao cấp/Thượng hạng, nội dung mẫu theo bảng đề xuất, số bàn bắt buộc (1 bàn = 10 khách), giữ Tự chọn | Bắt đầu |
| 2026-12-02 17:40 | Entity, `PackagePolicy`, ánh xạ EF, use case Admin, kiểm tra gói trong `BookEvent`, `GET /halls` kèm gói, endpoint, DI | Build 0 lỗi |
| 2026-12-02 17:50 | Tạm tắt API 5128 (do Claude chạy) để `dotnet ef migrations add HallPackages`; thêm RLS cho 2 bảng mới | Migration tạo xong |
| 2026-12-02 18:00 | Seeder: 15 dịch vụ theo hạng, 3 gói mỗi sảnh; unit test | 259/259 (một test sai do cộng nhầm giá dịch vụ Thuê sảnh, đã sửa test) |
| 2026-12-02 18:30 | React: hộp thoại gói ở màn Sảnh tiệc; ô Số bàn, thẻ gói, chế độ chỉ xem/Chỉnh sửa ở màn Tạo hợp đồng | `vite build` sạch |
| 2026-12-02 19:00 | `wpsm_verify`, e2e `hall-packages.js` | Sửa test: nhập tiền cọc, đặt lại gói trước khi chạy, mỗi lần chạy dùng một ngày khác để còn ca trống |
| 2026-12-02 19:40 | Chạy lại 6 bộ e2e liên quan; khởi động lại API trên database đã có dữ liệu | Đạt; vẫn 3 gói mỗi sảnh, phần Admin sửa được giữ |
| 2026-12-02 20:10 | Ảnh chụp màn hình: đổi thứ tự dịch vụ trong gói theo thứ tự Admin thêm | Chạy lại e2e đạt; xóa `wpsm_verify` |
| 2026-12-02 20:24 | Người dùng đồng ý: `dotnet ef database update` lên database chính; khởi động lại API 5128 | Không còn Pending; API chạy không lỗi |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Sảnh nào có gói nào | Admin tick sảnh / hạng sảnh / theo sức chứa / gói riêng từng sảnh | Gói riêng từng sảnh (`HallId` trên gói), theo yêu cầu "ba gói cho mỗi sảnh" |
| Giá trong gói | Lưu giá riêng / lấy giá mặc định | Lấy giá mặc định hiện tại, nên luôn trong khung giá và không phải sửa hai nơi |
| Quy mô | Số khách / số bàn | Số bàn, 10 khách một bàn; dòng "theo bàn" nhân với số bàn |
| Sửa dòng sau khi chọn gói | Khóa hẳn / sửa tự do | Chỉ xem cho tới khi bấm Chỉnh sửa, rồi sửa tự do trong khung giá, có nhãn "đã chỉnh" |
| Số bàn ở server | Luôn bắt buộc / bắt buộc khi có gói | Bắt buộc khi có gói (form luôn gửi), để không làm hỏng client và test cũ |

## Vấn đề gặp phải
- Không phát sinh I-xxx trong code sản phẩm. Khi chạy thử: API do Claude khởi động khóa `bin`, nên phải tắt để tạo migration (L-03). Script dựng database tạm cần dùng lại mật khẩu tài khoản mẫu khi khởi động lại.
- Database chính chưa có gói mẫu vì `SeedDevelopmentData` đang tắt trên máy người dùng.

## Kết quả kiểm tra
- Unit 259/259. E2E `hall-packages.js` 32/32; `hall-price.js`, `halls.js`, `price-frame-sync.js`, `customer-revenue.js`, `event-terms.js` đạt; `bug-reports.js` đạt khi chạy lại (bước xóa minh chứng chập chờn).
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26).

## Việc còn lại
- Tạo gói trên database chính (Admin làm trong màn Sảnh tiệc, hoặc chạy seed một lần).
- Hiện tên gói ở màn điều chỉnh dịch vụ (M-05) nếu cần.
