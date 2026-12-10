# [SEED-EXTRA] Thêm dữ liệu mẫu vào WPSM_DB

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude thực hiện) |
| Iteration / Độ khó | Ngoài WBS / Dễ |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | - |
| Bắt đầu / Kết thúc | 2026-11-16 21:05 / 2026-11-16 21:45 |
| Thời gian thực tế | khoảng 0,7 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu (UC-17, UC-39/40, GBR-14, MSG14, MSG23, SDS II.2, JOB-02/04)
- [x] Code xong (script SQL, không đổi code .NET nên không cần build lại)
- [x] Test: chạy trên database tạm 2 lần, kiểm tra số liệu
- [x] Chạy với phụ thuộc thật: đã áp vào WPSM_DB
- [x] Có file giải thích: [seed-extra-data.md](../explain/seed-extra-data.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 21:05 | Đọc dữ liệu WPSM_DB, seed gốc, DevelopmentDatabaseSeeder, cách code đọc chính sách | Seed gốc sẽ THROW 50002 trên WPSM_DB |
| 21:20 | Viết `Database/WPSM_DB_Seed_Extra.sql` | |
| 21:30 | Chạy thử trên `WPSM_SeedExtra_Test` (schema, seed gốc, extra ×2) | Lỗi cộng `datetime2` đã sửa; lần 2 không thêm dòng trùng |
| 21:38 | Chạy vào WPSM_DB, xóa database tạm | +6 user, +6 dự án, +1 sảnh, +11 dịch vụ, +5 tài nguyên, +2 khoảng phụ phí CR |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Seed gốc không chạy được trên WPSM_DB | Sửa guard của seed gốc; thêm vào `DevelopmentDatabaseSeeder` | Tạo script riêng, chỉ thêm dữ liệu: không đổi hành vi seed cũ và API |
| Thêm mức phụ phí CR | Tạo bộ quy tắc mới có ngày hiệu lực hôm nay | Thêm vào bộ mới nhất, không chồng khoảng: giữ nguyên mức 0–14 ngày 5% đang dùng |

## Vấn đề gặp phải
Không có lỗi cần ghi vào ISSUE_TRACKER.

## Kết quả kiểm tra
Đã kiểm tra bằng truy vấn SQL: tổng đặc tả, NRD/T30/FINAL, roadmap, tài nguyên, chạy lại an toàn. Chưa chạy `tools/e2e/run.ps1` vì task không đổi code (e2e dùng database riêng, không dùng script này). Chưa mở app để xem dữ liệu trên giao diện.

## Việc còn lại
- Dữ liệu mẫu cho CR, BEO, đánh giá, khiếu nại (nếu cần).
