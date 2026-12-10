# [M-05] Đặc tả và chốt baseline

**Trạng thái:** ✅ Xong · **Ngày:** 2026-10-30 · **Tài liệu:** UC-20, GBR-01, GBR-02, GBR-12, GBR-15, MSG06, MSG09, MSG12, MSG18, SDS 4.1

## Chức năng này làm gì
Manager nhập các hạng mục dịch vụ của hợp đồng, sau đó chốt thành baseline v1. Từ lúc chốt, đặc tả chỉ đọc, hệ thống tạo Master Roadmap và báo cho khách hàng.

## Luồng xử lý
```text
Sửa đặc tả: wpsm-api.js readSpecRows -> PUT /projects/{id}/specification -> UpdateSpecificationAsync
Chốt:       lưu các dòng đang sửa -> POST /projects/{id}/freeze -> FreezeBaselineAsync -> RoadmapTasks + Notifications + EmailOutbox
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `WPSM.Web/Areas/Manager/Pages/Specification.cshtml` | Khung màn hình | Dữ liệu đổ vào qua `data-field` |
| `WPSM.Web/wwwroot/js/wpsm-api.js` | `renderSpecificationEditor`, `readSpecRows`, `applySpecFilter` | Bảng là nguồn dữ liệu khi đang sửa |
| `src/Infrastructure/Persistence/Repositories/SpecificationRoadmapRepository.cs` | Kiểm tra và lưu | Lọc theo `ManagerId`, kiểm tra khung giá, Core Combo, tạo 11 task |
| `Database/WPSM_DB_Schema.sql` | `TR_SpecItems_BaselineImmutable` | Lớp bảo vệ cuối ở database |

**Vì sao đọc từ các dòng trong bảng?** Nếu dựa vào `project.specification`, các ô chưa lưu sẽ mất khi thêm/xóa hạng mục hoặc khi chốt. Vì vậy nút chốt lưu dữ liệu đang hiển thị trước rồi mới gọi freeze.

**Vì sao T-90 có thể lấy ngày chốt?** SDS 4.1 quy định hạn T-90 là E - 90 hoặc ngày chốt nếu ngày đó muộn hơn, để không tạo task đã quá hạn.

## Quy tắc nghiệp vụ và quyền
- Đơn giá phải nằm trong PriceFrame đang hiệu lực (GBR-02, MSG06).
- Thiếu một trong Hall, Catering, Decor, MC, AV thì không chốt được (GBR-15, MSG12).
- Sau khi chốt không sửa được (GBR-01, MSG09).
- Tổng đặc tả lệch giá trị hợp đồng chỉ hiển thị, không chặn chốt (UC-20).
- Chỉ Manager được phân công mới sửa và chốt được; người khác nhận 404 (GBR-12).

## Cách kiểm tra
`powershell -File tools/e2e/run.ps1`, phần `m05.js`: thêm/xóa, lọc, MSG06, MSG12, chốt kèm dữ liệu chưa lưu, khóa sau khi chốt, 11 task, thông báo khách.

## Hạn chế và việc còn lại
Trường hợp sự kiện còn dưới 90 ngày (hạn T-90 theo ngày chốt) chưa có test.
