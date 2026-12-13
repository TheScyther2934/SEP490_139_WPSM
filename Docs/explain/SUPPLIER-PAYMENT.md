# [SUPPLIER-PAYMENT] Danh mục nhà cung cấp, chi phí trả nhà cung cấp và lợi nhuận dự kiến

**Trạng thái:** ⚠️ Xong code, build 0 lỗi, unit test đạt; chưa test thật trên trình duyệt (thiếu mật khẩu tài khoản test) · **Ngày:** 2026-12-10, mở rộng 2026-12-12, 2026-12-13 · **Tài liệu:** Ngoài SRS/SDS (Grep `Supplier` không có mã UC/GBR liên quan) — theo yêu cầu trực tiếp của người dùng, dựa trên nhận xét Hội đồng bảo vệ lần 1 ("quản lý chi tiết từng nguồn lực")

## Mở rộng 2026-12-13: sửa lỗi "Loại tệp không hợp lệ" khi chuyển khoản, và "Lợi nhuận dự kiến" trong báo cáo A-11
- **Lỗi thật phát hiện khi tạo dữ liệu mẫu**: mọi lần xác nhận chi nhà cung cấp bằng **chuyển khoản** đều lỗi
  "Loại tệp không hợp lệ" (400). Nguyên nhân kép: (1) `SupplierRepository.StoreReceiptAsync` dùng purpose
  `"SupplierPaymentReceipt"` nhưng `FileService.Folders` (danh sách purpose hợp lệ) không có mục này; (2) sau khi
  thêm mục đó và CHECK `CK_StoredFiles_Purpose` tương ứng, lộ ra lỗi thứ hai: cột `StoredFiles.Purpose` là
  `varchar(20)` mà `"SupplierPaymentReceipt"` dài 22 ký tự (lỗi Postgres `22001`). Sửa bằng cách đổi sang tên ngắn
  hơn `"SupplierReceipt"` (15 ký tự) ở cả `FileService.cs` và `SupplierRepository.cs`. Hai migration liên tiếp:
  `AddSupplierPaymentReceiptPurpose` (thêm purpose dài, sai) rồi `FixSupplierReceiptPurposeLength` (đổi lại đúng,
  theo đúng cách "sửa tiếp" chứ không sửa migration đã áp — L-43) — cả hai đã `dotnet ef database update` lên
  database Supabase chính. Bài học: route pay-bank tưởng đã test (unit test `SupplierPaymentTests.cs` dùng
  `FakeFiles`, không chạm `FileService` thật) nhưng chưa từng gọi qua `FileService` thật; chỉ lộ ra khi tạo dữ liệu
  mẫu qua API thật.
- **"Lợi nhuận dự kiến" trong báo cáo Doanh thu thuần (A-11)**: người dùng hỏi có xem được chi phí sau khi trừ chi
  phí nhà cung cấp trong `/admin/reports/net-revenue` không. Thêm 2 trường vào `NetRevenueRow`
  (`IAdminRepository.cs`): `SupplierCost`, `NetProfit` — dùng lại đúng công thức `EventProfitView.ExpectedProfit`
  (Revenue = ContractValue + AddonValue, trừ SupplierCost Paid+Due, L-39), chỉ cộng dồn theo tháng (theo ngày cưới,
  cùng cơ sở với ContractValue/AddonValue) thay vì theo từng sự kiện. `AdminRepository.GetNetRevenueAsync` thêm
  `SupplierCost = x.SupplierPayments.Sum(p => (decimal?)p.Amount) ?? 0` vào ngay projection có sẵn (một query, L-36).
  `NetProfit` **không** chặn ở 0 như `Outstanding` — lỗ thật phải hiện số âm. Thêm `AdminReportView.NetProfit`
  (tổng cả khoảng) cho 1 thẻ KPI "Lợi nhuận dự kiến" ở trang tổng quan A-09 (`ReportSummary.jsx`), và 2 cột mới
  trong bảng A-11 (`NetRevenueReport.jsx`, tô đỏ/xanh theo dấu). Không đổi endpoint, không đổi quyền (route
  `/admin/reports` đã là Admin+Accountant đọc chung từ trước). Test mới: `tests/Tests/NetRevenueTests.cs`.

## Mở rộng 2026-12-12: trang "Chi phí nhà cung cấp" theo mọi sự kiện + Admin chỉ xem
Trước đây chỉ xem được chi phí nhà cung cấp **từng sự kiện một** (tab Nhà cung cấp trong trang quản lý sự kiện), và cả Admin
lẫn Kế toán đều xác nhận được Paid. Theo yêu cầu người dùng ("tôi muốn nó phải một trang để adim và kế toán xem được, kế
toán sẽ giải quyết về thu chi, admin chỉ cần xem"):
1. **Trang mới** `/admin/supplier-payments` và `/accountant/supplier-payments` (`pages/admin/SupplierPayments/index.jsx`,
   dùng chung cho cả hai role) — liệt kê khoản chi nhà cung cấp trên **mọi sự kiện**, lọc theo trạng thái (Due/Paid) và tìm
   theo mã sự kiện/tên khách/tên nhà cung cấp, theo đúng mẫu `pages/admin/Settlements/index.jsx` (URL giữ bộ lọc, gõ chữ debounce 350ms trước khi đẩy lên URL — L-18).
2. **Admin chỉ xem, Kế toán xác nhận chi**: thu hẹp nhóm quyền ghi (`finance` trong `SupplierEndpoints.cs`) từ
   `RequireRole("Accountant", "Admin")` xuống **`RequireRole("Accountant")`** — áp dụng cho cả route cũ `pay-cash`/`pay-bank`
   và tab Nhà cung cấp cũ (`SupplierPaymentsTab.jsx` thêm `canPay = useIsAccountant()`, ẩn nút "Xác nhận đã chi" và dialog
   thanh toán khi là Admin; nút tải biên nhận vẫn hiện cho cả hai vì đó là hành động đọc).
3. **Không thêm route ghi mới**: trang mới gọi lại đúng 2 route `pay-cash`/`pay-bank` theo từng sự kiện (dùng `projectCode`
   có sẵn trên mỗi dòng của danh sách tổng hợp), không cần endpoint ghi riêng.
4. **Dữ liệu tổng hợp**: thêm `SupplierPaymentListItemView` + `ISupplierPaymentRepository.ListAllAsync(status, search, ct)`
   — lọc trên entity trước khi `Select` sang DTO (L-21), `Include` đủ `Project.Customer`, `Project.Manager`, `Supplier`,
   `SpecItem`, `AddonItem` kèm `AsSplitQuery`, `Take(300)` giống `SettlementRequestEndpoints`/`SettlementStore`.

| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Application/Persistence/SupplierContracts.cs` | `SupplierPaymentListItemView`, `ListAllAsync` | Thêm `ProjectCode`/`CustomerName`/`ManagerName` để trang không cần tra cứu thêm |
| `src/Infrastructure/Persistence/Repositories/SupplierRepository.cs` | `ListAllAsync` | Lọc `status`/`search` (ILike) trên `SupplierPayments` trước khi chiếu sang view, không query thêm theo từng dòng (L-36) |
| `src/API/Endpoints/SupplierEndpoints.cs` | `GET /admin/supplier-payments` (nhóm `office`, Admin+Accountant); `finance` thu hẹp còn Accountant | Đọc vẫn ở `staff` (Manager, Admin, Accountant) cho tab cũ, không đổi |
| `src/Client/src/pages/admin/SupplierPayments/index.jsx` | Trang mới | Dùng lại `SupplierPayDialog`, ẩn cột/nút "Thao tác" khi `!useIsAccountant()` |
| `src/Client/src/pages/admin/ProjectDetail/components/SupplierPaymentsTab.jsx` | Tab cũ | Thêm `canPay` gating cho nút và dialog xác nhận chi |
| `src/Client/src/layouts/AdminLayout.jsx`, `AccountantLayout.jsx` | Menu "Chi phí nhà cung cấp" trong nhóm "Thanh toán" | Trỏ `A.supplierPayments` qua `useOfficePaths()` |

**Đã kiểm tra:** `dotnet build WPSM.sln` 0 lỗi, `dotnet test WPSM.sln` 352/352, `npm run build` 0 lỗi, khởi động lại API và
gọi `GET /api/wpsm/admin/supplier-payments` không token trả 401 (xác nhận route mới đã nạp và yêu cầu đăng nhập).
**Chưa test:** chưa đăng nhập thật bằng trình duyệt để xem trang/bấm xác nhận chi (không có mật khẩu tài khoản test, và theo
yêu cầu người dùng không dùng Chrome DevTools MCP trong phiên này).

## Chức năng này làm gì
Trước đây hệ thống chỉ ghi "minh chứng đã đặt nhà cung cấp" (`SupplierEvidence`: tên tự do, không tiền). Chức năng này thêm:
1. **Danh mục nhà cung cấp** (Admin quản lý, dùng lại giữa các sự kiện): tên, SĐT, loại dịch vụ, trạng thái Active/Inactive.
2. **Chi phí trả nhà cung cấp** theo từng dòng dịch vụ của một sự kiện: Manager ghi nhận khoản cần trả (Due), Kế toán hoặc Admin xác nhận đã chi (Paid) — tiền mặt không cần biên nhận, chuyển khoản bắt buộc có.
3. **Lợi nhuận dự kiến của sự kiện**: doanh thu (giá hợp đồng hiện tại + hợp đồng phát sinh đã xác nhận) trừ tổng chi phí nhà cung cấp, tách rõ phần đã chi và còn phải chi — tính bằng **một hàm duy nhất** (`SupplierRepository.GetProfitAsync`), mọi màn hình gọi lại hàm này, không tự tính riêng (tránh lỗi lặp lại kiểu I-044/I-046).

**Ngoài phạm vi lần này** (người dùng đã chốt bỏ qua khi lên kế hoạch): không làm "Proposal chi tiết trước hợp đồng" (vì hợp đồng ký trước), không làm module "Incident/sổ sự cố" (chỉ cần tính tiền thêm cho khách, không cần chi phí phát sinh nhà cung cấp — việc đó đã có ở hợp đồng phát sinh có sẵn), không thêm đánh giá (rating) nhà cung cấp (phát hiện khi code: `Rating` có `UQ_Rating_Project_Module` chỉ cho 1 dòng mỗi `(ProjectId, Module)` và `PostEventPolicy.RatingModules` cố định 4 giá trị `Hall/Menu/Decor/MC` cho khảo sát khách sau tiệc — khác hẳn mục đích "nhiều nhà cung cấp mỗi sự kiện", nên không gắn vào `Rating`).

## Luồng xử lý
```text
Manager (tab Nhà cung cấp) -> POST /projects/{code}/supplier-payments -> CreateSupplierPaymentDue
  -> SupplierPayment.CreateDue (Domain) -> SaveChanges

Kế toán/Admin (tab Nhà cung cấp của trang quản lý sự kiện) -> POST .../pay-cash hoặc .../pay-bank
  -> PaySupplierPaymentCash / PaySupplierPaymentBank -> SupplierPayment.PayCash / PayBank -> SaveChanges

Bất kỳ trang nào cần lợi nhuận -> GET /projects/{code}/profit -> SupplierRepository.GetProfitAsync
  (ContractValue + EventFlowSupport.ConfirmedAddonTotalAsync - SUM(SupplierPayments.Amount))
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/Supplier.cs`, `.Domain.cs` | Entity danh mục nhà cung cấp | `Create`/`Edit`/`SetStatus` validate qua `SupplierPolicy` |
| `src/Domain/Entities/SupplierPayment.cs`, `.Domain.cs` | Entity chi phí theo dòng dịch vụ | `CreateDue` ở trạng thái Due; `PayCash`/`PayBank` chuyển sang Paid, không cho chi hai lần (giống `Payment.RecordBankReceipt`) |
| `src/Domain/Rules/SupplierPolicy.cs` | Luật nghiệp vụ thuần | `ValidateLine`: đúng một trong `SpecItemId`/`AddonItemId` (XOR), không cả hai, không để trống |
| `src/Application/Persistence/SupplierContracts.cs` | View/Command/interface | `EventProfitView` có `SupplierCostPaid`/`SupplierCostDue` tách riêng theo yêu cầu người dùng |
| `src/Application/UseCases/Suppliers/SupplierUseCases.cs` | Use case | `CreateSupplierPaymentDue` dùng lại quy ước id âm = `AddonContractItem` (như `AddSupplierEvidence`, I-044) để một dòng dịch vụ có thể là đặc tả gốc hoặc hợp đồng phát sinh đã xác nhận |
| `src/Infrastructure/Persistence/WpsmDbContext.Suppliers.cs` | Ánh xạ EF Core | CHECK khai báo trong Fluent model (`t.HasCheckConstraint`) vì đây là bảng mới — khác với sửa bảng cũ (phải thêm bằng `AddCheckConstraint` tay trong migration, xem L-43) |
| `src/Infrastructure/Persistence/Repositories/SupplierRepository.cs` | Cài đặt `ISupplierStore`/`ISupplierRepository`/`ISupplierPaymentRepository` | `GetProfitAsync` gọi `EventFlowSupport.ConfirmedAddonTotalAsync` (hàm dùng chung có sẵn), không tự viết công thức addon riêng |
| `src/API/Endpoints/SupplierEndpoints.cs` | Route | `/admin/suppliers` tách 2 nhóm quyền: đọc (Manager, Admin, Accountant) và sửa/CRUD (Admin); `/projects/{id}/...` tách `manager` (tạo Due), `finance` (Accountant+Admin xác nhận Paid), `staff` (đọc cả 3) |
| `src/Infrastructure/Persistence/Migrations/20261210040532_AddSupplierPayments.cs` | Migration | CHECK tự sinh từ model (không cần sửa `InitialPostgresExtras.cs`) |
| `src/Client/src/pages/admin/Suppliers/` | Màn Admin CRUD danh mục | Giống mẫu `pages/admin/Resources/` (RESOURCE-STATUS) |
| `src/Client/src/pages/manager/Suppliers/index.jsx` (+ `components/SupplierCost*`) | Thêm khối "Chi phí nhà cung cấp" vào tab Nhà cung cấp có sẵn | Manager chỉ xem danh sách, ghi Due mới; không xác nhận Paid (đúng theo phân quyền) |
| `src/Client/src/pages/admin/ProjectDetail/components/SupplierPaymentsTab.jsx` (+ `SupplierPayDialog.jsx`) | Tab "Nhà cung cấp" trong trang quản lý sự kiện (dùng chung Admin/Accountant qua `useOfficePaths`) | Nơi duy nhất Accountant chạm vào dữ liệu sự kiện cho chức năng này; xác nhận Paid + xem lợi nhuận dự kiến |

## Quy tắc nghiệp vụ và quyền
- Nhà cung cấp Inactive không chọn được khi ghi khoản chi mới (khoản đã ghi trước đó vẫn giữ).
- Một khoản chi gắn đúng một dòng dịch vụ (SpecItem hoặc AddonContractItem đã Confirmed), không gắn chung hoặc bỏ trống.
- Manager tạo Due; chỉ Kế toán hoặc Admin xác nhận Paid (phân quyền theo route, không theo domain) — tách biệt người ghi nhận và người xác nhận chi tiền, giống mẫu `Payment`.
- CHECK `CK_SupplierPayments_Paid`: Paid bắt buộc có `PaymentMethod`, `PaidDate`, `RecordedBy`; chuyển khoản bắt buộc thêm `ReceiptFilePath`, tiền mặt thì không.

## Cách kiểm tra
- `dotnet build WPSM.sln` — 0 lỗi.
- `dotnet test WPSM.sln` — 333/333 (có 6 test mới trong `tests/Tests/SupplierPaymentTests.cs`: luật domain, Manager tạo Due đúng/sai dòng dịch vụ, nhà cung cấp Inactive bị chặn, Kế toán xác nhận cash/bank, không chi hai lần, công thức lợi nhuận).
- Migration `AddSupplierPayments` đã áp thành công vào database Supabase chính (`dotnet ef database update`), kèm đủ 4 CHECK constraint (`CK_SupplierPayments_Status/Amount/Line/Paid`) và `CK_Suppliers_Status`.
- `npm run build` (React) — 0 lỗi.

## Dữ liệu mẫu
Có thêm `DevelopmentDatabaseSeeder.SeedSuppliersAsync` (9 nhà cung cấp mẫu, mỗi loại ứng một nhóm dịch vụ có `RequiresSupplier
= true`: hoa, thực đơn, mâm quả, âm thanh ánh sáng, nội thất, văn nghệ, ảnh/video, trang điểm, xe hoa; chỉ thêm nhà cung cấp
chưa có theo `Name`, L-19) — nhưng **phương thức này không chạy trên database chính**, vì `appsettings.Development.json` đặt
`"Wpsm": { "SeedDevelopmentData": false }` (tắt từ 01/12, xem SEED-REVIEW, để không seed lại dữ liệu demo lên database chính
mỗi lần khởi động API). Lần đầu tôi đã báo nhầm là "đã xác nhận" chỉ vì API khởi động sạch không lỗi — API khởi động sạch
không chứng minh seeder đã chạy, chỉ chứng minh không có gì ném exception (đã ghi bài học L-45, issue I-053).

9 nhà cung cấp mẫu thực sự được thêm vào database chính bằng một script Npgsql độc lập, một lần, ngoài repo
(`scratchpad/seed-suppliers/`, không commit), chèn trực tiếp vào bảng `Suppliers` theo đúng dữ liệu mẫu, idempotent theo
`Name`. Kết quả chạy: "Đã thêm 9 nhà cung cấp, bỏ qua 0" — xác nhận đúng là bảng đang trống trước đó. `SeedSuppliersAsync`
trong `DevelopmentDatabaseSeeder` vẫn giữ lại trong code để seed một database dev mới (khi `SeedDevelopmentData=true`), nhưng
không có tác dụng trên database chính khi cờ này còn `false`.

## Hạn chế và việc còn lại
- **Chưa test thật trên trình duyệt** (Chrome, tài khoản Manager/Accountant/Admin thật): không có mật khẩu tài khoản test trong phiên này (đọc User Secrets bị chặn quyền). Người dùng cần tự test hoặc cung cấp mật khẩu để Claude test tiếp.
- Chưa có kịch bản `tools/e2e/` dạng HTTP như `integration-api.js` cho SUPPLIER-PAYMENT (cùng lý do thiếu mật khẩu); có thể viết thêm theo đúng mẫu khi có `TEST_PW`.
- Màn Admin "Danh mục nhà cung cấp" không có tìm kiếm/lọc (danh sách nhỏ, chưa cần).
