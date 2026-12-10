# Tài liệu thiết kế

Claude không đọc tốt `.docx`, nên hai báo cáo được xuất ra văn bản để Grep được.

| File | Nguồn | Nội dung |
|---|---|---|
| `SRS.txt` | WPSM_Report3_Software Requirement Specification.docx (29/10/2026) | Use case, field table màn hình, GBR, MSG, API, job |
| `SDS.txt` | WPSM – Report 4 – Software Design Specification (4).docx (29/10/2026) | Kiến trúc, bảng dữ liệu, class, API, job, thuật toán |

Tra cứu bằng mã (`M-05`, `UC-20`, `GBR-01`, `MSG06`, `JOB-07`). Khi nhóm đổi báo cáo, cần xuất lại hai file này.

## Thay đổi đã chốt nhưng chưa vào báo cáo
Hai file `.txt` là bản xuất nên không sửa tay. Nghiệp vụ mới được ghi trong file explain, kèm đoạn tiếng Anh để dán vào docx:

| Ngày | Nội dung | Đoạn đề xuất |
|---|---|---|
| 2026-12-03 | Kế toán lập hợp đồng và phiếu cọc thay Quản lý (UC-03, M-03) | [deposit-flow.md](../explain/deposit-flow.md) |
| 2026-12-04 | Ba cách đặt cọc, chính sách số ngày giữ sảnh chờ chuyển khoản (UC-03, UC-39/A-07) | [deposit-options.md](../explain/deposit-options.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4) |
| 2026-12-08 | Vai trò Kế toán (4.1 Actors, GBR-12); tất toán do Quản lý báo xong và Kế toán duyệt (UC-33, UC-34, bỏ JOB-06); nhận sự kiện trong 24 giờ và bàn giao, khách xác nhận điều chỉnh giai đoạn 2, vấn đề thanh toán, đối soát SePay (UC-46…UC-49, JOB-10…JOB-12) | [roles-and-settlement.md](../explain/roles-and-settlement.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4) |

Chưa có trong repo: sơ đồ `WPSM_SDS_Diagrams (5).drawio` và mockup `WPSM_Screens.drawio.html`. Giao diện hiện tại lấy từ các file `.cshtml`, nên chúng vẫn là nguồn chính khi sửa màn hình đã có.
