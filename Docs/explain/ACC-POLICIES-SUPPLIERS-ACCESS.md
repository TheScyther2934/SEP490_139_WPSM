# [ACC-POLICIES-SUPPLIERS-ACCESS] Kế toán xem được Chính sách và Nhà cung cấp (chỉ đọc)

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-12 · **Tài liệu:** Ngoài SRS/SDS (mở rộng theo yêu cầu người dùng, actor gốc của A-06..08 là Admin)

## Chức năng này làm gì
- Kế toán xem được màn "Chính sách" (`/accountant/policies`, A-06..A-08: % đặt cọc, khung giờ đặt hợp đồng, mốc khóa dịch
  vụ, hạn đặt nhà cung cấp, hạn tất toán, hotline) — chỉ đọc, giống cách Kế toán đã xem Catalog/Combo/Khung giá
  (ACC-CATALOG-ACCESS) và Sảnh tiệc (HALLS-ACCOUNTANT-ACCESS).
- Kế toán xem được màn "Nhà cung cấp" (`/accountant/suppliers`, SUPPLIER-PAYMENT: danh mục nhà cung cấp dùng chung giữa
  các sự kiện) — chỉ đọc. Dùng chung component với `/admin/suppliers`.
- **Phần mở rộng thêm (cùng ngày, theo yêu cầu tiếp theo của người dùng):** Kế toán xem được màn "Loại dịch vụ"
  (`/accountant/service-categories`, A-22) — chỉ đọc; nút "Quản lý danh mục" ở trang Bảng dịch vụ giờ hiện cho cả Kế toán
  (đổi chữ thành "Xem danh mục"), nhưng nút "Quy tắc sinh nhiệm vụ điều phối" vẫn ẩn (màn đó vẫn Admin-only).
- **Giao diện Kế toán đồng bộ với Admin:** gộp "Tất toán" và "Vấn đề thanh toán" vào nhóm menu "Thanh toán" (đỡ dàn trải
  thanh điều hướng); bỏ chữ "· Kế toán" khỏi logo trên thanh nav — logo giờ chỉ còn "WPSM", giống hệt Admin (trước đó
  Admin dùng `brand="WPSM"` còn Kế toán dùng `brand="WPSM · Kế toán"`, 2 chuỗi khác nhau không có lý do nghiệp vụ).
- **Phần mở rộng thứ ba (cùng ngày, theo yêu cầu "admin và kế toán nhìn nó phải tương đối về cả UI kể cả thanh navbar"):**
  gộp 8 màn Bảng dịch vụ/Loại dịch vụ/Combo dịch vụ/Khung giá/Sảnh tiệc/Nhà cung cấp/Tài nguyên/Chính sách vào chung 1
  nhóm "Danh mục" — **cùng tên nhóm, cùng icon, cùng thứ tự** ở cả `AdminLayout.jsx` và `AccountantLayout.jsx` (trước đó
  Admin để 5 màn này đứng rời rạc còn Kế toán để 4 màn đứng rời, mỗi bên icon khác nhau cho cùng 1 màn — ví dụ "Khung
  giá" Admin dùng `PriceChangeIcon` còn Kế toán dùng `PriceCheckIcon`). Admin giảm từ 12 xuống 8 mục trên thanh nav,
  Kế toán giảm từ 10 xuống 6 mục; 2 thanh nav giờ chỉ khác nhau ở các nhóm/mục Admin-only (Tổng quan, Giám sát, Hệ
  thống, và 2 mục riêng trong nhóm Thanh toán: Phân công quản lý, Kết nối SePay).
- Backend đã cho phép Accountant đọc Policies/Suppliers từ trước (không sửa gì ở API). Riêng Service Categories bản đầy
  đủ (gồm cả loại ngừng dùng) trước đó chỉ `RequireRole("Admin")` — đã mở thêm `"Accountant"` (giống cách đã làm với
  `/admin/packages`).
- **Phần mở rộng thứ hai (cùng ngày):** Kế toán xem được màn "Tài nguyên" (`/accountant/resources`, RESOURCE-STATUS —
  kho thiết bị dùng chung máy chiếu/ghế/loa…) — chỉ đọc. Ban đầu đề xuất **không mở** màn này (thuần vận hành, không
  liên quan tiền) nhưng người dùng xác nhận muốn mở, nên làm theo đúng mẫu các màn trên; `GET /admin/resources` trước
  đó chỉ `RequireRole("Admin")` — đã mở thêm `"Accountant"`.

## Luồng xử lý
```text
Admin/Kế toán -> GET /policies (không giới hạn role) -> PolicyCards (readOnly ẩn nút "Chỉnh sửa chính sách")
Admin/Kế toán -> GET /admin/suppliers (đọc: Manager, Admin, Accountant) -> SupplierTable (readOnly ẩn cột Thao tác)
Admin/Kế toán -> GET /admin/service-categories (đọc: Admin, Accountant — vừa mở thêm) -> CategoryTable (readOnly ẩn cột Thao tác)
Admin/Kế toán -> GET /admin/resources (đọc: Admin, Accountant — vừa mở thêm) -> ResourceTable (readOnly ẩn cột Thao tác)
Admin         -> PUT /policies, POST /admin/suppliers..., POST/PUT /admin/service-categories, POST/PUT /admin/resources... (Admin only) -> ghi
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Client/src/routes/paths.js` | Route | Chuyển `policies`, `suppliers` từ object `admin: {...}` vào hàm chung `office()` — tự có cả `PATHS.admin.*` và `PATHS.accountant.*`, URL của Admin không đổi |
| `src/Client/src/routes/AppRoutes.jsx` | Route | Thêm `<Route path="policies" element={<Policies />} />` và `<Route path="suppliers" element={<AdminSuppliers />} />` dưới `/accountant` — dùng lại đúng component Admin (`AdminSuppliers`, không phải `Suppliers` của Manager — 2 tên khác nhau trỏ 2 component khác nhau) |
| `src/Client/src/layouts/AccountantLayout.jsx` | UI | Thêm 2 mục menu "Chính sách" và "Nhà cung cấp" |
| `src/Client/src/pages/admin/Policies/index.jsx` | UI | Thêm `useIsAccountant()`; truyền `readOnly` cho `PolicyCards`; không render `PolicyDialog` khi `readOnly` |
| `src/Client/src/pages/admin/Policies/components/PolicyCards.jsx` | UI | Thêm prop `readOnly`, ẩn nút "Chỉnh sửa chính sách" khi `readOnly` |
| `src/Client/src/pages/admin/Suppliers/index.jsx` | UI | Thêm `useIsAccountant()`; ẩn nút "Thêm nhà cung cấp"; truyền `readOnly` cho `SupplierTable`; không render `SupplierDialog`/`TextDialog` đổi trạng thái khi `readOnly` |
| `src/Client/src/pages/admin/Suppliers/components/SupplierTable.jsx` | UI | Thêm prop `readOnly`, ẩn cột "Thao tác" (header + từng dòng), `colSpan` dòng rỗng đổi `6` → `5` khi `readOnly` — theo đúng mẫu `HallTable.jsx` |
| `src/API/Endpoints/PackageEndpoints.cs` | API | `GET /admin/service-categories` (bản đầy đủ) chuyển sang nhóm `adminRead` (role Admin, Accountant); `POST`/`PUT` vẫn ở nhóm `admin` (Admin only) |
| `src/Client/src/pages/admin/ServiceCategories/index.jsx` | UI | Thêm `useIsAccountant()`; dùng `useOfficePaths()` thay cho hardcode `PATHS.admin.catalog` (đúng L-34 — màn dùng chung Admin/Accountant không được gắn cứng `PATHS.admin`); ẩn nút "Thêm danh mục", link "Quy tắc sinh nhiệm vụ điều phối" và `CategoryDialog` khi `readOnly` |
| `src/Client/src/pages/admin/ServiceCategories/components/CategoryTable.jsx` | UI | Thêm prop `readOnly`, ẩn cột "Thao tác" — theo đúng mẫu `SupplierTable`/`HallTable` |
| `src/Client/src/pages/admin/Catalog/components/CatalogFilters.jsx` | UI | Nút "Quản lý danh mục" đổi từ `PATHS.admin.serviceCategories` (hardcode) sang `useOfficePaths().serviceCategories`, hiện cho cả Kế toán (chữ đổi thành "Xem danh mục" khi `readOnly`) |
| `src/Client/src/layouts/AccountantLayout.jsx` (cập nhật thêm) | UI | Thêm mục "Loại dịch vụ" vào nhóm "Danh mục"; gộp "Tất toán"/"Vấn đề thanh toán" vào nhóm "Thanh toán"; đổi `brand` từ `"WPSM · Kế toán"` thành `"WPSM"` cho giống Admin; thêm mục "Tài nguyên" |
| `src/API/Endpoints/OperationsEndpoints.cs` | API | `MapResourceCatalog`: tách `GET /admin/resources` sang nhóm `adminRead` (role Admin, Accountant); `POST`/`PUT`/`POST .../status` vẫn ở nhóm `admin` (Admin only) |
| `src/Client/src/pages/admin/Resources/index.jsx` | UI | Thêm `useIsAccountant()`; ẩn nút "Thêm tài nguyên"; truyền `readOnly` cho `ResourceTable`; không render `ResourceDialog`/`TextDialog` đổi trạng thái khi `readOnly` |
| `src/Client/src/pages/admin/Resources/components/ResourceTable.jsx` | UI | Thêm prop `readOnly`, ẩn cột "Thao tác" (header + từng dòng), `colSpan` dòng rỗng đổi `6` → `5` khi `readOnly` — theo đúng mẫu `SupplierTable`/`HallTable` |
| `src/Client/src/layouts/AdminLayout.jsx` (cập nhật thêm) | UI | Gộp Sảnh tiệc/Nhà cung cấp/Tài nguyên/Chính sách (trước đứng rời) và thêm Loại dịch vụ vào nhóm "Danh mục" (trước chỉ có Bảng dịch vụ/Combo/Khung giá); đổi "Combo" → "Combo dịch vụ" cho khớp chữ bên Kế toán |
| `src/Client/src/layouts/AccountantLayout.jsx` (cập nhật lần 2) | UI | Đổi icon 4 mục cũ trong "Danh mục" (Bảng dịch vụ, Loại dịch vụ, Combo dịch vụ, Khung giá) và icon "Tất toán" cho khớp hệt Admin; gộp thêm Sảnh tiệc/Nhà cung cấp/Tài nguyên/Chính sách vào cùng nhóm "Danh mục" (trước đứng rời) |

## Quy tắc nghiệp vụ và quyền
- Đọc Chính sách: mọi role đã đăng nhập (endpoint không giới hạn role từ trước). Sửa: chỉ Admin (`RequireRole("Admin")`).
- Đọc Nhà cung cấp: Manager, Admin, Accountant (nhóm `supplierReaders` có từ trước). Thêm/sửa/đổi trạng thái: chỉ Admin.
- Đọc Loại dịch vụ (bản đầy đủ, A-22): Admin, Accountant (vừa mở). Thêm/sửa: chỉ Admin. Danh sách rút gọn công khai
  (`GET /service-categories`, chỉ loại đang dùng, dùng cho các ô chọn) không đổi — đã không giới hạn role từ trước.
- Đọc Tài nguyên (kho thiết bị dùng chung): Admin, Accountant (vừa mở). Thêm/sửa/đổi trạng thái: chỉ Admin. Việc phân
  bổ tài nguyên cho từng sự kiện (Lịch tài nguyên, M-21) là màn riêng của Manager, không đổi gì ở task này.
- Không có quy tắc nghiệp vụ mới — chỉ mở route điều hướng, mở thêm 1 role đọc ở backend, và ẩn hành động ghi ở giao
  diện; không đổi hành vi tính toán hay validate.

## Cách kiểm tra
- `dotnet build WPSM.sln -v q --nologo -o <thư mục tạm>` (chạy nhiều lần qua các bước mở rộng): 0 lỗi mỗi lần (build ra
  thư mục tạm vì API đang chạy ở cổng 5128 — L-03).
- `npm run build` (src/Client, chạy nhiều lần): 0 lỗi, sinh `../API/wwwroot/assets/Suppliers-*.js`, `ServiceCategories-*.js` mới.
- Đã khởi động lại API (cổng 5128) 2 lần để nạp đổi role ở `PackageEndpoints.cs` và `OperationsEndpoints.cs`, mỗi lần
  kiểm tra `curl http://localhost:5128/` trả 200.
- Dùng Chrome DevTools MCP thử mở `http://localhost:5173/admin/resources` và `/admin/suppliers` bằng trình duyệt riêng
  của phiên làm việc này: cả hai bị chuyển về `/login` (không có session đăng nhập), không xác nhận được giao diện thật.
- Chưa test thật bằng tài khoản Kế toán/Admin thật (cùng hạn chế đã ghi ở ACC-CATALOG-ACCESS, HALLS-ACCOUNTANT-ACCESS).

## Hạn chế và việc còn lại
- Chưa test tay bằng trình duyệt thật (có đăng nhập): cần xác nhận đăng nhập Kế toán thấy nhóm "Danh mục" (8 mục, cùng
  icon Admin), nhóm "Thanh toán" (4 mục), logo chỉ còn "WPSM"; đăng nhập Admin xác nhận nhóm "Danh mục" mới (8 mục) và
  các mục/nhóm Admin-only (Tổng quan, Giám sát, Hệ thống, Phân công quản lý, Kết nối SePay) vẫn còn đủ, URL Admin không
  đổi (chỉ đổi cách sắp xếp trong menu, không đổi route).
- Không mở rộng thêm "Tổng quan" (A-01) cho Kế toán trong task này — đã nêu trong phần phân tích trước đó là trùng với
  3 màn Báo cáo Kế toán đã có, không thêm giá trị mới. Người dùng chưa yêu cầu mở thêm màn nào khác.
