# [COMBOS-CATEGORIES] Combo dùng chung và quản lý danh mục dịch vụ

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | 3 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-02 20:43 / 2026-12-02 21:12 |
| Thời gian thực tế | khoảng 0.5 giờ, lấy từ nhật ký |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: SRS/SDS không có combo hay quản lý danh mục; người dùng chốt dữ liệu mẫu, ngưỡng gợi ý, nạp lên database chính
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 263/263 (10 ca mới), e2e `combos.js` 35/35
- [x] Chạy với phụ thuộc thật: database tạm `wpsm_verify`, API Development, React build, Chrome; migration lên database chính, kiểm tra dữ liệu chỉ đọc
- [x] Có file giải thích: [combos-categories.md](../explain/combos-categories.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-02 20:43 | Người dùng chốt: 3 combo dùng chung, gợi ý 0/400/800 khách, một hợp đồng một combo, tùy chỉnh bỏ/thêm; quản lý danh mục; nạp dữ liệu mẫu lên database chính; không thêm combo khác | Bắt đầu |
| 2026-12-02 20:50 | Domain (`ServiceCategories` động, `CategoryPolicy`, combo, `Suggest`), use case, store, endpoint, DI, seeder; bỏ gói theo sảnh | Build 0 lỗi |
| 2026-12-02 20:53 | Unit test | 263/263; một ca lộ ra thứ tự dòng chưa theo Admin, sửa `Change` dựng lại danh sách |
| 2026-12-02 20:55 | Migration viết tay (EF định đổi tên `HallId` thành `SuggestedFromGuests`, sai nghĩa) | Giữ gói cũ, nạp danh mục, dữ liệu mẫu khi có Admin |
| 2026-12-02 21:00 | React: A-21, A-22, hook danh mục, màn Tạo hợp đồng (tick/bỏ tick, thêm ngoài combo, gợi ý) | `vite build` sạch |
| 2026-12-02 21:03 | e2e `combos.js` trên `wpsm_verify` | Lỗi 409 khi thêm dịch vụ vào danh mục mới: CHECK cũ `CK_Catalog_Category` (I-032, L-30); migration bỏ CHECK; chạy lại đạt |
| 2026-12-02 21:06 | Chạy lại 7 bộ e2e liên quan; khởi động lại API trên database đã có dữ liệu; chụp màn hình | Đạt (bug-reports đạt ở lần hai); rút gọn nhãn "Gợi ý" |
| 2026-12-02 21:08 | Xóa `wpsm_verify`; `dotnet ef database update` lên database chính; khởi động lại API 5128 | Không còn Pending; API không lỗi |
| 2026-12-02 21:10 | Đọc chỉ đọc database chính | 3 combo (4/9/11 dịch vụ), 12 danh mục, dịch vụ mẫu có khung giá, không còn CHECK cũ |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Combo theo sảnh hay dùng chung | Gói riêng từng sảnh / dùng chung có gợi ý | Dùng chung, gợi ý theo ngưỡng sức chứa: thêm sảnh mới không phải cấu hình lại |
| Gợi ý | Admin chọn combo cho từng sảnh / ngưỡng số khách | Ngưỡng "sảnh chứa tối đa từ … khách" trên combo |
| Bỏ dịch vụ khỏi combo | Xóa dòng / bỏ tick | Bỏ tick: thấy được combo gốc và tick lại được |
| Danh mục trong code | Join bảng ở mọi màn đọc / danh sách nạp sẵn | Danh sách nạp sẵn, nạp lại sau mỗi lần sửa; ít thay đổi truy vấn cũ (hạn chế: một bản API) |
| Dữ liệu mẫu lên database chính | Bật seed (thêm cả sự kiện mẫu) / trong migration | Trong migration, chỉ khi có Admin và chỉ thêm phần thiếu; seed vẫn lo database mới |

## Vấn đề gặp phải
- [I-032](../issues/ISSUE_TRACKER.md): CHECK cũ chặn danh mục mới, bắt được bằng e2e trên PostgreSQL trước khi lên database chính. Bài học L-30.
- `bug-reports.js`: lần chạy đầu trên database mới luôn lỗi 3 kiểm tra xóa minh chứng, lần hai đạt. Có từ trước, không liên quan, chưa điều tra.

## Kết quả kiểm tra
- Unit 263/263. E2E `combos.js` 35/35 (nhiều lần), `hall-price`, `halls`, `price-frame-sync`, `customer-revenue`, `event-terms`, `admin-dashboard` đạt; `bug-reports` đạt lần hai.
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26).

## Việc còn lại
- Hiện tên combo ở màn điều chỉnh dịch vụ (giai đoạn 2) nếu cần.
- Điều tra lỗi lần đầu của `bug-reports.js`.
