# [REPORT5-TEST-1127] Report 5 – Tài liệu kiểm thử (Test Documentation)

| Mục | Nội dung |
|---|---|
| Phụ trách | Cả nhóm (Claude soạn) |
| Iteration / Độ khó | Cuối kỳ / Trung bình |
| Trạng thái | ⚠️ Xong vòng 1 và vòng 2, còn vòng 3 kiểm thử hệ thống và kiểm thử chấp nhận |
| Tiến độ | 70% |
| Ước lượng WBS | 2 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-11-27 15:25 / 2026-11-27 19:25 |
| Thời gian thực tế | khoảng 4 giờ (theo giờ ghi file log và file kết quả) |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: mẫu Report 5 của trường, Report 3 v6, Report 4 v4
- [x] Code xong, build 0 lỗi: thêm `tools/e2e/integration-api.js`
- [x] Test tự động đạt: 227/227 unit test, 30/30 integration test
- [ ] Chạy với phụ thuộc thật: đã chạy trên database tạm Supabase, nhưng kiểm thử hệ thống mới chạy 85 ca, còn 46 ca và 15 ca chấp nhận chưa chạy
- [x] Có file giải thích: phần I và II của Report 5 mô tả kế hoạch, dữ liệu và cách chạy

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 15:25 | Tạo database tạm `wpsm_verify`, chạy migration, chạy API Development ở cổng 5300 (Smtp, Cloudinary tắt) | API chạy với dữ liệu mẫu |
| 15:31 | `dotnet test` có TRX | 227/227 đạt |
| 15:35 | Viết và chạy `integration-api.js` | 30/30 đạt |
| 15:36–15:38 | Chạy `react.js`, `bug-reports.js`, `event-terms.js` (vòng 1) | 41/3/chặn; 19/3; 18/18 |
| 15:43 | Chạy lại `bug-reports.js` với thời gian chờ dài hơn (vòng 2) | 22/22 đạt; xóa database tạm, tắt API test |
| 15:48 | Tạo 2 file Excel: Unit Test và Test Report | Số liệu khớp log |
| 19:19 | Tạo file Word `WPSM_Report5_Test_Documentation.docx`, chép log vào `Test Logs` | Kiểm tra số trong Word khớp Excel |
| 20:50–20:54 | Report 5 theo Report 3 v8 | Dẫn chiếu Report 3 v8; thêm lỗi D-24 (API cho Admin ghi tất toán, xuất biên nhận, ghi chú giai đoạn; Major, đang mở); dựng lại Word `_v2` và 7 file Excel (24 lỗi, 7 đang mở) |
| 20:12–20:22 | Đối chiếu chéo Report 3 v7, Report 4 v4, Report 5 (mã UC, tên 41 UC, mã màn hình, GBR, MSG, JOB, BF, API, số phiên bản) | Report 3 – 4 khớp. Report 5 lệch: mã màn hình cũ của client (A-03, A-06, A-19, C-09) trong ca kiểm thử hệ thống và ghi nhận thăm dò, "MSG01 … MSG30" (Report 3 tới MSG28), còn ghi Report 3 v6. Đã sửa script, dựng lại 7 file Excel và Word `_v2` (bản cũ đang mở trong Word); thêm lỗi D-23 (màn hình Report 3, đã sửa ở v7), cập nhật ghi chú D-20 |
| 19:40–19:48 | Đọc 5 file mẫu Excel của trường (`Report 5/Template`), điền dữ liệu vào `Report 5/Excel` theo đúng mẫu | 5.1: 27 sheet module, 227 ca; 5.2: 2 feature (28 ca) + 10 ca bảo mật; 5.3: 6 workflow (85 đã chạy, 46 kế hoạch); 5.4: 8 bảo mật + 4 hiệu năng; 5.5: 15 kịch bản chấp nhận + 8 ghi nhận thăm dò |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| `run.ps1` còn dựng SQL Server | Viết lại `run.ps1` ngay | Chạy từng suite trên database tạm Supabase (L-26); viết lại để vòng 3, ghi lỗi D-06 |
| Không có file Excel mẫu của trường (lúc đầu) | Chờ mẫu | Tự đặt cột theo mục II.2 của mẫu PDF; khi có mẫu thì điền lại vào `Report 5/Excel` bằng script đọc chính file mẫu (giữ định dạng, logo) |
| ExcelJS bỏ mất biểu đồ khi ghi lại file mẫu Unit Test | Vẽ lại tay trong Excel | Chèn lại 2 biểu đồ tròn của mẫu vào file, đổi ô tham chiếu sang dòng tổng mới |
| Công thức mẫu Integration/System đếm Round 2, 3 cùng cột F | Giữ nguyên | Sửa thành cột F, I, L cho đúng từng vòng |
| Ca thất bại của vòng 1 | Ghi là lỗi phần mềm | Đã tìm nguyên nhân: kịch bản test cũ (D-04) và chờ quá ngắn với database ở xa (D-05), không phải lỗi phần mềm |

## Vấn đề gặp phải
Lỗi mới ghi trong sheet Defects (D-01 … D-06 đang mở). Không có lỗi do hiểu sai cần thêm bài học.

## Kết quả kiểm tra
- Unit test 227/227, integration test 30/30, kiểm thử hệ thống vòng 1: 85 ca, 78 đạt, 6 không đạt, 1 bị chặn; vòng 2: 22/22.
- Chưa chạy: 46 ca kiểm thử hệ thống đã lên kế hoạch, 15 ca kiểm thử chấp nhận.

## Việc còn lại
- Viết lại `run.ps1` và các suite còn dùng SQL Server cho PostgreSQL (D-06), cập nhật `react.js` (D-04).
- Vòng 3 (01–03/12) và kiểm thử chấp nhận (04–05/12), cập nhật lại 2 file Excel và Word.
- Sửa hoặc chấp nhận D-01 (JOB-05 chỉ xét sự kiện trong ngày), D-02, D-03.
