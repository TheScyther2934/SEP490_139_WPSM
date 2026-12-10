# [SDS-GAPS] Hoàn thiện các chức năng còn thiếu theo Report 4 (SDS)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Hoàn thiện theo SDS / Rất lớn |
| Trạng thái | ⚠️ Xong code và test; còn 4 suite Razor cũ lỗi từ trước |
| Tiến độ | 100% |
| Ước lượng WBS | Không có trong WBS (gộp nhiều UC) |
| Bắt đầu / Kết thúc | 2026-11-05 16:46 / 2026-11-05 17:51 |
| Thời gian thực tế | khoảng 1,2 giờ |
| Git | Chưa commit |

## Tiến độ theo mốc
Mỗi mốc 20%. Chỉ đánh dấu khi có bằng chứng.
- [x] Đối chiếu tài liệu: Report 4 (SDS) mục II, III, IV; SRS UC-03, UC-07..UC-16, UC-21..UC-40, GBR-02..GBR-10, MSG06..MSG27
- [x] Code xong, build 0 lỗi: `dotnet build` API 0 lỗi 0 cảnh báo; `vite build` 0 lỗi
- [x] Test tự động đạt: `tools/e2e/operations.js` 96 mục đạt trong `run.ps1`; `react.js` 41/41; Admin đạt
- [x] Chạy với phụ thuộc thật: API + SQL LocalDB `WPSM_E2E_Test` + Chrome + Hangfire thật (JOB-05), QuestPDF sinh PDF thật
- [x] Có file giải thích: [sds-gaps.md](../explain/sds-gaps.md)

## Phạm vi (đối chiếu Report 4 với code ngày 2026-11-05)
| Nhóm | Use case / màn | Trước task |
|---|---|---|
| Thông báo | UC-03, G-04 | Chỉ có trang giữ chỗ |
| Lộ trình Manager | UC-21, M-01 "Việc của tôi", M-06 đánh dấu xong | Chỉ đọc |
| Change Request | UC-07..UC-11, UC-22..UC-24, C-05..C-08, M-07..M-09 | Chưa có API |
| Lịch tài nguyên | UC-25, UC-26, M-21, M-22 | Chưa có API |
| BEO | UC-27..UC-29, M-10..M-12 | Chưa có API |
| Ngày cưới | UC-30..UC-32, M-16, M-17, M-23 | Chưa có API |
| Thanh toán | UC-33, UC-34, M-14, M-15 | Chỉ đọc |
| Đánh giá, khiếu nại | UC-14..UC-16, UC-35, UC-36, C-12..C-16, M-18..M-20 | Chưa có API |
| Admin | UC-37 sửa/tắt, UC-38 lịch sử, UC-40 bảng phạt theo khoảng | Chỉ thêm, một mốc phạt |
| Job | JOB-01..JOB-06 | Chỉ có JOB-07 |

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-05 16:46 | Người dùng yêu cầu làm mọi chức năng còn thiếu theo Report 4 | Bắt đầu; đối chiếu SDS, SRS, schema, code |
| 2026-11-05 16:46–17:05 | Đọc SRS (UC, field table, GBR, MSG), schema, entity, endpoint | Schema đã đủ bảng trừ `SettlementReceipts`, `AuditLogs`; thêm QuestPDF (SDS I.1) |
| 2026-11-05 17:05–17:12 | Backend: 9 repository, `OperationsEndpoints.cs`, QuestPDF, JOB-01..06, `FileService.StoreAsync` | Build lỗi `long`→`int` ở FileService và trùng tên `ProofPhotoView`; đã sửa, build 0 lỗi |
| 2026-11-05 17:12–17:16 | React: thay toàn bộ trang giữ chỗ (G-04, M-07..M-12, M-14..M-23, C-05..C-08, C-11..C-16), mở rộng M-01, M-06, A-02, A-04, A-08 | `vite build` 0 lỗi |
| 2026-11-05 17:16–17:21 | Viết `tools/e2e/operations.js`, thêm vào `run.ps1`, sửa phép thử C-07 trong `react.js`; chạy `run.ps1` | Lần 1: React 41/41 đạt; operations crash trước phép thử UI đầu (selector theo nhãn MUI không khớp); Admin "A-18 reject keeps allocation" lỗi do hành vi mới đúng UC-47 (từ chối thì giải phóng) |
| 2026-11-05 19:56–20:02 | Người dùng yêu cầu test lại. Thêm `tests/Tests/OperationsJobsTests.cs` (JOB-01..06 gọi trực tiếp, mỗi job chạy 2 lần để kiểm tra không lặp; PDF tiếng Việt) | xUnit 34/34 đạt; mở PDF mẫu: dấu tiếng Việt hiển thị đúng; chạy lại `run.ps1` |
| 2026-11-05 17:21–17:46 | Sửa test: gắn `id` cho các select, gộp SQL một dòng cho `sqlcmd -Q`, cột nhập nhằng, toast fixed đè nút (L-14), `moveEvent` chọn ca trống ở sảnh khác; đổi kỳ vọng A-18 sang Released | operations 96/96 đạt trên API test riêng; chạy lại toàn bộ `run.ps1` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Biên nhận quyết toán (SDS có bảng `SettlementReceipts`) | Thêm bảng vào `WPSM_DB` / lưu là StoredFile | StoredFile Purpose `SettlementReceipt`: không đổi schema khi chưa được người dùng đồng ý |
| PDF phụ lục (SDS: Hangfire job) | Job nền / render sau commit | Render sau commit, lỗi thì render lại khi đọc: ít phụ thuộc job server, kết quả như nhau |
| Dòng phân bổ chờ ngoại lệ (CHECK không có `PendingException`) | Đổi CHECK / lọc theo ExceptionRequests | Lọc trong truy vấn xung đột, không đổi schema |
| Thay đổi đặc tả sau chốt | Sửa dòng / thêm phiên bản | Thêm phiên bản mới; trigger GBR-01 chặn sửa bản 1 |
| Ảnh minh chứng mới | Lưu đường dẫn / đổi các endpoint ảnh sang FileId | Qua FileService rồi lưu đường dẫn local: endpoint ảnh cũ dùng tiếp |

## Vấn đề gặp phải
- Máy không có Python; sửa file bằng perl/Edit. Heredoc trong Bash lỗi với dấu nháy, chuyển sang công cụ Write.
- Tên `ProofPhotoView` đã dùng cho A-13; đổi record mới thành `ProjectPhotoView`.

## Kết quả kiểm tra
- `dotnet build` API: 0 lỗi, 0 cảnh báo. `vite build`: 0 lỗi.
- `run.ps1` lúc 2026-11-05 17:51: G-01 form, Admin, quét màn hình (0 lỗi), React 41/41, Report 4 operations (96 mục), seeder I-018 đều đạt. 4 suite lỗi có từ trước: integration, C-09, M-05 Razor (selector không còn sau merge), SMTP (API trả mật khẩu tạm khi đã cấu hình SMTP).
- `run.ps1` lúc 2026-11-05 20:02: kết quả giống lần 17:51 (operations, React, Admin, quét màn hình 0 lỗi, seeder đạt; vẫn 4 suite Razor cũ lỗi từ trước).
- 2026-11-05 20:02: `dotnet test` 34/34 (thêm 7 test: JOB-01..06 trên EF InMemory, PDF tiếng Việt). Đã mở PDF mẫu, dấu tiếng Việt đúng.
- Giới hạn: test job dùng EF InMemory, chưa chạy job qua lịch Hangfire thật (trừ JOB-05).

## Việc còn lại
- Bảng `AuditLogs`, `SettlementReceipts` theo SDS cần đổi schema `WPSM_DB`: chờ người dùng quyết định.
- Sửa 4 suite Razor cũ hoặc bỏ cùng `WPSM.Web`.
- Chưa commit.
