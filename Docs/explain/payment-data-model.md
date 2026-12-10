# [PAYMENT-DATA] Dữ liệu thanh toán: phiếu đề nghị thanh toán, giao dịch SePay, nhật ký, vấn đề thanh toán

**Trạng thái:** 🔄 Mới có phần dữ liệu (bảng, ràng buộc, mã chuyển khoản). Chưa có màn hình hay API dùng tới. Đã áp lên database chính 2026-12-03. · **Ngày:** 2026-12-03 · **Tài liệu:** ngoài SRS. Thiết kế đã bàn với người dùng ngày 2026-12-03 (luồng thanh toán mới: Super Admin, kế toán lập hợp đồng, phiếu cọc có QR SePay, ủy nhiệm quản lý, tất toán có duyệt).

## Chức năng này làm gì
Đây là nền dữ liệu cho luồng thu tiền thật. Màn hình và API sẽ làm ở các bước sau.
- **Phiếu đề nghị thanh toán** (`PaymentRequests`): mỗi sự kiện có phiếu cọc, sau đó là phiếu tất toán.
  - Trạng thái: Nháp → Đã tạo → (Chờ kế toán duyệt) → Đã thanh toán, hoặc Đã hủy.
  - Khi đã tạo, số tiền và tài khoản nhận bị khóa. Phiếu sai thì hủy rồi lập phiếu mới, không sửa.
- **Giao dịch ngân hàng** (`BankTransactions`): mỗi giao dịch SePay báo về được lưu nguyên văn trước khi khớp vào phiếu.
- **Nhật ký thanh toán** (`PaymentLogs`): ghi mọi bước, từ lúc tạo phiếu và tạo QR đến lúc SePay gửi webhook. Chỉ được ghi thêm.
- **Vấn đề thanh toán** (`PaymentIssues`): các sự cố cho kế toán xử lý, như tiền chưa khớp, thừa tiền, thu trùng, tiền về sau hạn, xác nhận tay chưa thấy tiền.
- **Chứng từ** (`PaymentEvidences`): ảnh chuyển khoản, phiếu thu tiền mặt, ảnh hợp đồng đã ký, chứng từ hoàn tiền.
- **Tài khoản nhận tiền** (`PaymentAccounts`): chỉ một tài khoản đang dùng; chỉ Super Admin sửa.

## Nội dung chuyển khoản (mã phiếu)
Theo cấu hình "Cấu trúc mã thanh toán" của SePay: tiền tố 2–5 chữ cái (mặc định `MSK`, lưu ở `SystemSettings.PaymentCodePrefix`), sau đó **đúng 14 ký tự** số và chữ.

```text
MSK  DC  00000123  K7PQ
 │    │     │        └─ 4 ký tự kiểm tra ngẫu nhiên (không có 0/O/1/I để khách khỏi gõ nhầm)
 │    │     └────────── 8 chữ số thứ tự, lấy từ sequence PaymentCodeSerial (không bao giờ trùng)
 │    └──────────────── DC = đặt cọc, TT = tất toán
 └───────────────────── tiền tố cấu hình trong SePay
```

- Phần kiểm tra ngẫu nhiên làm cho mã gõ sai **không khớp với phiếu nào**, thay vì khớp nhầm sang phiếu của người khác. Giao dịch đó vào danh sách "tiền chưa khớp".
- Ngân hàng hay thêm chữ, dấu chấm, dấu cách, đổi chữ thường (ví dụ `MBVCB.3321.mskdc 00000123 k7pq.CT tu...`). `PaymentCodePolicy.FindAll` đổi sang chữ hoa, bỏ mọi ký tự không phải chữ và số, rồi mới tìm mã.
- Một giao dịch có từ hai mã trở lên thì không tự khớp.

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/PaymentCodePolicy.cs` | Quy tắc | Tạo mã (`Create`, `NewCheck`), đọc mã từ nội dung chuyển khoản (`FindAll`), kiểm tra tiền tố |
| `src/Domain/Rules/PaymentStatuses.cs` | Hằng số | Mọi giá trị trạng thái và loại của các bảng thanh toán. Các ràng buộc CHECK sinh từ chính các danh sách này nên không lệch nhau |
| `src/Domain/Entities/Payments.cs` | Entity | 6 entity. `PaymentRequest` giữ bản sao tài khoản ngân hàng lúc tạo phiếu, nên Super Admin đổi tài khoản thì QR cũ vẫn đúng. `RowVersion` (cột hệ thống `xmin` của PostgreSQL) chặn hai người, hoặc một người và webhook, sửa cùng lúc |
| `src/Infrastructure/Persistence/WpsmDbContext.Payments.cs` | Ánh xạ EF | Ràng buộc và chỉ mục (xem bảng dưới) |
| `src/Infrastructure/Persistence/Migrations/20261202182727_PaymentRequestsAndLogs.cs` | Migration | Bảng, sequence, các trigger, bật RLS, cài đặt tiền tố `MSK` |

## Các chốt chặn trong database
Đây là tầng chặn cuối cùng: lỗi code cũng không ghi được dữ liệu sai.

| Chốt chặn | Chặn điều gì |
|---|---|
| `UQ_PaymentRequests_OpenPerKind` | Hai phiếu cọc (hoặc hai phiếu tất toán) đang mở cho cùng một sự kiện |
| `CK_PaymentRequests_Code`, `CK_PaymentRequests_CodeKind` | Mã sai cấu trúc; phiếu cọc mang mã TT, hoặc ngược lại |
| `CK_PaymentRequests_IssuedAccount` | Phiếu đã tạo mà không có bản sao tài khoản nhận |
| `CK_PaymentRequests_Paid` | Đánh dấu đã thanh toán khi thiếu cách trả, giờ trả, hoặc số đã nhận nhỏ hơn số phải trả (không trả nhiều lần) |
| `CK_PaymentRequests_Overpaid` | Thừa tiền mà không gắn cờ chờ hoàn |
| `CK_PaymentRequests_Cancelled` | Hủy phiếu mà không ghi lý do |
| `UQ_BankTransactions_Provider_Id` | Lưu trùng một giao dịch (SePay gửi lại webhook tới 8 lần với cùng một id) |
| `TR_BankTransactions_KeepOriginal` | Sửa dữ liệu gốc của giao dịch (số tiền, nội dung, tin gốc). Chỉ phần khớp được đổi; không bao giờ xóa |
| `TR_PaymentLogs_AppendOnly` | Sửa hoặc xóa nhật ký |
| `TR_PaymentRequests/Issues/Evidences_NoDelete` | Xóa phiếu, sự cố, chứng từ |
| `CK_PaymentIssues_Resolved` | Đóng sự cố mà không ghi cách xử lý (ít nhất 10 ký tự) |
| `UQ_PaymentAccounts_Active` | Hai tài khoản nhận tiền cùng đang dùng |

Bảng nhật ký **không có khóa ngoại**, để dòng nhật ký còn mãi kể cả khi bản ghi liên quan đổi, và không bao giờ chặn thao tác khác. Tên người làm được chép vào dòng nhật ký.

## Cách kiểm tra
- Unit `tests/Tests/PaymentCodeTests.cs` (15 ca):
  - cấu trúc mã và phân biệt cọc với tất toán;
  - tiền tố, số thứ tự, ký tự kiểm tra sai thì bị từ chối;
  - ký tự kiểm tra không có ký tự dễ nhầm;
  - tìm được mã trong nội dung bị ngân hàng làm biến dạng;
  - nội dung không có mã thì không khớp gì;
  - hai mã trong một giao dịch.
- Toàn bộ unit test: 278/278.
- Trên database tạm `wpsm_verify` (PostgreSQL thật): migration lên và xuống đều chạy, 34 kiểm tra ràng buộc và trigger đều đạt, rồi đã xóa database. Script nằm trong scratchpad của phiên (`paycheck`).

## Hạn chế và việc còn lại
- Chưa có màn hình, API, webhook hay job nào dùng các bảng này.
- Id giao dịch của API đối soát SePay (`/v2/transactions`) là UUID, khác id số trong webhook. Đã chừa cột `ProviderAlternateId`; cần kiểm tra khi có tài khoản SePay thật.
- Khi chạy sau ngrok, địa chỉ IP ghi vào nhật ký phải lấy từ header `X-Forwarded-For`, và chỉ tin header đó khi request đến từ máy local. Việc này làm ở bước webhook.
