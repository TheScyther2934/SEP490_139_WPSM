# [RESOURCE-STATUS] Trạng thái thiết bị/tài nguyên + quản lý CRUD

**Trạng thái:** 🔄 Đang làm (chưa migration — xem Hạn chế) · **Ngày:** 2026-12-09 · **Tài liệu:** Không có mã SRS/GBR — mở rộng ngoài SRS (như `serviceCategories`, `coordinationTaskRules` trước đó), theo yêu cầu trực tiếp cuongnqhe173086 sau khi xem `/manager/resource-calendar` và nhận thấy thiếu đường quản lý loại tài nguyên. GBR-09 (công suất tài nguyên) và UC-25/UC-26 vẫn áp dụng nguyên vẹn, chỉ thêm điều kiện "phải Active mới nhận phân bổ mới".

## Chức năng này làm gì
- Admin có màn mới "Quản lý tài nguyên" (`/admin/resources`): thêm/sửa loại thiết bị dùng chung (tên, loại, tổng số lượng), và đổi trạng thái: **Đang dùng** (Active, mặc định) / **Đang bảo trì** (Maintenance) / **Đã loại bỏ** (Retired), kèm ghi chú.
- Manager, ngay trên `/manager/resource-calendar`, có nút "Báo hỏng" cho từng tài nguyên khi phát hiện hỏng trong lúc diễn ra sự kiện, và "Đã sửa xong" để dùng lại — chỉ chuyển giữa Active và Maintenance, không tự loại bỏ (Retired là quyết định của Admin).
- Tài nguyên không Active bị ẩn khỏi danh sách chọn khi **tạo phân bổ mới**, nhưng các phân bổ đã có từ trước không bị ảnh hưởng (không tự hủy, vẫn sửa/giải phóng được bình thường).

## Luồng xử lý
```text
Admin: /admin/resources -> resourceCatalogService -> /admin/resources (API) -> AddResource/UpdateResource/SetResourceStatus -> ResourceCatalogStore -> PostgreSQL
Manager: /manager/resource-calendar -> resourceService.reportIssue -> /resources/{id}/report-issue -> ReportResourceIssue -> ResourceCatalogStore -> PostgreSQL
Phân bổ mới: AllocateResource.HandleAsync -> ResourceAllocationPolicy.EnsureActive(resource.Status) -> chặn nếu không Active
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/Resource.cs` | Entity | Thêm `Status` (bắt buộc), `StatusNote` (tùy chọn). |
| `src/Domain/Entities/Resource.Domain.cs` | Domain logic | Hằng số `Active`/`Maintenance`/`Retired`, `Create`/`Edit`/`SetStatus` — theo đúng mẫu `Configuration.Domain.cs` (ServiceCatalogItem). |
| `src/Domain/Rules/ResourceAllocationPolicy.cs` | Luật nghiệp vụ | `EnsureActive` (chặn phân bổ mới khi không Active), `ValidateCatalog` (tên/loại/số lượng), `EnsureValidStatus`. |
| `src/Application/UseCases/Resources/ResourceAllocationUseCases.cs` | Luồng phân bổ cũ | Gọi `EnsureActive` ở `AllocateResource` và `UpdateResourceAllocation` (ngay sau `LoadAsync`), **không** gọi ở `RequestResourceException`/`ReleaseResourceAllocation` — vì hai luồng này xử lý allocation đã tồn tại, không tạo phân bổ mới. |
| `src/Application/UseCases/Resources/ResourceCatalogUseCases.cs` | Use case mới | `AddResource`/`UpdateResource`/`SetResourceStatus` (Admin, mọi trạng thái) và `ReportResourceIssue` (Manager, chỉ Active↔Maintenance) — theo mẫu `ConfigurationUseCases.cs`. |
| `src/Infrastructure/UseCases/ResourceCatalogStore.cs` | Store | `GetAllAsync` (không tracking, cho màn danh sách), `GetAsync` (tracking, để sửa/đổi trạng thái), `Add`. |
| `src/API/Endpoints/OperationsEndpoints.cs` | Endpoint | `MapResourceCatalog` (mới, Admin-only: `GET/POST /admin/resources`, `PUT /admin/resources/{id}`, `POST /admin/resources/{id}/status`); thêm `POST /resources/{id}/report-issue` vào group Manager hiện có. |
| `src/Client/src/pages/admin/Resources/` | Màn Admin | `index.jsx` + `ResourceTable.jsx` (bảng, nút Sửa/Bảo trì/Dùng lại/Loại bỏ) + `ResourceDialog.jsx` (thêm/sửa) — theo mẫu `pages/admin/Halls/`. |
| `src/Client/src/pages/manager/ResourceCalendar/components/ResourceStatusList.jsx` | Màn Manager | Danh sách tài nguyên + trạng thái + nút Báo hỏng/Đã sửa xong, dùng `TextDialog` có sẵn cho ghi chú tùy chọn. |
| `src/Client/src/pages/manager/ResourceCalendar/components/AllocationDialog.jsx` | Dialog phân bổ | Lọc picker: chỉ hiện tài nguyên Active, **trừ** tài nguyên đang được chọn (để sửa allocation cũ không bị vỡ nếu tài nguyên đó sau đó chuyển Maintenance). |

## Quy tắc nghiệp vụ và quyền
- Admin: toàn quyền CRUD + đổi mọi trạng thái (kể cả Retired).
- Manager: chỉ đổi Active↔Maintenance qua "Báo hỏng"/"Đã sửa xong", không CRUD tài nguyên, không Retired.
- Phân bổ mới (`AllocateResource`, `UpdateResourceAllocation`) bị chặn khi tài nguyên không Active (MSG: "Tài nguyên đang bảo trì hoặc đã loại bỏ, không thể phân bổ."). Release và yêu cầu ngoại lệ trên allocation đã có không bị chặn.

## Cách kiểm tra
- `dotnet build WPSM.sln -o <temp>` (tránh file lock — L-03): 0 lỗi.
- `cd src/Client && npm run build`: 0 lỗi.
- **Chưa test**: chưa tạo/áp migration (cần cột `Status`/`StatusNote` trên database), chưa test tay bằng Chrome DevTools, chưa có `tools/e2e/`.

## Hạn chế và việc còn lại
- **Chặn bởi cùng nguyên nhân với ACC-CATALOG-ACCESS**: `dotnet ef migrations add` cần build project thật (không build ra thư mục tạm được), bị API dev (PID 3624) khóa file. Đã hỏi người dùng xác nhận trước khi tắt/chạy lại process này.
- Sau khi có migration: cần thêm CHECK constraint `CK_Resources_Status` vào `InitialPostgresExtras.cs` (mẫu `CK_Halls_Status`) trước khi áp vào database chính (phải báo và xin phép người dùng, theo CLAUDE.md).
- **Có chủ đích chưa làm trong task này**: liên kết "Báo hỏng" với sổ sự cố (Incident entity, có bồi thường, liên kết hợp đồng phát sinh) — đây là mục 4 của plan lớn hơn đã trình bày với người dùng, để làm task riêng.
