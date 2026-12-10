# [MANUAL-CHROME-TEST] Test thủ công 9 luồng trên Chrome (database chính)

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo ghi chú bàn giao 08/12) |
| Iteration / Độ khó | Kiểm thử trước bảo vệ / Trung bình |
| Trạng thái | 🔄 Đang làm |
| Tiến độ | 40% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-08 14:12 / |
| Thời gian thực tế | đang đo |
| Git | chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [ ] Đối chiếu tài liệu
- [ ] Code xong, build 0 lỗi (chỉ khi phải sửa lỗi phát hiện)
- [ ] Test tự động đạt
- [ ] Chạy với phụ thuộc thật (Chrome + database chính)
- [ ] Có file giải thích (nếu có sửa code)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-08 14:12 | Đọc bàn giao, hỏi người dùng các điểm chưa chốt | Chọn: test thủ công trước; dữ liệu đánh dấu `[TEST]`, xóa cuối buổi (tạm tắt trigger cấm xóa); gặp lỗi thì sửa và ghi vào Excel |
| 2026-12-08 ~14:40 | Xác định tài khoản theo vai trò trên database chính | Super Admin `superadmin@gmail.com`, Kế toán `admin@wpsm.local`, Quản lý `manager@wpsm.local` và `rv.manager@yopmail.com`; đăng nhập được qua API 5128 |
| 2026-12-08 ~14:45 | Phát hiện rủi ro gửi email thật | `EmailDispatchJob` của API 5128 (Smtp thật) đọc hàng chờ email chung trong database; chờ người dùng đồng ý tạm tắt 5128 |
| 2026-12-08 14:24 | Tắt API 5128 (được người dùng đồng ý), chạy API test ở cổng 5310 (database chính, Smtp/Cloudinary trống, Hangfire tắt, seed tắt) | API 5310 lên, đăng nhập được cả 4 vai trò |
| 2026-12-08 14:27–14:41 | Chạy Luồng 1 (lập hợp đồng và đặt cọc theo 3 cách) trên Chrome DevTools MCP, dữ liệu đánh dấu `[TEST]` / `@wpsm-test.local` | 1a tiền mặt: hợp đồng #11 → sự kiện WPSM-2026-028. 1b chuyển khoản tại quầy (xác nhận tay): hợp đồng #12 → WPSM-2026-029. 1c về nhà chuyển khoản: hợp đồng #13, phiếu tạo + tài khoản khách tạo, dừng trước bước giả lập SePay (không an toàn trên dữ liệu ngân hàng thật) |
| 2026-12-08 ~14:30 | Phát hiện lỗi hiển thị I-039 (lặp lại 2/2 lần ở bước xác nhận cọc 1a và 1b) | Sửa `ContractDetail/index.jsx` (chụp `bankPaid` một lần lúc mở dialog), build lại client, build solution 0 lỗi. Ghi `Docs/issues/ISSUE_TRACKER.md`, `.claude/rules/lessons-learned.md` (L-35), `Docs/explain/roles-and-settlement.md` |
| 2026-12-08 14:45 | Xuất báo cáo Excel `tools/e2e/chrome-devtools-report/manual-test-20261208.xlsx` (3 sheet: bước test, Tổng kết, Lỗi phát hiện) kèm ảnh chụp màn hình | 8/9 bước Đạt, 1 bước Chưa test (chờ quyết định về webhook SePay thật) |
| 2026-12-08 15:02 | Người dùng đồng ý gọi thẳng webhook SePay của hệ thống mình (giả, không gọi ngân hàng/API SePay thật): giải mã `Sepay.WebhookSecret` thật bằng `Payments:SecretsKey` chung của nhóm (từ `src/API/.env`), dùng `tools/sepay/simulate-webhook.js` có sẵn gửi tới API test 5310 | `BankTransaction` #35 Matched, `PaymentRequest` #13 Paid/Bank, `ContractDraft` #13 Converted → sự kiện **WPSM-2026-030** tự tạo, UI tự cập nhật qua SignalR. Luồng 1c đạt 3/3 bước |
| 2026-12-08 15:10–15:22 | Chạy Luồng 2a–2c (quản lý nhận giao mới, bị chặn ghi trước khi nhận; từ chối với lý do ngắn bị chặn rồi từ chối hợp lệ; kế toán giao lại qua `/accountant/assignments`; quản lý mới nhận) trên Chrome DevTools MCP với `manager@wpsm.local` và `rv.manager@yopmail.com` | Toàn bộ đúng thiết kế (Bước 5, `Docs/explain/roles-and-settlement.md`): 403 khi chưa nhận, 400 khi lý do từ chối <5 ký tự, banner và trạng thái DB (`ManagerAssignments`) đúng ở mỗi bước |
| 2026-12-08 15:22 | Chạy Luồng 2d bước 1: Phạm Thu Trang bàn giao WPSM-2026-029 cho `manager@wpsm.local` | Gửi yêu cầu bàn giao thành công, banner đúng, DB có dòng Handover/Pending |
| 2026-12-08 ~15:25 | Phát hiện lỗi I-042: `manager@wpsm.local` bấm "Mở" từ thẻ "Chờ bạn nhận" (loại Bàn giao) thì trang báo 404 "Không tìm thấy sự kiện trong phạm vi tài khoản", không vào được để bấm Nhận | Tra mã: `ProjectRepository.GetProjectsAsync`/`CanAccessAsync` lọc Manager chỉ theo `ManagerId` hiện tại, chưa tính yêu cầu Handover đang chờ nhắm vào mình (Giao mới không lỗi vì `ReassignManager` đổi `ManagerId` ngay cả khi chưa nhận) |
| 2026-12-08 ~15:30 | Sửa I-042: thêm điều kiện `ManagerAssignments` Pending vào bộ lọc của cả hai hàm | Thử viết hàm dùng chung trước, EF Core báo "could not be translated" (L-21) → viết lặp lại trực tiếp trong từng truy vấn. Dừng task nền API test (khóa file DLL theo L-03), `dotnet build WPSM.sln` 0 lỗi, chạy lại API test 5310 |
| 2026-12-08 15:45 | Kiểm lại Luồng 2d bước 3 sau khi sửa, cập nhật Excel, `ISSUE_TRACKER.md` (I-042), `lessons-learned.md` (dẫn L-21), `Docs/explain/roles-and-settlement.md` | `manager@wpsm.local` vào được trang, thấy đúng banner bàn giao, bấm Nhận thành công; DB `WeddingProjects.ManagerId=2`, `AwaitingManagerSince=null` đúng. Luồng 2 đạt 9/9 bước (1 bước phát hiện lỗi, đã sửa và kiểm lại) |
| 2026-12-08 15:50–15:55 | Chạy Luồng 3 (khách đăng nhập lần đầu): Quản lý bấm "Gửi lại thông tin đăng nhập" cho `khach.cash1@wpsm-test.local` lấy mật khẩu tạm hiện trên màn (Smtp trống); đăng nhập lần đầu ở cửa sổ ngữ cảnh cô lập riêng; thử mật khẩu yếu "123" rồi đổi mật khẩu hợp lệ; đăng xuất và đăng nhập lại | Bị chuyển hướng bắt buộc `/change-password`, chặn đúng "Mật khẩu mới dài từ 8 đến 64 ký tự." với mật khẩu yếu; đổi thành công vào thẳng `/customer/overview` đúng dữ liệu; đăng nhập lại lần 2 không còn bị ép đổi mật khẩu. Luồng 3 đạt 4/4 bước, không phát hiện lỗi |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Xóa dữ liệu test khi bảng thanh toán có trigger cấm xóa | (1) đánh dấu và xóa cuối buổi, tạm tắt trigger; (2) test trên bản sao; (3) giữ dữ liệu, chỉ đánh dấu | (1), người dùng chọn |
| Không có mật khẩu tài khoản vai trò | Tạo tài khoản test mới; dùng tài khoản sẵn có | Dùng tài khoản sẵn có, người dùng đưa mật khẩu qua file trong `.tmp_scratch/` |
| Email thật bị gửi từ dữ liệu test | Để 5128 chạy; tạm tắt 5128 | Đề xuất tạm tắt 5128, chờ người dùng đồng ý |

## Vấn đề gặp phải
I-039 (đã sửa, xem ISSUE_TRACKER.md). I-042 (đã sửa, xem ISSUE_TRACKER.md).

## Kết quả kiểm tra
Luồng 1 (lập hợp đồng và đặt cọc 3 cách): **9/9 bước Đạt**. Luồng 2 (quản lý nhận, từ chối, giao lại, bàn giao): **9/9 bước Đạt** (1 bước phát hiện lỗi I-042, đã sửa và kiểm lại cùng buổi). Luồng 3 (khách đăng nhập lần đầu): **4/4 bước Đạt**. Chi tiết và ảnh: `tools/e2e/chrome-devtools-report/manual-test-20261208.xlsx` + `tools/e2e/chrome-devtools-report/screenshots/`.
- Người dùng đồng ý cho gọi thẳng webhook `/api/wpsm/webhooks/sepay` của hệ thống mình bằng dữ liệu giả, ký bằng secret thật (giải mã từ `SystemSettings.Sepay.WebhookSecret` bằng `Payments:SecretsKey`) qua công cụ có sẵn `tools/sepay/simulate-webhook.js`. Đây chỉ là gọi API nội bộ của WPSM (nơi SePay thật sẽ POST vào), không gọi API hay ngân hàng SePay thật, không có tiền thật di chuyển.
- Luồng 2 xác nhận cả chặn ghi phía server trước khi nhận (403) và ràng buộc lý do từ chối ≥5 ký tự (400) đúng thiết kế GBR; phát hiện lỗi thật (không phải do thao tác sai) chặn hoàn toàn nhánh Bàn giao, đã sửa ngay trong `ProjectRepository.cs` và build lại.
- Luồng 3 xác nhận ép đổi mật khẩu tạm lần đầu, ràng buộc độ dài 8–64 ký tự, và không bị ép đổi lại ở lần đăng nhập thứ hai. Không phát hiện lỗi.
- Chưa chạy: luồng 4–9.

## Việc còn lại
- Chạy tiếp luồng 4 (điều chỉnh giai đoạn 2) và các luồng còn lại, ghi Excel mỗi lần chạy. Có thể dùng lại cách giả lập webhook SePay ở luồng 8 (SePay giả lập, đối soát).
- Xóa dữ liệu test (hỏi lại trước khi chạy script), bật lại API 5128.
