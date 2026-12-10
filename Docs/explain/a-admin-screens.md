# [A-01, A-09..A-18] Màn hình Admin: tổng quan, báo cáo, ảnh minh chứng, khiếu nại, ngoại lệ

**Trạng thái:** ✅ Xong code · **Ngày:** 2026-11-03 · **Tài liệu:** UC-41..UC-47, GBR-09, GBR-12, GBR-13, MSG01, MSG02, MSG16; SDS 3.14 (ExceptionRequests), 4.5 (định nghĩa chỉ số)

## Chức năng này làm gì
Admin đăng nhập vào A-01 để xem chỉ số toàn venue, cảnh báo quá hạn và ảnh minh chứng mới nhất. Từ đó Admin xem báo cáo công suất sảnh, doanh thu, thống kê CR; xem ảnh theo ngày và chi tiết từng ảnh; giải quyết khiếu nại đã chuyển cấp; chấp thuận hoặc từ chối yêu cầu ngoại lệ của Manager.

## Luồng xử lý
```text
Trình duyệt -> wpsm-api.js (adminLoaders / adminActions) -> Web proxy /api/wpsm/admin/* -> API (role Admin) -> AdminRepository -> SQL Server
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `WPSM.Web/Areas/Admin/Pages/*.cshtml` | 10 trang A-01, A-09..A-16, A-18 | Chỉ giữ khung; A-17 là dialog trong A-16 (`/A17` chuyển về `/A16`) |
| `WPSM.Web/Areas/Admin/Pages/Shared/_AdminHeader.cshtml`, `_ReportFilter.cshtml` | Phần dùng chung | Bộ lọc ngày của 4 trang báo cáo |
| `WPSM.Web/wwwroot/js/wpsm-api.js` | Khối "Admin A-01, A-09..A-18" | `adminLoaders` chạy theo `data-wpsm-screen`; nút có `data-action` đi qua listener click chung |
| `src/API/Program.cs` | Nhóm `/admin/*` | Cả nhóm `RequireRole("Admin")`; `PhotoFile` dùng chung với ảnh của Customer |
| `src/Application/Persistence/IAdminRepository.cs` | Interface + DTO | |
| `src/Infrastructure/Persistence/Repositories/AdminRepository.cs` | Truy vấn và ghi | Mỗi thao tác ghi gói trong một `SaveChanges` |
| `Database/Updates/20261103_AdminScreens.sql` | Schema | Thêm `Complaints.EscalatedAt/ResolvedBy/ResolvedAt` và bảng `ExceptionRequests` |

**Cách tính chỉ số** (theo SDS 4.5):
- **Công suất sảnh:** số tiệc trong khoảng ngày ÷ (số ca của sảnh × số ngày).
- **Doanh thu thuần:** tổng thanh toán `Paid` có ngày thanh toán trong khoảng. Bảng theo tháng thêm giá trị gốc, chênh lệch CR đã duyệt và số còn phải thu của các tiệc diễn ra trong tháng.
- **Thống kê CR:** đếm CR tạo trong khoảng ngày. Thời gian thương lượng tính từ lúc tạo đến lần duyệt thứ hai (CR Approved), hoặc đến dòng `CRHistories` cuối (CR Rejected).
- **"CR đang thương lượng" ở A-01:** đếm CR có trạng thái `Negotiating`.

**Giờ:** mọi cột `DATETIME2` được coi là UTC (giống `SYSUTCDATETIME()`); API trả kèm hậu tố `Z` và trình duyệt đổi sang UTC+7. `DeadlineTime` của `DayOfTasks` cũng theo giả định này; JOB-04 khi làm cần ghi deadline theo UTC.

**Biểu đồ:** mỗi biểu đồ chỉ có một dãy số liệu nên dùng một màu, không có legend, có nhãn giá trị và tooltip trên từng cột; bảng bên cạnh là phần dữ liệu đầy đủ.

## Quy tắc nghiệp vụ và quyền
- **GBR-12:** Admin chỉ xem số liệu tổng hợp, ảnh và các mục đã chuyển cấp; mọi endpoint `/admin/*` trả 403 với Manager và Customer.
- **UC-46:** quyết định bắt buộc, tối đa 1000 ký tự. Khi giải quyết, khiếu nại chuyển sang `Resolved`, lưu người và thời điểm giải quyết, rồi gửi thông báo cho Manager và Khách hàng.
- **UC-47:** ghi chú quyết định bắt buộc cho cả chấp thuận và từ chối, tối đa 300 ký tự. Tài liệu có chỗ ghi "tùy chọn khi chấp thuận"; tôi theo field table, UC-47 và SDS. Mỗi yêu cầu chỉ được quyết định một lần.
  - **Chấp thuận miễn phí phạt:** `PenaltyFee = 0`, ghi `CRHistories` (GBR-13) và thông báo cho Manager.
  - **Chấp thuận xung đột tài nguyên:** cập nhật `ResourceAllocations` với các cờ audit (GBR-09).
  - **Từ chối:** không đổi allocation.

## Cách kiểm tra
```powershell
$env:Hangfire__Enabled='false'; powershell -File tools/e2e/run.ps1
```
`tools/e2e/admin.js` có 35 kiểm tra, tự tạo dữ liệu mẫu trên `WPSM_E2E_Test` và bấm nút thật:
- **Đăng nhập:** đăng nhập Admin xong vào thẳng A-01.
- **Hiển thị:** đủ KPI, cảnh báo và ảnh trên A-01; báo cáo A-09 đến A-12 đều có số liệu; bộ lọc ở A-13 hoạt động; A-14 đánh dấu ảnh tải trễ.
- **Luồng lỗi:** khoảng ngày `from > to` bị chặn ở cả form lẫn API; để trống quyết định hoặc ghi chú đều bị chặn; quyết định lại một yêu cầu đã xử lý trả 400.
- **Kiểm tra trong database:** giải quyết khiếu nại tạo đủ 2 thông báo; chấp thuận ngoại lệ làm phí phạt về 0 và có dòng lịch sử CR; từ chối ngoại lệ giữ nguyên allocation.
- **Quyền:** Manager bị chặn ở cả API lẫn trang `/A01`.

`screens.js` quét thêm toàn bộ màn Admin mới.

## Hạn chế và việc còn lại
- **Chưa có màn tạo yêu cầu ngoại lệ:** phía Manager (M-08, M-22) chưa làm, nên dữ liệu A-18 hiện chỉ đến từ SQL.
- **Xung đột tài nguyên không gửi thông báo:** `CK_Notifications_Type` chưa có loại thông báo phù hợp.
- **Chưa xuất được báo cáo:** A-09 chưa có nút xuất Excel/PDF như mô tả trong SRS.
- **Ảnh minh chứng chưa thật:** chưa có màn upload (M-17); ảnh test được ghi thẳng vào database.
