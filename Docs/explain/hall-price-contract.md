# [M-03] Tiền sảnh trong hợp đồng sự kiện mới

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-30 · **Tài liệu:** UC-03, M-03 (SRS 2.2 "Initialize Contract Baseline"), SDS bảng `Halls.BasePrice`

## Chức năng này làm gì
Khi Manager tạo hợp đồng sự kiện mới và chọn sảnh, tiền thuê sảnh (giá của sảnh, `Halls.BasePrice`) tự thành dòng đầu tiên trong mục "3. Dịch vụ khách đặt" và được cộng vào giá trị hợp đồng, tiền đặt cọc 30% và phần tất toán. Trước đây giá sảnh chỉ hiện trong ô chọn sảnh, còn giá trị hợp đồng chỉ tính các dịch vụ chọn tay.

## Luồng xử lý
```text
Chọn sảnh (ContractSection) -> hallPriceOf(halls, form.hall) -> ServicesSection hiện dòng "Thuê <sảnh>" (chỉ xem)
  -> contractValue(lines, hallPrice) cho tổng, đặt cọc, tóm tắt, hộp xác nhận
POST /api/wpsm/projects (items = các dịch vụ khác, không có dòng sảnh)
  -> BookEvent: từ chối dịch vụ loại Hall gửi lên, lấy dịch vụ Hall đang hoạt động,
     thêm dòng HallLine(hall.BasePrice) lên đầu -> WeddingProject.Book -> SpecItems + BaseContractValue
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/EventBookingPolicy.cs` | `HallLine`, thông báo `HallAddedByHand`, `NoHallService` | Dòng sảnh: số lượng 1, đơn giá = giá sảnh, mô tả `Thuê <tên sảnh>` |
| `src/Application/UseCases/EventBooking/EventBookingUseCases.cs` | `BookEvent` thêm dòng sảnh | Giá sảnh do server tính, client không gửi được giá khác. Dòng sảnh không đi qua khung giá (khung giá là của dịch vụ chọn tay) |
| `src/Infrastructure/UseCases/EventBookingStore.cs` | `GetHallServiceIdAsync`, `AnyHallServiceAsync` | `SpecItems` bắt buộc có `CatalogItemId`, nên dòng sảnh gắn vào dịch vụ loại `Hall` đang hoạt động có id nhỏ nhất (seed: "Thuê sảnh tiệc"). Không cần migration |
| `src/Client/src/pages/manager/CreateProject/validation.js` | `hallPriceOf`, `contractValue(lines, hallPrice)`, `requiredDeposit(..., hallPrice)` | Mọi chỗ tính tổng dùng chung một hàm, nên tổng ở bảng, ở tóm tắt và ở hộp xác nhận luôn khớp nhau |
| `.../components/ServicesSection.jsx` | Dòng `#hallContractLine`, ẩn dịch vụ loại "Sảnh" | Không cho thêm tay dịch vụ sảnh để không tính tiền sảnh hai lần |
| `.../components/SummaryCard.jsx`, `ConfirmDialog.jsx` | Hiện "Tiền sảnh" | |

Vì sao server tự thêm dòng sảnh mà không tin client gửi lên: nếu client gửi dòng sảnh, người gọi API có thể sửa giá hoặc bỏ dòng sảnh. Server thêm thì hợp đồng nào cũng có đúng một dòng sảnh, đúng giá sảnh.

## Quy tắc nghiệp vụ và quyền
- Giá trị hợp đồng = giá sảnh + tổng các dịch vụ khác. Tiền đặt cọc tối thiểu = tỷ lệ chính sách (30%) của giá trị này.
- Gửi dịch vụ loại Hall trong `items` thì bị từ chối (400): "Tiền sảnh được tính tự động theo sảnh đã chọn, ...".
- Không còn dịch vụ loại Hall đang hoạt động thì không ký được (400), Admin phải thêm lại dịch vụ đó ở A-03.
- Chọn sảnh mà không thêm dịch vụ nào vẫn ký được nếu giá sảnh > 0.
- Chỉ Manager tạo hợp đồng (không đổi).

## Cách kiểm tra
- `dotnet test tests/Tests/Tests.csproj`: 229/229. Ca mới: `The_hall_is_charged_from_the_hall_and_cannot_be_added_again_by_hand`, `Signing_is_refused_when_no_active_hall_service_exists`; ca cũ đã sửa giá trị mong đợi (120.000.000 = sảnh 50.000.000 + 20 bàn × 3.500.000).
- `node tools/e2e/hall-price.js` (API Development + database tạm `wpsm_verify`, React build thật, Chrome): 13/13. Kiểm tra API (giá trị, đặt cọc, dòng sảnh, từ chối dịch vụ sảnh thêm tay) và giao diện (dòng sảnh, tóm tắt, danh sách dịch vụ không còn mục "Sảnh").

## Hạn chế và việc còn lại
- ~~`Halls.BasePrice` chỉ seed đặt được (L-25).~~ Đã có màn Admin sửa giá sảnh từ 2026-11-30: [A-20](A-20-hall-management.md).
- Giai đoạn điều chỉnh chưa khóa dòng sảnh: Manager vẫn xóa được dòng này; sửa giá thì phải nằm trong khung giá dịch vụ Sảnh (xem I-030 bên dưới).
- Hợp đồng ký trước ngày sửa không được cập nhật: hợp đồng nào thiếu tiền sảnh vẫn giữ nguyên giá trị đã ký.

## Sửa thêm 2026-11-30: điều chỉnh bị chặn vì dòng sảnh (I-030)
Sau bản sửa trên, dòng "Thuê <sảnh>" mang giá `Halls.BasePrice` (vd. 80.000.000 ₫), trong khi khung giá của dịch vụ loại Hall chỉ 20.000.000–30.000.000 ₫. Khi điều chỉnh ở giai đoạn 2, cả `EventStageUseCases` (gọi `EventStagePolicy.EnsureWithinFrame`) lẫn `Specification/rules.js` đều kiểm tra mọi dòng theo khung giá. Vì vậy dòng sảnh luôn bị báo đỏ, nút "Lưu điều chỉnh" bị tắt, và mọi sự kiện mới đều không điều chỉnh được.

Cách sửa: dòng nào đã có trong hợp đồng và **giữ nguyên đơn giá lúc ký** thì không kiểm tra lại khung giá.
- `EventStagePolicy.EnsureWithinFrame(..., signedPrice)`: `signedPrice == unitPrice` thì bỏ qua.
- `EventStageUseCases`: truyền đơn giá đã ký của từng dịch vụ (`project.SpecItems`).
- `rules.js` `lineError(..., signedPrice)`, `SpecTable.jsx`: cột khung giá hiện "Giữ giá lúc ký" cho dòng ngoài khung đang giữ giá cũ.
- Đổi giá dòng sảnh (hoặc dòng nào khác) ra ngoài khung thì vẫn bị chặn. Dòng mới thêm vẫn phải nằm trong khung.
- Quy tắc này cũng che cả trường hợp Admin đổi khung giá sau khi ký: giá đã thỏa thuận không bị coi là sai.

Kiểm tra: `tests/Tests/SignedPriceFrameTests.cs` (4 ca, toàn bộ 244/244). Ngày 30/11 đã kiểm tra trên giao diện bằng script `hall-frame-adjust.js` (5/5: dòng sảnh không báo đỏ; đổi giá sảnh 85.000.000 ₫ thì bị báo và nút lưu tắt; trả về giá cũ thì hết báo; giảm 1 bàn rồi lưu thành công). Script này dùng dữ liệu review nên đã gỡ cùng dữ liệu review ngày 01/12; hiện chỉ còn unit test.
