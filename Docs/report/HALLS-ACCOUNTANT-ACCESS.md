# [HALLS-ACCOUNTANT-ACCESS] Bỏ cột "Sự kiện sắp tới"; Kế toán xem được Sảnh tiệc

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo yêu cầu người dùng) |
| Iteration / Độ khó | Nhỏ |
| Trạng thái | ⚠️ Xong code, chưa test thật trên trình duyệt |
| Tiến độ | 90% |
| Ước lượng WBS | 0.5 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-10 12:25 / 2026-12-10 12:38 |
| Thời gian thực tế | ~13 phút, lấy từ nhật ký |
| Git | Chưa commit/push |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu — ngoài SRS/SDS (A-20 vốn đã ngoài SRS), đối chiếu mẫu ACC-CATALOG-ACCESS đã có cho Catalog/Packages/PriceFrames
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt — 333/333 (không thêm test mới, không có quy tắc nghiệp vụ mới)
- [x] Chạy với phụ thuộc thật — API khởi động lại sạch, nối database chính
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-10 12:25 | Người dùng yêu cầu: bỏ "sự kiện sắp tới" ở /admin/halls, gộp giống /accountant/catalog | Hỏi rõ qua AskUserQuestion: chỉ bỏ cột hiển thị, giữ quy tắc chặn |
| 2026-12-10 12:26–12:35 | Sửa `HallEndpoints.cs` (thêm nhóm đọc Admin+Accountant), `paths.js`, `AppRoutes.jsx`, `AccountantLayout.jsx`, `Halls/index.jsx`, `HallTable.jsx` | Build .NET + React 0 lỗi, test 333/333 |
| 2026-12-10 12:38 | Khởi động lại API | Chạy sạch |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| "Bỏ sự kiện sắp tới" có nghĩa là gì | (a) chỉ bỏ cột hiển thị, giữ quy tắc chặn; (b) bỏ luôn quy tắc chặn | Hỏi người dùng qua AskUserQuestion vì (b) có rủi ro cho phép ngừng hoạt động sảnh đang có khách đặt — người dùng chọn (a) |
| Cho Kế toán xem Sảnh tiệc | (a) tạo trang riêng cho Kế toán; (b) dùng chung component như Catalog | Chọn (b): đúng mẫu `useOfficePaths()`/`useIsAccountant()` đã có (L-34), ít code, nhất quán |

## Vấn đề gặp phải
Không có vấn đề mới phát sinh.

## Kết quả kiểm tra
Build .NET và React đều 0 lỗi; `dotnet test` 333/333; API khởi động lại sạch trên database chính. Chưa test bấm thật trên Chrome (không có tài khoản thật).

## Việc còn lại
Test thủ công trên Chrome khi có tài khoản Admin/Kế toán thật.
