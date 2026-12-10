# [CLEAN-ARCH] Đưa backend về đúng Clean Architecture

**Trạng thái:** 🔄 Đang làm (bước 1–3 xong, còn chuyển dần các chức năng cũ) · **Ngày:** 2026-11-20, 2026-11-22 · **Tài liệu:** CLAUDE.md, README mục Architecture

## Chức năng này làm gì
Không thêm chức năng mới cho người dùng. Đây là việc sắp xếp lại code backend để:
- quy tắc nghiệp vụ nằm một chỗ, không lẫn với code database;
- kiểm thử được quy tắc mà không cần database;
- đổi công cụ (database, nơi lưu file, email) mà không phải sửa quy tắc.

## Bốn tầng và quy tắc phụ thuộc
Vòng ngoài được biết vòng trong; vòng trong không bao giờ biết vòng ngoài.

```text
API  ──►  Application  ──►  Domain
 │             ▲
 └──►  Infrastructure ──┘   (Infrastructure cài đặt các interface của Application)
```

| Tầng | Chứa gì | Không được chứa |
|---|---|---|
| `src/Domain` | Entity (`Domain/Entities`), quy tắc thuần (`Domain/Rules`, `Domain/Services`), sự kiện miền (`Domain/Events`) | EF Core, HTTP, email, file |
| `src/Application` | Interface repository và record trả về (`Persistence`), use case (`UseCases/<Khu vực>`), interface dịch vụ (`Auth`) | EF Core, `WpsmDbContext` |
| `src/Infrastructure` | `WpsmDbContext`, cấu hình bảng/cột, migration, repository, store, gửi email, Cloudinary, JWT, Hangfire | Quy tắc nghiệp vụ mới |
| `src/API` | Endpoint Minimal API, đăng ký DI trong `Program.cs` | `WpsmDbContext`, truy vấn database, quy tắc nghiệp vụ |

## Đọc và ghi đi theo hai đường khác nhau
```text
Đọc:  Endpoint ──► Repository (Infrastructure) ──► PostgreSQL
Ghi:  Endpoint ──► Use case (Application)
                     ├─ store.Get...           lấy dữ liệu cần thiết
                     ├─ Policy.EnsureCan...    Domain quyết định được hay không
                     ├─ store.Stage...         chuẩn bị thay đổi, chưa lưu
                     ├─ messages....           chuẩn bị thông báo, email
                     └─ unitOfWork.SaveChanges lưu tất cả một lần
```
Phía đọc không có quyết định nghiệp vụ nên không cần use case. Phía ghi có quy tắc, nên quy tắc phải nằm ở Domain và chỉ có một đường đi qua use case.

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/*.cs` | 28 file entity (32 bảng) | Chuyển từ `Infrastructure/Persistence/Entities` sang đây ngày 2026-11-22. Không có attribute EF nào; tên bảng, cột, khóa nằm ở `WpsmDbContext`. |
| `src/Domain/Entities/DayOfTask.Domain.cs` | Entity "giàu": `AddByHand`, `Edit`, `EnsureCanDelete`, `Complete`, `EnsureCanAddProof`, `MarkOverdue`, `IsLate` | Mỗi hàm tự kiểm tra quy tắc của một nhiệm vụ trước khi đổi trạng thái. Use case chỉ gọi hàm, không tự gán `Status`. |
| `src/Domain/Rules/AddonContractPolicy.cs` | Quy tắc hợp đồng phát sinh | Hàm tĩnh, nhận trạng thái và dữ liệu, báo `BusinessRuleException` khi sai. |
| `src/Domain/Rules/CoordinationSheetPolicy.cs` | Quy tắc chốt và duyệt lại phiếu điều phối | Chỉ chốt khi đã khóa; nháp thì chốt tại chỗ, đã chốt thì lên phiên bản mới. |
| `src/Domain/Rules/BusinessRuleException.cs` | Lỗi quy tắc | Kế thừa `InvalidOperationException` nên middleware trong `Program.cs` vẫn trả 400 kèm câu tiếng Việt. |
| `src/Application/UseCases/Ports.cs` | `IUnitOfWork`, `IEventMessages`, `EventParty` | Use case chỉ nói chuyện qua các interface này. |
| `src/Application/UseCases/AddonContracts/AddonContractUseCases.cs` | Tạo, nhắc, hủy, khách xác nhận phát sinh | Mỗi class là một hành động; đọc như kịch bản. |
| `src/Application/UseCases/CoordinationSheets/FreezeCoordinationSheet.cs` | Chốt / duyệt lại phiếu điều phối | Sau khi chốt thì sinh nhiệm vụ điều phối. |
| `src/Application/UseCases/EventStages/LockDueEvents.cs` | Khóa dịch vụ đúng hạn | Gọi từ tác vụ nền `EventStageJob`, không phải từ nút bấm. |
| `src/Domain/Rules/CoordinationTaskPolicy.cs` | Quy tắc nhiệm vụ điều phối theo sự kiện | Mở từ lúc khóa tới khi tất toán; 4 bộ phận; hạn trong khoảng từ 1 ngày trước khóa tới 23:59 ngày cưới; tối đa 3 tệp mỗi lần, 6 tệp mỗi nhiệm vụ. |
| `src/Application/UseCases/CoordinationTasks/CoordinationTaskUseCases.cs` | Sinh, thêm, sửa, xóa, hoàn thành nhiệm vụ, thêm minh chứng | 6 use case; `DayOfRepository` giờ chỉ còn đọc bảng nhiệm vụ và ảnh. |
| `src/Domain/Rules/EventBookingPolicy.cs` | Quy tắc giai đoạn 1: ký hợp đồng và đặt cọc | Thông tin khách, ca còn trống, ngày cưới cách 15–90 ngày, dịch vụ chọn một lần và nằm trong khung giá, đặt cọc tối thiểu 30%, mã sự kiện `WPSM-{năm}-{số}`. |
| `src/Domain/Entities/WeddingProject.Domain.cs`, `User.Domain.cs`, `Payment.Domain.cs` | Entity "giàu" của giai đoạn 1 | `WeddingProject.Book` tạo sự kiện kèm dịch vụ, người điều hành chính, khoản đặt cọc; `User.NewCustomer`, `PrepareForNewBooking` (email nhân viên bị từ chối), `ResetTemporaryPassword`; `Payment.RecordBankReceipt` (chỉ ghi nhận một lần). |
| `src/Application/UseCases/EventBooking/EventBookingUseCases.cs` | Ký sự kiện, gửi lại thông tin đăng nhập, ghi nhận biên nhận đặt cọc | `BookEvent` lưu hai lần trong một transaction (`IUnitOfWork.BeginTransactionAsync`): lần đầu để sự kiện và tài khoản có mã, lần sau cho thông báo và email. `ProjectRepository` giờ chỉ còn đọc. |
| `src/Application/Auth/IPasswordService.cs` | Băm, kiểm tra và tạo mật khẩu tạm | Thay cho việc endpoint tự tạo entity `User` để dùng `IPasswordHasher`. `NewTemporaryPassword` dùng chung cho khách (M-03) và tài khoản do Admin tạo (A-19). |
| `src/Domain/Rules/ResourceAllocationPolicy.cs` | Quy tắc phân bổ tài nguyên (GBR-09) | Trạng thái nào tính vào sức chứa (`Reserved`, `Exception Approved`), số còn thiếu (`Shortage`), số lượng và giờ hợp lệ, sự kiện đã tất toán / đóng thì không phân bổ, ghi chú gửi Admin bắt buộc và tối đa 300 ký tự. |
| `src/Domain/Entities/ResourceAllocation.Domain.cs`, `ExceptionRequest.Domain.cs` | Entity "giàu" của lịch tài nguyên | `ResourceAllocation.Reserve`, `EnsureCanEdit`, `Reschedule`, `Release`; `ExceptionRequest.ForResourceConflict` (gắn qua navigation nên lưu một lần cùng phân bổ mới), `Decide` (chỉ quyết định một lần; duyệt thì phân bổ được vượt, từ chối thì thu hồi). |
| `src/Domain/Rules/PostEventPolicy.cs`, `src/Domain/Entities/Complaint.Domain.cs`, `Rating.Domain.cs` | Quy tắc sau sự kiện | Đánh giá chỉ sau tất toán, một lần, đủ 4 hạng mục (GBR-10); khiếu nại chỉ sau khi sự kiện đã diễn ra, mã `CMP-{đuôi mã sự kiện}-{nn}`. `Complaint`: Manager chỉ xử lý khi đang mở (`ResolveByOperator`, `Escalate`), Admin chỉ quyết khi đã chuyển cấp (`ResolveByAdmin`). |
| `src/Application/UseCases/PostEvent/PostEventUseCases.cs` | 4 use case: `SubmitRatings`, `FileComplaint`, `RespondToComplaint`, `ResolveEscalatedComplaint` | Thông báo đi qua `IEventMessages` (link theo route React thay vì `/M19?...`, `/C16?...`, `/A16`). |
| `src/Application/UseCases/Resources/ResourceAllocationUseCases.cs` | 5 use case: `AllocateResource`, `UpdateResourceAllocation`, `ReleaseResourceAllocation`, `RequestResourceException`, `DecideExceptionRequest` | Phân bổ và dời giữ khóa theo tài nguyên (`LockResourceAsync`, advisory lock của PostgreSQL) trong transaction của `IUnitOfWork`, để hai Manager không cùng lọt qua bước kiểm tra sức chứa. |
| `src/Domain/Entities/Beo.Domain.cs`, `src/Application/UseCases/CoordinationSheets/CoordinationSheetDraftUseCases.cs` | Phiếu điều phối nháp: lưu ghi chú, phát hành 4 phiếu bộ phận, tác vụ nền tổng hợp bản nháp (JOB-03) | `Beo.NewDraft`, `EditNotes`, `Freeze`, `RefreshDepartmentSheets`; store chốt phiếu cũng dùng các hàm này nên phần tạo phiếu bộ phận không còn lặp. JOB-03 lưu một lần cho mọi sự kiện. |
| `src/Domain/Rules/ConfigurationPolicy.cs` (`ServiceCategories`, `ConfigurationPolicy`), `Configuration.Domain.cs` | Cấu hình của Admin: nhóm dịch vụ, khung giá, chính sách, hotline | Danh sách nhóm dịch vụ là quy tắc nên chuyển từ Infrastructure (`WpsmCategoryNames` chỉ còn gọi sang). Chính sách phải nhất quán: giá trị sau khi giảm tối đa vẫn lớn hơn đặt cọc, mốc khóa sau hạn nhà cung cấp và trước ngày ký sớm nhất. |
| `src/Application/UseCases/Configuration/ConfigurationUseCases.cs` | 5 use case: thêm / sửa / bật tắt dịch vụ, khung giá, chính sách | Khung giá và chính sách lưu theo phiên bản có ngày hiệu lực; ngày mới thêm phiên bản, cùng ngày thì sửa phiên bản đó. |
| `src/Domain/Rules/AccountPolicy.cs`, `User.Domain.cs`, `src/Application/UseCases/Accounts/AccountUseCases.cs` | Tài khoản (A-19), hồ sơ, đổi mật khẩu | 6 use case. Admin chỉ tạo Manager/Admin; không tự khóa hay tự đổi vai trò; Manager còn sự kiện chưa đóng thì không khóa, không chuyển Admin. Quy tắc đổi mật khẩu trước đây nằm ngay trong endpoint, nay ở `AccountPolicy.ValidateNewPassword`. Email mật khẩu tạm qua `IAccountMessages` (outbox). |
| `src/Domain/Rules/CoOperatorPolicy.cs`, `WeddingProject.CoOperators.cs`, `src/Application/UseCases/CoOperators/CoOperatorUseCases.cs` | Đồng điều hành: thêm / gỡ người điều hành | Chỉ người tạo hoặc Admin (403 nếu không); lý do 5–500 ký tự; không gỡ người tạo. Lỗi quy tắc giờ là `BusinessRuleException` (400) thay vì chuỗi `Error`. |
| `src/Domain/Rules/SettlementPolicy.cs`, `Settlement.Domain.cs`, `src/Application/UseCases/Settlement/*.cs` | Tất toán (giai đoạn 5): ghi nhận, phát hành biên nhận, JOB-06 phát hành hóa đơn | `RecordSettlement` kiểm tra mọi quy tắc trước rồi mới tải tệp và ghi, tất cả trong một transaction (`FileService` tự lưu nên phải nằm trong transaction). `IssueSettlementInvoices` thay `FinalSettlementService`, mỗi sự kiện lưu riêng, email lỗi không làm mất hóa đơn. |
| `src/Domain/Rules/EventStagePolicy.cs`, `EventStages.Domain.cs`, `src/Application/UseCases/EventStages/EventStageUseCases.cs` | Ghi chú giai đoạn, hủy sự kiện, điều chỉnh dịch vụ (giai đoạn 2), minh chứng nhà cung cấp (giai đoạn 3), nhắc hạn nhà cung cấp (JOB-01) | `WeddingProject.Cancel` hủy phát sinh đang chờ và thu hồi tài nguyên; `AdjustServices` thay dòng dịch vụ và tính lại tổng. `SpecificationRepository` đã xóa vì chỉ có hàm ghi. |
| `src/Infrastructure/UseCases/*.cs` | Store, `EventMessages`, `UnitOfWork` | Phần kỹ thuật: truy vấn EF, soạn nội dung email, `SaveChangesAsync`. |
| `src/Infrastructure/Persistence/WpsmDbContext.cs` | Ánh xạ entity sang bảng | `entity.Ignore(...)` cho `DomainEvents`, `IsLate`, `IsCustom`, `IsDone`: thành phần chỉ dùng cho hành vi, không lưu. Trước đây dùng `[NotMapped]` ngay trong entity. |

### Vì sao entity vẫn để `get; set;`
Chuyển entity vào Domain là để mọi tầng phụ thuộc vào nó, đúng chiều. Biến entity thành "giàu" (thuộc tính `private set`, chỉ đổi qua hàm như `Cancel()`) là bước riêng. Bước đó đụng tới mọi repository cũ đang gán thẳng thuộc tính, nên làm dần theo từng cụm, giống cách template của Jason Taylor cũng để entity gần như toàn `get; set;`.

### Vì sao đổi namespace mà không cần migration
EF Core so sánh bảng và cột, không so sánh namespace. Các chuỗi `Infrastructure.Persistence.Entities.X` trong snapshot và file Designer của migration đã được đổi thành `Domain.Entities.X` cho khớp. Kiểm tra bằng bộ so sánh mô hình của EF (`IMigrationsModelDiffer`) cho kết quả 0 khác biệt.

## Đã chuyển và chưa chuyển
| Phần | Trạng thái |
|---|---|
| Endpoint không dùng `WpsmDbContext` hay entity | ✅ Xong (bước 1). Chỉ còn `Program.cs` và `DevelopmentDatabaseSeeder` (tạo dữ liệu mẫu) dùng entity, vì đây là chỗ ghép hệ thống. |
| Chốt / duyệt lại phiếu điều phối | ✅ Use case + policy (bước 2) |
| Hợp đồng phát sinh: tạo, nhắc, hủy, xác nhận | ✅ Use case + policy (bước 2) |
| Khóa dịch vụ đúng hạn | ✅ Use case (bước 2), quy tắc ở `EventStageRules` |
| Entity nằm ở Domain | ✅ Xong (bước 3), vẫn `get; set;` |
| Nhiệm vụ điều phối trên giao diện (`/day-of`) | ✅ Use case + entity "giàu" + policy (2026-11-22). `DayOfRepository` chỉ còn đọc. |
| Tạo sự kiện, gửi lại thông tin đăng nhập, biên nhận đặt cọc | ✅ Use case + entity "giàu" + policy (2026-11-22). `ProjectRepository` chỉ còn đọc. |
| Lịch tài nguyên: phân bổ, dời / đổi tài nguyên, thu hồi, xin ngoại lệ, Admin quyết định ngoại lệ | ✅ Use case + policy + entity "giàu" (2026-11-23). `ResourceRepository` chỉ còn đọc; `AdminRepository` không còn ghi ngoại lệ. Đã xóa bộ API cũ không trang nào gọi (`ResourceCalendarEndpoints`, `ResourceCalendarRepository`, script `tests/fe07.resource-calendar.ps1`, `resourceCalendarService.js`) theo xác nhận của nhóm. |
| Đánh giá, khiếu nại (khách gửi, Manager xử lý / chuyển cấp, Admin quyết định) | ✅ Use case + policy + entity "giàu" (2026-11-23). `ComplaintRatingRepository` chỉ còn đọc; `AdminRepository` không còn ghi khiếu nại. Đã xóa bộ trùng không trang nào gọi (`FeedbackRepository` và 7 endpoint `/projects/{id}/post-event`, `/ratings`, `/complaints...`, `/resolve`, `/escalate`; các endpoint này cũng không kiểm tra người gọi có thuộc sự kiện). |
| Phiếu điều phối nháp, phiếu bộ phận, JOB-03 | ✅ Use case + entity "giàu" (2026-11-23). `BeoRepository` chỉ còn đọc và xuất PDF. |
| Cấu hình: dịch vụ, khung giá, chính sách, hotline | ✅ Use case + policy + entity (2026-11-23). `ConfigurationRepository`, `ConfigurationAdminRepository` chỉ còn đọc. |
| Tài khoản, hồ sơ, đổi mật khẩu | ✅ Use case + policy + entity (2026-11-23). `UserAccountRepository`, `AccountProfileRepository` chỉ còn đọc. |
| Đồng điều hành | ✅ Use case + policy + entity (2026-11-23). `ProjectManagerRepository` chỉ còn đọc. |
| Quản lý sảnh và ca tiệc (A-20) | ✅ Use case + policy + entity (2026-11-30), làm mới theo Clean Architecture: `HallPolicy`, `Hall.Create/Edit/SetActive/AddSlot`, `HallUseCases`, `HallStore`. Seeder dùng `Hall.Create`. |
| Tất toán và JOB-06 | ✅ Use case + policy + entity (2026-11-23). `ManagerPaymentRepository` chỉ còn đọc; xóa `FinalSettlementService`. |
| Ghi chú giai đoạn, hủy sự kiện, điều chỉnh dịch vụ, minh chứng nhà cung cấp, JOB-01 | ✅ Use case + policy + entity (2026-11-23). `EventFlowRepository`, `SupplierEvidenceRepository` chỉ còn đọc; xóa `SpecificationRepository`. |
| JOB-05 đánh dấu nhiệm vụ quá hạn | ⏳ Còn ở `DetectOverdueTasksService` (đã dùng `DayOfTask.MarkOverdue` và sự kiện miền). Còn lỗi chỉ xét sự kiện diễn ra hôm nay. |
| JOB-04 tải lịch trong ngày | ⏳ Chưa chuyển. Chỉ tạo nhiệm vụ khi sự kiện chưa có nhiệm vụ nào, mà nhiệm vụ đã sinh từ lúc khóa, nên gần như luôn bỏ qua: đề nghị nhóm bỏ. |
| Ghi kỹ thuật còn lại | Giữ: nhật ký thay đổi (`AuditLogRepository`), đánh dấu thông báo đã đọc (`NotificationRepository`), phiên đăng nhập (`RefreshTokenService`), lưu tệp (`FileService`), gửi email (JOB-07). Không có quy tắc nghiệp vụ. |
| Entity "giàu" (hàm hành vi) | 🔄 Có `DayOfTask`, `WeddingProject`, `User`, `Payment`, `ResourceAllocation`, `ExceptionRequest`, `Complaint`, `Rating`, `Beo`, `ServiceCatalogItem`, `PriceFrame`, `PolicyConfig`, `SystemSetting`, `SettlementInvoice`, `StageNote`, `SupplierEvidence`, `Hall`. Chưa đổi sang `private set`. |
| Dọn code không dùng (2026-11-22) | ✅ Bộ API `/day-of-tasks` (`DayOfTaskEndpoints`, `DayOfTaskService`, `IDayOfTaskService`, file test của nó); `IEventFlowRepository.GetPolicyAsync`, `GetHotlineAsync`; record `MarkAsReadResult`, `MarkAllAsReadResult`, `CompleteManagerTaskRequest`; class `SystemAuditActor`; 15 hàm gọi API phía React không trang nào dùng. |

Cách chuyển một chức năng cũ: quy tắc vào `Domain/Rules` (hoặc thành hàm trên entity), kịch bản vào `Application/UseCases/<Khu vực>`, phần đọc/ghi vào `Infrastructure/UseCases`, đăng ký trong `Program.cs`, đổi endpoint gọi use case, xóa hàm ghi cũ khỏi repository.

## Quy tắc nghiệp vụ và quyền
Không đổi quyền. Quy tắc và mã trả về giữ nguyên, trừ vài câu chữ khi gộp hai bộ quy tắc nhiệm vụ điều phối (một trên `DayOfRepository`, một trên `DayOfTask.Complete`) thành một:
- hoàn thành lần hai: "Nhiệm vụ đã được hoàn thành trước đó.";
- thiếu minh chứng bắt buộc: "Nhiệm vụ này yêu cầu từ 1 đến 3 ảnh minh chứng (MSG10).";
- quá 3 tệp một lần: bị chặn cả với nhiệm vụ không bắt buộc minh chứng (trước đây chỉ `DayOfRepository` chặn).

Khi ký sự kiện, ngày đến hạn và ngày trả của khoản đặt cọc giờ lấy theo ngày Việt Nam (`VietnamTime`) thay vì ngày của máy chủ. Trên máy chủ đặt múi giờ Việt Nam thì không khác gì.

## Cách kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi.
- `dotnet test tests/Tests`: 195/195 đạt. Test quy tắc không cần database: `DomainRulesTests.cs` (8), phần đầu `CoordinationTaskTests.cs` (10) và `EventBookingTests.cs` (9). Phần sau của hai file đó chạy use case trên database trong bộ nhớ (6 + 8).
- So sánh mô hình EF với snapshot: 0 khác biệt, không cần migration.
- Chạy API thật trên database tạm `wpsm_verify` (Supabase), đã xóa sau khi thử:
  - đăng nhập Manager và Admin;
  - xem sự kiện, sảnh, nhiệm vụ điều phối, phiếu điều phối;
  - chốt phiếu khi chưa khóa (400) và khi đã khóa (200, phiên bản 1);
  - tạo phát sinh (201), nhắc ngay (400), hủy thiếu lý do (400), hủy hợp lệ (200);
  - các trang Admin: tài khoản, sự kiện, nhật ký.
- Nhiệm vụ điều phối trên `wpsm_verify` (2026-11-22): sinh nhiệm vụ (15) và chặn khi chưa khóa; thêm khi chưa khóa (400), tên quá ngắn (400), thêm hợp lệ; sửa; hoàn thành thiếu ảnh bắt buộc (400, MSG10); hoàn thành có ảnh (ảnh lên Cloudinary thư mục `wpsm/test`, đã xóa); xóa nhiệm vụ đã xong (400), nhiệm vụ sinh từ dịch vụ (400), nhiệm vụ tự thêm (200); thêm minh chứng sau.

- Ký sự kiện trên `wpsm_verify` (2026-11-22): ngày cưới chỉ còn 10 ngày (400), đặt cọc dưới 30% (400), email nhân viên (400), ký hợp lệ trả tiền mặt (201, có mật khẩu tạm), trùng ca (400), khách cũ chuyển khoản (201, không mật khẩu mới); gửi lại thông tin đăng nhập (200); biên nhận đặt cọc: đã trả tiền mặt (400), chuyển khoản (200, PDF lên Cloudinary `wpsm/test`, đã xóa), ghi lần hai (400), tải về (200); ảnh JPG hỏng bị từ chối (MSG17).

- Lịch tài nguyên trên `wpsm_verify` (2026-11-23), đã xóa sau khi thử: phân bổ 8/10 (200); thêm 5 (409, MSG08); xin ngoại lệ thiếu ghi chú (400), có ghi chú (200, `EXC-0001`); phân bổ thêm 2 khi yêu cầu đang chờ (200, phân bổ chờ không tính); sửa phân bổ đang chờ (400); dời lên 9 (409), dời về 7 (200); `/resource-allocations/{id}/exception` khi không xung đột (400); sự kiện đã tất toán (400); xem xung đột, lịch (200); Admin: thiếu ghi chú (400), duyệt (204, phân bổ thành `Exception Approved`, Manager nhận thông báo), duyệt lần hai (400); thu hồi (204).
- Đánh giá và khiếu nại trên `wpsm_verify` (2026-11-23), đã xóa sau khi thử: sự kiện đã tổ chức nhưng chưa tất toán thì `canRate=false` và gửi đánh giá bị chặn (400); khiếu nại trống (400, MSG25); khiếu nại hợp lệ (201, `CMP-03-01`, tự tạo phiếu điều phối v1 vì sự kiện mẫu chưa có); sai phiên bản phiếu (400); sự kiện chưa diễn ra (400); sự kiện đã tất toán đánh giá được, lần hai bị chặn (400); thao tác lạ (400); chuyển cấp (200); Manager tự giải quyết khiếu nại đã chuyển cấp (400); Admin thiếu quyết định (400), giải quyết (204), lần hai (400); 5 thông báo có link đúng route React.
- Unit test sau các bước này: 185/185 (bỏ 30 test của code đã xóa, thêm 13 trong `ResourceAllocationTests.cs` và 9 trong `PostEventTests.cs`).
- Sau các cụm phiếu điều phối nháp, cấu hình, tài khoản, đồng điều hành, tất toán, giai đoạn và JOB-06 (2026-11-23): 200/200 (thêm `CoordinationSheetDraftTests.cs` 5, `ConfigurationUseCaseTests.cs` 5, `AccountUseCaseTests.cs` 5; các test cũ của đồng điều hành, tất toán, giai đoạn, JOB-06 đổi sang gọi use case). Các cụm này **chưa chạy thật** trên `wpsm_verify`.

## Hạn chế và việc còn lại
- Bộ ghi đang chạy không kiểm tra giờ phân bổ nằm trong ngày cưới, và cho sửa phân bổ đã được Admin duyệt vượt (code chết đã xóa có hai kiểm tra này). Giữ nguyên hành vi, chưa thêm.
- Hành vi thay đổi khi chuyển đánh giá / khiếu nại (theo SRS và giao diện): chặn đánh giá trước tất toán, chặn khiếu nại trước khi sự kiện diễn ra (lỗi ghi trong bàn giao 23/11); Manager không còn tự giải quyết khiếu nại đã chuyển Admin (giao diện vốn chỉ cho thao tác khi đang mở, và trang hiển thị "Admin" là người giải quyết); chọn sai phiên bản phiếu điều phối báo lỗi thay vì tạo phiếu v1 mới; trang C-13 báo "đánh giá sau khi tất toán" và ẩn nút gửi khi `canRate=false`.
- Biên nhận đặt cọc được tải lên Cloudinary trước khi kiểm tra "đã ghi nhận chưa", nên khi bị từ chối vẫn để lại một tệp thừa. Có từ trước khi chuyển; nên kiểm tra trước khi tải lên.
- Tác vụ nền JOB-04 và JOB-05 chạy qua `LoadDayOfTimelineService` và `DetectOverdueTasksService` (Infrastructure), chưa chuyển thành use case (xem bảng trên).
- Hành vi thay đổi ở các cụm 2026-11-23: ngày hiệu lực khung giá lấy theo ngày Việt Nam; lỗi quy tắc đồng điều hành trả 400 qua middleware; ghi nhận tất toán sai số tiền không còn để lại hóa đơn và trạng thái "Đã tổ chức" đã lưu trước đó; tất toán và hủy sự kiện gửi thông báo qua `IEventMessages` (không còn trường liên kết `RelatedEntity`).
- `ReceiptPdfGenerator` (tạo PDF) đang nằm ở `Domain/Services`; đúng ra là việc của Infrastructure, chưa chuyển.
- `FileService.StoreAsync` tự gọi `SaveChanges`; use case nào tải tệp phải bọc transaction hoặc gọi tải tệp ngay trước khi lưu. Hai hàm trùng chức năng không ai gọi trong `DayOfRepository` (`LoadTodayAsync`, `DetectOverdueAsync`) đã xóa.
- `tools/e2e/run.ps1` vẫn dùng SQL Server (`sqlcmd`), chưa chạy được trên PostgreSQL, nên chưa có kiểm thử giao diện bằng Chrome cho thay đổi này.
- JOB-04, JOB-05 trong bảng "chưa chuyển" ở trên.
