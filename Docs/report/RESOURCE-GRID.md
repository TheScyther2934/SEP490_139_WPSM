# [RESOURCE-GRID] Dựng lại lưới Lịch tài nguyên (M-21/M-22) theo SDS

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Ngoài WBS (yêu cầu trực tiếp) / Lớn |
| Trạng thái | ⚠️ Xong code, chưa test tay |
| Tiến độ | 60% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-12-10 19:10 / 2026-12-10 19:49 |
| Thời gian thực tế | khoảng 0,7 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu: SRS UC-25/26/47, GBR-09, M-21/M-22 (dòng 1493-1557, 2130-2156), SDS FE-07 (dòng 2411-2413)
- [x] Code xong, build 0 lỗi: `dotnet build WPSM.sln -v q --nologo` 0 lỗi; `cd src/Client && npm run build` 0 lỗi
- [ ] Test tự động đạt — không áp dụng: `tools/e2e/run.ps1`/`operations.js` đã biết hỏng với PostgreSQL từ trước (L-26), không phải việc của task này
- [ ] Chạy với phụ thuộc thật — chưa: không có tài khoản Manager hợp lệ trên database đang kết nối lúc làm task, và người dùng xác nhận không cần test lần này
- [x] Có file giải thích: [RESOURCE-GRID.md](../explain/RESOURCE-GRID.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-10 19:10 | Người dùng yêu cầu kiểm tra và giải thích nghiệp vụ Lịch tài nguyên, nhận xét còn "sơ sài" | Đọc SRS UC-25/26/47, GBR-09, M-21/M-22 (dòng 1493-1557, 2130-2156); đọc code hiện tại (`index.jsx`, `CalendarTables.jsx`, `AllocationDialog.jsx`, `ResourceAllocationUseCases.cs`, `ResourceAllocationPolicy.cs`); phát hiện 6 component lưới (`HallGrid`, `ResourceGrid`, `MonthCalendar`, `CalendarToolbar`, `CalendarSummaryCards`, `UsageDialog`) tồn tại trong repo nhưng không còn được import (bị bỏ rơi khi merge `edec817`, giữ bản bảng đơn giản). Đã hỏi hướng xử lý bằng AskUserQuestion — người dùng chọn "Dựng lại lưới đầy đủ" |
| 2026-12-10 19:10–19:35 | Sửa backend (`OperationsContracts.cs`, `ResourceAllocationPolicy.cs`, `ResourceRepository.cs`) thêm `Lanes`/`CoupleName`/`HallId`/`SlotId`; viết lại `index.jsx`, nối 6 component lưới, sửa field không khớp, xóa 2 bảng phẳng cũ | `dotnet build` và `npm run build` đều 0 lỗi |
| 2026-12-10 ~19:36 | Thử test bằng Chrome DevTools MCP: tắt API cũ (PID 204) đang chạy ở cổng 5128 (đã xin phép), build lại, chạy API Development | API lên thật (Hosting environment: Development, kết nối PostgreSQL thật — log EF Core cho EmailOutbox); nhưng không có tài khoản Manager hợp lệ để đăng nhập test |
| 2026-12-10 19:38 | Người dùng: "không cần test, kiểm tra rồi lên plan sửa" | Tắt tiến trình API test; vào Plan Mode; tự rà soát lại diff đã sửa (tương đương "kiểm tra") |
| 2026-12-10 19:40 | Rà soát diff: phát hiện `UsageDialog`'s `onAllocate` truyền chuỗi giờ địa phương trần vào `AllocationDialog.toLocalInput` (vốn giả định luôn nhận mốc UTC thật từ API) → giờ hiển thị bị lệch một lần offset nữa | Ghi vào plan là lỗi phải sửa trước khi coi là xong |
| 2026-12-10 19:45 | Hỏi người dùng cơ sở làm plan (giữ code đã sửa hay revert) | Người dùng chọn "Giữ code đã sửa, plan là phần còn lại"; viết plan, `ExitPlanMode` được duyệt |
| 2026-12-10 19:46–19:49 | Sửa bug `onAllocate` (dựng chuỗi ISO UTC thật bằng `new Date(...).toISOString()`); build lại cả hai phía; viết `docs/explain/RESOURCE-GRID.md`, cập nhật README; hoàn tất báo cáo này | `dotnet build` 0 lỗi, `npm run build` 0 lỗi |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Lọc theo loại tài nguyên (`type`) trên toolbar | Gửi `type` lên API như cũ / lọc ở client | Lọc ở client: nếu lọc server-side, danh sách `resources` trả về chỉ còn loại đang chọn, làm tổng số lượng các loại khác trên toolbar hiện sai (0) sau khi đã lọc một lần — lọc client giữ `allResources` đầy đủ để tính đúng mọi lúc |
| Dữ liệu theo ngày cho lưới tài nguyên (`Lanes`) | Query riêng theo từng ngày/tài nguyên / gộp trong bộ nhớ từ `allocations` đã nạp | Gộp trong bộ nhớ: tránh N+1 query (L-36), vì `allocations` đã được nạp một lần cho cả khoảng ngày (tối đa 62 ngày, đã chặn sẵn) |
| Bảng phẳng cũ (`CalendarFilters`, `CalendarTables`) sau khi có lưới | Giữ song song cả bảng và lưới / xóa bảng | Xóa: lưới đã thay thế đúng vai trò hiển thị (ô sảnh = `BookingTable` cũ, `UsageDialog` = chi tiết + hành động của `AllocationTable` cũ), giữ cả hai sẽ trùng lặp thông tin và dài trang không cần thiết |

## Vấn đề gặp phải
Lỗi `onAllocate` double-offset giờ địa phương (phát hiện khi tự rà soát lại code, không qua I-xxx cụ thể — ghi thêm ở đây vì chưa đủ độ lớn để tách thành mục riêng trong ISSUE_TRACKER).

## Kết quả kiểm tra
- `dotnet build WPSM.sln -v q --nologo`: 0 lỗi, 2 cảnh báo có từ trước (không liên quan).
- `cd src/Client && npm run build`: 0 lỗi.
- **Chưa test bằng trình duyệt thật**: không xác nhận được bằng mắt việc tô đỏ khi vượt sức chứa, chuyển Day/Week/Month, bấm ô lưới mở đúng dialog, giờ mặc định của "Phân bổ cho ngày này" sau khi sửa bug. Người dùng đã xác nhận không cần test lần này; cần tự kiểm tra khi có tài khoản Manager thật trên database đang dùng.
- `tools/e2e/run.ps1` không chạy (biết hỏng với PostgreSQL từ trước — L-26), không nằm trong phạm vi sửa của task này.

## Việc còn lại
- Test tay thật trên `/manager/resource-calendar` theo mục "Cách xác nhận" trong file giải thích/plan (cần tài khoản Manager có sự kiện + tài nguyên đã phân bổ).
- Cân nhắc ẩn tài nguyên `Retired` khỏi lưới nếu người dùng thấy rối sau khi dùng thật.
- Chưa commit.
