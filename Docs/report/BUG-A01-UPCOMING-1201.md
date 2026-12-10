# [BUG-A01-UPCOMING-1201] Thẻ "Sự kiện sắp tới" ở Admin dashboard không nhấn được

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude thực hiện) |
| Iteration / Độ khó | Sửa lỗi / Dễ |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | - |
| Bắt đầu / Kết thúc | 2026-12-01 10:25 / 2026-12-01 10:40 |
| Thời gian thực tế | khoảng 0,25 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS 10.1 (A-01) "KPI cards: each opens its detail screen"
- [x] Code xong, build 0 lỗi; `dotnet test` 244/244; React build
- [x] Test tự động đạt: `tools/e2e/admin-dashboard.js` 6/6
- [x] Chạy với phụ thuộc thật: API Development + PostgreSQL tạm `wpsm_verify` trên Supabase (đã xóa sau khi thử)
- [x] Có file giải thích: mục "Sửa 2026-12-01" trong [admin-ui.md](../explain/admin-ui.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 10:25 | Đọc `KpiGrid.jsx`, SRS 10.1, cách đếm trong `AdminRepository`, bộ lọc của `AdminProjectRepository` | Thẻ không có `to`; thẻ loại Đã hủy, Đã đóng nhưng danh sách chỉ lọc được một trạng thái |
| 10:30 | Thêm giá trị lọc `Active`, cho thẻ đếm cùng điều kiện, thẻ mở danh sách đã lọc | Build 0 lỗi, unit 244/244 |
| 10:35 | Chạy API trên `wpsm_verify`, viết và chạy `admin-dashboard.js` | Lần đầu báo lệch số do script đọc nhầm số "30" trong nhãn; sửa script thì 6/6 |
| 10:38 | Tắt API tạm, xóa `wpsm_verify` và tệp minh chứng do seed tạo | Xong |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Thẻ mở đâu | Chỉ lọc theo ngày; thêm lọc nhiều trạng thái; thêm giá trị lọc `Active` | Giá trị `Active`: chỉ lọc ngày thì sự kiện đã hủy cũng hiện, số dòng khác số trên thẻ; lọc nhiều trạng thái phải đổi API và giao diện bộ lọc nhiều hơn |
| Điều kiện đếm của thẻ | Giữ "khác Đã hủy, Đã đóng"; đổi thành "Đang điều chỉnh hoặc Đã chốt" | Đổi để thẻ và danh sách dùng chung một điều kiện. Với ngày từ hôm nay trở đi, hai cách cho cùng kết quả |

## Vấn đề gặp phải
[I-031](../issues/ISSUE_TRACKER.md). Không cần bài học mới: chỉ là thiếu một thuộc tính, không phải hiểu sai.

## Kết quả kiểm tra
- `admin-dashboard.js` 6/6 trên dữ liệu seed development (có `WPSM-DEMO-04` đã hủy nằm trong 30 ngày tới).
- Chưa chạy `tools/e2e/run.ps1` (vẫn dựng SQL Server, I-027). Chưa thử trên database chính.

## Việc còn lại
- API đang chạy ở máy cần khởi động lại để nhận bộ lọc `Active`; nếu chưa khởi động lại, thẻ vẫn mở được danh sách nhưng bộ lọc trạng thái chưa có tác dụng.
