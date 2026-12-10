# [FE-ROUTES] Khung route React và chuyển các màn đã có API

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Chuyển giao diện sang React / Lớn |
| Trạng thái | ⚠️ Xong code, còn điều kiện (suite Razor cũ lỗi từ trước) |
| Tiến độ | 100% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-04 12:45 / 2026-11-04 13:30 |
| Thời gian thực tế | khoảng 0,75 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu: SDS IV.5, SDS III.1.1, SRS G-01..G-04, M-01, M-03, A-02..A-08, MSG01..07
- [x] Code xong, build 0 lỗi: `vite build` 1169 module, 0 lỗi; `dotnet build` API 0 lỗi, 0 cảnh báo
- [x] Test tự động đạt: `tools/e2e/react.js` 41 mục đạt trong `run.ps1` (13:30)
- [x] Chạy với phụ thuộc thật: API thật + SQL LocalDB `WPSM_E2E_Test` + Chrome, tạo dự án và tài khoản khách thật
- [x] Có file giải thích: [fe-routes-react-client.md](../explain/fe-routes-react-client.md)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-04 12:45 | Người dùng chốt: chuyển sang React, dùng bảng URL theo nghĩa, trang chủ Manager `/manager/dashboard`, làm Bước A và Bước B | Bắt đầu |
| 2026-11-04 12:45–12:48 | Đọc wpsm-api.js, script trong các trang Razor, DTO API, SRS; cài package src/Client | Phát hiện C-09 và M-05 gọi hàm không còn trong JS (mất sau merge). Người dùng dừng để dặn cấu trúc |
| 2026-11-04 12:48–13:00 | Theo yêu cầu: `pages/<role>/<Trang>/index.jsx` + `components/`, Redux Toolkit, layout theo role, MUI. Viết paths, routes, store, layouts, Admin A-01..A-18, Manager M-01..M-06, M-13, trang giữ chỗ | Lệnh tạo trang giữ chỗ chạy sai thư mục (tạo ở gốc repo), đã chuyển vào `src/Client/src/pages` |
| 2026-11-04 13:00–13:06 | Người dùng báo import `@/` không load được (I-016) | Đổi 113 file sang import tương đối, gỡ alias khỏi Vite, thêm L-17 |
| 2026-11-04 13:06–13:10 | Viết M-05, C-01, C-02, C-03, C-09, C-10, C-11; `vite build` | 0 lỗi |
| 2026-11-04 13:10–13:14 | Viết `tools/e2e/react.js`, thêm build React vào `run.ps1`, cập nhật CLAUDE.md và `.claude/rules/frontend.md`; chạy e2e | Suite cũ lỗi 429: mọi suite đăng nhập từ một IP vượt giới hạn 5/phút. Thêm `Auth:SignInPermitLimit` (mặc định 5), `run.ps1` đặt 1000 |
| 2026-11-04 13:14–13:17 | Đọc kết quả e2e lần 1 | React: mọi bước trước M-03 đạt, M-03 không mở được dialog xác nhận (chưa rõ trường nào lỗi, đã thêm chẩn đoán). Suite cũ lỗi do giới hạn đăng nhập; SMTP lỗi có từ trước: `ProjectEndpoints` trả mật khẩu tạm khi đã cấu hình SMTP. Chạy lại e2e |
| 2026-11-04 13:17–13:28 | e2e lần 2: Admin đạt sau khi nâng giới hạn; React lỗi ở M-03. Dựng API debug trên `WPSM_E2E_Test`, chụp từng bước | M-03 chạy đúng khi làm từng bước; lỗi do test click lúc menu MUI chưa đóng. Sửa test (`chooseOption`). Test bắt lỗi thật I-017 ở ô tìm kiếm M-02, đã sửa. Suite React 41/41 đạt trên API debug |
| 2026-11-04 13:28–13:30 | Chạy lại toàn bộ `run.ps1` | `react client passed: true`; G-01 form, Admin, sweep màn hình đạt. 4 suite cũ lỗi có từ trước (integration, C-09, SMTP, M-05 Razor) |
| 2026-11-04 13:30–13:38 | Người dùng báo API không khởi động (I-018): seed vi phạm `UQ_Projects_Hall_Slot_Date` trên `WPSM_DB` | Seeder bỏ qua dự án mẫu khi ca sảnh đã bị dự án khác giữ; thêm bước test vào `run.ps1`; build API 0 lỗi; chạy lại e2e. Kết quả 13:41: bước I-018 PASS, React đạt; 4 suite cũ vẫn lỗi như trước |
| 2026-11-04 13:44 | Đăng nhập React trả 409: `WPSM_DB` thiếu bảng `RefreshTokens`. Người dùng đồng ý, chạy `Database/Updates/20261104_RefreshTokens.sql` trên `WPSM_DB` | exit 0; có đủ 9 cột, PK, UQ_RefreshTokens_Hash, IX_RefreshTokens_User |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Lưu access token | `localStorage` / bộ nhớ | Bộ nhớ (Redux) + refresh cookie HttpOnly theo SDS III.1.1; F5 thì gọi refresh |
| Dữ liệu dự án trong các tab | Mỗi trang tự tải / `ProjectLayout` tải một lần | `ProjectLayout` + `projectSlice`, các tab đọc từ store |
| Ảnh minh chứng với Bearer | Tải blob từng ảnh / signed URL | Signed URL `imageUrl` mà API đã trả sẵn |
| Import | Alias `@/` + jsconfig / tương đối | Tương đối theo yêu cầu người dùng (I-016) |
| Giới hạn đăng nhập làm hỏng e2e | Chờ 61 giây giữa suite / cấu hình được | Cấu hình `Auth:SignInPermitLimit`, mặc định giữ 5 |
| Biên nhận NRD (SRS bắt buộc, API chỉ khi chuyển khoản) | Theo SRS / theo API | Theo API, ghi lệch vào file explain |

## Vấn đề gặp phải
- [I-016](../issues/ISSUE_TRACKER.md): import `@/` không resolve trong VS Code.
- Lệnh `cd` thất bại làm tạo thư mục trang ở gốc repo; đã kiểm tra chỉ có file mới rồi chuyển đi.
- Giới hạn đăng nhập 5/phút (thay đổi backend chưa commit có từ trước) làm suite `integration` và `C-09` lỗi.
- [I-017](../issues/ISSUE_TRACKER.md): ô tìm kiếm M-02 mất ký tự khi gõ nhanh (bind thẳng vào query string).
- Suite Razor cũ lỗi vì selector không còn trong trang Razor sau merge (`#c02PendingNotice` ở C-02, `data-field="coupleName"` ở M-05); suite SMTP lỗi vì API trả mật khẩu tạm khi đã cấu hình SMTP. Có từ trước, ngoài phạm vi task, chưa sửa.

## Kết quả kiểm tra
- `vite build`: 0 lỗi, cảnh báo bundle 858 KB.
- `dotnet build src/API/API.csproj -o <tạm>`: 0 lỗi, 0 cảnh báo (bản trong `bin` bị khóa vì API của người dùng đang chạy, L-03).
- e2e `run.ps1` 13:30: React 41/41 đạt (route, chặn role, F5 giữ phiên, M-03 tạo dự án, M-05 lưu nháp, ép đổi mật khẩu, C-01/C-02/C-03/C-09). G-01 form, Admin, sweep màn hình đạt. Lỗi có từ trước: integration và M-05 Razor (selector không còn sau merge), C-09 (phụ thuộc integration), SMTP (API trả mật khẩu tạm khi đã cấu hình SMTP).
- Chưa test: chốt baseline qua React, A-05/A-07/A-08 lưu thật, A-17, A-18, C-04, tải biên nhận NRD và phụ lục.

## Việc còn lại
- Sửa các suite Razor cũ và lỗi SMTP (ngoài phạm vi task này).
- Màn chờ API: G-04, M-07..M-12, M-14..M-23, C-05..C-08, C-12..C-16; M-01 "Việc của tôi".
- Test thêm: chốt baseline qua React, A-05/A-07/A-08 lưu thật, A-17, A-18, C-04.
- Tách bundle theo role.
