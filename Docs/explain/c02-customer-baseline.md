# [C-02] Hợp đồng và đặc tả của khách

**Trạng thái:** ✅ Xong · **Ngày:** 2026-10-30 · **Tài liệu:** UC-04, GBR-12

## Chức năng này làm gì
Khách hàng xem tóm tắt hợp đồng và đặc tả chi tiết theo nhóm. Màn hình chỉ đọc. Trước khi chốt, khách chỉ thấy thông báo đặc tả đang được chuẩn bị.

## Luồng xử lý
```text
/C02 -> GET /api/wpsm/bootstrap -> WpsmPortalSnapshotReader -> renderCustomerContract
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `WPSM.Web/Areas/Customer/Pages/Contract.cshtml` | Khung màn hình | Bảng đặc tả do JS sinh ra |
| `WPSM.Web/wwwroot/js/wpsm-api.js` | `renderCustomerContract` | Dùng `baselineFrozenAt` để chọn trạng thái hiển thị |
| `src/Infrastructure/Persistence/ProjectReadModel.cs` | Tạo `WeddingProjectView` | Thêm khung giờ, ngày chốt, trạng thái NRD, số phụ lục |

**Vì sao ẩn bảng trước khi chốt?** SRS yêu cầu hiển thị thông báo đang chuẩn bị, và giá đang nháp có thể còn thay đổi.

## Quy tắc nghiệp vụ và quyền
Bootstrap chỉ trả dự án của khách đang đăng nhập; API sửa đặc tả trả 403 với Customer.

## Cách kiểm tra
`tools/e2e/integration.js`: trạng thái trước và sau khi chốt, không còn dữ liệu giả, escape mô tả, thu gọn nhóm, chỉ đọc.

## Hạn chế và việc còn lại
Đã bỏ nút tải PDF hợp đồng, tạo CR và nhắn tin vì chưa có chức năng phía sau.
