# [ADMIN-UI] Giao diện Admin với thanh điều hướng ngang

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-08 · **Tài liệu:** SRS 10.1–10.5 (A-01..A-12), UC-37, UC-39, UC-40, UC-41; mockup A-01, A-02, A-03, A-06 do người dùng gửi

## Chức năng này làm gì
Khu vực Admin bỏ sidebar, thay bằng một thanh điều hướng ngang màu xanh đậm ở trên cùng, giống mockup. Các màn dùng tiêu đề lớn, thẻ số liệu to, bảng có viền và nền tiêu đề xám. Manager và Customer vẫn giữ giao diện cũ.

## Luồng xử lý
```text
/admin/* -> RequireRole(Admin) -> AdminLayout
  AdminLayout = ThemeProvider(adminTheme) + TopNavShell(items)
  TopNavShell: thanh ngang (>= 1200px) hoặc nút menu + drawer (< 1200px) -> <Outlet/> = màn A-xx
```
Không đổi API hay database.

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Client/src/adminTheme.js` | Theme riêng của Admin | Bao `AdminLayout` bằng `ThemeProvider` lồng nhau, nên dialog và menu (portal) của Admin cũng nhận theme này. Cờ `wpsm.plainHeader` báo cho `PageHeader` dùng tiêu đề lớn |
| `src/Client/src/layouts/TopNavShell.jsx` | Khung có thanh ngang | Link dùng `NavLink` nên tự có class `active` (nền trắng, chữ xanh). Màn hình hẹp ẩn link, mở bằng drawer. Bên phải có chuông thông báo và menu tài khoản (hồ sơ, đăng xuất) |
| `src/Client/src/layouts/AdminLayout.jsx` | Danh sách 9 mục Admin | Thứ tự theo SRS 10.1. Hồ sơ nằm trong menu tài khoản để thanh không quá dài |
| `src/Client/src/components/PageHeader.jsx` | Tiêu đề màn | Có `plainHeader`: tiêu đề h4 màu chữ thường, mã màn ghi nhỏ trước phụ đề. Theme khác vẫn hiện chip "Mã: …" như cũ |
| `pages/admin/Dashboard/*` | A-01 | 6 thẻ KPI (3 × 2), thẻ quá hạn hoặc khiếu nại > 0 thì số và viền trái màu đỏ. Dải cảnh báo đỏ có chấm nhấp nháy, link sang A-15 và ảnh minh chứng. Ảnh mới nhất xếp 5 cột |
| `pages/admin/Catalog/*` | A-02, A-03 | Thanh công cụ (tìm, danh mục, trạng thái, nút Thêm) nằm trên bảng. Bộ lọc và trang ở query string (`q`, `category`, `status`, `page`); ô tìm giữ state riêng rồi đẩy lên URL sau 300 ms (L-18). Phân trang 10 dòng. Dialog 2 cột, trạng thái là cặp radio |
| `pages/admin/Policies/components/PolicyCards.jsx` | A-06 | Thẻ trái: NRD là con số lớn, kèm T-30 và quyết toán. Thẻ phải: bảng khoảng T-day, mức phạt, hiệu lực |
| `pages/admin/PriceFrames/*` | A-04 | Cùng kiểu thẻ + thanh công cụ + bảng có cột Mã như A-02 |
| `components/reports/BarChart.jsx`, `components/PhotoCard.jsx` | Báo cáo, ảnh | Bỏ màu cứng, dùng màu theme (`primary.main`, `action.hover`) |

## Quy tắc nghiệp vụ và quyền
- Không đổi nghiệp vụ. Kiểm tra form A-03 giữ nguyên (SRS 10.2). Quyền vẫn do `RequireRole` và API (GBR-12).
- Nút bật/tắt dịch vụ vẫn là nút cuối của dòng `[data-item]`, vì test operations dựa vào điều này.

## Cách kiểm tra
`powershell -File tools/e2e/run.ps1`. Bộ React kiểm tra thêm: thanh ngang có 9 link, link của màn hiện tại có class active, không còn sidebar cố định, A-01 có 6 thẻ và dải cảnh báo, A-02 có cột Mã, ô tìm và bộ lọc trạng thái nằm trên URL, F5 giữ ô tìm, A-03 có cặp radio, A-06 phạt hiển thị dạng bảng, màn hình 800px ẩn link và mở được drawer. Đặt `SHOTS_DIR` thì test lưu ảnh chụp từng màn.

`run.ps1` xóa `API.staticwebassets.runtime.json` sau khi build client. Nếu còn file này, API test (môi trường Development) sẽ phục vụ `src/API/wwwroot` cũ thay vì bản vừa build, và test chạy trên giao diện cũ (I-019, L-20). Với MUI 9, `id` của TextField select gắn vào phần tử combobox hiển thị, nên test bấm thẳng `#catalogStatusFilter`.

## Hạn chế và việc còn lại
- Các màn A-09..A-18 chỉ đổi qua theme (màu, bảng, tiêu đề), chưa vẽ lại bố cục vì chưa có mockup.
- Mockup Customer (C-01) chưa làm; người dùng mới yêu cầu Admin.

## Sửa 2026-12-01: thẻ "Sự kiện sắp tới" mở được danh sách (I-031)
SRS 10.1 yêu cầu mỗi thẻ KPI mở màn chi tiết, nhưng thẻ "Sự kiện sắp tới (30 ngày)" trong `KpiGrid.jsx` không có `to`, nên không nhấn được (5 thẻ còn lại đều có).
- Thẻ giờ mở `/admin/projects?status=Active&from=<hôm nay>&to=<hôm nay + 30>&sort=eventDate`: danh sách sự kiện, ngày cưới sớm nhất lên đầu.
- `Active` là **giá trị lọc**, không phải trạng thái lưu trong database: gồm sự kiện "Đang điều chỉnh" và "Đã chốt" (`EventStatus.ActiveFilter`). Bộ lọc trạng thái có thêm lựa chọn "Đang chuẩn bị (điều chỉnh, đã chốt)".
- Thẻ đếm theo đúng điều kiện đó (`AdminRepository.GetDashboardAsync`). Trước đây thẻ loại "Đã hủy" và "Đã đóng"; với ngày từ hôm nay trở đi thì kết quả như nhau. Dùng chung một điều kiện để con số trên thẻ luôn bằng số dòng của danh sách, kể cả khi có sự kiện đã hủy trong 30 ngày tới.
- Kiểm tra: `node tools/e2e/admin-dashboard.js` (API Development + seed, database tạm): 6/6. Thẻ là link; URL đúng bộ lọc; số dòng bằng số trên thẻ; có nhãn bộ lọc; không có sự kiện đã hủy hay đã đóng (seed có `WPSM-DEMO-04` đã hủy trong 30 ngày tới); không lỗi trang.
