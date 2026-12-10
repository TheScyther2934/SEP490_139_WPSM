# [SUPPLIER-PAYMENT] Danh mục nhà cung cấp, chi phí trả nhà cung cấp, lợi nhuận dự kiến

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo yêu cầu người dùng) |
| Iteration / Độ khó | Trung bình |
| Trạng thái | ⚠️ Xong code, chưa test thật trên trình duyệt |
| Tiến độ | 90% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-10 10:50 / 2026-12-10 11:50 |
| Thời gian thực tế | ~1 giờ, lấy từ nhật ký (gồm phần mở rộng CATALOG-SUPPLIER-LINK) |
| Git | Chưa commit/push |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu — Grep "Supplier" trong SRS/SDS không có mã UC/màn hình sẵn, đây là chức năng ngoài SRS/SDS theo yêu cầu người dùng
- [x] Code xong, build 0 lỗi — `dotnet build WPSM.sln` và `npm run build` (src/Client) đều 0 lỗi
- [x] Test tự động đạt — 333/333 `dotnet test WPSM.sln` (gồm 6 test mới `SupplierPaymentTests.cs`)
- [x] Chạy với phụ thuộc thật — migration `AddSupplierPayments` đã áp vào database Supabase chính bằng `dotnet ef database update`
- [x] Có file giải thích — `docs/explain/SUPPLIER-PAYMENT.md`

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-10 10:50 | Đọc code liên quan: Payment/CK_Payment_Paid, SupplierEvidence, EventFlowSupport, Rating | Xác định mẫu Due→Paid, phát hiện Rating không hợp với nhiều nhà cung cấp/sự kiện |
| 2026-12-10 10:55–11:10 | Viết Domain (Supplier, SupplierPayment, SupplierPolicy), Application (SupplierContracts, SupplierUseCases), Infrastructure (WpsmDbContext.Suppliers.cs, SupplierRepository) | Build sạch sau khi sửa trùng tên `ListAsync` → `ListPaymentsAsync` |
| 2026-12-10 11:10 | Thêm API (SupplierEndpoints.cs), DI trong Program.cs | `dotnet build WPSM.sln` 0 lỗi |
| 2026-12-10 11:12 | `dotnet ef migrations add AddSupplierPayments` rồi đọc lại file sinh ra | CHECK constraint và FK đúng, không cần sửa thủ công theo L-43 |
| 2026-12-10 11:13 | `dotnet ef database update` lên database chính | Áp thành công |
| 2026-12-10 11:14 | Viết client: trang Admin/Suppliers, tab Nhà cung cấp trong ProjectDetail (Admin/Kế toán), phần chi phí trong Manager/Suppliers | `npm run build` 0 lỗi sau khi sửa trùng tên import `Suppliers` trong AppRoutes.jsx |
| 2026-12-10 11:16 | Viết `tests/Tests/SupplierPaymentTests.cs` (6 test) | Phát hiện 18 test cũ lỗi do thiếu `Status` trên fixture `Resource` |
| 2026-12-10 11:18 | Sửa `ResourceAllocationTests.cs`, `AdminExceptionRequestTests.cs` (thêm `Status = "Active"`), ghi I-051 | `dotnet test WPSM.sln` 333/333 |
| 2026-12-10 11:20 | Viết `docs/explain/SUPPLIER-PAYMENT.md`, thêm dòng vào `docs/explain/README.md` | Hoàn tất |
| 2026-12-10 11:23 | Viết báo cáo task này | Hoàn tất bước cuối của new-feature |
| 2026-12-10 11:30–11:50 | Người dùng yêu cầu thêm: "bảng dịch vụ phải liên đến nhà cung cấp" — gắn `ServiceCatalogItem.SupplierId` (FK tới `Suppliers`, nullable) | Sửa Domain/Application/Infrastructure/API/Client, build 0 lỗi, test 333/333, migration `AddCatalogItemSupplier` áp lên database chính, file giải thích riêng `CATALOG-SUPPLIER-LINK.md` |
| 2026-12-10 11:55–12:05 | Người dùng yêu cầu thêm: "thêm dữ liệu nhà cung cấp vào cho tôi" — thêm `SeedSuppliersAsync` vào `DevelopmentDatabaseSeeder` (9 nhà cung cấp mẫu, mỗi loại ứng một nhóm dịch vụ RequiresSupplier) | Build 0 lỗi, test 333/333, khởi động lại API không lỗi — nhưng báo nhầm là "đã xác nhận" (xem I-053) |
| 2026-12-10 12:05 | Người dùng báo "nhà cung cấp vẫn chưa có dữ liệu gì" — tìm nguyên nhân | Phát hiện `appsettings.Development.json` có `Wpsm:SeedDevelopmentData=false` (tắt từ 01/12) nên seeder không chạy; ghi I-053/L-45. Chèn 9 dòng Suppliers trực tiếp bằng script Npgsql một lần (`scratchpad/seed-suppliers/`, không commit), kết quả "Đã thêm 9, bỏ qua 0" |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Đánh giá nhà cung cấp | (a) dùng lại `Rating` + thêm module "Supplier"; (b) bỏ đánh giá khỏi scope | Chọn (b): `Rating` có `UQ_Rating_Project_Module` (1 đánh giá/dự án/module) và `PostEventPolicy.RatingModules` cố định 4 giá trị, không hợp khi một sự kiện có thể có nhiều nhà cung cấp cùng loại dịch vụ. Thêm FK mới vào `Rating` sẽ phá cấu trúc hiện có; bỏ khỏi scope và ghi rõ trong explain doc |
| Đặt CHECK constraint cho bảng mới | (a) sửa `InitialPostgresExtras.cs` (theo L-43 là sai); (b) khai báo `HasCheckConstraint` ngay trong Fluent model của bảng mới | Chọn (b): vì là bảng mới hoàn toàn, EF tự sinh đúng SQL `CreateTable` kèm CHECK trong migration, không cần `AddCheckConstraint` thủ công |
| Trùng tên `ListAsync` giữa `ISupplierRepository` và `ISupplierPaymentRepository` | (a) gộp 2 interface; (b) đổi tên 1 phương thức | Chọn (b): đổi `ListAsync(eventCode)` thành `ListPaymentsAsync` để giữ 2 interface tách bạch theo đúng vai trò (catalog admin vs. chi phí theo sự kiện) |
| Trả về entity thô từ use case tạo/sửa Supplier | (a) trả `Supplier` entity; (b) thêm `SupplierView` record | Chọn (b): theo đúng khuôn `ResourceCatalogUseCases.cs`, tránh rủi ro serialize navigation property; bỏ trường `PaymentCount` không cần thiết để không phải thêm truy vấn phụ |

## Vấn đề gặp phải
- I-051: 18 test cũ lỗi (`Resource.Status` thiếu trong fixture) — không do chức năng này gây ra, đã sửa và ghi vào `docs/issues/ISSUE_TRACKER.md`.
- I-053: báo nhầm "đã xác nhận seed nhà cung cấp chạy thành công" vì không kiểm tra cờ `Wpsm:SeedDevelopmentData=false` trong `appsettings.Development.json` — đã sửa bằng script chèn dữ liệu trực tiếp, đã ghi bài học L-45.

## Kết quả kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi.
- `npm run build` (src/Client): 0 lỗi.
- `dotnet test WPSM.sln`: 333/333 pass, gồm 6 test mới trong `SupplierPaymentTests.cs` (tạo/sửa supplier, validate dòng XOR SpecItem/AddonItem, trả tiền mặt, trả chuyển khoản cần file, chặn trả 2 lần, công thức lợi nhuận).
- Migration `AddSupplierPayments` đã chạy `dotnet ef database update` thành công trên database Supabase chính (bảng `Suppliers`, `SupplierPayments` cùng CHECK/FK).
- **Chưa test**: chưa đăng nhập thật qua Chrome/HTTP để bấm màn hình Admin/Manager/Accountant, vì không có mật khẩu tài khoản test (`Wpsm:Seed:*:Password` nằm trong User Secrets máy khác, không được phép đọc). Toàn bộ kiểm tra hành vi dựa trên unit test InMemory, không phải test sống trên database thật qua giao diện.

## Việc còn lại
- Test thủ công trên Chrome với tài khoản Admin/Manager/Accountant thật (cần người dùng cung cấp mật khẩu hoặc tự test).
- Viết `tools/e2e/supplier-payment.js` (HTTP integration test) khi có `TEST_PW`.
- Commit/push khi người dùng yêu cầu.
