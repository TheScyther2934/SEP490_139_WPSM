# [SEED-REVIEW] Dữ liệu review cho 3 vai trò (@yopmail.com)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude thực hiện) |
| Iteration / Độ khó | Ngoài WBS / Trung bình |
| Trạng thái | ✅ Xong (code seeder đã gỡ ngày 01/12, dữ liệu vẫn còn trên database chính) |
| Tiến độ | 100% |
| Ước lượng WBS | - |
| Bắt đầu / Kết thúc | 2026-11-30 22:06 / 2026-11-30 23:28 (gỡ code: 2026-12-01 10:23) |
| Thời gian thực tế | khoảng 1,4 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: luồng 5 giai đoạn, ràng buộc CHECK/UNIQUE trong `InitialPostgresExtras.cs`, cách form thật tạo hợp đồng, phiếu điều phối, khiếu nại, yêu cầu đặc biệt
- [x] Code xong, build 0 lỗi (API, React build, `dotnet test` 244/244)
- [x] Test tự động đạt: `tools/e2e/review-data.js` 70/70, `tools/e2e/hall-frame-adjust.js` 5/5
- [x] Chạy với phụ thuộc thật: database chính `postgres` trên Supabase, ảnh/PDF lên Cloudinary `wpsm/dev`
- [x] Có file giải thích: [seed-review-data.md](../explain/seed-review-data.md), bổ sung [hall-price-contract.md](../explain/hall-price-contract.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 22:06 | Lên kế hoạch dữ liệu theo giai đoạn và vai trò; người dùng chốt mật khẩu `Password123@`, ngày review 01/12 | |
| 22:10 | Đọc seeder cũ, entity, ràng buộc database, `CoordinationPlan`, `FileService`, bộ ghi nhật ký | |
| 22:20 | Viết `ReviewDataSeeder.cs`, gắn vào `Program.cs` | Build 0 lỗi |
| 22:25 | Tạo `wpsm_verify`, chạy migration, chạy seeder | Lần 1 lỗi: database trống chưa có dịch vụ Sảnh (seed development đang tắt); bật cho lần chạy thử thì tạo đủ 18 sự kiện |
| 22:35 | Viết `review-data.js`, chạy Chrome | 5 mục báo thiếu: 4 do phân trang và ghi chú nằm ở tab khác (sửa script); 1 lỗi thật của ứng dụng: dòng tiền sảnh báo đỏ, chặn điều chỉnh (I-030) |
| 22:50 | Người dùng chọn sửa I-030 và chạy vào `postgres` | |
| 22:55 | Sửa I-030 (use case, policy, React), unit test, e2e `hall-frame-adjust.js` | 244/244, 5/5 |
| 23:05 | Kiểm tra `dotnet ef migrations list` trên `postgres` (không còn Pending), chạy seeder vào `postgres` | 18 sự kiện, không sự kiện nào bị bỏ qua |
| 23:10 | Kiểm tra trên `postgres` | RV-07 (ngày cưới) không có ảnh nào |
| 23:15 | Sửa: chọn việc chuẩn bị theo loại; thêm bước bổ sung chạy được nhiều lần cho RV-07 | RV-07: 9 việc xong, 9 ảnh, ảnh tải được |
| 23:20 | Sửa `review-data.js` đợi vòng tải tròn biến mất trước khi kiểm tra; chạy lại trên `postgres` | 70/70 |
| 23:26 | Tắt API tạm, xóa `wpsm_verify` | Còn 0 database tạm |
| 01/12 10:20 | Người dùng yêu cầu gỡ seeder: xóa `src/API/ReviewDataSeeder.cs`, đăng ký trong `Program.cs` (về đúng bản ở HEAD), `tools/e2e/review-data.js`, `tools/e2e/hall-frame-adjust.js`, `docs/explain/seed-review-data.md`, 52 tệp `App_Data/files/WPSM-RV-*` của lần chạy thử | Build 0 lỗi. Bản sửa I-030 và unit test giữ nguyên. Dữ liệu trên `postgres` chưa gỡ |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Ghi dữ liệu | Gọi API từng bước như người dùng; script SQL; seeder C# | Seeder C#: API không cho tạo sự kiện đã qua ngày, đã tất toán; SQL không dùng lại được quy tắc tính tiền và chính sách |
| Ngày của sự kiện | Ngày cố định; tính từ ngày chạy | Tính từ `ReviewDate` và chính sách đang áp dụng, để đúng giai đoạn kể cả khi Admin đổi số ngày khóa |
| Dòng tiền sảnh ngoài khung giá | Ghi giá sảnh trong khung 20–30 triệu cho khỏi báo đỏ; sửa ứng dụng | Sửa ứng dụng (người dùng chọn): lỗi cũng chặn mọi hợp đồng thật |
| Nhật ký ghi "Hệ thống" | Bỏ qua; ghi tay; gắn người dùng vào HttpContext | Gắn người dùng (`ActAs`) để nhật ký mang tên Manager, Admin hoặc khách đúng với việc họ làm |
| RV-07 thiếu ảnh trên database chính | Gỡ rồi chạy lại; bổ sung | Bổ sung chạy được nhiều lần: không đụng dữ liệu khác, và nhật ký không xóa được nên không nên chạy lại từ đầu |

## Vấn đề gặp phải
- [I-030](../issues/ISSUE_TRACKER.md): dòng tiền sảnh theo `Halls.BasePrice` bị kiểm tra theo khung giá dịch vụ Sảnh khi điều chỉnh, chặn mọi điều chỉnh. Bài học L-29.
- `CoordinationPlan.EnsureTasksAsync` đẩy hạn đã trễ lên khoảng 2 giờ sau thời điểm tạo, nên chọn việc "đã xong" theo hạn thì không có việc nào (lỗi của seeder, đã sửa, ghi trong file giải thích).
- API của người dùng (process 26360) khóa `src/API/bin`, nên build ra thư mục tạm và chạy migration bằng `--no-build` (L-03). Không tắt process của người dùng.
- `dotnet ef database drop` không nhận `--connection`. Không đổi biến môi trường để tránh xóa nhầm database chính; xóa `wpsm_verify` bằng câu lệnh `DROP DATABASE wpsm_verify` ghi rõ tên.

## Kết quả kiểm tra
- `dotnet build` 0 lỗi, `dotnet test` 244/244 (thêm 4 ca `SignedPriceFrameTests`).
- `review-data.js` trên `wpsm_verify` và trên `postgres`: 70/70. Gồm 57 màn của Admin, 2 Manager và 10 khách, kiểm tra không có lỗi API ≥ 400 (trừ 401), không lỗi trang, không có chữ `undefined`/`NaN`, có nội dung mong đợi; tài khoản ngừng hoạt động không đăng nhập được.
- `hall-frame-adjust.js` 5/5 trên `wpsm_verify` (không chạy trên `postgres` vì script ghi điều chỉnh vào dữ liệu).
- Ảnh của khách: RV-05 có 2 ảnh, RV-07 có 9, RV-08 có 11; tải được PNG qua link đã ký (Cloudinary).
- **Chưa test:** `tools/e2e/run.ps1` (vẫn dựng SQL Server, I-027); suite e2e cũ chưa chạy lại sau khi sửa I-030; chưa bấm thử các thao tác ghi (xác nhận phát sinh, tất toán, đánh giá) trên dữ liệu review.

## Việc còn lại
- Giữ ngày review 01/12/2026: từ 02/12 job sẽ chuyển RV-07 sang "Đã tổ chức", RV-04 khóa vào 05/12.
- Chưa có script gỡ dữ liệu review. Khoảng 1.000 dòng nhật ký do seeder tạo sẽ ở lại vì bảng nhật ký chỉ thêm, không xóa được.
- Nhóm cần pull code mới (bản sửa I-030) và build lại React để điều chỉnh dịch vụ chạy đúng trên máy của từng người.

## Gỡ seeder (2026-12-01)
- Đã gỡ: `ReviewDataSeeder.cs`, cờ `Wpsm:Seed:ReviewData` trong `Program.cs`, hai script e2e dùng dữ liệu review, file giải thích, tệp cục bộ của lần chạy thử.
- Giữ lại: bản sửa I-030 (`EventStagePolicy`, `EventStageUseCases`, `Specification/rules.js`, `SpecTable.jsx`, `index.jsx`) và `tests/Tests/SignedPriceFrameTests.cs`.
- Chưa gỡ: dữ liệu trên database chính `postgres` (22 tài khoản `rv.*@yopmail.com`, 18 sự kiện `WPSM-RV-*` cùng dữ liệu con, ảnh/PDF trên Cloudinary `wpsm/dev`). Nhật ký thao tác không xóa được.
