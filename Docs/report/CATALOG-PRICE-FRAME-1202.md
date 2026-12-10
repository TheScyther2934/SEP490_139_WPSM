# [CATALOG-PRICE-FRAME-1202] Giá mặc định dịch vụ luôn nằm trong khung giá

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Trung bình |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-02 16:22 / 2026-12-02 16:38 |
| Thời gian thực tế | khoảng 0.3 giờ, lấy từ nhật ký (chưa tính thời gian bàn kế hoạch trước đó) |
| Git | chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu: UC-37, UC-38, SRS 10.2/10.3. SRS không có quy tắc giá mặc định nằm trong khung; người dùng chốt quy tắc mới
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 250/250, e2e `price-frame-sync.js` 24/24
- [x] Chạy với phụ thuộc thật: database tạm `wpsm_verify` trên Supabase, API Development, React build, Chrome; đã xóa database
- [x] Có file giải thích: [catalog-price-frame-sync.md](../explain/catalog-price-frame-sync.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-02 16:22 | Mở task sau khi người dùng duyệt: thêm dịch vụ tự tạo khung ±20%, sửa giá thì tự nới khung sau khi xác nhận, trang Khung giá chặn khung không chứa giá mặc định | |
| 2026-12-02 16:25 | Domain, use case, store, endpoint; unit test | Build 0 lỗi, 250/250 |
| 2026-12-02 16:28 | React: hộp thoại dịch vụ (gợi ý khung, xác nhận), cột khung giá, hộp thoại khung giá | `vite build` sạch |
| 2026-12-02 16:31 | Tạo `wpsm_verify`. API của người dùng (PID 18752) khóa `bin` nên migration chạy `--no-build`, API test build ra thư mục tạm | Không tắt process của người dùng |
| 2026-12-02 16:33 | `price-frame-sync.js`: sửa test (chọn dịch vụ mẫu chạy lại được, đợi dữ liệu tải xong) | 24/24, chạy 3 lần liền đều đạt |
| 2026-12-02 16:35 | Chạy lại `halls.js`, `hall-price.js`, `bug-reports.js` | Đạt; `bug-reports` lỗi 3 kiểm tra lần đầu (test chập chờn), lần sau đạt trọn |
| 2026-12-02 16:37 | Xóa `wpsm_verify` (`--dry-run` xác nhận tên trước) | Database chính `postgres` không bị sửa |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Giá dịch vụ ra ngoài khung | Chặn / tự nới khung | Tự nới khung theo yêu cầu người dùng, có hộp xác nhận để tránh gõ nhầm |
| Khung khi thêm dịch vụ | Tự tạo ±20% / sàn = trần = giá / thêm 2 ô vào form | Tự tạo ±20% (người dùng đồng ý), form gọn; chỉnh sau ở trang Khung giá |
| Trang Khung giá đặt khung không chứa giá mặc định | Chặn / tự kéo giá mặc định | Chặn: trang Khung giá là nơi đặt giới hạn, không âm thầm đổi giá dịch vụ |
| Nới khung đang hiệu lực từ trước | Sửa khung cũ / phiên bản mới từ hôm nay | Phiên bản mới: khung cũ là lịch sử của hợp đồng đã ký (UC-38) |
| Khung tương lai | Bỏ qua / nới theo | Nới theo, nếu không đến ngày đó giá lại ra ngoài khung |

## Vấn đề gặp phải
- Không phát sinh I-xxx mới. Bài học L-03 (file bị khóa do API đang chạy) và L-26 (kiểm tra trên database tạm) đã áp dụng.
- `dotnet ef database drop` không nhận `--connection`; phải truyền chuỗi kết nối qua biến môi trường và kiểm tra tên database bằng `--dry-run` trước.

## Kết quả kiểm tra
- Unit: 250/250 (6 ca mới trong `ConfigurationUseCaseTests.cs`).
- E2E: `price-frame-sync.js` 24/24; `halls.js`, `hall-price.js`, `bug-reports.js` đạt.
- Chưa chạy `tools/e2e/run.ps1`, vì script này còn dựng SQL Server LocalDB (L-26).
- Chưa kiểm tra dữ liệu thật trên database chính (dịch vụ lệch khung, dịch vụ chưa có khung).

## Việc còn lại
- Nếu cần: truy vấn chỉ đọc trên database chính để liệt kê dịch vụ lệch khung hoặc chưa có khung.
