# ACC-CATALOG-ACCESS Cho Kế toán xem Catalog/Packages/PriceFrames

| Mục | Nội dung |
|---|---|
| Phụ trách | Claude (theo yêu cầu cuongnqhe173086) |
| Iteration / Độ khó | Nhỏ |
| Trạng thái | ⚠️ Xong code, chờ restart API dev để test thật |
| Tiến độ | 60% |
| Ước lượng WBS | ~1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-09 23:00 / |
| Thời gian thực tế | |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu
- [x] Code xong, build 0 lỗi
- [ ] Test tự động đạt
- [ ] Chạy với phụ thuộc thật
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-09 23:00 | Đối chiếu SRS A-02..A-05 (Catalog, PriceFrames — actor "Admin"), grep role hiện tại ở `ConfigurationEndpoints.cs`, `OperationsEndpoints.cs`, `PackageEndpoints.cs`, `paths.js`, `AppRoutes.jsx` | Xác nhận: GET `/catalog`, `/price-frames`, `/policies` đã mở cho mọi role xác thực (không chỉ Admin). Chỉ 2 endpoint đọc còn Admin-only cần mở thêm cho Accountant: `GET /admin/packages` (danh sách đầy đủ, `PackageEndpoints.cs`) và `GET /price-frames/history/{itemId}` (`OperationsEndpoints.cs`). Mọi endpoint ghi (POST/PUT catalog, packages, price-frames) giữ Admin-only — Kế toán chỉ xem, không sửa (theo xác nhận ngầm của yêu cầu "muốn kế toán có thể vào được", không nói sửa). Route `catalog`/`packages`/`priceFrames` hiện định nghĩa riêng trong object `admin` ở `paths.js`, chưa nằm trong hàm `office()` dùng chung với `accountant`. |
| 2026-12-09 23:20 | Sửa backend (tách 2 route đọc sang group Admin+Accountant), frontend (paths.js, AppRoutes.jsx, AccountantLayout.jsx, ẩn nút sửa ở Catalog/Packages/PriceFrames bằng `useIsAccountant()`). Build `dotnet build WPSM.sln -o /tmp/wpsm-build-check` (tránh file lock — L-03) và `npm run build` | Cả hai build 0 lỗi. |
| 2026-12-09 23:30 | Thử tắt/chạy lại API dev (PID 3624) để nạp code backend mới, chuẩn bị test tay bằng Chrome DevTools | Bị auto-mode chặn ("Destructive or Unwanted Actions") — đã hỏi người dùng xác nhận, chưa test thật được. |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Kế toán xem được 3 trang, có sửa được không | (a) chỉ đọc, (b) đọc+sửa | Chọn (a) chỉ đọc: yêu cầu gốc chỉ nói "vào được", không nói sửa; sửa catalog/khung giá ảnh hưởng `EnsureWithinFrame` dùng chung cho mọi hợp đồng (L-41/I-047) nên để Admin giữ quyền ghi, tránh rủi ro. Có thể mở thêm quyền sửa sau nếu người dùng yêu cầu. |
| Mở role cho GET admin-only | Thêm `RequireRole("Admin","Accountant")` ngay trên route đang nằm trong group `RequireRole("Admin")` | Không được: ASP.NET Core minimal API cộng dồn (AND) các `RequireAuthorization` ở group và ở route, không thể "nới" bằng cách gọi lại ở route. Phải tách route đọc ra khỏi group Admin-only, đặt policy riêng `RequireRole("Admin","Accountant")`. |

## Vấn đề gặp phải
Không có lỗi — chỉ bị chặn hành động tắt process (xem Hướng giải quyết/Nhật ký).

## Kết quả kiểm tra
Đã test: `dotnet build` (temp output) 0 lỗi, `npm run build` 0 lỗi. **Chưa test:** chạy tay bằng Chrome DevTools (đăng nhập Accountant xem 3 trang, đăng nhập Admin xác nhận không đổi hành vi, gọi API ghi bằng token Accountant xác nhận vẫn 403) — cần restart API dev trước, đang chờ người dùng xác nhận cho tắt/chạy lại PID 3624 hoặc tự restart.

## Việc còn lại
- Restart API dev (chờ xác nhận người dùng) rồi test tay bằng Chrome DevTools.
- Thêm vào `tools/e2e/` sau khi xác nhận hành vi đúng bằng tay.
