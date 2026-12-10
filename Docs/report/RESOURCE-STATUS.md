# RESOURCE-STATUS Trạng thái thiết bị/tài nguyên + quản lý CRUD

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo yêu cầu cuongnqhe173086) |
| Iteration / Độ khó | Vừa |
| Trạng thái | ⚠️ Xong code, chờ tạo + áp migration (cùng lý do với ACC-CATALOG-ACCESS: API dev PID 3624 đang khóa file build) |
| Tiến độ | 60% |
| Ước lượng WBS | ~2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-09 23:00 / |
| Thời gian thực tế | ~45 phút code |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu (không có mã SRS — xác nhận là mở rộng ngoài SRS, như `serviceCategories`/`coordinationTaskRules` trước đó)
- [x] Code xong, build 0 lỗi (.NET và React)
- [ ] Test tự động đạt
- [ ] Chạy với phụ thuộc thật (cần migration áp vào database)
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-09 23:00 | Đọc `Resource.cs`, `ResourceAllocationUseCases.cs`, `ResourceAllocationPolicy.cs`, `ResourceRepository.cs`, `OperationsEndpoints.cs` để biết chỗ nối vào | Resource chỉ có 3 cột (Name/Type/TotalQuantity), không có đường ghi (CRUD) — đúng như đã nêu trong plan trước. |
| 2026-12-09 23:05 | Thêm `Status`/`StatusNote` vào `Resource.cs`, domain logic `Resource.Domain.cs` (3 trạng thái Active/Maintenance/Retired, theo mẫu `ServiceCatalogItem`/`Configuration.Domain.cs`) | — |
| 2026-12-09 23:08 | Thêm `ResourceAllocationPolicy.EnsureActive`, `ValidateCatalog`, `EnsureValidStatus`. Gọi `EnsureActive` chỉ ở `AllocateResource` (tạo mới) và `UpdateResourceAllocation`, **không** ở `RequestResourceException`/`ReleaseResourceAllocation` — để allocation đã có từ trước không bị chặn khi release hoặc xin ngoại lệ | Quyết định: "chỉ chặn phân bổ MỚI" đúng như plan đã chốt với người dùng, không tự đoán rộng hơn. |
| 2026-12-09 23:10 | Thêm `Application/UseCases/Resources/ResourceCatalogUseCases.cs` (AddResource, UpdateResource, SetResourceStatus — Admin; ReportResourceIssue — Manager, chỉ đổi Active↔Maintenance, không đổi Retired) + `Infrastructure/UseCases/ResourceCatalogStore.cs` + đăng ký DI ở `Program.cs` | — |
| 2026-12-09 23:13 | Thêm endpoint `OperationsEndpoints.cs`: `POST /resources/{id}/report-issue` (Manager), `GET/POST /admin/resources`, `PUT /admin/resources/{id}`, `POST /admin/resources/{id}/status` (Admin) | — |
| 2026-12-09 23:15 | `dotnet build -o /tmp/wpsm-build-check2` | 0 lỗi. |
| 2026-12-09 23:16 | Thử `dotnet ef migrations add AddResourceStatus` | **Lỗi build** — vì `dotnet ef` build project vào `bin/` thật (không build ra temp được), đang bị API dev (PID 3624) khóa file, cùng nguyên nhân với ACC-CATALOG-ACCESS. Đã hỏi người dùng xác nhận tắt/chạy lại API, chưa có câu trả lời — chuyển sang làm phần frontend trong lúc chờ. |
| 2026-12-09 23:16–23:18 | Màn Admin "Quản lý tài nguyên" (`pages/admin/Resources/`: `index.jsx`, `ResourceTable.jsx`, `ResourceDialog.jsx`), route `/admin/resources`, mục menu `AdminLayout`. Màn Manager: `ResourceStatusList.jsx` (nút "Báo hỏng"/"Đã sửa xong") nối vào `ResourceCalendar/index.jsx`; lọc `AllocationDialog` chỉ hiện tài nguyên Active (giữ tài nguyên đang chọn khi sửa). `npm run build` | 0 lỗi. |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Resource đang Maintenance, allocation cũ xử lý sao | (a) chặn mọi thao tác, (b) chỉ chặn tạo/sửa mới | Chọn (b): đúng yêu cầu "các allocation đã đặt từ trước vẫn giữ, không tự huỷ" đã chốt với người dùng. |
| Manager "Báo hỏng" có đổi được Retired không | (a) cho đổi mọi trạng thái, (b) chỉ Active↔Maintenance | Chọn (b): loại bỏ thiết bị (Retired) là quyết định mua sắm/thanh lý, để riêng cho Admin qua màn CRUD; Manager chỉ xử lý tình huống tại sự kiện. |
| Phạm vi "sổ sự cố" (Incident) liên kết với báo hỏng | (a) làm luôn Incident entity đầy đủ trong task này, (b) chỉ đổi Status + ghi chú, để Incident log là task riêng | Chọn (b): Incident log (liên kết AddonContract, bồi thường, nhiều màn Admin/Manager/Customer) là một chức năng lớn riêng theo đúng mục 4 của plan đã trình bày — gộp vào đây sẽ phá vỡ quy ước "mỗi task một báo cáo" và làm task này khó test độc lập. Báo rõ với người dùng đây là phạm vi đã thu hẹp có chủ đích, không phải bỏ sót. |

## Vấn đề gặp phải
Không có lỗi code — bị chặn `dotnet ef migrations add` vì file lock từ API dev đang chạy (cùng nguyên nhân đã ghi ở ACC-CATALOG-ACCESS, không phải lỗi mới, không cần thêm bài học riêng).

## Kết quả kiểm tra
`dotnet build` (temp output) 0 lỗi, `npm run build` 0 lỗi. **Chưa**: tạo migration, áp migration, test tay bằng Chrome DevTools, test tự động.

## Việc còn lại
- Chờ xác nhận người dùng để restart API dev, sau đó: `dotnet ef migrations add AddResourceStatus`, xem lại script sinh ra, thêm CHECK constraint `CK_Resources_Status` vào `InitialPostgresExtras.cs` (mẫu `CK_Halls_Status`), rồi áp migration (báo và xin phép như lần trước, vì đổi schema database chính).
- Test tay: Admin thêm/sửa tài nguyên, đổi trạng thái; Manager báo hỏng/sửa xong trên `/manager/resource-calendar`, xác nhận tài nguyên Maintenance biến mất khỏi picker phân bổ mới nhưng allocation cũ vẫn còn.
- Thêm vào `tools/e2e/` sau khi xác nhận hành vi đúng.
- **Không nằm trong phạm vi task này** (để làm task riêng theo plan mục 4): liên kết "Báo hỏng" với sổ sự cố (Incident) và hợp đồng phát sinh.
