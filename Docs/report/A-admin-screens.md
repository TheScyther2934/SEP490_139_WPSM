# [A-01, A-09..A-18] Màn hình Admin còn thiếu

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Admin portal |
| Trạng thái | ⚠️ Xong code, còn điều kiện |
| Tiến độ | 80% |
| Ước lượng WBS | Chưa có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-03 20:36 / 2026-11-03 20:58 |
| Thời gian thực tế | khoảng 0,4 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: UC-41..UC-47, field table A-01..A-18, GBR-09/12/13, SDS 3.14 và 4.5
- [x] Code xong, build 0 lỗi (bản Release trong `run.ps1`)
- [x] Test tự động đạt: `admin.js` 35/35, quét màn hình 0 lỗi
- [ ] Chạy với phụ thuộc thật: chưa áp script lên `WPSM_DB`
- [x] Có file giải thích: [a-admin-screens.md](../explain/a-admin-screens.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-03 20:36 | Kiểm kê màn hình Admin | A-02..A-08 đã có; thiếu A-01, A-09..A-18 |
| 2026-11-03 | Schema, entity, `AdminRepository`, endpoint `/admin/*` | Build 0 lỗi |
| 2026-11-03 | 10 trang, khối JS Admin, `tools/e2e/admin.js` | Lỗi I-014 ở A-16, đã sửa |
| 2026-11-03 20:58 | Chạy `tools/e2e/run.ps1` | Admin đạt; 4 bộ cũ vẫn lỗi như trước |
| 2026-11-03 22:08 | Sao lưu rồi áp `20261103_AdminScreens.sql` lên WPSM_DB; build lại, khởi động API/Web; đăng nhập Admin bằng form trên Chrome | Dữ liệu giữ nguyên (4 user, 1 dự án); A-01, A-02, A-04, A-06, A-09..A-13, A-15, A-16, A-18 trả 200, không lỗi JS/API |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| A-18 chưa có bảng lưu yêu cầu ngoại lệ | Dùng cờ trên `ResourceAllocations` / thêm bảng `ExceptionRequests` | Thêm bảng theo SDS 3.14 vì yêu cầu còn đến từ CR, không chỉ từ allocation |
| Thêm cột cho `Complaints` | Sửa file scaffold / partial class | Partial `Complaint.Integration.cs`, theo rule backend |
| Tài liệu mâu thuẫn ghi chú quyết định ở A-18 | Tùy chọn khi chấp thuận / bắt buộc cả hai | Bắt buộc cả hai, theo field table, UC-47 và SDS |
| Bộ lọc sảnh ở A-13 | Mở quyền `/halls` cho Admin / lọc trên dữ liệu ảnh | Lọc trên dữ liệu ảnh, không mở rộng quyền endpoint của Manager |
| Biểu đồ báo cáo | Thư viện chart / thanh HTML | Thanh HTML, một dãy số liệu, có bảng đi kèm; không thêm thư viện |

## Vấn đề gặp phải
I-014: nhãn trạng thái API đè lên nút sát mép phải.

## Kết quả kiểm tra
- **Đạt:** `admin.js` 35/35, `login.js`, quét màn hình 0 lỗi.
- **Lỗi cũ, không liên quan lần này:** `integration`, `C-09`, `SMTP`, `M-05` lỗi giống hệt trước khi làm.
- **Chưa kiểm tra:** chạy trên `WPSM_DB` và ảnh upload thật, vì M-17 chưa có.

## Việc còn lại
- **Áp script lên `WPSM_DB`:** chạy `Database/Updates/20261103_AdminScreens.sql` (cần người dùng đồng ý).
- **Màn tạo yêu cầu ngoại lệ:** làm phía Manager (M-08, M-22).
- **Xuất báo cáo:** thêm xuất Excel/PDF cho A-09.
