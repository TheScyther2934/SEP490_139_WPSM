# [A-11-CUSTOMER-REVENUE] Doanh thu thuần: chi tiết theo khách hàng

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Trung bình |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-02 17:02 / 2026-12-02 17:12 |
| Thời gian thực tế | khoảng 0.2 giờ, lấy từ nhật ký (chưa tính thời gian bàn kế hoạch) |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS 10.5 (A-09..A-12), bảng màn hình A-11. SRS chỉ yêu cầu bảng theo tháng; bảng theo khách là yêu cầu mới của người dùng, không mâu thuẫn
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 253/253, e2e `customer-revenue.js` 18/18
- [x] Chạy với phụ thuộc thật: database tạm `wpsm_verify` trên Supabase, API Development, React build, Chrome; đã xóa database
- [x] Có file giải thích: [A-11-customer-revenue.md](../explain/A-11-customer-revenue.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-02 17:02 | Người dùng duyệt: bảng theo khách (ngày cưới trong khoảng, đã thu là toàn bộ tiền của tiệc), không xuất Excel | Bắt đầu |
| 2026-12-02 17:04 | Record, `GetRevenueByCustomerAsync`, tách điều kiện lọc dùng chung với bảng tháng, endpoint; unit test | 253/253 |
| 2026-12-02 17:06 | React: bảng khách hàng, chi tiết mở ra/thu lại, dòng tổng; bộ lọc trên URL | `vite build` sạch |
| 2026-12-02 17:08 | `wpsm_verify`, e2e `customer-revenue.js` | 18/18 ngay lần đầu |
| 2026-12-02 17:09 | Xem ảnh chụp màn hình: email dính vào tên (`display="block"` không còn tác dụng ở MUI v7), chi tiết hai cột quá chật | Sửa bằng `sx`, xếp hai bảng chồng lên nhau; chạy lại e2e đạt |
| 2026-12-02 17:10 | Chạy lại `admin-dashboard.js`; xóa `wpsm_verify` (`--dry-run` kiểm tra tên trước) | Đạt; database chính không bị sửa |
| 2026-12-02 17:11 | Khởi động lại API ở cổng 5128 (bản do Claude chạy trong phiên) để có endpoint mới | Đang chạy |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Hiện chi tiết ở đâu | Dưới bảng / hộp thoại / trang riêng | Bảng khách ngay dưới bảng tháng, mỗi khách mở ra tại chỗ; bộ lọc trên URL |
| Khách nào tính vào khoảng | Theo ngày cưới / theo ngày thu | Ngày cưới, giống bảng tháng, để tổng khớp |
| "Đã thu" của khách | Chỉ trong khoảng / toàn bộ | Toàn bộ, để "Còn phải thu" là số nợ thật |
| Hai bảng lệch số | Viết hai truy vấn / dùng chung điều kiện lọc | Dùng chung `RevenueProjects`, có test kiểm tra tổng |

## Vấn đề gặp phải
- Không phát sinh I-xxx. Phát hiện lỗi có sẵn: `Typography display="block"` không còn tác dụng với MUI v7, nên chữ dính dòng ở `OverdueAlerts/components/OverdueTable.jsx`, `customer/PostEvent`, `customer/Ratings`. Chưa sửa, đã báo người dùng.

## Kết quả kiểm tra
- Unit 253/253 (3 ca mới). E2E `customer-revenue.js` 18/18, `admin-dashboard.js` đạt.
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26).

## Việc còn lại
- Xuất Excel/CSV nếu cần.
