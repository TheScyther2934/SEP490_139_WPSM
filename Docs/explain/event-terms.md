# [EVENT-TERMS] Điều khoản chính sách chỉ áp dụng cho hợp đồng ký sau ngày hiệu lực

**Trạng thái:** ✅ Xong (chưa chạy migration trên database chính) · **Ngày:** 2026-11-26 · **Tài liệu:** UC-39 / A-06..A-08 (chính sách), M-03 (ký hợp đồng), SDS 3.8 PolicyConfigs (phiên bản theo `EffectiveFrom`). SRS/SDS còn tả luồng T-90/T-30 cũ, phần "giữ điều khoản lúc ký" nằm ngoài tài liệu.

## Chức năng này làm gì
- Admin đổi chính sách (đặt cọc, mức giảm tối đa, số ngày khóa dịch vụ, hạn nhà cung cấp, hạn tất toán). Chính sách mới **chỉ áp dụng cho hợp đồng ký từ ngày hiệu lực**.
- Tiệc đã ký giữ nguyên điều khoản lúc ký: ngày khóa, mức sàn khi giảm, hạn nhà cung cấp, hạn tất toán không đổi theo chính sách mới.
- Màn chính sách cho biết có bao nhiêu sự kiện đang chạy theo điều khoản cũ. Trang tổng quan sự kiện (Manager, Admin) có thẻ "Điều khoản áp dụng".
- Manager mở form ký trước khi Admin đổi chính sách: bấm ký sẽ bị chặn và được nhắc tải lại trang, không ký nhầm điều khoản cũ.

## Luồng xử lý
```text
Ký hợp đồng:   React CreateProject (gửi policyStamp) -> POST /projects -> BookEvent
                 -> chính sách đang hiệu lực + ngày hiệu lực (EventBookingStore.GetPolicyInForceAsync)
                 -> EventBookingPolicy.EnsurePolicyUnchanged(stamp)
                 -> WeddingProject.Book(..., EventTerms.Capture(policy)) -> lưu tiệc và EventTerms cùng giao dịch

Sau khi ký:    mọi màn / job -> EventTerms của tiệc -> EventTerms.PolicyOf(terms, chính sách hiện tại khi thiếu)
                 -> EventStageRules.LockDate / SupplierDeadline / MinimumTotal / SettlementDueDate (không đổi)

Admin đổi chính sách: thêm dòng PolicyConfigs -> chỉ ảnh hưởng hợp đồng ký sau ngày hiệu lực
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/EventTerms.cs` | Bảng điều khoản của từng tiệc (1–1, khóa là `ProjectId`) | Chép **giá trị** chứ không trỏ tới dòng `PolicyConfigs`: dòng chính sách cùng ngày hiệu lực có thể bị sửa (`PolicyConfig.Change`), giá trị đã chép thì không. `ToPolicy()` trả về đúng kiểu `EventPolicy` nên các hàm tính mốc cũ dùng lại nguyên vẹn |
| `src/Domain/Services/EventStageRules.cs` | `EventPolicy.Stamp()` | Chuỗi các giá trị (`30|30|15|90|10|8|7`). Cùng giá trị thì cùng stamp, dùng để so "form đang hiện chính sách nào" và "điều khoản tiệc có khác chính sách hiện tại không" |
| `src/Domain/Rules/EventBookingPolicy.cs` | `EnsurePolicyUnchanged` | Không gửi stamp (client cũ) thì bỏ qua; khác stamp thì báo lỗi, không lưu gì |
| `src/Application/UseCases/EventBooking/EventBookingUseCases.cs` | `BookEvent` | Lấy chính sách và ngày hiệu lực tại lúc bấm ký, tạo `EventTerms` cùng giao dịch với tiệc |
| `src/Application/UseCases/EventStages/LockDueEvents.cs` | Job khóa | Store trả về từng tiệc kèm điều khoản; mỗi tiệc khóa theo `LockDays` của chính nó. Không lọc theo ngày trong SQL nữa vì số ngày khác nhau giữa các tiệc (số tiệc đang điều chỉnh nhỏ) |
| `src/Application/UseCases/EventStages/EventStageUseCases.cs` | Điều chỉnh dịch vụ, nhắc nhà cung cấp | `AdjustServices` dùng hạn khóa và mức sàn lúc ký; `RemindSupplierDeadlines` lấy tiệc đã khóa rồi lọc theo hạn nhà cung cấp của từng tiệc |
| `src/Infrastructure/Persistence/EventFlowSupport.cs` | `LoadPolicyVersionAsync`, `LoadEventPolicyAsync`, `TermsView` | `LoadPolicyAsync` chỉ còn dùng cho ký mới và màn chính sách; mọi màn của một tiệc gọi `LoadEventPolicyAsync` |
| `src/Infrastructure/Persistence/ProjectReadModel.cs`, `Repositories/*` | Màn Manager, khách, Admin, thanh toán, nhà cung cấp, dashboard | Đọc `Include(x => x.Terms)` hoặc `LoadEventPolicyAsync`; 27 chỗ tính mốc giữ nguyên hàm, chỉ đổi chính sách truyền vào |
| `src/Infrastructure/Persistence/Repositories/ConfigurationRepository.cs` | `GetPoliciesAsync` | Trả thêm `Stamp`, `EffectiveFrom`, `EventsOnOlderTerms` (tiệc Đang điều chỉnh / Đã chốt / Đã tổ chức có điều khoản khác chính sách hiện tại) |
| `src/Infrastructure/Persistence/Migrations/20261126061054_EventTerms.cs` | Bảng mới, CHECK, RLS, chuyển dữ liệu | Mỗi tiệc cũ nhận chính sách **có hiệu lực vào ngày tạo tiệc** (`CreatedAt` đổi sang ngày Việt Nam), thiếu thì giá trị mặc định |
| `src/Client/src/components/EventTermsCard.jsx` | Thẻ "Điều khoản áp dụng" | Dùng ở `manager/ProjectHub` và `admin/ProjectDetail` (tab Tổng quan) |
| `src/Client/src/pages/admin/Policies/*` | Màn chính sách | Câu "chỉ áp dụng cho hợp đồng ký từ ngày hiệu lực", số sự kiện theo điều khoản cũ |
| `src/Client/src/pages/manager/CreateProject/index.jsx` | Form ký | Gửi `policyStamp` của chính sách form đang hiện |

## Quy tắc nghiệp vụ và quyền
- Chỉ Admin đổi chính sách (`PUT /policies`, Manager nhận 403). Mọi role đọc được chính sách.
- Hai giá trị chỉ dùng lúc ký (khoảng ngày được ký, tỷ lệ đặt cọc) vẫn đọc chính sách hiện tại; tiền cọc đã lưu ở `DepositAmount`.
- Hợp đồng phát sinh không có điều khoản riêng, theo `EventTerms` của tiệc gốc.
- Tiệc chưa có `EventTerms` (không nên xảy ra sau migration) dùng chính sách hiện tại như trước.
- Không làm trong đợt này: áp dụng chính sách mới cho tiệc đã ký, Admin đổi mốc riêng một tiệc, đổi ngày cưới.

## Cách kiểm tra
```powershell
dotnet build WPSM.sln -v q --nologo
dotnet test WPSM.sln                 # 227 test, có EventTermsTests (11)
# e2e trên database tạm (L-26): tạo wpsm_verify, dotnet ef database update --connection ..., chạy API Development, rồi:
$env:REACT_BASE="http://localhost:5310"; $env:TEST_PW="<mật khẩu seed>"; node tools/e2e/event-terms.js
```
Đã kiểm tra:
- **Unit test:** chép đủ giá trị; dùng chính sách hiện tại khi tiệc thiếu điều khoản; stamp; ký bị chặn khi stamp cũ và không lưu gì; ký lưu chính sách đang hiệu lực (bỏ qua bản hiệu lực tương lai); job khóa không khóa tiệc ký trước khi tăng số ngày khóa và vẫn khóa đúng hạn khi giảm; màn hiện mốc và mức sàn lúc ký; tiệc đã tất toán không tính là "điều khoản cũ"; nhắc nhà cung cấp theo hạn lúc ký.
- **E2E trên PostgreSQL thật (`wpsm_verify`), 18/18:** Admin đổi số ngày khóa bằng click thật; màn chính sách đếm tiệc theo điều khoản cũ; mốc khóa của tiệc đã ký không đổi; thẻ điều khoản ở Manager và Admin hiện số ngày cũ kèm thông báo; ký với stamp cũ bị 400; ký với stamp mới dùng số ngày mới; Manager đổi chính sách bị 403. `bug-reports.js` chạy lại đạt.
- **Migration:** thử trên `wpsm_verify` với dữ liệu ở phiên bản trước: tiệc ký trước/sau ngày đổi chính sách nhận đúng giá trị, tiệc ký 01:00 giờ Việt Nam (18:00 UTC hôm trước) tính đúng ngày Việt Nam.

## Hạn chế và việc còn lại
- Chưa chạy migration trên database chính: cần người dùng đồng ý (xem báo cáo, mục lệch mốc khóa).
- Trang khách không có thẻ điều khoản riêng; dòng thời gian của khách đã ghi các con số theo điều khoản lúc ký.
- Form ký chưa có bước bấm thật trong e2e cho trường hợp chính sách đổi giữa chừng (đã test ở API và unit test).
