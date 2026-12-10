# [BUG-HALL-PRICE-1130] Tiền sảnh không cộng vào hợp đồng khi tạo sự kiện

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Sửa lỗi / Trung bình |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | 0.5 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-11-30 ~15:45 (giờ ảnh chụp người dùng gửi) / 2026-11-30 16:10 |
| Thời gian thực tế | khoảng 0.5 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS M-03 chỉ ghi "Base contract value", không nói giá sảnh; SDS có cột `Halls.BasePrice`. Không mâu thuẫn, người dùng chọn tính theo `Halls.BasePrice`
- [x] Code xong, build 0 lỗi (API build ra thư mục tạm vì API của người dùng đang chạy, L-03; React `vite build`)
- [x] Test tự động đạt: unit 229/229
- [x] Chạy với phụ thuộc thật: API Development trên database tạm `wpsm_verify` (Supabase), React build thật, Chrome; `hall-price.js` 13/13. Đã xóa database sau khi thử
- [x] Có file giải thích: [hall-price-contract.md](../explain/hall-price-contract.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-30 ~15:45 | Đọc `CreateProject`, `BookEvent` | Giá trị hợp đồng chỉ cộng các dòng dịch vụ, cả ở client lẫn server; giá sảnh chỉ hiển thị |
| 2026-11-30 | Người dùng đồng ý hướng sửa | Tính theo `Halls.BasePrice`, dòng sảnh tự thêm, ẩn dịch vụ loại Sảnh |
| 2026-11-30 | Sửa Domain/Application/Infrastructure + React, sửa unit test | 229/229 |
| 2026-11-30 16:00 | Tạo `wpsm_verify`, chạy migration, API cổng 5310, `hall-price.js` | Lần 1 lỗi selector của test (ô "Chọn dịch vụ"); sửa test, lần 2 đạt 13/13 |
| 2026-11-30 16:00 | Chạy lại `bug-reports.js` | 19/22: 3 bước "xóa minh chứng nhà cung cấp" thất bại, trang `/suppliers` không hiện nội dung. Không do lần sửa này (không đụng trang đó), ghi vào việc còn lại |
| 2026-11-30 16:06 | Tắt API test, xóa `wpsm_verify` | Database chính `postgres` không bị sửa |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Giá sảnh lấy ở đâu | Dịch vụ "Thuê sảnh tiệc" (một giá chung, có khung giá) hoặc `Halls.BasePrice` | `Halls.BasePrice`: mỗi sảnh một giá, đúng con số đang hiện ở ô chọn sảnh |
| Ai thêm dòng sảnh | Client gửi dòng sảnh / server tự thêm | Server tự thêm: không ai gửi được hợp đồng thiếu tiền sảnh hoặc sai giá sảnh. Client chỉ hiện dòng đó để Manager thấy |
| `SpecItems` bắt buộc có `CatalogItemId` | Thêm cột/bảng mới (cần migration) / gắn vào dịch vụ loại Hall | Gắn vào dịch vụ Hall đang hoạt động, mô tả "Thuê <sảnh>": không cần migration, báo cáo theo danh mục vẫn đúng loại Sảnh |
| Tính tiền sảnh hai lần | Cho thêm tay / chặn | Chặn ở API (400) và ẩn khỏi danh sách chọn |

## Vấn đề gặp phải
[I-029](../issues/ISSUE_TRACKER.md)

## Kết quả kiểm tra
- Unit: 229/229 (thêm 2 ca, sửa 3 ca cũ cho giá trị mới).
- E2E `tools/e2e/hall-price.js`: 13/13 trên database tạm.
- `tools/e2e/bug-reports.js`: 19/22; 3 bước của trang Nhà cung cấp lỗi có sẵn (xem dưới).
- Chưa chạy `tools/e2e/run.ps1` vì script này còn dựng SQL Server (I-027, L-26).

## Việc còn lại
- Admin chưa có màn hình sửa `Halls.BasePrice` (L-25).
- Giai đoạn điều chỉnh chưa khóa dòng sảnh (xóa hoặc sửa được như dòng thường).
- Trang `/manager/projects/:code/suppliers` không hiện nội dung dưới các tab trên bản build hiện tại (API `GET suppliers` trả 200, trình duyệt có một request 404): cần kiểm tra riêng.
- `src/API/wwwroot/index.html` đổi do build React lại (mã hash của bundle).
