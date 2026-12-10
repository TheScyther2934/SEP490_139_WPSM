# [EVENT-TERMS] Điều khoản chính sách chỉ áp dụng cho hợp đồng ký sau ngày hiệu lực

| Mục | Nội dung |
|---|---|
| Phụ trách | Cường (Claude hỗ trợ) |
| Iteration / Độ khó | Ngoài WBS / Trung bình |
| Trạng thái | ⚠️ Xong code, còn điều kiện (chưa chạy migration trên database chính, chưa commit) |
| Tiến độ | 80% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-11-26 12:41 / 2026-11-26 14:10 |
| Thời gian thực tế | khoảng 1,5 giờ |
| Git | chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu (UC-39/A-06..A-08, M-03, SDS 3.8; SRS/SDS còn luồng T-90/T-30 cũ)
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt (227 unit test; e2e `event-terms.js` 18/18, `bug-reports.js` đạt)
- [ ] Chạy với phụ thuộc thật: đã chạy trên PostgreSQL Supabase (database tạm `wpsm_verify`), **chưa** áp migration lên database chính
- [x] Có file giải thích ([event-terms.md](../explain/event-terms.md))

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-26 12:41 | Người dùng duyệt kế hoạch: chép chính sách vào tiệc lúc ký | Bắt đầu |
| 12:45 | Đọc code: 27 chỗ tính mốc trong 12 file đều gọi chính sách mới nhất | Xác nhận lỗi: đổi chính sách làm đổi mốc tiệc đã ký |
| 13:00 | Entity `EventTerms`, mapping, `BookEvent` lưu điều khoản, stamp chống ký nhầm | Build 0 lỗi |
| 13:15 | Chuyển màn hình, job khóa, job nhắc nhà cung cấp, thanh toán sang điều khoản của tiệc | Build 0 lỗi |
| 13:25 | Migration + chuyển dữ liệu; thử trên `wpsm_verify` với dữ liệu phiên bản trước | Giá trị đúng, kể cả múi giờ |
| 13:35 | React: màn chính sách, thẻ điều khoản, form ký gửi stamp | Vite build đạt |
| 13:40 | 11 unit test mới | 227/227 đạt |
| 13:50 | e2e `event-terms.js` trên `wpsm_verify` | 17/18, sai kỳ vọng mã 200 (API trả 201); sửa test, 18/18 |
| 13:55 | Chạy lại `bug-reports.js` | 2 lần lỗi do Supabase ngắt kết nối khi đăng nhập; lần 3 đạt hết |
| 14:00 | Truy vấn chỉ đọc trên database chính: tiệc nào sẽ đổi mốc khi chạy migration | Xem mục "Việc còn lại" |
| 14:06 | Dừng API thử, xóa `wpsm_verify`, viết tài liệu | Xong |
| 2026-11-28 10:20 | Người dùng báo mọi màn sự kiện lỗi | `migrations list` trên database chính: `EventTerms` Pending, bảng chưa có (I-028) |
| 10:28 | Chạy thử chỉ đọc phần chép điều khoản trên 16 dự án thật; chạy đủ migration trên `wpsm_verify` rồi xóa | 0 dòng vi phạm CHECK; migration đạt |
| 10:32 | `database update` lên database chính | Bị chế độ tự động chặn; chờ người dùng chạy |
| 10:40 | Người dùng cấp quyền; `database update` lên database chính | Áp dụng xong, `migrations list` hết Pending, `EventTerms` 16/16 dự án |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Lưu điều khoản cũ/mới | (a) Tiệc trỏ tới "phiên bản" chính sách; (b) chép giá trị vào tiệc | (b): `PolicyConfigs` không có số phiên bản và dòng cùng ngày hiệu lực có thể bị sửa; chép giá trị thì tiệc đã ký không bao giờ đổi |
| Thay 27 chỗ tính mốc | Viết hàm tính mốc mới | Giữ nguyên `EventStageRules`, chỉ truyền `EventPolicy` của tiệc (`EventTerms.ToPolicy()`): ít thay đổi, không đụng quy tắc đã test |
| Sửa thẳng `PolicyConfig.Change` | Bỏ hẳn, mỗi lần lưu tạo dòng mới | Giữ: bảng có UNIQUE (loại, ngày hiệu lực); tiệc đã chép giá trị nên sửa dòng không còn ảnh hưởng tiệc đã ký |
| Job khóa lọc theo ngày | Lọc trong SQL bằng số ngày của từng tiệc | Lấy mọi tiệc Đang điều chỉnh rồi lọc trong bộ nhớ: số lượng nhỏ, tránh phụ thuộc cách Npgsql dịch `AddDays(cột)` |
| Chính sách đổi khi Manager đang ký | Bỏ qua; ký theo chính sách lúc bấm | Form gửi `policyStamp`; khác thì báo lỗi để Manager không ký điều khoản khác cái đã báo khách |

## Vấn đề gặp phải
- I-028: code mới đã chạy trên database chính trước khi áp dụng migration, nên mọi màn sự kiện lỗi `relation "EventTerms" does not exist`. Bài học L-27.
- Supabase ngắt kết nối giữa chừng (lỗi mạng tạm thời) làm API thử dừng ở bước seed, và làm hỏng bước đăng nhập của e2e hai lần. Không phải lỗi code; chạy lại thì đạt. Không ghi issue.

## Kết quả kiểm tra
- `dotnet build`: 0 lỗi. `dotnet test`: 227/227 (11 test mới trong `EventTermsTests`).
- `tools/e2e/event-terms.js`: 18/18 trên PostgreSQL thật (database tạm). `tools/e2e/bug-reports.js`: đạt.
- Migration thử trên `wpsm_verify` với dữ liệu ở phiên bản trước: đúng.
- Chưa test: bấm ký thật trên form khi chính sách đổi giữa chừng (đã test qua API); `tools/e2e/run.ps1` vẫn hỏng vì dùng SQL Server (I-027).

## Việc còn lại
- ~~Chạy migration trên database chính~~: đã chạy 28/11 10:40. Kết quả truy vấn chỉ đọc ngày 26/11: ngày 21/11 có người đổi số ngày khóa từ 10 lên 13. Code cũ đã kéo mốc khóa của các tiệc đang chạy sớm lên 3 ngày. Migration trả các tiệc về điều khoản lúc ký (10 ngày):

| Tiệc | Trạng thái | Ngày cưới | Mốc khóa đang hiện | Sau migration |
|---|---|---|---|---|
| WPSM-2026-014 | Đang điều chỉnh | 20/12/2026 | 07/12 | 10/12 |
| WPSM-DEMO-01 | Đang điều chỉnh | 07/01/2027 | 25/12 | 28/12 |
| WPSM-2025-008 | Đang điều chỉnh | 16/01/2027 | 03/01 | 06/01 |
| WPSM-DEMO-02, DEMO-03 | Đã chốt / Đã tổ chức | | đã khóa, chỉ đổi chữ "hạn khóa" ở Admin | |

  Các tiệc ký từ năm 2025 không có dòng chính sách nên nhận giá trị mặc định (đều đã kết thúc).
- Commit khi người dùng yêu cầu.
