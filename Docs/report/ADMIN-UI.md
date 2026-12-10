# [ADMIN-UI] Thiết kế lại giao diện Admin theo mockup

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Giao diện React / Trung bình |
| Trạng thái | ✅ Xong (4 suite Razor cũ lỗi từ trước) |
| Tiến độ | 100% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-06 13:05 / 2026-11-08 15:24 |
| Thời gian thực tế | khoảng 1 giờ (13:05–13:35 ngày 06/11, 15:00–15:24 ngày 08/11) |
| Git | Chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu: SRS 10.1–10.5, mockup A-01, A-02, A-03, A-06
- [x] Code xong, build 0 lỗi: `vite build` 0 lỗi
- [x] Test tự động đạt: `react.js` đạt trong `run.ps1` lúc 15:24
- [x] Chạy với phụ thuộc thật: API + SQL LocalDB `WPSM_E2E_Test` + Chrome
- [x] Có file giải thích: [admin-ui.md](../explain/admin-ui.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-06 13:05 | Người dùng gửi mockup A-01, A-02, A-03, A-06: thanh điều hướng ngang, không sidebar, tiếng Việt | Bắt đầu; đọc layout, theme, các màn admin, e2e liên quan, SRS 10.1–10.4 |
| 2026-11-06 13:08–13:18 | `adminTheme.js`, `TopNavShell.jsx`, `AdminLayout.jsx`, `PageHeader` (plainHeader), A-01, A-02/A-03, A-04, A-06, màu BarChart/PhotoCard | `vite build` lỗi: icon `CheckCircleOutline` không có trong bản MUI đang dùng → đổi `CheckCircleOutlineOutlined`; build 0 lỗi |
| 2026-11-06 13:18–13:23 | Thêm 14 kiểm tra vào `tools/e2e/react.js` (thanh ngang, active, không sidebar, KPI, query string A-02, radio A-03, bảng A-06, drawer 800px) và ảnh chụp khi có `SHOTS_DIR`; viết `docs/explain/admin-ui.md`; chạy `run.ps1` | Lần 1: React dừng ở `#catalogStatusFilter`, operations lỗi M-11. Cả hai do test thao tác ngay sau `goto` khi trang còn khôi phục phiên (`RequireRole` đang hiện vòng tải). Ảnh A-01, A-02 đúng bố cục |
| 2026-11-06 13:27 | Sửa test: `chooseOption` và M-11 chờ phần tử xuất hiện; chạy lại `run.ps1` | Lần 2 bị gián đoạn (máy ngủ, Chrome mất kết nối ở bộ quét màn hình Razor); React vẫn không thấy `#catalogStatusFilter` sau 8 giây |
| 2026-11-08 15:00–15:18 | Chạy riêng bộ React bằng script tạm, in id trong DOM thật | DOM chỉ có id tự sinh: API test đang phục vụ bản `src\API\wwwroot` ngày 06/11 qua `API.staticwebassets.runtime.json` (Development). Sửa `run.ps1` xóa file này ([I-019](../issues/ISSUE_TRACKER.md), L-20). Còn lỗi bấm link drawer khi đang trượt vào → chờ hết hiệu ứng. Bộ React đạt; xem ảnh A-01, A-02, A-03, A-06, màn 800px |
| 2026-11-08 15:20–15:24 | `npm run build` lại vào `src\API\wwwroot`; chạy toàn bộ `run.ps1` | React, operations, Admin, quét màn hình (0 lỗi), seeder đạt; 4 suite Razor cũ lỗi như trước |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Đổi màu chỉ cho Admin | Sửa `theme.js` chung / theme riêng lồng `ThemeProvider` | Theme riêng: Manager và Customer không bị ảnh hưởng |
| Bỏ sidebar | Sửa `PortalShell` có tùy chọn / tạo `TopNavShell` | Layout mới: `PortalShell` vẫn phục vụ Manager, Customer; mỗi file một kiểu khung, dễ đọc |
| Thanh 9 mục trên màn hẹp | Cuộn ngang / gập vào drawer | Dưới 1200px gập vào drawer, trên đó thanh ngang (có cuộn ngang dự phòng) |
| Mã màn trong tiêu đề | Bỏ / giữ chip / ghi nhỏ | Ghi nhỏ trước phụ đề: giữ liên kết SRS mà không làm rối tiêu đề như mockup |
| Phân trang A-02 | Phân trang API / phân trang client | Client: API trả cả danh mục (vài chục dòng); trang để trên query string |

## Vấn đề gặp phải
- [I-019](../issues/ISSUE_TRACKER.md): `run.ps1` phục vụ giao diện cũ do static web assets của môi trường Development. Bài học L-20.
- Test thao tác ngay sau khi tải trang, lúc phiên đang khôi phục; test bấm link drawer khi drawer đang trượt.

## Kết quả kiểm tra
- `vite build` 0 lỗi. Không đổi backend.
- `run.ps1` lúc 2026-11-08 15:24: React đạt (thêm 21 kiểm tra giao diện Admin), operations đạt, Admin (Razor) đạt, quét màn hình 0 lỗi, seeder I-018 đạt. 4 suite lỗi có từ trước, không liên quan: integration, C-09, M-05 (selector Razor cũ), SMTP.
- Đã xem bằng mắt ảnh chụp A-01, A-02, A-03, A-06 ở 1440px và A-06 ở 800px.
- Chưa test: A-09..A-18 chỉ đổi theme, chưa có kiểm tra bố cục riêng; chưa thử trên trình duyệt khác Chrome.

## Việc còn lại
- Vẽ lại A-09..A-18 khi có mockup.
- Mockup Customer (C-01) nếu người dùng muốn áp dụng cùng kiểu.
- Chưa commit.
