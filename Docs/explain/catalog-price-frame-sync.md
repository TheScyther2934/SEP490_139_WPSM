# [CATALOG-PRICE-FRAME-1202] Giá mặc định dịch vụ luôn nằm trong khung giá

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-02 · **Tài liệu:** UC-37, UC-38, A-02/A-03, A-04/A-05 (SRS 9.1, 9.2, 10.2, 10.3), luật "Spec prices stay within PriceFrame"

## Chức năng này làm gì
Giá mặc định của mỗi dịch vụ trong Danh mục dịch vụ luôn nằm giữa giá sàn và giá trần của khung giá. Khi Admin thêm dịch vụ, hệ thống tự tạo khung ±20% có hiệu lực từ hôm nay. Khi Admin sửa giá ra ngoài khung, khung tự nới ra cho vừa giá mới, sau khi Admin xác nhận. Ở trang Khung giá, khung nào không chứa giá mặc định thì bị chặn.

Nhờ vậy, khi Manager chọn dịch vụ trong đặc tả, giá điền sẵn không còn bị báo "ngoài khung giá".

## Luồng xử lý
```text
React (CatalogItemDialog / PriceFrameDialog) -> axios /api/wpsm -> ConfigurationEndpoints / OperationsEndpoints
  -> AddCatalogItem / UpdateCatalogItem / UpdatePriceFrame (Application) -> ConfigurationPolicy (Domain, hàm thuần)
  -> ConfigurationStore (Infrastructure) -> PostgreSQL (ServiceCatalogItems, PriceFrames)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/ConfigurationPolicy.cs` | Quy tắc | `InitialFrame` (±20%), `WidenToInclude` (chỉ nới, không thu hẹp), `EnsureFrameContainsDefaultPrice` (chặn ở trang Khung giá) |
| `src/Application/UseCases/Configuration/ConfigurationUseCases.cs` | Use case | `AddCatalogItem` tạo dịch vụ và khung đầu tiên trong cùng một lần lưu. `UpdateCatalogItem.KeepPriceInFramesAsync` nới khung. `UpdatePriceFrame` kiểm tra giá mặc định |
| `src/Infrastructure/UseCases/ConfigurationStore.cs` | Store | `GetFramesFromAsync`: khung đang hiệu lực hôm nay, rồi các khung có ngày hiệu lực sau đó |
| `src/Infrastructure/Persistence/Repositories/ConfigurationRepository.cs` | Đọc | `GET /catalog` trả kèm `minPrice`/`maxPrice` của khung hôm nay. `GET /price-frames` trả kèm `defaultPrice`. Ngày "hôm nay" tính theo giờ Việt Nam |
| `src/API/Endpoints/ConfigurationEndpoints.cs`, `OperationsEndpoints.cs` | Endpoint | Thêm, sửa dịch vụ nhận mã Admin để ghi vào cột `UpdatedBy` của khung |
| `src/Client/src/pages/admin/Catalog/components/CatalogItemDialog.jsx` | Màn A-03 | Dòng gợi ý dưới ô giá: khung sẽ tạo (khi thêm) hoặc khung hiện tại (khi sửa). Giá ra ngoài khung thì hiện cảnh báo "khung sẽ đổi từ … thành …" và nút "Đồng ý lưu"; chưa đồng ý thì không gọi API |
| `src/Client/src/pages/admin/Catalog/components/CatalogTable.jsx` | Màn A-02 | Cột "Khung giá (hôm nay)" |
| `src/Client/src/pages/admin/PriceFrames/components/PriceFrameDialog.jsx` | Màn A-05 | Hiện giá mặc định; giá sàn cao hơn hoặc giá trần thấp hơn giá mặc định thì báo lỗi ngay |

**Vì sao nới khung tạo phiên bản mới thay vì sửa khung cũ:** khung đang hiệu lực nếu bắt đầu trước hôm nay thì đã là lịch sử của các hợp đồng ký trong thời gian đó (UC-38: khung mới chỉ áp dụng từ ngày hiệu lực). Vì vậy khung nới ra được lưu thành phiên bản mới từ hôm nay. Khung bắt đầu đúng hôm nay, hoặc khung lên lịch cho sau này, thì sửa luôn, vì chưa có hợp đồng nào ký theo nó.

**Vì sao nới cả khung tương lai:** nếu chỉ nới khung hôm nay, đến ngày khung tương lai có hiệu lực thì giá mặc định lại nằm ngoài khung.

**Vì sao chỉ nới mà không thu hẹp:** dòng đặc tả Manager đang nhập (nằm trong khung cũ) vẫn hợp lệ với khung mới.

**Dịch vụ chưa có khung** (thêm trước thay đổi này): lần sửa đầu tiên sẽ tạo khung ±20% từ hôm nay. Sau đó dịch vụ hiện ở trang Khung giá.

## Quy tắc nghiệp vụ và quyền
- Giá sàn ≤ giá mặc định ≤ giá trần, áp dụng cho khung hôm nay và mọi khung đã lên lịch sau hôm nay. SRS không ghi quy tắc này; người dùng chốt ngày 2026-12-02.
- Sửa giá dịch vụ: thấp hơn giá sàn thì giá đó thành giá sàn mới; cao hơn giá trần thì thành giá trần mới. Giao diện bắt xác nhận trước khi lưu để tránh gõ nhầm làm khung nhảy vọt.
- Trang Khung giá: khung không chứa giá mặc định bị chặn (lỗi 400, thông báo nêu giá mặc định). Muốn đổi khung ra ngoài giá mặc định thì sửa giá mặc định ở Danh mục dịch vụ trước.
- Hợp đồng đã ký không bị ảnh hưởng: các phiên bản khung cũ giữ nguyên.
- Chỉ Admin thêm, sửa dịch vụ và đặt khung. Manager gọi `POST /catalog` nhận 403.

## Cách kiểm tra
- Unit `tests/Tests/ConfigurationUseCaseTests.cs` (6 ca mới): quy tắc ±20% và nới khung; dịch vụ mới có khung từ hôm nay và hiện ở trang Khung giá; giá vượt giá trần tạo phiên bản mới, giữ phiên bản cũ; giá dưới giá sàn hạ giá sàn ở cả khung hôm nay và khung tương lai; giá nằm trong khung không tạo phiên bản; dịch vụ chưa có khung được tạo khung khi sửa; trang Khung giá chặn khung không chứa giá mặc định. Toàn bộ: 250/250.
- E2E `tools/e2e/price-frame-sync.js` (24 kiểm tra) chạy trên database tạm `wpsm_verify`, với bản build React thật và Chrome. Gồm: phân quyền 403; kiểm tra qua API (thêm, nới lên, nới xuống, giá trong khung, phiên bản mới cho khung cũ, chặn khung sai); trên giao diện: thêm dịch vụ và thấy khung sẽ tạo, cột khung giá, sửa giá vượt giá trần thì hiện xác nhận và chưa lưu cho tới khi đồng ý, trang Khung giá hiện giá mặc định và chặn giá sàn quá cao.
- Chạy lại `halls.js` (đạt trọn), `hall-price.js` (đạt trọn), `bug-reports.js` (lần đầu lỗi 3 kiểm tra xóa minh chứng do test chập chờn, lần sau đạt trọn).

## Hạn chế và việc còn lại
- Chưa kiểm tra trên database chính xem dịch vụ nào đang lệch khung hoặc chưa có khung. Những dịch vụ này sẽ được sửa dần khi Admin sửa dịch vụ, vì giao diện hiện xác nhận trước khi nới khung.
- Dịch vụ chỉ có khung tương lai (chưa có khung hiệu lực hôm nay) không hiện ở trang Khung giá; trường hợp này hiếm.
- Không cần migration: không đổi bảng hay cột.
