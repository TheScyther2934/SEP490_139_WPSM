# [SUPPLIER-PAYMENT] Danh mục nhà cung cấp, chi phí trả nhà cung cấp, lợi nhuận dự kiến

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo yêu cầu người dùng) |
| Iteration / Độ khó | Trung bình |
| Trạng thái | ⚠️ Xong code, chưa test thật trên trình duyệt |
| Tiến độ | 90% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-10 10:50 / 2026-12-13 00:10 |
| Thời gian thực tế | ~2 giờ 15 phút, lấy từ nhật ký (gồm CATALOG-SUPPLIER-LINK, trang Chi phí nhà cung cấp 2026-12-12, sửa lỗi pay-bank và "Lợi nhuận dự kiến" A-11 2026-12-13) |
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
| 2026-12-12 ~23:00 | Người dùng: "tôi muốn nó phải một trang để adim và kế toán xem được, kế toán sẽ giải quyết về thu chi, admin chỉ cần xem" — thêm `SupplierPaymentListItemView`/`ListAllAsync`, route `GET /admin/supplier-payments` (Admin+Accountant), thu hẹp nhóm `finance` (`pay-cash`/`pay-bank`) từ Admin+Accountant xuống chỉ Accountant | `dotnet build` 0 lỗi, `dotnet test` 352/352 |
| 2026-12-12 23:15 | Thêm trang client `pages/admin/SupplierPayments/index.jsx`, route `/admin/supplier-payments` + `/accountant/supplier-payments`, menu "Chi phí nhà cung cấp" trong nhóm Thanh toán ở cả 2 layout; thêm `canPay = useIsAccountant()` vào tab cũ `SupplierPaymentsTab.jsx` để Admin không còn thấy nút/dialog xác nhận chi | `npm run build` 0 lỗi |
| 2026-12-12 23:26 | Khởi động lại API (port 5128), gọi `GET /api/wpsm/admin/supplier-payments` không token | Trả 401 — xác nhận route mới đã nạp, yêu cầu đăng nhập đúng như kỳ vọng |
| 2026-12-12 ~23:30 | Người dùng: "chưa có data về cái này, bạn hãy thêm data vào cho tôi" — tạo dữ liệu mẫu qua API thật (không chèn SQL thẳng): đăng nhập `manager@wpsm.local`/`admin@wpsm.local` (tài khoản test có sẵn), gọi đúng route `CreateSupplierPaymentDue`/`pay-cash`/`pay-bank` cho các dòng dịch vụ thật của `WPSM-2026-033` (9 dòng) | Phát hiện lỗi thật: `pay-bank` trả 400 "Loại tệp không hợp lệ" |
| 2026-12-12 ~23:40 | Sửa lỗi: thêm `"SupplierPaymentReceipt"` vào `FileService.Folders` + migration `AddSupplierPaymentReceiptPurpose` (CHECK) | `pay-bank` vẫn lỗi — lộ lỗi thứ 2: cột `Purpose` varchar(20), tên 22 ký tự vượt giới hạn (Postgres 22001) |
| 2026-12-12 23:41–23:42 | Đổi tên ngắn hơn `"SupplierReceipt"` (15 ký tự) ở `FileService.cs`/`SupplierRepository.cs`, migration `FixSupplierReceiptPurposeLength` áp lên database Supabase chính | `dotnet build` 0 lỗi; `pay-bank` qua được sau khi khởi động lại API |
| 2026-12-12 23:4x | Khởi động lại API 4 lần liên tiếp bị lỗi `PostgreSqlDistributedLockException` (khóa Hangfire kẹt) | Tìm nguyên nhân bằng script Npgsql tạm (`.tmp_scratch/lockfix/`, dùng `AddUserSecrets` để lấy đúng connection string như API, không tự đọc secret): bảng `hangfire."lock"` tồn 28 dòng khóa kẹt từ nhiều ngày trước, không tự dọn khi tiến trình dừng không sạch — chưa xóa (đang xin phép người dùng), tạm chạy API với `Hangfire__Enabled=false` cho riêng phiên này |
| 2026-12-12 23:50–2026-12-13 00:05 | Người dùng hỏi: xem được "chi phí sau khi trừ chi phí nhà cung cấp" trong `/admin/reports/net-revenue` không — lập plan (dùng EnterPlanMode), người dùng duyệt | Thêm `SupplierCost`/`NetProfit` vào `NetRevenueRow`, `NetProfit` tổng vào `AdminReportView`; cột mới ở `NetRevenueReport.jsx`; thẻ KPI "Lợi nhuận dự kiến" ở `ReportSummary.jsx`; test mới `NetRevenueTests.cs` |
| 2026-12-13 00:08 | `dotnet build` 0 lỗi; `dotnet test WPSM.sln` | 353/353 pass (1 lỗi nhỏ trong assert của test mới tự viết sai — sửa lại rồi pass) |
| 2026-12-13 00:09 | `npm run build` (src/Client) | 0 lỗi |
| 2026-12-13 00:10 | Khởi động lại API, chạy tiếp script tạo dữ liệu mẫu còn thiếu cho `WPSM-2026-033` (đủ 9 dòng, gồm 1 chuyển khoản đã sửa lỗi), gọi `GET /admin/reports?from=2026-12-01&to=2026-12-31` đúng URL người dùng đưa ra | `supplierCost=81,950,000`, `netProfit` khác 0 — xác nhận đúng trên database thật |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Đánh giá nhà cung cấp | (a) dùng lại `Rating` + thêm module "Supplier"; (b) bỏ đánh giá khỏi scope | Chọn (b): `Rating` có `UQ_Rating_Project_Module` (1 đánh giá/dự án/module) và `PostEventPolicy.RatingModules` cố định 4 giá trị, không hợp khi một sự kiện có thể có nhiều nhà cung cấp cùng loại dịch vụ. Thêm FK mới vào `Rating` sẽ phá cấu trúc hiện có; bỏ khỏi scope và ghi rõ trong explain doc |
| Đặt CHECK constraint cho bảng mới | (a) sửa `InitialPostgresExtras.cs` (theo L-43 là sai); (b) khai báo `HasCheckConstraint` ngay trong Fluent model của bảng mới | Chọn (b): vì là bảng mới hoàn toàn, EF tự sinh đúng SQL `CreateTable` kèm CHECK trong migration, không cần `AddCheckConstraint` thủ công |
| Trùng tên `ListAsync` giữa `ISupplierRepository` và `ISupplierPaymentRepository` | (a) gộp 2 interface; (b) đổi tên 1 phương thức | Chọn (b): đổi `ListAsync(eventCode)` thành `ListPaymentsAsync` để giữ 2 interface tách bạch theo đúng vai trò (catalog admin vs. chi phí theo sự kiện) |
| Trả về entity thô từ use case tạo/sửa Supplier | (a) trả `Supplier` entity; (b) thêm `SupplierView` record | Chọn (b): theo đúng khuôn `ResourceCatalogUseCases.cs`, tránh rủi ro serialize navigation property; bỏ trường `PaymentCount` không cần thiết để không phải thêm truy vấn phụ |
| Trang "Chi phí nhà cung cấp" tổng hợp cần route ghi riêng hay dùng lại route cũ | (a) thêm `pay-cash`/`pay-bank` dưới `/admin/supplier-payments/{id}/...`; (b) dùng lại route cũ `/projects/{code}/supplier-payments/{id}/...`, nhờ `projectCode` có sẵn trên mỗi dòng của `ListAllAsync` | Chọn (b): không cần route ghi mới, không lặp logic; danh sách tổng hợp chỉ là một cách đọc khác của cùng dữ liệu |
| Chặn Admin xác nhận chi | (a) chỉ ẩn nút ở client (`canPay`); (b) ẩn nút client + thu hẹp quyền ở route `finance` | Chọn (b): ẩn ở client không đủ, Admin vẫn gọi được API trực tiếp nếu chỉ ẩn UI; phải khóa ở backend mới đúng là "Admin chỉ xem" |
| Tạo dữ liệu mẫu SupplierPayment | (a) chèn SQL trực tiếp vào `SupplierPayments` (như đã làm với `Suppliers` trước đó); (b) gọi đúng use case qua API thật bằng tài khoản Manager/Accountant test có sẵn | Chọn (b): đi qua use case thật (`CreateSupplierPaymentDue`, `PaySupplierPaymentCash`/`Bank`) vừa tạo dữ liệu vừa là một lượt test thủ công thật trên database thật — nhờ vậy phát hiện được lỗi `pay-bank` thật (xem dưới), điều mà chèn SQL thẳng sẽ không bao giờ lộ ra |
| Tên purpose file quá dài cho cột `varchar(20)` | (a) nới cột `Purpose` lên varchar dài hơn (đổi schema cột hiện có); (b) đổi tên purpose ngắn hơn (`"SupplierReceipt"` thay `"SupplierPaymentReceipt"`) | Chọn (b): không cần đổi kiểu cột đang dùng cho 8 purpose khác, chỉ cần chọn tên trong giới hạn 20 ký tự — ít rủi ro hơn, đúng tinh thần "chỉ sửa vừa đủ" |
| "Lợi nhuận dự kiến" tính theo cơ sở nào (ngày cưới hay ngày chi) | (a) theo `PaidDate` của SupplierPayment (dòng tiền thực tế); (b) theo `EventDate` của sự kiện, cùng cơ sở với ContractValue/AddonValue | Chọn (b): khoản `Due` chưa có `PaidDate`, và mọi cột khác trong bảng (trừ "Đã thu") đã theo ngày cưới — theo (a) sẽ tạo 2 cơ sở thời gian khác nhau trong cùng 1 dòng, khó hiểu hơn |

## Vấn đề gặp phải
- I-051: 18 test cũ lỗi (`Resource.Status` thiếu trong fixture) — không do chức năng này gây ra, đã sửa và ghi vào `docs/issues/ISSUE_TRACKER.md`.
- I-053: báo nhầm "đã xác nhận seed nhà cung cấp chạy thành công" vì không kiểm tra cờ `Wpsm:SeedDevelopmentData=false` trong `appsettings.Development.json` — đã sửa bằng script chèn dữ liệu trực tiếp, đã ghi bài học L-45.
- Lỗi thật mới (2026-12-12, chưa có mã I- riêng, nên ghi vào `docs/issues/ISSUE_TRACKER.md` ở bước sau): route `pay-bank` cho chi phí nhà cung cấp **chưa từng chạy được thật** từ lúc tạo (10/12) đến lúc phát hiện (12/12), vì `FileService.Folders` thiếu purpose và cột `Purpose` quá ngắn cho tên purpose đã chọn. Unit test (`SupplierPaymentTests.cs`) dùng `FakeFiles` nên không gọi `FileService` thật, không bắt được. Bài học: route có upload file bắt buộc phải test ít nhất 1 lần qua `FileService` thật (hoặc qua API thật), không chỉ qua fake trong unit test.
- Tiến trình API bị dừng không sạch (TaskStop) nhiều lần trong phiên trước đó làm kẹt khóa `hangfire."lock"` (28 dòng tồn đọng từ nhiều ngày) — không liên quan trực tiếp đến SUPPLIER-PAYMENT nhưng chặn việc khởi động lại API để nạp các sửa lỗi trên; đang tạm chạy với `Hangfire__Enabled=false`, chưa xóa các dòng khóa kẹt (đang chờ người dùng xác nhận vì đây là hành động xóa dữ liệu trên database dùng chung).

## Kết quả kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi.
- `npm run build` (src/Client): 0 lỗi.
- `dotnet test WPSM.sln`: 333/333 pass, gồm 6 test mới trong `SupplierPaymentTests.cs` (tạo/sửa supplier, validate dòng XOR SpecItem/AddonItem, trả tiền mặt, trả chuyển khoản cần file, chặn trả 2 lần, công thức lợi nhuận).
- Migration `AddSupplierPayments` đã chạy `dotnet ef database update` thành công trên database Supabase chính (bảng `Suppliers`, `SupplierPayments` cùng CHECK/FK).
- **Chưa test**: chưa đăng nhập thật qua Chrome/HTTP để bấm màn hình Admin/Manager/Accountant, vì không có mật khẩu tài khoản test (`Wpsm:Seed:*:Password` nằm trong User Secrets máy khác, không được phép đọc). Toàn bộ kiểm tra hành vi dựa trên unit test InMemory, không phải test sống trên database thật qua giao diện.

### Mở rộng 2026-12-12: trang "Chi phí nhà cung cấp" tổng hợp + Admin chỉ xem
- `dotnet build WPSM.sln -v q --nologo -o <tmp>`: 0 lỗi (3 warning có trước, không liên quan).
- `dotnet test WPSM.sln -v q --nologo`: 352/352 pass (không thêm test mới — thay đổi chỉ là đọc tổng hợp + thu hẹp quyền route, không thêm luật nghiệp vụ mới để test domain; đã có test cho `PaySupplierPaymentCash`/`Bank` từ trước).
- `npm run build` (src/Client): 0 lỗi.
- Khởi động lại API (dừng tiến trình cũ, chạy lại `dotnet run --project src/API/API.csproj --launch-profile http`), `curl http://localhost:5128/` 200, `curl http://localhost:5128/api/wpsm/admin/supplier-payments` (không token) trả 401 — xác nhận route mới đã nạp và yêu cầu đăng nhập.
- **Chưa test**: chưa đăng nhập thật bằng trình duyệt để xem trang mới, xác nhận Admin không còn thấy nút "Xác nhận đã chi", hoặc Kế toán bấm xác nhận chi thành công — không có mật khẩu tài khoản test, và theo yêu cầu người dùng không dùng Chrome DevTools MCP trong phiên này nữa.

### Mở rộng 2026-12-13: sửa lỗi pay-bank + "Lợi nhuận dự kiến" trong báo cáo A-11
- `dotnet build WPSM.sln -v q --nologo -o .tmp_scratch/build_netrevenue`: 0 lỗi.
- `dotnet test WPSM.sln -v q --nologo`: 353/353 pass (thêm `tests/Tests/NetRevenueTests.cs`: chi phí nhà cung cấp = Paid + Due, lợi nhuận dự kiến cộng dồn đúng theo tháng và không bị chặn ở 0 khi lỗ).
- `npm run build` (src/Client): 0 lỗi.
- 2 migration `AddSupplierPaymentReceiptPurpose`/`FixSupplierReceiptPurposeLength` đã `dotnet ef database update` lên database Supabase chính.
- Xác nhận thật qua API (không qua trình duyệt): đăng nhập Kế toán (`admin@wpsm.local`), gọi `GET /admin/reports?from=2026-12-01&to=2026-12-31` — đúng URL người dùng đưa ra — trả `supplierCost=81.950.000`, `netProfit` khác 0, khớp đúng tổng các khoản chi đã tạo cho `WPSM-2026-033`. Đồng thời xác nhận `pay-bank` đã hết lỗi (gọi được, trả 200).
- **Chưa test**: chưa mở bằng trình duyệt thật để xem 2 cột mới và thẻ KPI hiển thị đúng giao diện (không dùng Chrome DevTools MCP theo yêu cầu người dùng) — mời người dùng tự mở `http://localhost:5173/admin/reports/net-revenue?from=2026-12-01&to=2026-12-31` để xem.
- Dữ liệu mẫu SupplierPayment chỉ hoàn tất đầy đủ cho `WPSM-2026-033` (9 dòng); 3 sự kiện còn lại dự định (`WPSM-2026-023/031/028`) không tạo được vì tài khoản Manager test (`manager@wpsm.local`) không phải người phụ trách được "nhận" các sự kiện đó (403 "Người phụ trách là Minh Manager" — đúng cơ chế `IOperatorGate`, L-38) — không ảnh hưởng tính năng, chỉ là dữ liệu mẫu còn ít hơn kế hoạch ban đầu.

## Việc còn lại
- Test thủ công trên Chrome với tài khoản Admin/Manager/Accountant thật (cần người dùng cung cấp mật khẩu hoặc tự test) — gồm cả trang mới `/admin/supplier-payments`, `/accountant/supplier-payments` và báo cáo A-11 với 2 cột mới.
- Viết `tools/e2e/supplier-payment.js` (HTTP integration test) khi có `TEST_PW`.
- Xóa các dòng khóa kẹt trong `hangfire."lock"` khi người dùng xác nhận, rồi chạy lại API với Hangfire bật đầy đủ.
- Tạo thêm dữ liệu mẫu SupplierPayment cho các sự kiện còn lại nếu người dùng muốn (cần tài khoản Manager đúng người phụ trách).
- Commit/push khi người dùng yêu cầu.
