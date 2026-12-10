# [COORD-RULES] Cấu hình quy tắc sinh nhiệm vụ điều phối theo danh mục dịch vụ

| Mục | Nội dung |
|---|---|
| Phụ trách | auto fix bot (theo yêu cầu cuongnqhe173086, chốt qua Discord #sep-code 2026-12-09) |
| Iteration / Độ khó | Vừa (thêm bảng mới + migration + màn Admin CRUD + sửa logic sinh nhiệm vụ) |
| Trạng thái | ✅ Xong, đã áp migration lên database chính (2026-12-09 14:29, theo yêu cầu trực tiếp cuongnqhe173086) |
| Tiến độ | 100% |
| Ước lượng WBS | ~2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-09 12:03 / 2026-12-09 14:29 |
| Thời gian thực tế | ~37 phút code + test, migrate database chính lúc 14:29 |
| Git | chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu (Grep SRS/SDS UC-30/31, GBR-06/07; đọc `coordination-tasks.md` và code hiện tại `CoordinationPlan.cs`, `OperationsSupport.cs` trước khi sửa)
- [x] Code xong, build 0 lỗi (`dotnet build WPSM.sln`)
- [x] Test tự động đạt (`dotnet test` 327/327; `tools/e2e/coordination-task-rules.js` 25/25 mới; `beo-suppliers.js` 29/29, `complaints-ratings.js` 39/39 chạy lại không gãy)
- [x] Chạy với phụ thuộc thật (migration áp lên `wpsm_verify` trên Supabase; API chạy `dotnet run` thật, test UI bằng Chrome DevTools)
- [x] Có file giải thích (`docs/explain/coord-rules-admin-config.md`)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-09 12:03 | Mở báo cáo. Bối cảnh: emaien báo trên Discord là quy tắc sinh nhiệm vụ điều phối (danh mục dịch vụ nào sinh việc, tên, hạn, bộ phận, cần minh chứng không) đang fix cứng trong code, thêm dịch vụ mới muốn tự sinh là phải sửa code. 2 hướng đưa ra: (a) bỏ tự sinh, Manager tạo tay 100%; (b) thêm bảng cấu hình cho Admin. Nhóm (pussy_slayer011103) chốt (b) trên Discord, cuongnqhe173086 xác nhận làm luôn. | Đang đọc thiết kế |
| 2026-12-09 12:10 | Đọc code hiện tại: `CoordinationPlan.Rules` (Dictionary viết cứng, 13 bước cho 12 danh mục cũ) và `OperationsSupport.DepartmentOf`/`DayOfTemplate`. Thấy danh mục dịch vụ đã là bảng động (`ServiceCategories`, từ COMBOS-CATEGORIES) nên danh mục Admin thêm sau không có trong Dictionary — đúng gốc lỗi Discord báo. | Xác định phạm vi: chỉ thay `CoordinationPlan.Rules`, không đụng `DayOfTemplate`/`DepartmentOf` |
| 2026-12-09 12:15 | Viết entity `CoordinationTaskRule`, policy `CoordinationTaskRulePolicy`, use case, store, endpoint `/admin/coordination-task-rules`, sửa `CoordinationPlan.EnsureTasksAsync` đọc từ DB. Build 0 lỗi. | — |
| 2026-12-09 12:18 | Tạo migration `CoordinationTaskRules`, sửa tay thêm `InsertData` seed 13 dòng đúng dữ liệu cũ (gặp lỗi `DBNull.Value` cho cột `TimeOnly?` — Npgsql không sinh được literal, phải đổi sang `null`). Áp lên `wpsm_verify` thành công. | Migration chạy sạch |
| 2026-12-09 12:22 | Viết `tools/e2e/coordination-task-rules.js` (25 ca: CRUD, validate, quyền, và ca chính — thêm quy tắc mới cho danh mục Sảnh rồi gọi lại `day-of/load`, nhiệm vụ mới xuất hiện ngay không cần sửa code). Chạy: 25/25 PASS. Chạy lại `beo-suppliers.js` (29/29) và `complaints-ratings.js` (39/39) — không suite nào gãy. `dotnet test` 327/327. | Tất cả PASS |
| 2026-12-09 12:30 | Build React, chạy API thật bằng `dotnet run` trên `wpsm_verify` (cổng 5322), test màn Admin bằng Chrome DevTools: đăng nhập, mở màn, bấm Thêm — **phát hiện màn quên hẳn ô nhập "Thứ tự"** (dialog luôn gửi `sortOrder=0`, API vẫn chấp nhận vì không bắt buộc khác 0, nhưng Admin không sắp được thứ tự nhiều bước trong 1 danh mục). Sửa `RuleDialog.jsx` thêm ô, build lại, test lại: thêm/sửa/xóa đều đúng. | Lỗi UI tìm thấy và sửa qua test thật, không chỉ đọc code |
| 2026-12-09 12:38 | Viết file giải thích, cập nhật báo cáo. | — |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Quy tắc sinh nhiệm vụ điều phối đang hard-code, không scale khi thêm danh mục dịch vụ mới | (a) Bỏ tự sinh, Manager tạo tay hoàn toàn — mất tự động, dễ quên; (b) Thêm bảng cấu hình theo danh mục dịch vụ cho Admin quản lý | (b) — giữ được tự động cho danh mục đã khai báo, không mất chức năng tạo tay hiện có cho danh mục chưa khai báo |

## Vấn đề gặp phải
- `migrationBuilder.InsertData` với cột `TimeOnly?` không chấp nhận `DBNull.Value` cho giá trị null (Npgsql ném `InvalidCastException: Can't generate a time SQL literal for CLR type System.DBNull`) — phải dùng `null` (C# null), không phải `DBNull.Value`, trong mảng `object[,]` của `InsertData`. Không phải lỗi đã có trong `ISSUE_TRACKER.md`, không đủ nghiêm trọng để thêm I-xxx (lỗi cú pháp lúc viết migration, phát hiện và sửa ngay khi chạy thử).
- Tự phát hiện (không phải người dùng báo): dialog thêm/sửa quy tắc quên hẳn ô "Thứ tự" khi mới viết — chỉ tìm ra khi test thật bằng Chrome DevTools (L-14/L-15: không suy ra lỗi UI chỉ từ đọc code).

## Kết quả kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi. `dotnet test WPSM.sln`: 327/327.
- `tools/e2e/coordination-task-rules.js`: 25/25 PASS trên `wpsm_verify` (migration đã áp) — CRUD, validate, quyền (Admin/Manager/ẩn danh), và ca chính: thêm quy tắc cho danh mục đã khóa dịch vụ (Sảnh, sự kiện `WPSM-DEMO-02`) rồi gọi lại sinh nhiệm vụ, nhiệm vụ mới xuất hiện ngay.
- `tools/e2e/beo-suppliers.js` (29/29) và `tools/e2e/complaints-ratings.js` (39/39, chạy sau theo đúng thứ tự I-049) chạy lại sau khi đổi `CoordinationPlan.cs` — không gãy.
- Test thủ công bằng Chrome DevTools trên API chạy `dotnet run` (phục vụ bản build React mới, theo L-20) nối `wpsm_verify`: đăng nhập Admin, mở màn Quy tắc sinh nhiệm vụ, thêm quy tắc mới cho danh mục Sảnh (thấy ngay dòng mới trong bảng, thông báo "Đã thêm quy tắc sinh nhiệm vụ."), sửa (dialog hiện đúng giá trị cũ), xóa (dialog xác nhận đúng tên quy tắc và danh mục, xóa xong về đúng 13 dòng ban đầu).
- Chưa test: màn hình trên trình duyệt thật ngoài Chrome DevTools (di động, trình duyệt khác); chưa test tình huống đổi `SortOrder` của quy tắc đã có sự kiện đang chạy dùng tới (ghi hạn chế trong file giải thích, không chặn trên UI).

## Việc còn lại
- ~~Áp migration `20261209051310_CoordinationTaskRules` lên database chính~~ — **đã chạy 2026-12-09 14:29** theo yêu cầu trực tiếp của cuongnqhe173086 ("chạy lệnh migrate đi"). Lệnh: `dotnet ef database update --project src/Infrastructure --startup-project src/API --connection "<chuỗi kết nối chính, lấy từ User Secrets, không in ra terminal>"`. Cùng lúc đã chạy luôn migration `SupplierEvidenceAddonItem` (I-044) đang chờ sẵn từ trước. Xác nhận bằng `dotnet ef migrations list`: không còn dòng `(Pending)`.
- Báo cho nhóm trên Discord #sep-code là đã làm xong (đã báo khi hoàn tất code; cần báo thêm là đã migrate xong database chính).
- Cân nhắc thêm cảnh báo trên UI khi sửa `SortOrder` của quy tắc đang được một sự kiện dùng (hiện chỉ ghi chú trong file giải thích).
