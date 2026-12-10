# [A-11-CUSTOMER-REVENUE] Doanh thu thuần: chi tiết theo khách hàng

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-02 · **Tài liệu:** A-09, A-11, UC-42/UC-43 (SRS 10.5 "Net Revenue: per month: base value, CR variance, payments received, outstanding")

## Chức năng này làm gì
Ở trang Doanh thu thuần (`/admin/reports/net-revenue`), Admin xem được từng khách hàng đã trả bao nhiêu và còn nợ bao nhiêu, cho các tiệc cưới trong khoảng ngày đã chọn. Bấm vào một khách để xem các tiệc của khách (mã, sảnh, ca, ngày, trạng thái, số tiền) và từng khoản đã thu (ngày, đặt cọc hay tất toán, hình thức, người ghi nhận). Bảng theo tháng có thêm dòng Tổng cộng.

## Luồng xử lý
```text
NetRevenue/index.jsx -> CustomerRevenueTable (useAsync) -> adminService.getRevenueByCustomer
  -> GET /api/wpsm/admin/reports/net-revenue/customers?from&to (Admin) -> AdminRepository.GetRevenueByCustomerAsync -> PostgreSQL
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Application/Persistence/IAdminRepository.cs` | Hợp đồng dữ liệu | `CustomerRevenueRow` (tổng theo khách, kèm `events` và `payments`), `CustomerRevenueEventView`, `CustomerRevenuePaymentView` |
| `src/Infrastructure/Persistence/Repositories/AdminRepository.cs` | Đọc | `RevenueProjects(from, to)` là điều kiện lọc dùng chung cho bảng tháng và bảng khách (ngày cưới trong khoảng, không tính tiệc đã hủy), nên hai bảng luôn khớp nhau. `EnsureRange` kiểm tra khoảng ngày cho cả hai |
| `src/API/Endpoints/AdminEndpoints.cs` | Endpoint | `GET /admin/reports/net-revenue/customers`, nằm trong nhóm `/admin` (chỉ Admin) |
| `src/Client/src/pages/admin/NetRevenue/components/CustomerRevenueTable.jsx` | Màn hình | Bảng khách hàng, hàng mở ra/thu lại (`Collapse`), dòng tổng. Ô tìm và "Chỉ khách còn nợ" nằm trên URL (`customer`, `owing`); ô tìm giữ state riêng khi gõ (L-18) |
| `src/Client/src/pages/admin/NetRevenue/components/NetRevenueReport.jsx` | Bảng tháng | Thêm dòng tổng và ghi chú về mốc ngày của từng cột |
| `src/Client/src/components/reports/ReportLayout.jsx` | Dùng chung | `ChartWithTable` có thêm tham số `total`: cột nào có `total(rows)` thì hiện ở dòng Tổng cộng |

**Vì sao "Đã thu" của khách gồm cả tiền cọc trả trước khoảng ngày:** để "Còn phải thu" của khách là số tiền khách thực sự còn nợ. Nếu chỉ tính tiền thu trong khoảng ngày, một khách đã cọc từ tháng trước sẽ bị hiện là nợ cả hợp đồng.

**Vì sao "Đã thu" ở bảng tháng có thể khác tổng "Đã thu" ở bảng khách:** bảng tháng tính tiền theo ngày nhận tiền (doanh thu thực vào trong tháng), còn bảng khách tính theo tiệc. Giá trị hợp đồng, phát sinh và còn phải thu thì luôn bằng nhau ở hai bảng (có unit test và e2e kiểm tra).

## Quy tắc nghiệp vụ và quyền
- Khách được tính vào khoảng ngày khi có ngày cưới trong khoảng đó. Tiệc đã hủy không tính, giống bảng tháng.
- Phát sinh chỉ tính hợp đồng phát sinh đã xác nhận (`Confirmed`). Khoản thu chỉ tính khoản đã thu (`Paid`).
- Còn phải thu = hợp đồng + phát sinh − đã thu, không âm. Danh sách sắp theo Còn phải thu giảm dần.
- Khoảng ngày: ngày bắt đầu ≤ ngày kết thúc, tối đa 2 năm (lỗi 400).
- Chỉ Admin gọi được; Manager nhận 403. Admin không sửa dữ liệu ở màn này, chỉ đọc.
- Người dùng chốt ngày 2026-12-02: không xuất Excel trong task này.

## Cách kiểm tra
- Unit `tests/Tests/CustomerRevenueTests.cs` (3 ca): gom theo khách; tiền cọc trả trước khoảng ngày vẫn được tính; tiệc hủy và tiệc ngoài khoảng bị loại; phát sinh chưa xác nhận không tính; còn phải thu không âm; tổng theo khách bằng bảng tháng; khoảng ngày sai bị từ chối. Toàn bộ: 253/253.
- E2E `tools/e2e/customer-revenue.js` (18 kiểm tra) trên database tạm `wpsm_verify`, với bản build React thật và Chrome. Gồm: 403 cho Manager, 400 khi khoảng ngày sai, tổng khớp bảng tháng, sắp theo nợ giảm dần; giao diện: dòng tổng của bảng tháng, tên khách và số tiền thật, dòng tổng của bảng khách, mở chi tiết thấy mã tiệc và từng khoản thu, tìm theo mã sự kiện và giữ được sau khi tải lại trang, lọc "Chỉ khách còn nợ".
- `tools/e2e/admin-dashboard.js` chạy lại (cần `ADMIN_EMAIL`, `ADMIN_PW`): đạt trọn.

## Hạn chế và việc còn lại
- Chưa xuất Excel/CSV (SRS 10.5 có nhắc "Export"), để task sau.
- Danh sách tải hết khách trong khoảng ngày, không phân trang. Khoảng 2 năm vẫn nhẹ với số tiệc hiện tại.
- Không cần migration.
