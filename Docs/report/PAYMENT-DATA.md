# [PAYMENT-DATA] Bảng dữ liệu thanh toán và mã chuyển khoản

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | ✅ Phần dữ liệu xong, đã áp lên database chính |
| Tiến độ | 100% phần dữ liệu (luồng thanh toán còn các bước sau) |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-03 01:23 / 2026-12-03 01:32 |
| Thời gian thực tế | khoảng 0.2 giờ, lấy từ nhật ký (chưa tính thời gian bàn thiết kế trước đó) |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS/SDS không có; thiết kế chốt với người dùng ngày 2026-12-03, gồm mẫu mã SePay `MSK` + 14 ký tự
- [x] Code xong, build 0 lỗi (.NET 8)
- [x] Test tự động đạt: unit 278/278 (15 ca mới)
- [x] Chạy với phụ thuộc thật: migration lên và xuống trên `wpsm_verify` (PostgreSQL), 34 kiểm tra ràng buộc/trigger đạt, đã xóa database
- [x] Có file giải thích: [payment-data-model.md](../explain/payment-data-model.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-03 01:23 | Người dùng gửi mẫu mã SePay (tiền tố MSK, 14 ký tự), yêu cầu phân biệt cọc với tất toán, thêm bảng và nhật ký rõ ràng | Bắt đầu |
| 2026-12-03 01:26 | `PaymentCodePolicy`, hằng số trạng thái, 6 entity, ánh xạ EF, migration (thêm trigger, RLS, cài đặt tiền tố) | Build 0 lỗi |
| 2026-12-03 01:28 | Unit test mã chuyển khoản | 278/278 |
| 2026-12-03 01:30 | `wpsm_verify`: lần đầu migration không được áp vì bản Release build trước khi thêm file; build lại rồi áp | Lên/xuống đều chạy; 34/34 kiểm tra đạt; đã xóa database |
| 2026-12-03 01:31 | Áp lên database chính | Lệnh bị chặn bởi quyền; chờ người dùng |
| 2026-12-03 01:39 | Người dùng cho phép; `dotnet ef database update` lên database chính, đọc kiểm tra | Không còn Pending; 6 bảng có RLS, 5 trigger, tiền tố MSK, sequence |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| 14 ký tự sau tiền tố | Số tăng dần / ngẫu nhiên hoàn toàn / loại + số + kiểm tra | `DC`/`TT` + 8 số + 4 ký tự kiểm tra: phân biệt cọc/tất toán ngay trong mã; gõ sai không khớp nhầm phiếu khác |
| Cọc và tất toán | Hai bảng / một bảng có cột Kind | Một bảng: cùng luồng QR, webhook, nhật ký |
| Chống sửa dữ liệu tiền | Chỉ chặn ở code / chặn cả trong database | Trigger và CHECK trong database: lỗi code cũng không ghi sai |
| Tài khoản nhận đổi khi phiếu đang chờ | Đọc tài khoản hiện tại / chép vào phiếu | Chép vào phiếu lúc tạo: QR đã gửi khách luôn đúng |

## Vấn đề gặp phải
- Migration mới không được áp ở lần đầu vì bản build Release có trước file migration (lỗi thao tác, đã build lại). Giống bài học đã có: build lại trước khi chạy `--no-build`.

## Kết quả kiểm tra
- Unit 278/278. Ràng buộc và trigger 34/34 trên PostgreSQL thật.
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26). Chưa có màn hình nên chưa có e2e.

## Việc còn lại
- Các bước tiếp của luồng: Super Admin, kế toán lập hợp đồng và phiếu cọc, QR và webhook SePay, vấn đề thanh toán, ủy nhiệm, điều chỉnh có khách xác nhận, tất toán mới.
