# [ACC-CATALOG-ACCESS] Cho Kế toán xem Catalog/Packages/PriceFrames

**Trạng thái:** 🔄 Đang làm (chưa test thật — xem Hạn chế) · **Ngày:** 2026-12-09 · **Tài liệu:** A-02, A-03, A-04, A-05 (SRS 10.2, 10.3 — actor gốc là "Admin"; mở thêm cho Accountant là mở rộng ngoài SRS, theo yêu cầu trực tiếp cuongnqhe173086)

## Chức năng này làm gì
Kế toán (role `Accountant`) xem được 3 trang Danh mục dịch vụ, Combo dịch vụ, Khung giá tại `/accountant/catalog`, `/accountant/packages`, `/accountant/price-frames` — cùng dữ liệu Admin thấy ở `/admin/...`, nhưng **chỉ xem, không sửa** (không có nút Thêm/Sửa/Ngừng dùng). Admin vẫn là người duy nhất thêm/sửa/xóa.

## Luồng xử lý
```text
Trình duyệt (role Accountant) -> React Catalog/Packages/PriceFrames (dùng lại component của Admin)
  -> configurationService / adminService (axios)
  -> ConfigurationEndpoints.cs / PackageEndpoints.cs / OperationsEndpoints.cs
  -> Application/UseCases/Configuration -> Infrastructure (ConfigurationRepository, ConfigurationAdminRepository)
  -> PostgreSQL (không đổi schema)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/API/Endpoints/PackageEndpoints.cs` | Endpoint packages | Tách `GET /admin/packages` (danh sách đầy đủ, kể cả ngừng dùng) ra khỏi group `RequireRole("Admin")`, đặt group riêng `RequireRole("Admin","Accountant")`. Các route ghi (POST/PUT) vẫn ở group Admin-only cũ. |
| `src/API/Endpoints/OperationsEndpoints.cs` | Endpoint catalog/price-frame history | Tương tự: tách `GET /price-frames/history/{itemId}` ra group riêng cho phép Accountant đọc lịch sử giá. `PUT /catalog/{id}`, `POST /catalog/{id}/status` giữ Admin-only. |
| `src/API/Endpoints/ConfigurationEndpoints.cs` | Endpoint catalog/price-frames/policies | Không đổi — `GET /catalog`, `GET /price-frames`, `GET /policies` đã `RequireAuthorization()` không giới hạn role từ trước, nên Accountant đã đọc được các route này sẵn. |
| `src/Client/src/routes/paths.js` | Đường dẫn URL | Chuyển `catalog`, `packages`, `priceFrames` từ object `admin{}` riêng vào hàm `office()` dùng chung — để `PATHS.accountant.catalog` v.v. tự có, không đổi URL cũ của Admin. |
| `src/Client/src/routes/AppRoutes.jsx` | Khai báo route | Thêm 3 route `catalog`, `packages`, `price-frames` dưới nhánh `/accountant`, dùng lại đúng component `Catalog`/`Packages`/`PriceFrames` đã import cho Admin. |
| `src/Client/src/layouts/AccountantLayout.jsx` | Menu điều hướng Kế toán | Thêm mục "Danh mục" với 3 mục con. |
| `src/Client/src/pages/admin/Catalog/`, `Packages/`, `PriceFrames/` (`index.jsx` + bảng con) | Màn hình dùng chung | Thêm `readOnly = useIsAccountant()` (hook đã có từ trước, dùng ở các màn hợp đồng/tất toán — L-34), truyền xuống bảng để ẩn cột/nút Thao tác, ẩn nút Thêm/Sửa, ẩn nút "Quản lý danh mục" (route đó vẫn Admin-only, không mở). |

## Quy tắc nghiệp vụ và quyền
- Kế toán: chỉ đọc 3 trang này. Mọi hành động ghi (thêm dịch vụ, đổi khung giá, tạo/sửa combo, đổi trạng thái) vẫn yêu cầu role Admin ở cả backend và ẩn nút ở frontend.
- `GET /price-frames/history/{itemId}` trước đây Admin-only dù chỉ đọc — đã mở cho Accountant vì màn Khung giá của Accountant cũng cần xem lịch sử.
- Không đổi quyền của màn "Quản lý danh mục dịch vụ" (`/admin/service-categories`) — vẫn Admin-only, nút ẩn khỏi Accountant.

## Cách kiểm tra
- `dotnet build WPSM.sln -v q --nologo` (build vào thư mục tạm vì API đang chạy khóa file — L-03): 0 lỗi.
- `cd src/Client && npm run build`: build thành công, 0 lỗi.
- **Chưa test thật bằng trình duyệt** — xem Hạn chế.

## Hạn chế và việc còn lại
- API dev (PID 3624) đang chạy bản code cũ (trước khi sửa `PackageEndpoints.cs`/`OperationsEndpoints.cs`); tắt process này bị auto-mode chặn ("Destructive or Unwanted Actions"), đã hỏi người dùng xác nhận trước khi tắt/chạy lại.
- Chưa đăng nhập thử bằng tài khoản Accountant để xác nhận: (1) 3 trang hiện đúng dữ liệu, không có nút sửa; (2) tài khoản Admin không đổi hành vi; (3) gọi trực tiếp API ghi (PUT/POST) bằng token Accountant vẫn bị 403.
- Chưa thêm vào `tools/e2e/` — nằm trong "việc còn lại" vì cần restart API trước.
