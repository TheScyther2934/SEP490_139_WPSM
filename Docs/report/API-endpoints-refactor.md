# [API] Tách endpoint khỏi Program.cs

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Refactor |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-03 21:00 / 2026-11-03 21:15 |
| Thời gian thực tế | khoảng 0,25 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: CLAUDE.md (Minimal API), rule backend
- [x] Code xong, build 0 lỗi, 0 cảnh báo
- [x] Test tự động đạt: kết quả giống hệt trước khi tách
- [x] Chạy với phụ thuộc thật: API, Web, SQL Server và Chrome trên `WPSM_E2E_Test`
- [x] Có file giải thích: [api-endpoints-structure.md](../explain/api-endpoints-structure.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-03 21:00 | Chia 43 endpoint thành 6 nhóm trong `src/API/Endpoints/` | `Program.cs` từ 555 xuống 158 dòng |
| 2026-11-03 | Build lần 1 | Lỗi: record cùng tên trong `API` (`WpsmPortalStore.cs`) bị dùng nhầm; sửa bằng cách đặt record vào `API.Endpoints` |
| 2026-11-03 21:15 | So route, chạy `run.ps1` | Đủ 43 route; e2e như cũ |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Endpoint dồn trong `Program.cs` | Chuyển sang Controller / Minimal API tách file | Minimal API tách file: đúng quyết định của nhóm, thân endpoint chép nguyên nên ít rủi ro |
| Hàm dùng chung | Sửa từng lời gọi / `using static` | `using static EndpointHelpers` để không phải sửa thân endpoint |

## Vấn đề gặp phải
Không ghi vào issue tracker: lỗi build do trùng tên record được phát hiện ngay khi build lần đầu và sửa luôn.

## Kết quả kiểm tra
Build 0 lỗi, 0 cảnh báo. E2E: `G-01`, Admin (35/35) và quét màn hình đạt. Bốn bộ `integration`, `C-09`, `SMTP`, `M-05` vẫn lỗi như trước khi tách, do merge cũ.

## Việc còn lại
- **Báo nhóm cấu trúc mới:** endpoint mới viết vào `src/API/Endpoints/`; khi merge các nhánh đã sửa `Program.cs` sẽ có conflict.
- **Xem xét xóa `WpsmPortalStore.cs`:** file không còn được dùng.
