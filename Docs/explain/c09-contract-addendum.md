# [C-09] Phụ lục hợp đồng

**Trạng thái:** ✅ Xong màn hình; phụ thuộc M-09 để có dữ liệu thật · **Ngày:** 2026-10-31 · **Tài liệu:** UC-11, GBR-12

## Chức năng này làm gì
Khách hàng xem các phụ lục sinh ra từ Yêu cầu thay đổi đã duyệt: mã, CR, chênh lệch, ngày ký, hạng mục thay đổi, và tải PDF.

## Luồng xử lý
```text
/C09 -> GET /api/wpsm/addenda -> AddendumRepository -> renderAddendum
Tải PDF -> GET /api/wpsm/files/{id} -> link ký 5 phút -> /files/{id}/content
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `WPSM.Web/Areas/Customer/Pages/Addenda.cshtml` | Khung màn hình | Danh sách do JS sinh ra |
| `WPSM.Web/wwwroot/js/wpsm-api.js` | `loadCustomerAddenda`, `renderAddendum` | Tải riêng, không nằm trong bootstrap |
| `src/Infrastructure/Persistence/Repositories/AddendumRepository.cs` | Đọc phụ lục | Lọc dự án theo vai trò trước khi truy vấn |

**Vì sao trả null khi không có quyền?** Để endpoint trả 404, không tiết lộ dự án đó có tồn tại hay không.

## Quy tắc nghiệp vụ và quyền
- Chênh lệch dương là phụ thu, âm là giảm trừ. Ngày ký để trống đến khi có bản đã ký.
- Trang chỉ dành cho Customer. API cho Customer và Manager phụ trách; Admin nhận 403, Manager khác nhận 404.

## Cách kiểm tra
`tools/e2e/c09.js`, dùng dữ liệu phụ lục chèn trực tiếp vào database test.

## Hạn chế và việc còn lại
Luồng CR và M-09 chưa có nên hệ thống chưa tự tạo phụ lục. Khi làm M-09, `ContractAddenda.FilePath` phải chứa mã `StoredFiles`.
