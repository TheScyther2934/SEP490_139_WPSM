# [DEPOSIT-OPTIONS] Ba cách đặt cọc: tiền mặt tại quầy, chuyển khoản tại quầy, về nhà chuyển khoản

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | ✅ Xong, đã lên database chính |
| Tiến độ | 100% |
| Ước lượng WBS | 4 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-04 11:11 / 2026-12-04 11:59 |
| Thời gian thực tế | khoảng 50 phút (Claude làm, chưa tính thời gian người dùng duyệt) |
| Git | `82b74e1` trên `setup-supabase` (đã push) |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu (UC-03, M-03, UC-39/A-07; luồng mới chưa có trong SRS/SDS, đã viết đoạn đề xuất)
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt (unit 319/319; e2e `deposit-options.js` mới và 6 bộ cũ)
- [x] Chạy với phụ thuộc thật (PostgreSQL Supabase, database tạm `wpsm_verify`; SePay và email vẫn giả lập)
- [x] Có file giải thích ([deposit-options.md](../explain/deposit-options.md))

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-04 11:11 | Bắt đầu theo kế hoạch đã chốt với người dùng cùng ngày | |
| 2026-12-04 11:26 | Domain, use case, endpoint, React, migration `DepositOptions` | Build 0 lỗi, unit 319/319 |
| (giữa 11:26 và 11:57) | Áp migration lên `wpsm_verify`, chạy API thử | API dừng khi seed: `CK_Policy_Type` (I-035) → sửa migration, chạy `Down` rồi `Up` lại |
| (giữa 11:26 và 11:57) | e2e `deposit-options.js` | 409 `CK_ContractDrafts_LaterTransfer` khi tạo phiếu cách 3 (I-036) → đổi thứ tự lưu; 2 chỗ test bấm khi hộp thoại trước chưa đóng hẳn → test chờ hộp thoại đóng |
| 2026-12-04 11:57 | Chạy đủ các bộ, xóa `wpsm_verify`, xem migration trên database chính | Mọi bộ liên quan đạt; `DepositOptions` còn Pending trên database chính |
| 2026-12-04 11:59 | Tài liệu, sổ lỗi, bài học | Xong |
| 2026-12-04 14:39 | Người dùng đồng ý: `dotnet ef database update` lên database chính | `DepositOptions` đã áp, không còn Pending; API 5128 chạy không lỗi |
| 2026-12-04 14:4x | Commit `82b74e1` cả chuỗi luồng thanh toán, push `setup-supabase` | Không commit `src/API/wwwroot/index.html` (file build); `Docs/` mới và `.claude/` bị .gitignore |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Cách 3 tạo gì lúc tạo phiếu | (a) Tạo luôn sự kiện, hủy nếu quá hạn; (b) Chỉ giữ hợp đồng nháp + ảnh hợp đồng + tài khoản khách | (b): sự kiện giữ ca sảnh vĩnh viễn và mở các giai đoạn sau; hủy sự kiện kéo theo nhiều dữ liệu. Tiền về thì tạo từ đúng dữ liệu đã chốt |
| Tệp ảnh hợp đồng khi chưa có dự án | (a) Cột tệp trên `ContractDrafts`; (b) `StoredFiles` với `ProjectId` rỗng, thư mục `contract-drafts/{id}/`, gắn sang dự án khi tạo | (b): dùng lại `PaymentEvidence` và URL ký sẵn, phân quyền khách theo `CustomerUserId` |
| Số ngày giữ sảnh của cách 3 | Cố định 3 ngày / chính sách Admin | Chính sách `DEPOSIT_TRANSFER_DAYS` (người dùng chốt). Chốt vào phiếu lúc tạo để đổi chính sách không làm đổi phiếu đang chờ. Không vượt ngày khóa dịch vụ |
| Hạn giữ của cách 1 và 2 | Cấu hình / hết ngày tạo phiếu | Hết ngày tạo phiếu: khách đang ở quầy |
| Tự tạo sự kiện khi SePay báo tiền | Trong cùng transaction webhook / scope riêng sau khi lưu giao dịch | Scope riêng: lỗi tạo sự kiện không làm mất giao dịch hay làm SePay gửi lại; lỗi ghi `AutoConvertFailed` |
| QR cho khách cách 3 | Link công khai / trang sau đăng nhập | Trang sau đăng nhập: tài khoản đã có ngay, không lộ thông tin hợp đồng qua link |
| Sửa SRS/SDS | Sửa `SRS.txt`/`SDS.txt` / viết đoạn đề xuất | Đề xuất trong file explain (hai file `.txt` là bản xuất từ docx) và trỏ từ `Docs/design/README.md` |

## Vấn đề gặp phải
- [I-035](../issues/ISSUE_TRACKER.md): `CK_Policy_Type` liệt kê cứng các khóa chính sách → khóa mới bị chặn. L-30 lặp lại; đã mở rộng trigger.
- [I-036](../issues/ISSUE_TRACKER.md): CHECK mới `CK_ContractDrafts_LaterTransfer` chặn lần lưu giữa chừng trong `IssueDepositRequest`. Thêm L-32.
- Test giao diện: bấm nút mở hộp thoại thứ hai khi hộp thứ nhất đang mờ dần thì `[role=dialog]` đầu tiên là hộp cũ. Sửa trong `deposit-options.js` và `deposit-flow.js`.

## Kết quả kiểm tra
- `dotnet build WPSM.sln`: 0 lỗi. `dotnet test`: 319/319.
- PostgreSQL thật (Supabase, database tạm `wpsm_verify`, đã xóa sau khi thử), API Development cổng 5310, Smtp/Cloudinary để trống, SePay giả lập bằng webhook có chữ ký:
  - `deposit-options.js`: đạt hết.
  - `super-admin.js`, `deposit-flow.js`, `webhook.js`, `event-terms.js`, `admin-dashboard.js`: đạt.
  - `bug-reports.js`: lần đầu hỏng 3 kiểm tra xóa minh chứng nhà cung cấp (bấm giao diện). Gọi API xóa trực tiếp thì chạy đúng; lần chạy lại đạt hết. Đây là lỗi chập chờn của test, không liên quan.
  - `react.js`: 3 kiểm tra cũ hỏng (menu Admin 9 mục, chữ "Tỷ lệ các đợt thanh toán", `#penaltyCard`). Các chuỗi này không có cả ở commit HEAD, nên test đã cũ từ trước.
  - `sepay.js`: không chạy, cần token SePay thật.
- Chưa chạy `tools/e2e/run.ps1` vì còn dựng SQL Server LocalDB (I-027, L-26).
- Chưa thử: SePay thật, email thật, job Hangfire chạy theo lịch (chỉ có unit test cho nhắc hạn và hết hạn).

## Việc còn lại
- Nhóm dán đoạn đề xuất vào Report 3/4 và xuất lại `SRS.txt`/`SDS.txt`; vẽ lại sơ đồ drawio.
- Sửa 3 kiểm tra cũ của `react.js`.
