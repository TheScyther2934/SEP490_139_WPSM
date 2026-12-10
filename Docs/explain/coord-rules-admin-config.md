# [COORD-RULES] Admin cấu hình quy tắc sinh nhiệm vụ điều phối theo danh mục dịch vụ

**Trạng thái:** ✅ Xong, đã áp migration lên database chính (2026-12-09 14:29) · **Ngày:** 2026-12-09 · **Tài liệu:** UC-30/UC-31 (SRS), GBR-06, GBR-07 (CoordinationTaskPolicy); không có mã SRS riêng cho việc sinh tự động theo danh mục — phần này vốn chỉ là `CoordinationPlan.Rules`, một Dictionary viết cứng trong code, ngoài SRS.

## Chức năng này làm gì
Trước đây, khi phiếu điều phối (BEO) được chốt hoặc nhiệm vụ điều phối được tạo, hệ thống tự sinh nhiệm vụ theo một bảng quy tắc viết cứng trong code (`CoordinationPlan.Rules`): mỗi danh mục dịch vụ (Sảnh, Ẩm thực, Trang trí...) ứng với 1-2 bước, mỗi bước có tên, hạn, có cần ảnh minh chứng không. Bộ phận thực hiện lấy từ một hàm ánh xạ chung (`OperationsSupport.DepartmentOf`). Khi Admin thêm một **danh mục dịch vụ mới** (màn A-22, từ khi danh mục trở thành bảng động — xem `combos-categories.md`), danh mục đó không có trong Dictionary nên không tự sinh nhiệm vụ gì — phải sửa code mới thêm được. Đây là lỗi nhóm báo trên Discord #sep-code ngày 09/12/2026 (emaien).

Giờ quy tắc này nằm trong bảng `CoordinationTaskRules`, Admin tự quản lý qua màn "Quy tắc sinh nhiệm vụ điều phối" (liên kết từ màn Danh mục dịch vụ): mỗi dòng là 1 bước của 1 danh mục, có tên nhiệm vụ, sinh theo từng dịch vụ hay chung cả danh mục, bộ phận, cách tính hạn (số ngày trước ngày cưới + giờ, hoặc số phút trước giờ bắt đầu tiệc), có bắt buộc ảnh minh chứng không. Danh mục chưa có quy tắc thì không tự sinh — Quản lý vẫn thêm nhiệm vụ bằng tay được như trước (không mất chức năng).

## Luồng xử lý
```text
Admin (React: pages/admin/CoordinationTaskRules)
  -> adminService -> API /admin/coordination-task-rules (CRUD)
  -> AddCoordinationTaskRule / UpdateCoordinationTaskRule / DeleteCoordinationTaskRule
  -> CoordinationTaskRuleStore -> bảng CoordinationTaskRules (PostgreSQL)

Quản lý mở Day-of/BEO -> POST /projects/{code}/day-of/load hoặc chốt BEO
  -> GenerateCoordinationTasks / FreezeCoordinationSheet
  -> CoordinationPlan.EnsureTasksAsync: đọc CoordinationTaskRules theo danh mục của từng dòng dịch vụ (SpecItems + AddonContracts đã xác nhận)
  -> sinh DayOfTask còn thiếu (so SourceKey)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/CoordinationTaskRule.cs` | Entity | `RuleId`, `Category` (FK → `ServiceCategories.Code`), `SortOrder`, `TaskName`, `PerItem`, `Department`, `DayOffset`/`AtTime` hoặc `MinutesBeforeSlot` (đúng 1 cách), `ProofRequired`. |
| `src/Domain/Rules/CoordinationTaskRulePolicy.cs` | Luật | `TaskName` phải có `"{0}"` nếu `PerItem=true`, không được chứa `{`/`}` nếu `PerItem=false` (tránh `string.Format` lỗi lúc sinh nhiệm vụ). Đúng 1 trong 2 cách tính hạn. `DayOffset` 0..-30, `MinutesBeforeSlot` 0..1440. |
| `src/Application/UseCases/Configuration/CoordinationTaskRuleUseCases.cs` | Use case | List/Add/Update/Delete; `AddCoordinationTaskRule`/`UpdateCoordinationTaskRule` kiểm tra danh mục tồn tại trước khi validate. |
| `src/Infrastructure/UseCases/CoordinationTaskRuleStore.cs` | Store | `GetViewsAsync` join `ServiceCategories` lấy tên hiển thị; sắp theo Category, SortOrder, RuleId. |
| `src/Infrastructure/Persistence/Repositories/CoordinationPlan.cs` | Sinh nhiệm vụ | Đã bỏ Dictionary viết cứng; đọc `db.CoordinationTaskRules`, nhóm theo `Category`. Bộ phận lấy trực tiếp từ `rule.Department` (Admin chọn), không còn qua `DepartmentOf(category)` cho phần này — `DepartmentOf` vẫn dùng ở nơi khác (BEO, xem `BeoRepository.MapCategoryToDepartment`). |
| `src/Infrastructure/Persistence/Migrations/20261209051310_CoordinationTaskRules.cs` | Migration | Tạo bảng + CHECK (`Department`, `SortOrder`, đúng 1 cách tính hạn) + FK tới `ServiceCategories`. **Seed 13 dòng đúng bằng dữ liệu cũ trong `CoordinationPlan.Rules`** (cùng tên, giờ, bộ phận) để sự kiện đang chạy không đổi hành vi. |
| `src/API/Endpoints/CoordinationTaskRuleEndpoints.cs` | Endpoint | `/admin/coordination-task-rules` — chỉ role Admin, CRUD đầy đủ (GET/POST/PUT/DELETE). |
| `src/Client/src/pages/admin/CoordinationTaskRules/` | Màn Admin | `index.jsx` + `components/RuleTable.jsx` + `components/RuleDialog.jsx`, liên kết 2 chiều với màn Danh mục dịch vụ (A-22). |

### Điểm cần hiểu kỹ: `SourceKey` và thứ tự quy tắc
Mỗi `DayOfTask` tự sinh có `SourceKey` để tránh sinh trùng (`spec:{id}:{i}` hoặc `cat:{category}:{i}`, `i` là **vị trí của quy tắc trong danh mục đó**, sắp theo `SortOrder` rồi `RuleId`). Dữ liệu seed đặt `SortOrder` đúng theo thứ tự khai báo cũ trong code, nên với các danh mục đã có quy tắc từ trước, sửa/xóa/thêm quy tắc **không đổi thứ tự các quy tắc cũ** thì nhiệm vụ đã sinh cho sự kiện đang chạy không bị sinh trùng hoặc đổi khác. Nếu Admin **chèn một quy tắc mới vào giữa** (đổi `SortOrder` của quy tắc đã có), vị trí `i` của các quy tắc sau nó dịch đi — nhiệm vụ cũ (SourceKey cũ) không mất, nhưng nhiệm vụ sinh từ lần `EnsureTasksAsync` kế tiếp có thể dùng key khác, dẫn đến sinh thêm nhiệm vụ tưởng là mới. Hạn chế này được chấp nhận (đổi quy tắc là việc hiếm, và nhiệm vụ "dư" không gây sai dữ liệu, chỉ dư 1 dòng) — ghi lại ở đây để ai sau này đụng vào biết.

## Quy tắc nghiệp vụ và quyền
- Chỉ Admin đọc/sửa `CoordinationTaskRules` (role "Admin", như các màn cấu hình khác A-02..A-22).
- Danh mục dịch vụ của quy tắc phải tồn tại trong `ServiceCategories` (không cần đang active — một danh mục ngừng dùng vẫn giữ quy tắc, chỉ không còn dịch vụ mới thuộc nó).
- Xóa quy tắc không xóa nhiệm vụ đã sinh trước đó cho các sự kiện (không có cascade), đúng như Dictionary cũ không có khái niệm "xóa ngược".

## Cách kiểm tra
- `dotnet build WPSM.sln` 0 lỗi; `dotnet test WPSM.sln` 327/327 (không suite nào phụ thuộc `CoordinationPlan.Rules` cũ, không suite nào gãy).
- `tools/e2e/coordination-task-rules.js` (mới, 25/25 PASS trên database `wpsm_verify`): CRUD, validate (danh mục không tồn tại, PerItem thiếu `{0}`, tên không PerItem chứa `{`, bộ phận sai, chọn 0 hoặc 2 cách tính hạn, DayOffset quá 30 ngày), quyền (Manager/ẩn danh bị chặn), và **phần quan trọng nhất**: thêm 1 quy tắc mới cho danh mục Sảnh trên sự kiện `WPSM-DEMO-02` (đã khóa) rồi gọi lại `day-of/load` — nhiệm vụ mới xuất hiện ngay, không cần sửa code (đúng vấn đề Discord báo).
- `tools/e2e/beo-suppliers.js` (29/29) và `tools/e2e/complaints-ratings.js` (39/39, chạy sau `beo-suppliers.js`) chạy lại trên cùng database sau khi áp migration — không suite nào gãy do đổi `CoordinationPlan`.
- Test thủ công bằng Chrome DevTools (API chạy `dotnet run`, phục vụ bản build React mới nhất — L-20): đăng nhập Admin, mở màn Quy tắc sinh nhiệm vụ điều phối, thêm quy tắc cho danh mục Sảnh (phát hiện và sửa ngay: màn ban đầu quên hẳn ô nhập "Thứ tự" — dialog luôn gửi `sortOrder=0`), sửa, xóa — cả 3 hành động hiện đúng và cập nhật đúng trên bảng.

## Hạn chế và việc còn lại
- ~~Migration `20261209051310_CoordinationTaskRules` chưa áp lên database chính~~ — **đã áp 2026-12-09 14:29** (`dotnet ef database update`, theo yêu cầu trực tiếp cuongnqhe173086), xác nhận không còn `(Pending)` qua `dotnet ef migrations list`. Màn Admin và logic sinh nhiệm vụ đã dùng được trên production.
- Thay đổi thứ tự quy tắc (chèn giữa) của một danh mục đã có sự kiện đang chạy có thể sinh dư 1 nhiệm vụ (xem mục SourceKey trên) — chưa có cảnh báo trên UI, chỉ ghi lại ở đây.
- `OperationsSupport.DayOfTemplate` (lịch trình cố định ngày cưới, 5 mốc theo giờ bắt đầu tiệc, không theo danh mục dịch vụ) và `DepartmentOf` (dùng cho BEO) **không** nằm trong phạm vi sửa lần này — đúng những gì Discord báo chỉ nói đến quy tắc theo danh mục dịch vụ.
