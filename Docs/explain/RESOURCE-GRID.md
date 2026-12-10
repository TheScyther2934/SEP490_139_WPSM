# [RESOURCE-GRID] Lưới Lịch tài nguyên theo Day/Week/Month

**Trạng thái:** ⚠️ Xong code, chưa test tay · **Ngày:** 2026-12-10 · **Tài liệu:** UC-25, UC-26, UC-47, GBR-09, M-21, M-22

## Chức năng này làm gì
Manager mở `/manager/resource-calendar` (M-21) và xem hai lưới: **lưới sảnh** (sảnh × ca × ngày, mỗi ô là một sự kiện hoặc trống) và **lưới tài nguyên dùng chung** (âm thanh, đèn follow, khung trang trí, kỹ thuật, bếp × ngày, ô tô đỏ khi vượt tổng số lượng, tô vàng khi có yêu cầu ngoại lệ đang chờ Admin). Có thể chuyển giữa xem theo Ngày/Tuần/Tháng, lùi/tiến theo kỳ, lọc theo sảnh hoặc loại tài nguyên, và bật "chỉ hiện xung đột". Bấm vào một ô của lưới tài nguyên mở hộp thoại xem chi tiết các phân bổ của ngày đó, có thể đổi giờ/tài nguyên, giải phóng, hoặc phân bổ mới ngay cho ngày đang xem. Bấm vào một ô sảnh có sự kiện mở sẵn hộp thoại phân bổ tài nguyên cho đúng sự kiện đó.

## Luồng xử lý
```text
Trình duyệt -> resourceService.calendar(from,to,hallId) -> GET /resources/calendar -> ResourceRepository.GetCalendarAsync
  -> (Resources, Bookings, Allocations từ PostgreSQL) -> BuildLanes (gộp trong bộ nhớ theo từng ngày, dùng ResourceAllocationPolicy)
  -> OpResourceCalendarView -> index.jsx lọc thêm theo `type` ở client -> HallGrid / ResourceGrid / MonthCalendar / UsageDialog
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Application/Persistence/OperationsContracts.cs` | DTO | `ResourceLaneView`/`ResourceDayUsageView` mới: một tài nguyên với danh sách usage theo từng ngày trong khoảng xem. Thêm `CoupleName` vào `AllocationView`, thêm `HallId`/`SlotId`/`CoupleName` vào `HallBookingView` để lưới sảnh khớp ô theo `hallId`+`slotId`+ngày và hiển thị tên khách. |
| `src/Domain/Rules/ResourceAllocationPolicy.cs` | Luật nghiệp vụ | `IsOverCapacity(committed, total)`: cùng công thức GBR-09 dùng để chặn phân bổ mới (`Shortage`), nay dùng lại để tô đỏ ô lưới — một nguồn sự thật cho "vượt sức chứa". |
| `src/Infrastructure/Persistence/Repositories/ResourceRepository.cs` | Repository | `BuildLanes`: với mỗi tài nguyên, mỗi ngày trong khoảng (tối đa 62 ngày, đã chặn từ trước), lọc các allocation đã nạp sẵn (không query thêm — L-36) theo giờ Việt Nam (`VnToUtc` + `ResourceAllocationPolicy.Overlaps`), cộng số lượng theo trạng thái (`Reserved`/`Exception Approved`/`PendingException`). Đây là bước gộp dữ liệu hiển thị, không phải luật nghiệp vụ mới — luật vượt sức chứa vẫn là `ResourceAllocationPolicy.IsOverCapacity`. |
| `src/Client/src/pages/manager/ResourceCalendar/index.jsx` | Trang | Viết lại: `view`/`date`/`hall`/`type`/`conflicts` trên query string (F5 giữ nguyên); `periodOf(view, anchor)` tính khoảng Day/Week/Tháng chứa ngày neo; lọc `type` **ở client** (không gửi API) để tổng số lượng theo loại trên toolbar luôn đúng dù đang lọc loại nào — `hallId` vẫn lọc ở server như cũ. |
| `src/Client/src/pages/manager/ResourceCalendar/components/{HallGrid,ResourceGrid,MonthCalendar,CalendarToolbar,CalendarSummaryCards,UsageDialog}.jsx` | Lưới | Viết từ nhánh `feature/FE07 Resource Calendar V1`, bị bỏ rơi khi merge (`edec817`) — không ai `import`. Nối lại, sửa 3 chỗ field không khớp dữ liệu thật: `HallGrid` (`booking.code`→`projectCode`), `ResourceGrid` (`lane.typeLabel`→`lane.type`), `UsageDialog` (`allocation.hallName`→`allocation.hall`). `UsageDialog` thêm nút Đổi/Giải phóng/Xung đột (giữ đúng hành động mà bảng phẳng cũ có). |
| `src/Client/src/pages/manager/ResourceCalendar/components/{CalendarFilters,CalendarTables}.jsx` | — | **Đã xóa**: 2 bảng phẳng cũ, không còn ai dùng sau khi lưới thay thế. |

Điểm khó: `onAllocate` của `UsageDialog` ("Phân bổ cho ngày này") phải dựng giờ mặc định 08:00–17:00 bằng `new Date(...).toISOString()` (chuỗi UTC thật), không phải chuỗi giờ địa phương trần — vì `AllocationDialog.toLocalInput` giả định đầu vào luôn là mốc UTC tuyệt đối giống API trả về, rồi tự trừ `getTimezoneOffset()`; truyền chuỗi địa phương trần vào sẽ bị trừ lệch hai lần.

## Quy tắc nghiệp vụ và quyền
- GBR-09 không đổi: một tài nguyên không được vượt `TotalQuantity` trong các khoảng giờ trùng, trừ khi Admin duyệt ngoại lệ (UC-47). Lưới chỉ là cách hiển thị khác của cùng luật này (`IsOverCapacity`), không thêm luật mới.
- Đổi/Giải phóng/Xung đột trong `UsageDialog` chỉ hiện khi `allocation.mine` — đúng quyền của bảng phẳng cũ (chỉ sửa được phân bổ của sự kiện mình phụ trách, GBR-12 qua repository).
- Đổi sảnh/ca/ngày của dự án đã có vẫn không làm ở màn này (phải qua Change Request) — lưới sảnh chỉ hiển thị, bấm vào ô mở hộp thoại phân bổ **tài nguyên** cho đúng sự kiện đó, không đổi sảnh/ca.

## Cách kiểm tra
- `dotnet build WPSM.sln -v q --nologo`: 0 lỗi (2026-12-10, sau khi sửa bug `onAllocate`).
- `cd src/Client && npm run build`: 0 lỗi.
- **Chưa test**: chưa mở bằng trình duyệt thật (không có tài khoản Manager hợp lệ trên database đang kết nối lúc làm task; `tools/e2e/run.ps1` đã biết hỏng với PostgreSQL — L-26). Chưa kiểm tra bằng mắt: ô lưới tô đỏ khi vượt sức chứa, chuyển Day/Week/Month, bấm ô mở `UsageDialog`/`AllocationDialog`.

## Hạn chế và việc còn lại
- Cần người dùng tự mở `/manager/resource-calendar` một lần với dữ liệu thật để xác nhận các luồng trên hoạt động đúng (xem mục "Cách xác nhận" trong plan task này).
- Tài nguyên `Retired` vẫn hiện trong lưới tài nguyên (không bị ẩn như ở `ResourceStatusList`) — giữ đúng quy ước hiện có, có thể ẩn thêm nếu người dùng thấy rối sau khi dùng thật.
- `hallId` lọc vẫn áp cho cả `allocations` (dùng để dựng `Lanes`): khi lọc theo một sảnh cụ thể, số đã giữ của một tài nguyên dùng chung có thể hiện thấp hơn thực tế toàn venue (tài nguyên dùng chung không thuộc riêng một sảnh) — hành vi này có từ trước (bảng phẳng cũ cũng lọc allocations theo hallId), không phải lỗi mới của lưới.
