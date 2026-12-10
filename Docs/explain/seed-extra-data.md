# [SEED-EXTRA] Dữ liệu mẫu bổ sung

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-16 · **Tài liệu:** UC-17, UC-39, UC-40, GBR-14, MSG14, MSG23, SDS II.2 (CR penalty), JOB-02, JOB-04

## Chức năng này làm gì
Script `Database/WPSM_DB_Seed_Extra.sql` thêm dữ liệu demo vào database có sẵn. Mục đích là để màn hình Admin, Manager và Customer có đủ trường hợp mà xem: nhiều mức phụ phí CR, nhiều dịch vụ, dự án ở mọi trạng thái, có cả đợt thanh toán đến hạn và đợt đã trả.

## Luồng xử lý
```text
sqlcmd -> WPSM_DB_Seed_Extra.sql (1 transaction) -> PolicyConfigs, Halls/Slots, ServiceCatalogItems/PriceFrames,
Resources, Users, WeddingProjects, SpecItems, Payments, RoadmapTasks, ResourceAllocations
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `Database/WPSM_DB_Seed_Extra.sql` | Thêm dữ liệu demo, chạy lại được | Chỉ INSERT kèm `NOT EXISTS`, không UPDATE hay DELETE dữ liệu đang có |

- **Vì sao tách khỏi `WPSM_DB_Seed.sql`:** script gốc tự dừng (THROW 50002) khi mã dự án mẫu đã thuộc email khác. WPSM_DB do `DevelopmentDatabaseSeeder` tạo nên rơi đúng trường hợp này. Script mới không phụ thuộc email cố định: Admin và Manager lấy theo role (UserId nhỏ nhất đang Active).
- **Phụ phí CR:** code chỉ đọc *bộ quy tắc* có `EffectiveFrom` mới nhất (`OperationsSupport.PenaltyRulesAsync`). Vì vậy các khoảng 15–30 ngày (3%) và 31–60 ngày (1%) được thêm vào đúng bộ mới nhất. Script bỏ qua khoảng nào chồng lên khoảng đã có (giống kiểm tra MSG23 ở A-08). Tỷ lệ NRD và T30 không bị đổi.
- **Giá trị hợp đồng:** `BaseContractValue` bằng tổng các dòng đặc tả của dự án. NRD = giá trị × tỷ lệ của từng dự án (30% hoặc 35%); nếu chính sách NRD hiện hành cao hơn thì nâng NRD lên mức đó (MSG14).
- **Thanh toán:** T30 = `round(tổng × T30_RATIO) − NRD`, là tỷ lệ cộng dồn (L-12). FINAL là phần còn lại. Dòng `Paid` dùng `Cash` vì `Bank` bắt buộc có file biên nhận (`CK_Payment_Paid`). Script chỉ tạo đúng các dòng mà app sẽ có ở trạng thái đó:
  - Dự án Active Baseline chỉ có dòng NRD.
  - Dự án Frozen mà đã qua mốc T-30 thì có thêm T30 ở trạng thái `Due`.
  - Dự án Event Completed có thêm FINAL ở trạng thái `Due`; dự án Settled thì mọi dòng đều `Paid`.
- **Trùng ca sảnh:** dự án nào trùng mã của khách khác, hoặc trùng sảnh/ca/ngày (`UQ_Projects_Hall_Slot_Date`), sẽ bị bỏ qua. Mã bị bỏ qua được in ra ở cột `Skipped`, không làm hỏng cả lần chạy (L-19).
- **Ngày giờ:** `CreatedAt`, `BaselineFrozenAt` và `CompletedAt` không vượt quá ngày chạy, để không có dữ liệu "ở tương lai".

## Dữ liệu được thêm
- Chính sách: CR_PENALTY 15–30 ngày 3%, 31–60 ngày 1%.
- Sảnh Ngọc Trai (250–400 khách) cùng 2 ca Lunch và Evening.
- 11 dịch vụ mới thuộc Catering, Decor, Photo/Video, Makeup, Transport, AV, Attire, mỗi dịch vụ có khung giá ±20%.
- 5 tài nguyên dùng chung: âm thanh, đèn follow, khung backdrop, kỹ thuật viên, bếp.
- 6 khách hàng `demo.extra1..6@example.invalid` (mật khẩu `WpsmDemo@2026!`, phải đổi khi đăng nhập lần đầu) và 6 dự án:

| Mã | Trạng thái | Ngày tiệc | Điểm đáng xem |
|---|---|---|---|
| WPSM-2026-101 | Baseline Frozen | 2026-12-06 | T30 đang `Due`, đã giữ tài nguyên |
| WPSM-2026-102 | Baseline Frozen | 2026-12-27 | Chưa tới T-30; JOB-02 sẽ phát hành T30 ngày 2026-11-27 |
| WPSM-2027-103 | Active Baseline | 2027-03-14 | NRD 35%, nhiều dịch vụ cao cấp |
| WPSM-2027-104 | Active Baseline | 2027-02-20 | Ở sảnh mới Ngọc Trai |
| WPSM-2026-105 | Event Completed | 2026-11-08 | FINAL đang `Due` |
| WPSM-2026-106 | Settled | 2026-10-18 | Đã trả đủ 3 đợt |

## Cách kiểm tra
```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -I -b -f 65001 -i Database\WPSM_DB_Seed_Extra.sql
```
Đã thử trên database tạm `WPSM_SeedExtra_Test` (schema, rồi seed gốc, rồi script này 2 lần). Lần 2 không thêm dòng nào. Tổng đặc tả khớp giá trị hợp đồng, số tiền T30/FINAL đúng công thức. Sau đó đã chạy vào WPSM_DB.

## Hạn chế và việc còn lại
- Chưa có dữ liệu mẫu cho CR, BEO, ảnh ngày cưới, đánh giá và khiếu nại.
- Dự án mẫu gán cho Manager có UserId nhỏ nhất (trên WPSM_DB hiện tại là `manager@wpsm.local`).
- Phải chạy bằng `-f 65001`, nếu không tên tiếng Việt bị lỗi font và script không tìm thấy dịch vụ gốc (THROW 50102).
