# [COMBOS-CATEGORIES] Combo dùng chung và quản lý danh mục dịch vụ

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-02 · **Tài liệu:** ngoài SRS; A-21 (combo), A-22 (danh mục), M-03 (tạo hợp đồng), L-10, L-19, L-25, L-27, L-28, L-30. Thay cho thiết kế gói theo sảnh ở [hall-packages.md](hall-packages.md).

## Chức năng này làm gì
- **Combo dùng chung (A-21, `/admin/packages`):** Admin tạo, sửa, sao chép, bật/tắt combo. Mỗi combo là danh sách dịch vụ, số lượng cố định hoặc nhân theo số bàn. Combo không gắn với sảnh; mỗi combo có ngưỡng "gợi ý cho sảnh chứa tối đa từ … khách", để sảnh càng lớn thì combo được gợi ý càng cao.
- **Danh mục dịch vụ (A-22, `/admin/service-categories`, mở từ nút "Quản lý danh mục" ở Bảng dịch vụ):** thêm danh mục (mã tiếng Anh, tên tiếng Việt), đổi tên, thứ tự, ngừng dùng. Danh mục Sảnh là danh mục hệ thống.
- **Tạo hợp đồng (M-03):** chọn một combo (combo gợi ý cho sảnh hiện đầu tiên với nhãn "Gợi ý"). Bấm "Chỉnh sửa" để bỏ tick dịch vụ không lấy (dòng gạch ngang, tick lại được), sửa số lượng hoặc giá, thêm dịch vụ ngoài combo. Đổi sảnh vẫn giữ combo.

## Luồng xử lý
```text
A-21: Packages page -> GET/POST/PUT /api/wpsm/admin/packages -> ListPackages / SavePackage -> PackageStore
A-22: ServiceCategories page -> GET/POST/PUT /api/wpsm/admin/service-categories -> Add/UpdateServiceCategory -> ServiceCategoryStore
      -> ReloadAsync -> ServiceCategories.Use (danh sách dùng cho quy tắc và màn đọc)
M-03: CreateProject -> GET /packages (combo đang áp dụng), GET /halls (SuggestedPackageId, MinTables, MaxTables)
      -> POST /projects (packageId, tableCount, chỉ các dòng đang tick) -> BookEvent
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/ServicePackage*.cs` | Entity | Combo: `Name` (duy nhất), `SuggestedFromGuests`, `SortOrder`, `IsActive`. `Change` dựng lại danh sách dòng để thứ tự theo đúng Admin sắp xếp |
| `src/Domain/Rules/PackagePolicy.cs` | Quy tắc | `Suggest`: combo có ngưỡng lớn nhất mà sảnh đạt (theo sức chứa tối đa), hòa thì lấy thứ tự nhỏ hơn. `Validate`, `TableRange`, `EnsureOffered` |
| `src/Domain/Rules/ConfigurationPolicy.cs` | Quy tắc | `ServiceCategories` giữ danh sách đang dùng (nạp từ bảng lúc khởi động và sau mỗi lần Admin sửa). `NormalizeActive` cho dịch vụ mới/sửa; `Normalize` đọc dữ liệu cũ. `CategoryPolicy`: mã tiếng Anh, tên ≤ 50, Sảnh không đổi tên/ngừng, danh mục còn dịch vụ đang dùng không ngừng được |
| `src/Domain/Entities/ServiceCategory.cs` | Entity | Khóa là `Code`; `ServiceCatalogItems.Category` có khóa ngoại sang đây |
| `src/Application/UseCases/Configuration/PackageUseCases.cs`, `ServiceCategoryUseCases.cs` | Use case | Combo chặn dịch vụ không tồn tại, đã ngừng, loại Sảnh; tên trùng |
| `src/Infrastructure/UseCases/PackageStore.cs`, `ServiceCategoryStore.cs` | Store | Đọc combo kèm giá mặc định hiện tại; `ServiceCategoryStore.LoadAsync` được gọi ở `Program.cs` khi khởi động |
| `src/Infrastructure/Persistence/Migrations/20261202135053_SharedCombosAndCategories.cs` | Migration (viết tay) | Gói theo sảnh cũ (nếu có) giữ lại thành combo "hạng - sảnh"; tạo bảng danh mục, nạp 12 danh mục và mọi mã đang dùng; **bỏ `CK_Catalog_Category`** (I-032); thêm khóa ngoại; nạp 22 dịch vụ mẫu còn thiếu, khung giá ±20% và 3 combo khi database có Admin. **Đã chạy lên database chính 2026-12-02** |
| `src/API/Endpoints/PackageEndpoints.cs` | Endpoint | `GET /packages` (Manager, Admin), `GET /service-categories` (mọi vai trò), nhóm `/admin/...` chỉ Admin. Mã có "/" (Photo/Video) được mã hóa trên URL |
| `src/Client/src/pages/admin/Packages/` | Màn A-21 | Bảng combo: giá theo bàn + phần cố định, các sảnh được gợi ý; hộp thoại thêm/sửa/sao chép, đổi thứ tự dịch vụ bằng mũi tên |
| `src/Client/src/pages/admin/ServiceCategories/` | Màn A-22 | Bảng danh mục với số dịch vụ đang dùng / tổng |
| `src/Client/src/hooks/useServiceCategories.js` | Dùng chung | Thay danh sách viết cứng `utils/catalog.js` ở Bảng dịch vụ và hộp chọn dịch vụ khi điều chỉnh |
| `src/Client/src/utils/combo.js` | Dùng chung | Công thức giá combo, combo gợi ý (giống `PackagePolicy.Suggest`) |
| `src/Client/src/pages/manager/CreateProject/` | Màn M-03 | `ServicesSection`: thẻ combo, ô tick "Lấy", nhãn "đã bỏ", "thêm ngoài combo", "đã chỉnh"; `validation.js`: `signedLines` (chỉ dòng đang tick được tính tiền và gửi lên), `comboChanges` |

**Vì sao danh sách danh mục nằm trong bộ nhớ của API:** mã danh mục được hiển thị ở nhiều màn đọc (đặc tả, nhà cung cấp, chi tiết dự án). Đọc từ một danh sách nạp sẵn giữ nguyên các truy vấn cũ. Danh sách được nạp lại ngay sau khi Admin sửa. Hạn chế: chỉ đúng khi chạy một API; nếu chạy nhiều bản API, bản khác phải khởi động lại mới thấy thay đổi.

**Vì sao Sảnh bị khóa:** tiền thuê sảnh tự thêm theo dịch vụ loại `Hall`, và màn Tạo hợp đồng ẩn dịch vụ loại "Sảnh". Đổi tên hay ngừng loại này sẽ làm hỏng cả hai chỗ.

**Vì sao bỏ tick thay vì xóa dòng:** để Manager thấy rõ combo gốc có gì và khách đã bỏ gì, và tick lại được khi khách đổi ý. Dòng bỏ tick không gửi lên server, nên hợp đồng chỉ có dịch vụ khách thật sự lấy.

## Quy tắc nghiệp vụ và quyền
- Một hợp đồng một combo (hoặc "Tự chọn dịch vụ"). Sảnh nào cũng chọn được combo nào; gợi ý theo ngưỡng 0 / 400 / 800 khách (Vườn Ngọc → Tiêu chuẩn, Pha Lê và Kim Cương → Cao cấp, Hoàng Gia → Thượng hạng).
- Số bàn bắt buộc khi có combo, trong khoảng sức chứa sảnh (10 khách một bàn). Giá trị hợp đồng do server tính, mỗi dòng vẫn phải trong khung giá.
- Combo không lưu giá: lấy giá mặc định của dịch vụ. Sửa combo không ảnh hưởng hợp đồng đã ký.
- Danh mục: mã không đổi sau khi tạo; ngừng danh mục khi không còn dịch vụ đang dùng; danh mục ngừng không còn trong ô chọn, dịch vụ cũ vẫn giữ.
- Chỉ Admin quản lý combo và danh mục (Manager nhận 403).

## Cách kiểm tra
- Unit: `ComboTests.cs` (6 ca: gợi ý theo cỡ sảnh, thêm/sửa/tên trùng, các trường hợp bị chặn, Manager chỉ thấy combo đang áp dụng, sảnh nhỏ ký combo cao cấp, combo tắt/số bàn sai), `ServiceCategoryTests.cs` (4 ca, chạy riêng vì dùng danh sách chung của tiến trình). Toàn bộ: 263/263.
- E2E `tools/e2e/combos.js` (35 kiểm tra) trên database tạm `wpsm_verify`, với bản build React thật và Chrome. Gồm: 403; 3 combo mẫu và gợi ý theo sảnh; chặn tiền sảnh trong combo, tên trùng; lưu lại combo cùng dịch vụ trên PostgreSQL; Sảnh không đổi tên, danh mục còn dịch vụ không ngừng được, mã có "/"; Admin thêm danh mục, thêm dịch vụ vào danh mục mới, sao chép combo; Manager: combo gợi ý đứng đầu, combo tắt không hiện, sảnh nhỏ chọn combo lớn, bỏ tick, tick lại, thêm ngoài combo, đổi sảnh giữ combo, ký và kiểm tra các dòng đã lưu. Đạt nhiều lần liên tiếp.
- Chạy lại: `hall-price`, `halls`, `price-frame-sync`, `customer-revenue`, `event-terms`, `admin-dashboard` đạt; `bug-reports` đạt ở lần chạy thứ hai (lần đầu trên database mới luôn lỗi 3 kiểm tra xóa minh chứng, có từ trước, chưa điều tra).
- Khởi động lại API trên database đã có dữ liệu: không tạo combo trùng.
- Database chính sau migration (đọc chỉ đọc): 3 combo với 4/9/11 dịch vụ, 12 danh mục, dịch vụ mẫu có khung giá, không còn `CK_Catalog_Category`.

## Hạn chế và việc còn lại
- Danh sách danh mục trong bộ nhớ chỉ đúng với một bản API.
- Màn điều chỉnh dịch vụ giai đoạn 2 chưa hiện tên combo.
- SRS chưa có A-21, A-22.
