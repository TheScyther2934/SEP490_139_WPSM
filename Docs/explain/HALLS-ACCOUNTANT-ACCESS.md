# [HALLS-ACCOUNTANT-ACCESS] Bỏ cột "Sự kiện sắp tới" ở Quản lý sảnh tiệc; Kế toán xem được Sảnh tiệc

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-10 · **Tài liệu:** Ngoài SRS/SDS (mở rộng theo yêu cầu người dùng)

## Chức năng này làm gì
- Bảng "Quản lý sảnh tiệc" (A-20, `/admin/halls`) không còn hiện cột "Sự kiện sắp tới" — chỉ bỏ hiển thị, quy tắc chặn
  không cho ngừng hoạt động một sảnh còn sự kiện sắp diễn ra (hộp thoại xác nhận) vẫn giữ nguyên (đã hỏi và chốt với người dùng).
- Kế toán xem được màn "Sảnh tiệc" (chỉ đọc), giống cách Kế toán đã xem Catalog/Combo/Khung giá (ACC-CATALOG-ACCESS):
  `/accountant/halls`, dùng chung component với `/admin/halls`.

## Luồng xử lý
```text
Admin/Kế toán -> GET /admin/halls (đọc: Admin + Accountant) -> HallTable (readOnly ẩn cột Thao tác)
Admin         -> POST/PUT /admin/halls... (Admin only) -> ghi
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/API/Endpoints/HallEndpoints.cs` | API | Tách `GET /admin/halls` sang nhóm `adminRead` (role Admin, Accountant); `POST`/`PUT` vẫn ở nhóm `admin` (Admin only) |
| `src/Client/src/routes/paths.js` | Route | Chuyển `halls` từ `admin: {...}` vào hàm chung `office()` — tự có cả `PATHS.admin.halls` và `PATHS.accountant.halls` |
| `src/Client/src/routes/AppRoutes.jsx` | Route | Thêm `<Route path="halls" element={<Halls />} />` dưới `/accountant` (dùng chung component `Halls`) |
| `src/Client/src/layouts/AccountantLayout.jsx` | UI | Thêm mục "Sảnh tiệc" vào menu Kế toán |
| `src/Client/src/pages/admin/Halls/index.jsx` | UI | Thêm `useIsAccountant()`; ẩn nút "Thêm sảnh" và 2 dialog sửa/đổi trạng thái khi `readOnly` |
| `src/Client/src/pages/admin/Halls/components/HallTable.jsx` | UI | Bỏ cột "Sự kiện sắp tới"; thêm prop `readOnly` ẩn cột "Thao tác" (giống `CatalogTable`) |

## Quy tắc nghiệp vụ và quyền
- Đọc danh sách sảnh: Admin và Accountant. Thêm/sửa/đổi trạng thái: chỉ Admin — đúng theo mẫu Catalog/Packages/PriceFrames
  (ACC-CATALOG-ACCESS).
- Quy tắc chặn ngừng hoạt động sảnh còn sự kiện sắp tới (`hall.upcomingEvents > 0`, `HallConfirmDialog`) không đổi — vẫn
  tính và dùng ở phía server/client, chỉ không còn hiển thị số trong bảng danh sách.

## Cách kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi.
- `npm run build` (src/Client): 0 lỗi.
- `dotnet test WPSM.sln`: 333/333 (không có test riêng — thay đổi UI/quyền đọc, tái dùng toàn bộ use case và quy tắc đã có,
  không thêm quy tắc nghiệp vụ mới).
- Đã khởi động lại API và kiểm tra khởi động sạch, không lỗi.

## Hạn chế và việc còn lại
- Chưa test thật trên Chrome (không có tài khoản Kế toán/Admin thật — cùng hạn chế đã ghi ở các chức năng trước).
