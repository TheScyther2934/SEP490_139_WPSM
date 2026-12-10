# [CLEAN-ARCH] Đưa backend về đúng Clean Architecture

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Refactor |
| Trạng thái | ⚠️ Mọi luồng ghi nghiệp vụ qua use case, trừ JOB-04 và JOB-05; chưa chạy e2e giao diện |
| Tiến độ | 80% (thiếu mốc kiểm thử giao diện e2e; 6 cụm của ngày 23/11 mới test bằng unit test) |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-20 18:37 / 2026-11-23 (phần code); cập nhật tài liệu 2026-11-27 14:19 |
| Thời gian thực tế | khoảng 2,5 giờ (bước 1–2 khoảng 1 giờ ngày 2026-11-20; ngày 2026-11-22: bước 3 khoảng 0,5 giờ, nhiệm vụ điều phối 0,25 giờ, dọn code không dùng và ký sự kiện 0,75 giờ). Ngày 2026-11-23: không ghi giờ bắt đầu/kết thúc từng phần trong phiên làm việc, nên không ước lượng |
| Git | Đã commit trong `3fabe42` (2026-11-24, 204 tệp) và đã push `origin/setup-supabase`. Lưu ý: tên commit là "revert clean architecture" nhưng nội dung là thêm code Clean Architecture |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: CLAUDE.md, README mục Architecture, template Jason Taylor (Clean Architecture cho .NET)
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt: 200/200 (2026-11-23). Đến 2026-11-22: 195/195, thêm 8 test quy tắc Domain, 16 test nhiệm vụ điều phối, 17 test ký sự kiện; bỏ 4 test của bộ API đã xóa
- [x] Chạy với phụ thuộc thật: API trên database tạm `wpsm_verify` (Supabase PostgreSQL), đã xóa sau khi thử. Chưa chạy thật: phiếu điều phối nháp, cấu hình, tài khoản, đồng điều hành, tất toán, nhóm giai đoạn, JOB-06
- [x] Có file giải thích: [clean-architecture.md](../explain/clean-architecture.md)

Chưa chạy `tools/e2e/run.ps1` vì script vẫn viết cho SQL Server.

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-20 18:37 | Bước 1: gỡ `WpsmDbContext` và entity khỏi endpoint | 3 truy vấn chuyển vào repository (sảnh, biên nhận đặt cọc, ảnh minh chứng); thêm `IPasswordService` |
| 2026-11-20 | Bước 2: tách quy tắc khỏi repository cho 3 luồng ghi | `CoordinationSheetPolicy`, `AddonContractPolicy`; 6 use case; store, `EventMessages`, `UnitOfWork`; gỡ hàm ghi cũ khỏi `BeoRepository`, `AddonContractRepository`, `EventFlowRepository` |
| 2026-11-20 | Test và chạy thật | 166/166; chạy trên `wpsm_verify`, các mã trả về đúng |
| 2026-11-22 11:05 | Bước 3: chuyển 28 file entity sang `src/Domain/Entities` | Đổi namespace ở 94 file (code, test, migration) |
| 2026-11-22 11:08 | Build | Lỗi khóa file do API của người dùng đang chạy; build sang thư mục riêng (`--artifacts-path`), 0 lỗi |
| 2026-11-22 11:10 | So sánh mô hình EF với snapshot | 0 khác biệt, không cần migration |
| 2026-11-22 11:11 | Gỡ `[NotMapped]` khỏi Domain | EF hiểu `DomainEvents` là bảng liên kết và báo lỗi; chuyển sang `entity.Ignore(...)` trong `WpsmDbContext`, so sánh lại 0 khác biệt |
| 2026-11-22 11:14 | Chạy API thật trên `wpsm_verify` | Đăng nhập, xem dữ liệu, chốt phiếu, tạo/nhắc/hủy phát sinh, trang Admin đều đúng; đã xóa database tạm |
| 2026-11-22 11:20 | Viết file giải thích và báo cáo | Thêm bảng đã chuyển / chưa chuyển |
| 2026-11-22 11:31 | Phần 1: nhiệm vụ điều phối (`DayOfRepository`) | Phát hiện bộ API thứ hai `/day-of-tasks` không có trang nào gọi, và 2 hàm tác vụ nền trùng không ai dùng (đã xóa) |
| 2026-11-22 11:33 | Quy tắc vào `CoordinationTaskPolicy` và entity `DayOfTask` (`AddByHand`, `Edit`, `EnsureCanDelete`, `Complete`, `EnsureCanAddProof`); 6 use case; `CoordinationTaskStore`; `DayOfRepository` chỉ còn đọc | Build 0 lỗi, EF 0 khác biệt |
| 2026-11-22 11:35 | Chạy test | 3 test cũ của `DayOfTask` đòi đúng `InvalidOperationException`, đổi sang `BusinessRuleException`; thêm 16 test; 182/182 |
| 2026-11-22 11:38 | Chạy thật trên `wpsm_verify`, Cloudinary thư mục `wpsm/test` | 13 trường hợp đúng; đã xóa database tạm và 4 file thử trên Cloudinary |
| 2026-11-22 12:12 | Xóa code không dùng (theo yêu cầu) | Bộ API `/day-of-tasks` và test của nó, 2 hàm của `IEventFlowRepository`, 3 record, `SystemAuditActor`, 15 hàm gọi API phía React; React build đạt, 178/178 |
| 2026-11-22 12:17 | Phần 2: ký sự kiện, gửi lại thông tin đăng nhập, biên nhận đặt cọc (`ProjectRepository`) | `EventBookingPolicy`; hành vi trên `WeddingProject`, `User`, `Payment`; 3 use case; `EventBookingStore`; `IUnitOfWork.BeginTransactionAsync`; `IPasswordService.NewTemporaryPassword` (Admin dùng chung) |
| 2026-11-22 12:30 | Test | Thêm 17 test, 195/195; EF 0 khác biệt |
| 2026-11-22 12:35 | Chạy thật trên `wpsm_verify` | Script thử lỗi 2 lần (thiếu mã dịch vụ; Git Bash làm hỏng chữ có dấu), sửa script; 15 trường hợp đúng; đã xóa database tạm và 5 file thử |
| 2026-11-23 | Lịch tài nguyên | `ResourceAllocationPolicy`, entity `ResourceAllocation`/`ExceptionRequest`, 5 use case, khóa theo tài nguyên trong transaction; xóa `SaveAsync`/`ReleaseAsync` không endpoint nào gọi; chạy thật trên `wpsm_verify` 17 trường hợp đúng, đã xóa database |
| 2026-11-23 | Nhóm quyết định xóa 2 bộ API trùng không trang nào gọi | Xóa `ResourceCalendarEndpoints`/`ResourceCalendarRepository`, `resourceCalendarService.js`, `tests/fe07.resource-calendar.ps1`; xóa `FeedbackRepository` và 7 endpoint |
| 2026-11-23 | Đánh giá, khiếu nại | `PostEventPolicy`, entity `Complaint`/`Rating`, 4 use case; thêm quy tắc theo SRS (đánh giá sau tất toán, khiếu nại sau sự kiện); trang C-13 xét `canRate`; chạy thật 15 trường hợp đúng (một lần mất kết nối Supabase, chạy lại đạt), đã xóa database |
| 2026-11-23 | Phiếu điều phối nháp, cấu hình, tài khoản, đồng điều hành | Entity `Beo`, `ConfigurationPolicy`/`ServiceCategories`, `AccountPolicy`, `CoOperatorPolicy`; 16 use case; quy tắc đổi mật khẩu chuyển khỏi endpoint; 200/200 |
| 2026-11-23 | Tất toán, nhóm giai đoạn, JOB-06 | `SettlementPolicy`, `EventStagePolicy`; 8 use case; `IssueSettlementInvoices` thay `FinalSettlementService`; xóa `SpecificationRepository`. Test tất toán lỗi vì test tự tạo database không bỏ cảnh báo transaction, chuyển sang `TestFixtures.NewDb()`; 200/200 |
| 2026-11-23 | Chạy toàn bộ test lần đầu treo quá 10 phút ở bước build | Chạy lại với `--blame-hang-timeout 60s`: 200/200 trong 8 giây, không có test treo |
| 2026-11-24 21:41 | Sửa build lỗi CS0234 sau khi xóa `FinalSettlementService.cs` (I-022) | Xóa `using Infrastructure.Payments;` ở `Program.cs`; build 0 lỗi, 200/200 unit test đạt. Chưa chạy e2e vì `run.ps1` còn dùng SQL Server |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Hai bộ API cùng làm một việc (lịch tài nguyên, khiếu nại) | Chuyển cả hai / chỉ chuyển bộ trang đang gọi, xóa bộ kia | Hỏi nhóm; nhóm chọn xóa bộ không dùng: giữ một bộ quy tắc, bộ khiếu nại cũ còn thiếu kiểm tra quyền theo sự kiện |
| Bộ ghi đang chạy thiếu quy tắc mà code chết có (giờ trong ngày cưới) | Thêm quy tắc / giữ nguyên | Giữ nguyên hành vi đang chạy, ghi vào việc còn lại; chỉ thêm quy tắc khi SRS và bàn giao đã ghi là lỗi (đánh giá, khiếu nại) |
| `FileService` tự `SaveChanges` trong use case | Sửa `FileService` / bọc transaction | Bọc transaction ở tất toán và kiểm tra mọi quy tắc trước khi tải tệp; sửa `FileService` đụng nhiều chỗ khác |
| Lỗi 403 của đồng điều hành | Ngoại lệ riêng cho 403 / giữ kết quả `Forbidden` | Giữ `ProjectManagerResult` cho 404/403, quy tắc dùng `BusinessRuleException` (400) như mọi cụm |
| Quy tắc lẫn trong repository | Chuyển tất cả một lần / chuyển 3 luồng quan trọng trước | 3 luồng trước (phiếu điều phối, phát sinh, khóa dịch vụ) để có mẫu; các chức năng khác chuyển khi sửa tới, tránh rủi ro lớn một lần |
| Phía đọc có cần use case không | Mọi endpoint qua use case / chỉ phía ghi | Chỉ phía ghi: phía đọc không có quyết định, thêm use case chỉ là một lớp rỗng |
| Entity nằm ở Infrastructure | Entity "giàu" kiểu DDD / chuyển nguyên trạng vào Domain | Chuyển nguyên trạng: database không đổi, không phải viết lại repository; entity "giàu" làm dần theo cụm |
| `[NotMapped]` trong Domain | Giữ attribute / cấu hình trong Infrastructure | `entity.Ignore(...)` trong `WpsmDbContext`: Domain không còn chỉ dẫn nào dành cho database |
| Application có nên dùng `DbSet` như template Jason Taylor | Dùng `IApplicationDbContext` / giữ store và repository | Giữ store và repository: Application hiện không phụ thuộc EF, không cần đổi lại |

## Vấn đề gặp phải
Không ghi vào issue tracker: các lỗi build (thiếu gói Identity ở Infrastructure, thiếu `using`) và lỗi `[NotMapped]` được phát hiện và sửa ngay trong lúc làm.

## Kết quả kiểm tra
- Build 0 lỗi. 3 cảnh báo cũ, không liên quan (tham số không dùng, lệch phiên bản EF Relational trong project test).
- 200/200 unit test đạt (2026-11-23).
- Mô hình EF khớp snapshot: 0 khác biệt.
- Chạy thật trên Supabase (`wpsm_verify`): 15 lời gọi API cho bước 1–3, 13 trường hợp nhiệm vụ điều phối và 15 trường hợp ký sự kiện / đặt cọc (có tải tệp lên Cloudinary) đều đúng.
- Lịch tài nguyên và đánh giá/khiếu nại chạy thật trên `wpsm_verify` (2026-11-23).
- **Chưa test:** giao diện React bằng Chrome (e2e); chạy thật cho phiếu điều phối nháp, cấu hình, tài khoản, đồng điều hành, tất toán, nhóm giai đoạn, JOB-06.

## Việc còn lại
- **Viết lại `tools/e2e/run.ps1` cho PostgreSQL** (tạo database tạm trên Supabase, `dotnet ef database update`, xóa sau khi chạy) để có lại kiểm thử giao diện.
- **Chạy thật trên `wpsm_verify`** các cụm của ngày 23/11 chưa chạy (danh sách ở trên).
- **JOB-05:** chuyển thành use case và sửa lỗi chỉ xét sự kiện hôm nay. **JOB-04:** nhóm quyết định bỏ.
- **Đổi tên hoặc ghi chú commit `3fabe42`** để nhóm không hiểu nhầm là đã gỡ Clean Architecture.
- **Biên nhận đặt cọc:** kiểm tra "đã ghi nhận chưa" trước khi tải tệp lên, để không để lại tệp thừa trên Cloudinary.
- **API backend không trang nào gọi** (chưa xóa, vì có thể nằm trong đặc tả API): `/projects/beo/compile-t7`, tóm tắt và các mốc thanh toán của khách, `PUT /profile`. Cần nhóm xác nhận trước khi xóa.
- **Báo nhóm:** entity giờ ở `Domain.Entities`; nhánh nào còn `using Infrastructure.Persistence.Entities;` sẽ lỗi build khi merge, chỉ cần đổi `using`.
