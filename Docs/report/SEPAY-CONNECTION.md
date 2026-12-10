# [SEPAY-CONNECTION] Kết nối SePay và đối chiếu tài khoản nhận tiền

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude hỗ trợ) |
| Iteration / Độ khó | Làm thêm / Trung bình |
| Trạng thái | ✅ Xong, đã lên database chính |
| Tiến độ | 100% |
| Ước lượng WBS | 1.5 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-03 02:53 / 2026-12-03 10:30 (có quãng phiên bị ngắt) |
| Thời gian thực tế | khoảng 1 giờ làm việc, lấy từ nhật ký |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: ngoài SRS; người dùng chốt: chỉ dùng tài khoản SePay theo dõi được, Super Admin tự đổi token trên màn hình, QR là ảnh của SePay
- [x] Code xong, build 0 lỗi (.NET 8, `vite build` sạch)
- [x] Test tự động đạt: unit 289/289 (5 ca mới), e2e `sepay.js` 24/24, `super-admin.js` 39/39
- [x] Chạy với phụ thuộc thật: API SePay thật (chỉ đọc), `wpsm_verify` (PostgreSQL), React build, Chrome; đã xóa database tạm
- [x] Có file giải thích: [sepay-connection.md](../explain/sepay-connection.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-12-03 02:30 | Người dùng gửi token SePay; gọi thử `GET /v2/bank-accounts` (chỉ đọc) | Token dùng được; 1 tài khoản MBBank đã liên kết; SePay trả đủ BIN và tên chủ |
| 2026-12-03 02:45 | Người dùng chốt QR phải là ảnh của SePay; tra `qr.sepay.vn/banks.json` | 18/20 ngân hàng được hỗ trợ; Nam A Bank và SHB thì không |
| 2026-12-03 02:53 | Người dùng chọn làm màn Kết nối SePay và chặn tài khoản không liên kết | Bắt đầu |
| 2026-12-03 03:10 | Domain, use case, Infrastructure (AES-GCM, store, client), endpoint, migration | Build 0 lỗi |
| 2026-12-03 (phiên bị ngắt) | Chạy unit test | Phiên kết thúc giữa chừng |
| 2026-12-03 10:00 | Chạy lại: thiếu gói `Microsoft.Extensions.Configuration` trong project test; một giá trị mong đợi viết sai trong test | 289/289 |
| 2026-12-03 10:10 | React: màn Kết nối SePay, khung Theo dõi tiền về, menu; khóa chủ ngẫu nhiên ghi vào `.env` | `vite build` sạch |
| 2026-12-03 10:20 | E2E trên `wpsm_verify` | 1 lỗi ở chính e2e: chờ hộp thoại đóng 8 giây trong khi toast tự tắt sau 5 giây; sửa thành chờ cái nào đến trước; 21/21 |
| 2026-12-03 10:30 | Xóa `wpsm_verify`; áp migration lên database chính | Lệnh áp migration bị chặn bởi quyền; chờ người dùng |
| 2026-12-03 11:05 | Người dùng chạy API bản mới trước khi có migration: màn Tài khoản nhận tiền lỗi 500 `column p.ProviderVerifiedAt does not exist` (đúng như L-27); áp migration lên database chính | Không còn migration chưa áp; `GET /admin/payment-accounts` trả 200 |

| 2026-12-03 11:14 | Người dùng thấy tài khoản đang dùng (lưu trước khi có token) báo "Chưa đối chiếu SePay" mà không cách nào đối chiếu, vì lưu lại bị chặn "không có gì thay đổi" (bỏ sót trường hợp) | Thêm `VerifyPaymentAccount`, `POST /admin/payment-account/verify`, nút "Đối chiếu với SePay"; unit 290/290; e2e viết thêm nhưng lần chạy bị người dùng dừng giữa chừng, chưa có kết quả |
| 2026-12-03 11:18 | Chạy lại e2e trên database tạm mới | `super-admin.js` 39/39, `sepay.js` 24/24 (có nút Đối chiếu); đã xóa database tạm |
## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Kiểm tra số tài khoản | Dịch vụ tra tên chủ tài khoản của bên khác (có phí) / danh sách tài khoản đã liên kết của SePay | SePay: đúng câu hỏi cần trả lời ("SePay có báo tiền về tài khoản này không"), không tốn thêm phí |
| Cất token | Chỉ `.env` / database dùng Data Protection / database dùng AES-GCM với khóa chủ trong `.env` | AES-GCM với khóa chủ chung: Super Admin tự đổi được; các máy dùng chung database đều đọc được; database lộ thì vẫn không đọc được token |
| Tài khoản không liên kết | Chỉ cảnh báo / chặn | Chặn (theo đề xuất, người dùng đồng ý): lưu tài khoản không được theo dõi thì mọi phiếu sau đó đều phải xác nhận tay |
| Chưa có token | Chặn / lưu kèm ghi chú | Lưu kèm ghi chú "chưa đối chiếu" để vẫn thử được hệ thống khi chưa có SePay |

## Vấn đề gặp phải
- Phiên bị ngắt giữa lúc chạy test; khi chạy lại thì phát hiện thiếu một gói trong project test.
- E2E đọc toast trễ hơn thời gian toast tự tắt (5 giây). Đây là lỗi của bộ test, không phải của chức năng.
- Lệnh áp migration lên database chính bị hệ thống quyền chặn, nên cần người dùng cho phép.

## Kết quả kiểm tra
- Unit 289/289. E2E `sepay.js` 21/21 với API SePay thật, `super-admin.js` 39/39, cùng chạy trên PostgreSQL thật.
- Chưa chạy `tools/e2e/run.ps1` (còn dùng SQL Server LocalDB, L-26).

## Việc còn lại
- Gửi khóa chủ `Payments__SecretsKey` trong `src/API/.env` cho cả nhóm qua kênh riêng (không qua git).
- Đổi token SePay sau khi thử xong, vì token đã nằm trong lịch sử trò chuyện.
