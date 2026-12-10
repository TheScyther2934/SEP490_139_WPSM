# [CATALOG-SUPPLIER-LINK] Gắn nhà cung cấp mặc định cho dịch vụ trong danh mục

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-10 · **Tài liệu:** Ngoài SRS/SDS (mở rộng theo yêu cầu người dùng, cùng nhóm SUPPLIER-PAYMENT)

## Chức năng này làm gì
Mỗi dịch vụ trong danh mục chuẩn (A-02, bảng "Danh mục dịch vụ chuẩn") có thể gắn với một nhà cung cấp mặc định
(tùy chọn) trong danh mục nhà cung cấp dùng chung (xem [SUPPLIER-PAYMENT.md](SUPPLIER-PAYMENT.md)). Admin chọn
nhà cung cấp khi thêm/sửa dịch vụ; bảng danh mục hiện tên nhà cung cấp đã gắn ngay cạnh tên dịch vụ.

## Luồng xử lý
```text
Admin (trang Danh mục dịch vụ) -> CatalogItemDialog -> POST/PUT /catalog
  -> AddCatalogItem/UpdateCatalogItem -> ServiceCatalogItem.SupplierId (FK Suppliers)
  -> GET /catalog -> ConfigurationRepository.GetCatalogAsync -> CatalogTable (chip tên nhà cung cấp)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/ServiceCatalogItem.cs` | Entity | Thêm `SupplierId` (nullable) + nav `Supplier` |
| `src/Domain/Entities/Supplier.cs` | Entity | Thêm nav ngược `CatalogItems` |
| `src/Domain/Entities/Configuration.Domain.cs` | `Create`/`Edit` | `SupplierId` luôn nhận giá trị gửi lên (null = bỏ gắn); khác `RequiresSupplier` (null = giữ nguyên) vì dialog luôn gửi đủ, không cập nhật từng phần |
| `src/Application/Persistence/WpsmPortalContracts.cs` | `CatalogItemView`/`CatalogItemCommand` | Thêm `SupplierId`, `SupplierName` (chỉ ở View) |
| `src/Application/UseCases/Configuration/ConfigurationUseCases.cs` | `IConfigurationStore.GetSupplierAsync`, `AddCatalogItem`, `UpdateCatalogItem` | Validate `SupplierId` tồn tại (ném `BusinessRuleException` nếu không), gán thủ công `item.Supplier` để `CatalogViews.View` có `SupplierName` ngay trong response, không cần load lại |
| `src/Infrastructure/UseCases/ConfigurationStore.cs` | `ConfigurationStore` | `GetCatalogItemAsync` thêm `Include(x => x.Supplier)`; thêm `GetSupplierAsync` |
| `src/Infrastructure/Persistence/Repositories/ConfigurationRepository.cs` | `GetCatalogAsync` | Nạp toàn bộ `Suppliers` một lần vào dictionary rồi map theo `SupplierId` (L-36: không query từng dòng trong loop) |
| `src/Infrastructure/Persistence/WpsmDbContext.Integration.cs` | `ConfigureEventFlow` | Khai báo FK `ServiceCatalogItem.Supplier` → `Supplier.CatalogItems`, `OnDelete(ClientSetNull)` giống các FK khác tới `Supplier` |
| `src/API/Endpoints/Requests.cs`, `ConfigurationEndpoints.cs`, `OperationsEndpoints.cs` | API | Thêm `SupplierId` vào `CatalogItemRequest`, chuyển tiếp vào `CatalogItemCommand` ở cả endpoint tạo (`POST /catalog`) và sửa (`PUT /admin/catalog/{id}`) |
| `src/Client/src/pages/admin/Catalog/components/CatalogItemDialog.jsx` | UI | Thêm ô chọn Nhà cung cấp (`supplierCatalogService.list()`), chỉ hiện nhà cung cấp Active + giữ nhà cung cấp đang gắn dù đã ngừng hoạt động (cùng cách category cũ đang làm) |
| `src/Client/src/pages/admin/Catalog/components/CatalogTable.jsx` | UI | Thêm chip tên nhà cung cấp cạnh tên dịch vụ (không thêm cột mới để tránh vỡ layout bảng dày đặc hiện có) |
| `src/Infrastructure/Persistence/Migrations/20261210044739_AddCatalogItemSupplier.cs` | Migration | Cột `SupplierId` nullable + FK tới `Suppliers`, không có CHECK (quan hệ tùy chọn, không có ràng buộc nghiệp vụ thêm) |

## Quy tắc nghiệp vụ và quyền
- `SupplierId` là tùy chọn, độc lập với `RequiresSupplier` (một dịch vụ có thể cần nhà cung cấp ngoài mà chưa gắn nhà cung cấp cụ thể, hoặc ngược lại).
- Chỉ Admin được thêm/sửa dịch vụ (và do đó gắn/bỏ nhà cung cấp) — giữ đúng phân quyền A-02/A-03 hiện có; Kế toán chỉ đọc (ACC-CATALOG-ACCESS).
- Dropdown chỉ hiện nhà cung cấp `Active`, trừ nhà cung cấp đang được gắn sẵn (để không "biến mất" khỏi form khi mở sửa một dịch vụ cũ).
- Server luôn kiểm tra `SupplierId` gửi lên có tồn tại (`BusinessRuleException` → 400) trước khi lưu, không chỉ dựa vào ràng buộc FK của database.

## Cách kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi.
- `npm run build` (src/Client): 0 lỗi.
- `dotnet test WPSM.sln`: 333/333 (không có test mới riêng cho phần này — thay đổi nhỏ, tái dùng toàn bộ luồng và validate đã có của A-02/A-03; không thêm rủi ro nghiệp vụ mới cần ca kiểm thử riêng).
- Migration `AddCatalogItemSupplier` đã áp thành công vào database Supabase chính (`dotnet ef database update`).

## Hạn chế và việc còn lại
- Chưa test thật trên Chrome (không có mật khẩu tài khoản Admin thật — cùng hạn chế đã ghi ở [SUPPLIER-PAYMENT.md](SUPPLIER-PAYMENT.md)).
- Chưa dùng liên kết này ở nơi khác (vd. gợi ý sẵn nhà cung cấp khi Manager ghi chi phí ở trang Suppliers của Manager) — ngoài phạm vi yêu cầu lần này ("bảng dịch vụ phải liên đến nhà cung cấp"), có thể làm thêm nếu người dùng cần.
