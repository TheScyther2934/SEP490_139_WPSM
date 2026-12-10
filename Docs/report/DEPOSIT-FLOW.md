# [DEPOSIT-FLOW] Kế toán lập hợp đồng và thu cọc (bước 2 luồng thanh toán)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Khó |
| Trạng thái | ✅ Xong, đã lên database chính |
| Tiến độ | 100% |
| Ước lượng WBS | 4 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-03 11:20 / 2026-12-03 11:56 |
| Thời gian thực tế | khoảng 0.6 giờ (11:20 → 11:56 theo Get-Date; các bước giữa không ghi giờ riêng) |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: ngoài SRS (UC-03/M-03 mô tả Manager ký và ghi cọc); luồng mới chốt với người dùng ngày 2026-12-03
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 296/296 (6 ca mới), e2e `deposit-flow.js` 33/33 và 5 bộ cũ đã chuyển sang luồng mới đều đạt
- [x] Chạy với phụ thuộc thật: `wpsm_verify` (PostgreSQL), API Development, React build, Chrome; migration lên/xuống; đã xóa database
- [x] Có file giải thích: [deposit-flow.md](../explain/deposit-flow.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-03 11:20 | Bắt đầu; đọc `BookEvent`, `WeddingProject.Book`, ràng buộc trạng thái, chỉ mục ca sảnh, màn Tạo hợp đồng, các bộ e2e đang gọi `POST /projects` | Chọn bảng `ContractDrafts` riêng thay vì thêm trạng thái vào `WeddingProjects` |
| 2026-12-03 (11:20–11:56) | Domain (bản nháp, quy tắc, hành vi phiếu cọc, `Book` nhận cọc đã thu), tách `BookEvent` thành `EventBookingPlanner` + `EventCreator`, 5 use case | Build 0 lỗi |
| 2026-12-03 (11:20–11:56) | Infrastructure (ánh xạ, store, repository, loại tệp `PaymentEvidence`, job 15 phút), endpoint, bỏ `POST /projects`, migration | Build 0 lỗi |
| 2026-12-03 (11:20–11:56) | Unit test | 296/296 (1 lỗi ở chính test lúc dựng dữ liệu) |
| 2026-12-03 (11:20–11:56) | React: danh sách, lập/sửa (dùng lại khối của màn cũ), chi tiết; màn Quản lý chỉ còn phát sinh; `lib/book.js`, `deposit-flow.js`, chuyển 5 bộ e2e cũ | `vite build` sạch |
| 2026-12-03 (11:20–11:56) | Áp migration lên `wpsm_verify` | Lỗi: dấu nháy quanh 'Issued', 'Cancelled', 'Converted' mất khi chèn code qua bash; sửa ánh xạ, gỡ và tạo lại migration |
| 2026-12-03 (11:20–11:56) | E2E | `GET /halls` chỉ cho Quản lý (403 với Kế toán) → mở cho Admin, ca đang giữ hiện là đã kín; ô cọc trống bị báo thiếu dù gợi ý "để trống lấy mức tối thiểu" → sửa; `combos` kẹt lần đầu do danh sách sảnh đang tải lại → e2e chờ mạng yên |
| 2026-12-03 (11:20–11:56) | Chạy toàn bộ e2e liên quan; chụp màn hình | Đạt hết (bug-reports đạt lần hai như trước); sửa 3 lỗi bố cục (₫ rơi dòng, mã sự kiện dính nhãn, nút cao) |
| 2026-12-03 11:56 | Thử gỡ/áp lại migration; xóa `wpsm_verify`; áp lên database chính | Gỡ chạy được; áp lại vướng `CK_PaymentRequests_Owner` vì database thử còn phiếu cọc (hạn chế đã ghi); lệnh áp lên database chính bị chặn bởi quyền |

| 2026-12-03 12:24 | Người dùng chạy API bản mới trước khi có migration: `relation "ContractDrafts" does not exist` ở `GET /halls` và job hết hạn (đúng như L-27); áp migration lên database chính | Không còn migration chưa áp; `/halls`, `/admin/contract-drafts` trả 200 |
| 2026-12-03 12:52 | Người dùng hỏi mã QR: thêm ảnh QR SePay vào phiếu cọc (`PaymentQrPolicy`, `QrUrl`, thẻ phiếu có ảnh, mở ảnh, in) | Unit 301/301; tải thử ảnh từ qr.sepay.vn: PNG VietQR có logo MB và NAPAS 247 |
## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Hợp đồng trước khi cọc lưu ở đâu | Thêm trạng thái Nháp/Chờ cọc vào `WeddingProjects` / bảng `ContractDrafts` riêng | Bảng riêng: sự kiện và tài khoản khách chỉ có khi đã cọc (đúng nghiệp vụ); không phải rà hàng chục truy vấn và màn đang đọc `WeddingProjects` |
| Tránh viết lại quy tắc ký | Chép kiểm tra của `BookEvent` / tách ra dùng chung | Tách `EventBookingPlanner` + `EventCreator`: nháp, tạo phiếu, xác nhận và `BookEvent` cùng một bộ kiểm tra |
| Giá thay đổi trong 3 ngày chờ | Tính lại theo hôm nay / chốt theo ngày tạo phiếu | Chốt theo ngày tạo phiếu và dùng đúng số cọc trên phiếu: khách trả đúng số đã được báo |
| Quản lý điều hành | Giao sau khi cọc (cột `ManagerId` cho phép trống) / Kế toán chọn trong nháp | Chọn trong nháp; Quản lý chỉ thấy sự kiện khi đã cọc; bước 5 thêm bấm "Nhận" và chuyển giao |
| Tạo sự kiện kiểu cũ của Quản lý | Giữ API / bỏ hẳn | Bỏ hẳn `POST /projects`; e2e cũ chuyển sang `lib/book.js` |

## Vấn đề gặp phải
- Lỗi thao tác lặp lại: chèn code có dấu nháy đơn qua bash làm mất dấu nháy (lần này trong ràng buộc CHECK, phát hiện khi áp migration trên PostgreSQL). Từ giữa bước này đã chuyển sang ghi script ra file rồi chạy.
- `GET /halls` chỉ cho Quản lý, Kế toán nhận 403 (phát hiện bằng e2e trước khi đưa cho người dùng).
- Ô cọc để trống bị báo thiếu dù có gợi ý "để trống lấy mức tối thiểu" (hàm kiểm tra dùng chung tính ô trống là 0đ); đã sửa cho màn Kế toán.
- `bug-reports.js`: lần đầu trên database mới vẫn lỗi 3 kiểm tra xóa minh chứng, có từ trước.

## Kết quả kiểm tra
- Unit 296/296. E2E: `deposit-flow` 33/33, `combos` 35, `hall-price` 13, `halls` 24, `event-terms` 17, `bug-reports` 22 (lần hai), `super-admin` 39, `sepay` 24, `customer-revenue` 18, `price-frame-sync` 24, `admin-dashboard` đạt.
- Chưa chạy `tools/e2e/run.ps1` (L-26). `operations.js`, `react.js` (viết theo luồng cũ) chưa sửa.

## Việc còn lại
- Bước 3 (phần còn lại): link xem phiếu cho khách, webhook SePay, SignalR, đối soát.
