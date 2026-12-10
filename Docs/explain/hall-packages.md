# [HALL-PACKAGES] Gói dịch vụ theo sảnh

**Trạng thái:** ⚠️ Đã thay bằng combo dùng chung, xem [combos-categories.md](combos-categories.md) · **Ngày:** 2026-12-02 · **Tài liệu:** ngoài SRS (UC-20/M-03 chỉ mô tả thêm từng hạng mục); A-20 (quản lý sảnh), M-03 (tạo hợp đồng), L-19, L-25, L-27, L-28, L-29

## Chức năng này làm gì
Mỗi sảnh có 3 gói dịch vụ: **Tiêu chuẩn, Cao cấp, Thượng hạng**. Mỗi gói là một danh sách dịch vụ, số lượng cố định hoặc nhân theo số bàn. Khi tạo hợp đồng, Manager chọn sảnh, nhập số bàn, chọn một gói của sảnh đó. Danh sách dịch vụ tự điền ở chế độ chỉ xem; bấm **Chỉnh sửa** mới sửa được những chỗ cần sửa. Vẫn có lựa chọn **Tự chọn dịch vụ** như trước. Admin sửa 3 gói của từng sảnh trong màn Sảnh tiệc.

## Luồng xử lý
```text
Admin:   Halls/HallPackagesDialog -> GET/PUT /api/wpsm/admin/halls/{id}/packages[/{tier}] -> GetHallPackages / SaveHallPackage -> HallPackageStore
Manager: CreateProject (ContractSection: số bàn; ServicesSection: thẻ gói) -> GET /halls (kèm gói, khoảng số bàn)
         -> POST /projects (packageId, tableCount) -> BookEvent (kiểm tra gói thuộc sảnh, đang áp dụng, số bàn theo sức chứa) -> PostgreSQL
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/ServicePackage.cs`, `ServicePackage.Domain.cs` | Entity | `ServicePackage` (sảnh, hạng, mô tả, bật/tắt), `ServicePackageItem` (dịch vụ, số lượng, `PerTable`). `Change` thay cả danh sách dịch vụ |
| `src/Domain/Rules/PackagePolicy.cs` | Quy tắc | 3 hạng và tên hiển thị; `TableRange` (10 khách một bàn: sức chứa tối thiểu làm tròn lên, tối đa làm tròn xuống); `EnsureTableCount`; `Validate` (1–1000 mỗi dòng, mỗi dịch vụ một dòng, gói đang dùng phải có dịch vụ); `EnsureOffered` |
| `src/Domain/Entities/WeddingProject.cs` | Cột mới | `PackageId`, `TableCount` (cho phép trống: sự kiện cũ và sự kiện tự chọn) |
| `src/Infrastructure/Persistence/WpsmDbContext.Integration.cs` | Ánh xạ | UNIQUE (sảnh, hạng), UNIQUE (gói, dịch vụ), CHECK hạng, CHECK số lượng, CHECK số bàn > 0 |
| `src/Infrastructure/Persistence/Migrations/20261202103000_HallPackages.cs` | Migration | 2 bảng, 2 cột, bật RLS cho 2 bảng mới như mọi bảng trên Supabase. **Đã chạy lên database chính 2026-12-02** |
| `src/Application/UseCases/Halls/HallPackageUseCases.cs` | Use case | `SaveHallPackage` chặn dịch vụ không tồn tại, đã ngừng, hoặc loại Sảnh (tiền sảnh luôn tính riêng) |
| `src/Application/UseCases/EventBooking/EventBookingUseCases.cs` | Ký hợp đồng | `BookEvent`: có gói thì gói phải thuộc đúng sảnh và đang bật, và bắt buộc số bàn trong khoảng của sảnh. Giá trị hợp đồng vẫn do server tính từ các dòng, mỗi dòng vẫn phải trong khung giá |
| `src/Infrastructure/Persistence/Repositories/ProjectRepository.cs` | Đọc | `GET /halls` trả `minTables`, `maxTables` và các gói đang bật (chỉ dịch vụ đang dùng, giá là giá mặc định hiện tại) |
| `src/API/DevelopmentDatabaseSeeder.cs` | Dữ liệu mẫu | 15 dịch vụ theo hạng và 3 gói mỗi sảnh. Hạng đã có thì giữ nguyên như Admin đã sửa; dịch vụ thiếu thì bỏ qua và ghi log (L-19) |
| `src/Client/src/pages/admin/Halls/components/HallPackagesDialog.jsx` | Màn Admin | 3 tab, mỗi tab lưu riêng; thêm/bỏ dịch vụ, số lượng, "tính theo bàn", ước tính theo số bàn tối thiểu–tối đa. Lưu một tab không làm mất thay đổi chưa lưu ở tab khác |
| `src/Client/src/pages/manager/CreateProject/` | Màn Manager | `ContractSection` thêm ô Số bàn; `ServicesSection` thẻ gói + "Tự chọn", chế độ chỉ xem / Chỉnh sửa, nhãn "đã chỉnh"; `validation.js` có `packageLines`, `retable`, `tablesValid` |

**Vì sao gói không lưu giá:** để giá trong gói luôn khớp giá mặc định của dịch vụ, và vì vậy luôn nằm trong khung giá (task khung giá ngày 2026-12-02). Admin đổi giá dịch vụ thì giá gói đổi theo.

**Vì sao đổi sảnh thì bỏ gói:** gói gắn với một sảnh. Giữ lại các dòng của gói sảnh cũ sẽ làm Manager tưởng đang dùng gói của sảnh mới.

**Vì sao đổi số bàn chỉ cập nhật dòng chưa chỉnh:** dòng Manager đã sửa tay (ví dụ 300 ghế thay vì 400) là thỏa thuận với khách, không được ghi đè.

**Vì sao server chỉ bắt buộc số bàn khi có gói:** form luôn gửi số bàn. Các client và test cũ gọi `POST /projects` không có số bàn vẫn chạy; sự kiện đó được lưu `TableCount` trống.

## Quy tắc nghiệp vụ và quyền
- Mỗi sảnh tối đa 3 gói, một gói cho mỗi hạng (UNIQUE). Gói tắt hoặc không có dịch vụ thì không hiện cho Manager.
- Số bàn: 10 khách một bàn, trong khoảng sức chứa của sảnh (ví dụ Sảnh Pha Lê 300–450 khách là 30–45 bàn).
- Sửa gói không ảnh hưởng hợp đồng đã ký: các dòng đã chép vào hợp đồng lúc ký.
- Chỉ Admin xem và sửa gói ở `/admin/halls/{id}/packages` (Manager nhận 403). Manager đọc gói qua `GET /halls`.
- Người dùng chốt ngày 2026-12-02: tên 3 hạng, nội dung mẫu, số bàn bắt buộc trên form, giữ "Tự chọn dịch vụ".

## Cách kiểm tra
- Unit `tests/Tests/HallPackageTests.cs` (6 ca): khoảng số bàn; Admin lưu một hạng, luôn thấy đủ 3 hạng, lưu lại thì thay danh sách; chặn dịch vụ Sảnh, dịch vụ đã ngừng, trùng dòng, gói đang dùng mà trống, số lượng 0; Manager chỉ thấy gói đang bật; ký theo gói lưu gói và số bàn; chặn gói của sảnh khác, gói đã tắt, số bàn ngoài khoảng, thiếu số bàn khi có gói; không gói thì số bàn không bắt buộc. Toàn bộ: 259/259.
- E2E `tools/e2e/hall-packages.js` (32 kiểm tra) trên database tạm `wpsm_verify`, với bản build React thật và Chrome. Gồm: gói mẫu; 403; các trường hợp bị chặn; Admin thêm dịch vụ vào gói Cao cấp và lưu; Manager: thẻ gói bị khóa khi chưa nhập số bàn, giá ước tính, chọn gói thì tự điền, dòng chỉ xem, Chỉnh sửa, nhãn đã chỉnh, đổi số bàn, đổi sảnh, ký hợp đồng và kiểm tra các dòng đã lưu. Chạy lại nhiều lần đều đạt.
- Chạy lại: `hall-price.js`, `halls.js`, `price-frame-sync.js`, `customer-revenue.js`, `event-terms.js`, `bug-reports.js` (bước xóa minh chứng chập chờn, chạy lại thì đạt).
- Khởi động lại API trên database đã có dữ liệu: vẫn đúng 3 gói mỗi sảnh, phần Admin đã sửa được giữ nguyên.

## Hạn chế và việc còn lại
- Database chính đã có bảng nhưng **chưa có gói mẫu**, vì seed đang tắt trên máy người dùng. Admin cần tạo gói trong màn Sảnh tiệc (hoặc chạy seed một lần).
- Màn điều chỉnh dịch vụ ở giai đoạn 2 (M-05) chưa hiện tên gói; các dòng vẫn sửa như trước.
- Gói chưa có ảnh hay mô tả dài. SRS chưa có màn hay use case cho gói; cần bổ sung nếu hội đồng yêu cầu.
