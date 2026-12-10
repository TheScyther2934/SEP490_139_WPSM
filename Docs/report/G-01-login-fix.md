# [G-01] Sửa lỗi đăng nhập qua form sau merge

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Sửa lỗi |
| Trạng thái | ⚠️ Xong code, còn điều kiện |
| Tiến độ | 80% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | Không đo giờ bắt đầu / 2026-11-02 12:44 |
| Thời gian thực tế | Chưa đo |
| Git | Chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: chỉ đối chiếu với bản `8902abe` và `0ac0192^2`, không đổi nghiệp vụ
- [x] Code xong, build 0 lỗi
- [ ] Test tự động đạt: `G-01` và quét màn hình đạt, còn 4 bộ test lỗi
- [x] Chạy với phụ thuộc thật: Chrome, API và SQL Server trên `WPSM_E2E_Test`
- [x] Có file giải thích: [g01-login-form.md](../explain/g01-login-form.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-02 | Thêm `tools/e2e/login.js`, chạy trước khi sửa | Tái hiện: form không đăng nhập được, 17/17 màn hình lỗi JS |
| 2026-11-02 | Sửa `wpsm-api.js` theo cấu trúc `8902abe` | `node --check` đạt |
| 2026-11-02 12:44 | Chạy lại `tools/e2e/run.ps1` | `G-01` đạt, quét màn hình 0 lỗi, 4 bộ khác lỗi |
| 2026-11-02 12:51 | Sao lưu rồi chạy script tài khoản trên `WPSM_DB`, đăng nhập bằng form trên Chrome | Admin, Manager, Customer đều vào đúng trang, không có lỗi JS |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| `wpsm-api.js` không biên dịch | Chỉ sửa dòng 1095 / bỏ toàn bộ phần merge thừa | Bỏ phần thừa: `displayValues` không được dùng, liên kết `/M04`, `/M05` đã có code xử lý |
| `run.ps1` dùng tên project cũ | Viết script riêng / sửa tên | Sửa tên `API`, `Web` vì đây là bộ test bắt buộc |

## Vấn đề gặp phải
I-013.

## Kết quả kiểm tra
Chạy `tools/e2e/run.ps1` với `Hangfire__Enabled=false` vì Hangfire làm API sập khi khởi động. JOB-07 vì vậy chưa được kiểm tra.

- Đạt: `G-01`, quét màn hình.
- Lỗi: `integration`, `C-09`, `M-05` thiếu phần tử giao diện có ở `0ac0192^2` (`#c02PendingNotice`, `c02AddendumCount`, `coupleName`).
- Lỗi: `smtp.js` trả `temporaryPassword` khác null, chưa tìm nguyên nhân.

## Việc còn lại
- Khôi phục giao diện `C-02` và `M-05` bị mất khi merge.
- Sửa Hangfire ở `src/API/Program.cs:121`.
- Tìm nguyên nhân lỗi `smtp.js`.
- Đăng nhập sai đang hiện `API trả về 401` thay vì thông báo thân thiện.
- Cập nhật tên `.csproj` trong `CLAUDE.md`.
