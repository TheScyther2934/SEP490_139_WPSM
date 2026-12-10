# [A-20] Quản lý sảnh tiệc

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-30 · **Tài liệu:** Ngoài SRS (như A-19). Đối chiếu SDS bảng `Halls` (Name UNIQUE, Min/MaxCapacity, BasePrice ≥ 0, Status Active/Inactive) và `Slots`; ràng buộc trong `InitialPostgresExtras.cs` (`CK_Slots_SlotName` chỉ Lunch/Evening, `CK_Slots_Time`). Liên quan I-029 (tiền sảnh) và L-25.

## Chức năng này làm gì
Admin vào menu **Sảnh tiệc** (`/admin/halls`) để xem mọi sảnh, thêm sảnh, sửa tên, sức chứa, giá sảnh, chọn ca Trưa/Tối, và ngừng hoặc mở lại sảnh. Giá sảnh là giá của dòng "Thuê sảnh" khi Manager ký hợp đồng mới. Trước đây sảnh chỉ tạo được bằng dữ liệu mẫu.

## Luồng xử lý
```text
pages/admin/Halls -> adminService (getHalls/createHall/updateHall/setHallStatus)
  -> /api/wpsm/admin/halls (HallEndpoints, chỉ Admin)
  -> ListHalls / AddHall / UpdateHall / SetHallStatus (Application/UseCases/Halls)
  -> HallPolicy (Domain/Rules) + Hall.Create/Edit/SetActive/AddSlot (Domain/Entities/Hall.Domain.cs)
  -> HallStore (Infrastructure/UseCases) -> bảng Halls, Slots
Nhật ký thao tác: AuditSaveChangesInterceptor tự ghi, không cần code thêm.
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/HallPolicy.cs` | Quy tắc thuần | Kiểm tra tên/sức chứa/giá; `NormalizeSlots` nhận "Trưa"/"Tối"/"Lunch"/"Evening", bỏ trùng, xếp theo thứ tự chuẩn, bắt buộc ≥ 1 ca; giờ ca chuẩn `StandardSlots` (Trưa 11:00–14:00, Tối 17:30–21:30); thông báo chặn bỏ ca và chặn ngừng sảnh |
| `src/Domain/Entities/Hall.Domain.cs` | Hành vi của entity | `AddSlot` luôn lấy giờ chuẩn, nên không có đường nào đổi giờ ca |
| `src/Application/UseCases/Halls/HallUseCases.cs` | 4 use case + `IHallStore` | `UpdateHall` so danh sách ca: ca thiếu thì thêm giờ chuẩn, ca bị bỏ thì phải chưa từng có sự kiện. `SetHallStatus` chỉ kiểm tra sự kiện sắp tới khi ngừng |
| `src/Application/Persistence/HallContracts.cs` | `AdminHallView`, `AdminHallSlotView`, `HallCommand` | `used` của ca là "đã có sự kiện tham chiếu" (kể cả sự kiện đã hủy) |
| `src/Infrastructure/UseCases/HallStore.cs` | Truy vấn | Trùng tên so không phân biệt hoa thường. "Sự kiện sắp tới" = cùng sảnh, ngày cưới ≥ hôm nay (giờ Việt Nam), chưa hủy |
| `src/API/Endpoints/HallEndpoints.cs` | 4 endpoint | `GET/POST /admin/halls`, `PUT /admin/halls/{id}`, `PUT /admin/halls/{id}/status`; nhóm `RequireRole("Admin")` |
| `src/API/DevelopmentDatabaseSeeder.cs` | Dữ liệu mẫu | Chỉ tạo sảnh chưa có (kèm 2 ca). Sảnh đã có giữ nguyên như Admin đặt; trước đây seeder thêm lại ca thiếu mỗi lần API khởi động |
| `src/Client/src/pages/admin/Halls/` | Màn hình | `index.jsx` lắp ghép, lọc theo tên và trạng thái trên URL; `HallTable` (nút bật/tắt luôn cuối dòng cho e2e), `HallDialog` (ca đã có sự kiện bị khóa ô chọn, cảnh báo khi đổi giá), `HallConfirmDialog` (sảnh còn sự kiện sắp tới thì chỉ giải thích, không có nút xác nhận) |
| `routes/paths.js`, `AppRoutes.jsx`, `layouts/AdminLayout.jsx`, `api/endpoints.js`, `services/adminService.js` | Nối màn | Menu "Sảnh tiệc" đặt trước "Bảng dịch vụ" |

Vì sao không xóa sảnh: sự kiện, lịch thiết bị và báo cáo công suất tham chiếu tới sảnh; ngừng hoạt động giữ đủ lịch sử. Vì sao bỏ ca chỉ khi chưa từng có sự kiện: bảng sự kiện có khóa ngoại tới ca (`SlotId`, `HallId`), kể cả sự kiện đã hủy.

## Quy tắc nghiệp vụ và quyền
- Tên sảnh bắt buộc, ≤ 100 ký tự, không trùng (không phân biệt hoa thường, khoảng trắng thừa được gộp).
- 0 < sức chứa tối thiểu ≤ sức chứa tối đa. Giá sảnh ≥ 0, tính theo đồng.
- Mỗi sảnh có ca Trưa và/hoặc ca Tối theo giờ chuẩn; **không đổi giờ ca** (người dùng chốt 2026-11-30).
- Đổi giá chỉ áp dụng cho hợp đồng ký sau; hợp đồng đã ký giữ đơn giá dòng "Thuê sảnh" lúc ký.
- Ngừng hoạt động: bị chặn khi còn sự kiện sắp diễn ra (thông báo nêu số sự kiện và mã sự kiện gần nhất). Sảnh ngừng không hiện ở `GET /halls` (màn tạo hợp đồng).
- Chỉ Admin quản lý. Manager và Khách gọi `/admin/halls` nhận 403; Manager vẫn đọc sảnh đang hoạt động qua `GET /halls`.

## Cách kiểm tra
- Unit `tests/Tests/HallManagementTests.cs` (11 ca): quy tắc; thêm sảnh tạo ca giờ chuẩn và chặn trùng tên; chặn bỏ ca đã có sự kiện (kể cả đã hủy), thêm lại ca; chặn ngừng khi còn sự kiện, ngừng xong không còn trong danh sách ký hợp đồng; giá mới chỉ vào hợp đồng ký sau. Toàn bộ: 240/240.
- E2E `tools/e2e/halls.js` (24 kiểm tra) trên database tạm `wpsm_verify`, React build thật, Chrome: phân quyền 403; mở menu; form trống bị chặn; thêm sảnh chỉ ca Trưa; Manager thấy sảnh mới; trùng tên, sức chứa sai, không có ca bị từ chối; sửa giá trên giao diện; ký hợp đồng ở sảnh mới dùng giá mới; chặn bỏ ca đã đặt; chặn ngừng sảnh còn sự kiện (API và hộp thoại); ngừng sảnh trống trên giao diện, sảnh biến mất khỏi danh sách ký; mở lại.
- `tools/e2e/hall-price.js` chạy lại: 13/13.

## Hạn chế và việc còn lại
- Chưa có ảnh, mô tả sảnh. Không thêm loại ca khác ngoài Trưa/Tối (cần migration bỏ `CK_Slots_SlotName`).
- Không có chức năng chuyển sự kiện sang sảnh khác; muốn ngừng sảnh còn sự kiện phải đợi sự kiện diễn ra hoặc hủy.
- Chưa thử được tình huống seeder thêm lại ca đã bỏ trên dữ liệu thật vì mọi ca của sảnh mẫu đều đã có sự kiện; chỉ xác nhận seeder chạy lại không lỗi và không tạo thêm sảnh.
- SRS chưa có màn A-20; cần bổ sung field table nếu hội đồng yêu cầu.
