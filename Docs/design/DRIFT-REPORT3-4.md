# Kiểm kê độ lệch giữa SRS.txt/SDS.txt (29/10/2026) và hệ thống thật (13/12/2026)

Giai đoạn 0 của task [REPORT3-4-REFRESH](../report/REPORT3-4-REFRESH.md). File này là bảng theo dõi, dùng để
giới hạn đúng việc cần sửa ở Giai đoạn 1 (Report 4/SDS) và Giai đoạn 2 (Report 3/SRS), không phải tài liệu giao
được. Cập nhật tiếp khi làm từng giai đoạn — đánh dấu "Đã đối chiếu kỹ" cho mục nào đã thật sự đọc hết và sửa.

## 1. Mã đã dùng trong SRS.txt (gốc, 29/10/2026)
- **UC-01 .. UC-47** (47 use case, xem danh sách đủ bằng `grep "^UC-\d+$" -A1 docs/design/SRS.txt`).
- **GBR-01 .. GBR-15** (15 luật nghiệp vụ chung).
- **MSG01 .. MSG27** (27 thông báo).
- **JOB-01 .. JOB-07** (7 job nền) — còn trống JOB-08, JOB-09.
- Mã màn hình trong field table: `G-01, G-04` (G-02/G-03 có nhưng không có heading riêng), `M-01..M-09, M-23`
  (xác nhận còn M-10..M-22 ở nơi khác chưa grep hết), `C-01, C-02, C-05, C-06, C-09, C-10, C-11`.
- Mã màn hình trong `WPSM_Report3_Screens.drawio` (43 trang, không có ảnh thật — chỉ mockup vẽ tay): `G-01..G-04`,
  `C-01, C-02, C-04..C-10`, `M-01..M-17`, `A-01..A-05, A-09..A-16`. **Không có C-03**, **không có M-18..M-22**
  (Complaints, Resource Calendar/Conflict của Manager — SRS.txt đã có UC/field table cho các màn này nhưng chưa
  từng vẽ mockup), **không có A-06..A-08, A-17, A-18** (Policies, Complaints/Exceptions Admin).

## 2. Lệch đã xác nhận chắc, cần sửa

### 2.1 Vai trò (Actors)
Super Admin không còn là vai trò riêng; thêm **Accountant**. Đề xuất đã viết sẵn, dùng trực tiếp:
[roles-and-settlement.md § Đề xuất sửa SRS/SDS](../explain/roles-and-settlement.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4).

### 2.2 Trùng số UC — PHẢI đổi số trước khi dán vào docx
`roles-and-settlement.md` tự ghi chú: *"Mã UC/JOB mới (UC-46…UC-49, JOB-10…JOB-12) là đề xuất, nhóm đổi số nếu
docx đã dùng."* — và **đã dùng thật**: UC-46 = "Resolve Escalated Complaints" (Admin), UC-47 = "Approve Special
Exceptions" (Admin) trong SRS gốc, hai UC này vẫn còn hiệu lực (route `/admin/complaints`, `/admin/exception-requests`
còn chạy). Đề xuất đổi số (chưa code nào dùng số UC, có thể đổi tự do):
| Số đề xuất cũ (collision) | Tên | Số mới đề xuất |
|---|---|---|
| UC-46 Accept Event Assignment (Manager) | | **UC-48** |
| UC-47 Confirm Stage-2 Adjustment (Customer) | | **UC-49** |
| UC-48 Handle Payment Issue (Accountant) | | **UC-50** |
| UC-49 Reconcile SePay Transactions (Accountant) | | **UC-51** |

**JOB-10/11/12 KHÔNG cần đổi số — đã code đúng y số đề xuất.** Xem `src/API/Program.cs` dòng ~475-511 (đã đọc
kỹ, không phải đoán): `job-10-payment-issue-reminders`, `job-11-manager-assignments`, `job-12-sepay-reconcile`
đã đăng ký thật với Hangfire bằng đúng số 10/11/12; **`job-06-final-settlement` đã bị gỡ thật**
(`recurringJobs.RemoveIfExists("job-06-final-settlement")`, kèm comment "Settlement invoices are no longer
issued by date: the Manager reports the event operated, the Accountant approves.") — đề xuất "bỏ JOB-06" trong
`roles-and-settlement.md` **đã triển khai xong, không còn là đề xuất**. JOB-08 và JOB-09 cũng đã có chủ, nhưng là
2 job khác, ngoài SRS, không liên quan đề xuất trên: **JOB-08** = `FileCleanupJob` (dọn file không ai còn tham
chiếu, Chủ nhật 03:00), **JOB-09** = `ExpireDepositRequestsJob` (hết hạn giữ sảnh 3 ngày chưa chuyển khoản, mỗi
15 phút). Giai đoạn 2 chỉ cần thêm cả 2 job này (ngoài SRS, như `Suppliers`/`ServicePackages`) và JOB-10/11/12
vào bảng JOB của SRS — không cần quyết định số.

### 2.3 Màn hình — đối chiếu `paths.js` (đã tự ghi mã SRS trong comment) với mockup cũ
`src/Client/src/routes/paths.js` đã tự chú thích đúng/sai lệch mã màn hình ngay trong code:
- Còn khớp: G-01..G-04, C-01, C-10, C-11..C-16, M-01..M-23 (Manager đã có đủ M-01..M-23, kể cả M-18..M-23 SRS.txt
  đã tả nhưng mockup `Screens.drawio` chưa vẽ), A-01, A-02/03 (catalog), A-04/05 (price frames), A-06..A-08
  (policies), A-09/10/11 (reports), A-14 (photo), A-15..A-18 (overdue/complaints/exceptions, SRS.txt đã tả nhưng
  mockup chưa vẽ).
- **Mới, ngoài SRS, đã tự ghi "outside the SRS" trong comment** (không có mã UC nào bọc, cần Giai đoạn 2 đặt mã
  mới nếu muốn đưa vào SRS chính thức, hoặc giữ nguyên "ngoài SRS" như `SUPPLIER-PAYMENT.md` đã làm): A-19
  (account management), A-20 (halls), A-21 (packages/combo), A-22 (service categories), coordination-task-rules,
  audit-logs, sepay-connection, và toàn bộ cụm `office()` mới (contracts trước đặt cọc, settlements, assignments,
  payment-issues, payment-account, payment-logs, suppliers, resources, supplier-payments).
- **Toàn bộ khu `/accountant/*`**: dùng lại đúng `office()` như Admin (reports/projects/contracts/settlements/...)
  — chưa có mã UC/screen-flow riêng cho Kế toán trong SRS lẫn trong `WPSM_Report3_Diagrams.drawio` (trang
  "UC Admin"/"Screen Flow Admin" không có bản tương ứng cho Accountant).
- Customer: `contracts` (hợp đồng chờ đặt cọc tại nhà) và `event` (dịch vụ đã đặt, giai đoạn, phụ lục xác nhận)
  là 2 trang mới chưa có mã, thay cho cụm mã cũ C-02/C-04..C-09 (cần xem lại Giai đoạn 2: các UC cũ đó có còn
  đúng hay đã gộp vào 2 trang mới này).

### 2.4 Bảng dữ liệu — entity thật trong `src/Domain/Entities/` chưa có trong ERD/Database Diagram cũ
Danh sách entity mới hoàn toàn (không có trong ERD "11. ERD" của `WPSM_Report3_Diagrams.drawio` cũ và không có
trong `Figure 3 - Database Diagram.drawio` cũ — **đã thêm vào Database Diagram ở Giai đoạn 1**, 13/12):
`ContractDraft`, `CoordinationTaskRule`, `EventTerms` (đã có từ trước), `ManagerAssignment`, `ServiceAdjustment`,
`ServiceCategory`, `ServicePackage` + `ServicePackageItem`, `Supplier` + `SupplierPayment`. Trong `Payments.cs`
(1 file nhiều class, **đã thêm**): `PaymentAccount`, `PaymentRequest`, `BankTransaction`, `PaymentLog`,
`PaymentIssue`, `PaymentEvidence`.

**Phát hiện quan trọng khi vẽ (đừng lặp lại nhầm lẫn này):** `PaymentRequest`/`BankTransaction`/... (bảng mới,
từ `payment-data-model.md`, 02-03/12) **không thay thế** bảng `Payment` (số ít, bảng `Payments`) và
`SettlementInvoice`/`SettlementInvoiceLine` cũ — cả hai bộ bảng **cùng tồn tại thật trong code đang chạy**, vai
trò khác nhau: `PaymentRequest` là luồng yêu cầu/duyệt/khớp SePay (mã MSKDC/MSKTT, `SettlementRequestUseCases.cs`,
`PaymentIssueEndpoints.cs`, `AssignmentEndpoints.cs` — đã có endpoint thật); `Payment`/`SettlementInvoice` là sổ
cái đã tất toán cuối cùng mà báo cáo doanh thu (`AdminRepository.GetNetRevenueAsync`) và biên nhận PDF đọc
(`SettlementCompletion.CompleteAsync` ghi vào cả hai: tạo `PaymentRequest` xong thì gọi `Payment.NewSettlement`
+ `RecordSettlement`). Không có FK thật nối 2 bộ bảng (chỉ nối gián tiếp qua `ProjectId`). Lần đầu vẽ tôi đã xóa
nhầm `Payments`/`SettlementInvoices`/`SettlementInvoiceLines` vì tưởng bị thay thế — đã khôi phục lại.

**Hệ quả cho Giai đoạn 2 (SRS):** đọc kỹ `src/API/Program.cs` xác nhận cả đề xuất UC-33 mới (Kế toán duyệt tất
toán qua `PaymentRequest`, mã MSKTT) **và** việc bỏ JOB-06 trong `roles-and-settlement.md` (08/12) **đều đã
code thật, không còn là đề xuất** — `recurringJobs.RemoveIfExists("job-06-final-settlement")` gỡ hẳn job cũ.
`Payment`/`SettlementInvoice` (bảng cũ) không "chết": sau khi `PaymentRequest` được duyệt/khớp tiền,
`SettlementCompletion.CompleteAsync` tự ghi tiếp vào `Payment.NewSettlement`/`RecordSettlement` và
`SettlementInvoice` làm sổ cái cuối + biên nhận PDF — đây là bước trong của cùng một luồng mới, không phải tàn
dư. Giai đoạn 2 viết UC-33/34 theo đúng nội dung đã có sẵn trong `roles-and-settlement.md`, coi là hiện trạng
thật, không cần hỏi lại người dùng.

### 2.5 Kiến trúc / hạ tầng (ảnh hưởng toàn bộ SDS, không theo UC)
SQL Server → **PostgreSQL/Supabase**; `WPSM.Web` Razor → **React** (`src/Client`); tổ chức code theo
**Clean Architecture** (`Domain/Entities` + `Domain/Rules`, `Application/UseCases/<khu vực>`,
`Infrastructure/Persistence/Repositories`) thay cho cấu trúc cũ. Nguồn: [clean-architecture.md](../explain/clean-architecture.md),
[api-endpoints-structure.md](../explain/api-endpoints-structure.md), [fe-routes-react-client.md](../explain/fe-routes-react-client.md).
Đây là phần phải vẽ lại ở Giai đoạn 1 (Software Architecture + Package Diagram), ảnh hưởng mọi class/sequence
diagram theo UC vì tên layer/namespace đổi hết.

### 2.6 Lệch số UC trong `Report 4/Diagram/Class Diagram|Sequence Diagram` — phát hiện mới 13/12, có từ TRƯỚC tháng 12
Phát hiện khi làm UC-33/34 (Settlement): file cũ `UC-29 - Record Settlement and Issue Receipt.drawio` nhưng
`SDS.txt` tự ghi **"4.33 UC-33 Record Payments and Final Settlement"** — tức diagram và chính văn bản SDS.txt
(cùng bộ Report 4) đã không khớp số UC với nhau từ trước, không phải do thay đổi tháng 12. Kiểm tra toàn bộ gần
40 file trong 2 thư mục (Class Diagram và Sequence Diagram, luôn đi cặp) thì thấy **hầu hết** số UC trong tên
file + `<diagram name>` lệch so với `SRS.txt`/`SDS.txt` hiện tại — có file lệch +4, có file lệch +5/+6, không
đều, và một số không khớp bất kỳ UC nào trong 47 UC hiện có.

Cách xác định số đúng: dùng bảng "mã màn hình (M-xx/A-xx/C-xx/G-xx) → Use cases: UC-xx" lấy trực tiếp từ
`SRS.txt` Part III (mỗi màn hình có dòng "Use cases: ..." ngay sau tiêu đề, ví dụ dòng 1891 "2.4 Specification
Editor and Freeze Baseline (M-05)" → "Use cases: UC-20" — khớp đúng ví dụ M-05/UC-20 đã có trong
`design-first.md`), cộng với so khớp tiêu đề/nội dung thật khi không trích được mã màn hình đủ tin cậy (vài file
cũ còn ghi nhầm cả mã màn hình, không chỉ nhầm số UC, nên so khớp qua mã màn hình không phải lúc nào cũng chắc —
xem cột "Độ tin cậy" dưới).

**Đã đổi tên + sửa `<diagram name>` cho cả 37 cặp file (74 file) theo bảng sau** (nội dung bên trong mỗi file —
class/sequence thật — giữ nguyên, chỉ sửa nhãn số UC ở tên file và dòng tiêu đề; **chưa rà lại chữ "UC-xx" nằm
rải rác trong nội dung từng file**, nếu có, để lần sau):

| File cũ (số sai) | File mới (số đúng) | Độ tin cậy | Ghi chú |
|---|---|---|---|
| UC-04 Manage Signed-in Devices | *Manage Signed-in Devices (ngoài SRS)* | Cao | Không có route/mã màn hình nào trong `paths.js`; tính năng có thật trong code (`AuthEndpoints.cs`) nhưng ngoài SRS |
| UC-19 Manage Co-managers | *Manage Co-managers (ngoài SRS)* | Cao | Tương tự — có thật (`AssignmentEndpoints.cs`...) nhưng không có mã UC/màn hình riêng |
| UC-40 Manage Accounts | *Manage Accounts (ngoài SRS, A-19)* | Cao | `paths.js` tự ghi "A-19 (outside the SRS: account management)" |
| UC-41 View Audit Log | *View Audit Log (ngoài SRS)* | Cao | `paths.js` tự ghi "Audit log (outside the SRS: who changed what)" |
| UC-07 Confirm Addon Contract | UC-09 Confirm Addon Contract | Trung bình | UC-09 "Review Cost Impact and Approve/Reject CR" (Customer) — AddonContract là tên code của CR |
| UC-20 Manage Addon Contracts | UC-22 Manage Addon Contracts | Trung bình | UC-22 "Create/Negotiate CR Ticket" (Manager) |
| UC-01/02/03 (Login/Change Password/Notifications) | giữ nguyên | Cao | Khớp đúng 100% với UC-01/02/03 hiện tại |
| UC-06 View Booked Services | UC-04 View Booked Services | Trung bình | UC-04 "View Contract Baseline and Detailed Specification" |
| UC-16 Adjust Booked Services | UC-08 Adjust Booked Services | Trung bình | UC-08 "Select Item and Requested Change" |
| UC-32 Manage Service Catalog | UC-37 Manage Service Catalog | Cao | Gần khớp tên "Manage Master Service Catalog" |
| UC-33 Configure Price Frames | UC-38 Configure Price Frames | Cao | Khớp tên "Configure PriceFrames" |
| UC-34 Configure Event Policy | UC-39-40 Configure Event Policy | Trung bình | Gộp UC-39 (NRD ratio) + UC-40 (CR penalty policy) |
| UC-22 Freeze or Re-approve Coordination Sheet | UC-27-29 Freeze or Re-approve Coordination Sheet | Cao | Gộp UC-27 (Approve & Freeze BEO T-7) + UC-29 (Re-approve Stale BEO) — BEO = Coordination Sheet |
| UC-23 Export Department Sheets | UC-28 Export Department Sheets | Cao | Khớp tên "Generate Department PDFs" |
| UC-09 View Proof Photos | UC-13 View Proof Photos | Cao | Khớp "View Live Proof-of-Execution Photos" (Customer) |
| UC-24 Manage Coordination Tasks | UC-30 Manage Coordination Tasks | Trung bình | UC-30 "Run Event-Day Operations" |
| UC-25 Complete Task with Proof | UC-31 Complete Task with Proof | Cao | Khớp "Upload 1–3 Proof Photos" |
| UC-13 Sign Event and Record Deposit | UC-17-18 Sign Event and Record Deposit | Cao | Gộp UC-17 (Initialize Contract Baseline) + UC-18 (Attach NRD Receipt) |
| UC-14 Send Customer Credentials | UC-19 Send Customer Credentials | Cao | Khớp tên 100% |
| UC-18 Cancel Event | *Cancel Event (chưa xác nhận UC)* | **Thấp — cần xác nhận** | Không có UC nào trong 47 UC hiện tại tên "Cancel Event"; có thể chỉ còn là GBR/MSG, không phải UC riêng |
| UC-05 View Event Overview and Stages | UC-21 View Event Overview and Stages *(tạm)* | **Thấp — cần xác nhận** | Tạm gán UC-21 "Manage Master Roadmap Tasks" (Manager), chưa chắc đúng góc nhìn |
| UC-17 Record Stage Note | *Record Stage Note (ngoài SRS, tạm)* | **Thấp — cần xác nhận** | Không thấy UC tương ứng, có thể là tính năng ngoài SRS |
| UC-31 View Manager Dashboard | UC-21 View Manager Dashboard | Trung bình | M-01 Manager Dashboard dẫn tới UC-21, UC-32 (SRS cho 1 màn nhiều UC là bình thường) |
| UC-35 View Executive Dashboard | UC-41 View Executive Dashboard | Cao | Khớp tên 100% |
| UC-36 View Reports | UC-42-43 View Reports | Trung bình | Gộp UC-42 (Hall Utilization/Net Revenue) + UC-43 (CR Statistics) |
| UC-37 Oversee Events | UC-44-45 Oversee Events *(tạm)* | **Thấp — cần xác nhận** | Tạm gán UC-44 (Live Proof-Photo Feed) + UC-45 (Overdue Operational Alerts), chưa chắc đúng |
| UC-26 Receive Overdue Alert | UC-32 Receive Overdue Alert | Cao | Khớp tên 100% |
| UC-08 Track Payments | UC-12 Track Payments | Cao | Khớp "Track Payment Milestones and Balance" |
| UC-15 Record Deposit Bank Receipt | UC-18 Record Deposit Bank Receipt | Cao | Khớp "Attach NRD Receipt" |
| UC-29 Record Settlement and Issue Receipt | **UC-33-34** Record Payments and Final Settlement, Issue Settlement Receipt | Cao | Đã làm xong ở Giai đoạn 1 (nội dung vẽ lại hoàn toàn theo code tháng 12, không chỉ đổi số) |
| UC-10/11/12 (Ratings/Complaint/Complaint Status) | UC-14/15/16 | Cao | Khớp tên gần như 100% |
| UC-30 Handle Customer Complaint | UC-35 Handle Customer Complaint | Cao | Khớp tên 100% |
| UC-38 Resolve Escalated Complaint | UC-46 Resolve Escalated Complaint | Cao | Khớp tên 100% |
| UC-27 Manage Resource Calendar | UC-25 Manage Resource Calendar | Cao | Khớp tên 100% |
| UC-28 Request Resource Exception | *Request Resource Exception (chưa xác nhận UC)* | **Thấp — cần xác nhận** | Không thấy UC riêng cho phía Manager "xin" exception, chỉ có UC-47 (Admin quyết) |
| UC-39 Decide Exception Request | UC-47 Decide Exception Request | Cao | Khớp "Approve Special Exceptions" |
| UC-21 Upload Supplier Evidence | *Upload Supplier Evidence (ngoài SRS)* | Cao | Supplier là khái niệm thêm sau, không có trong 47 UC gốc |

**5 file đánh dấu "Thấp — cần xác nhận"** (Cancel Event, View Event Overview and Stages, Record Stage Note,
Oversee Events, Request Resource Exception): tôi tạm gán hoặc để ngoài SRS theo suy luận tốt nhất, **chưa đọc
lại toàn bộ nội dung từng file để xác nhận chắc** — nếu Giai đoạn 2 (SRS) cần dùng tới UC nào trong 5 file này,
phải đọc kỹ nội dung file + đối chiếu `SRS.txt` lần nữa trước khi dùng số đã tạm gán.

## 3. Danh sách explain chưa đối chiếu kỹ (đọc đầy đủ khi tới đúng giai đoạn, không đọc trước 2 lần)
Các file sau có mtime sau 29/10/2026 nhưng **chưa có đoạn "đề xuất sửa SRS/SDS" sẵn** (chỉ 2 file
[deposit-options.md](../explain/deposit-options.md) và [roles-and-settlement.md](../explain/roles-and-settlement.md)
có) — khi viết nội dung Giai đoạn 1/2 phải đọc hết file tương ứng, không chỉ dựa dòng mô tả ngắn dưới đây:

| File | Chủ đề | Chắc chắn ảnh hưởng |
|---|---|---|
| deposit-flow.md | Kế toán lập hợp đồng + phiếu cọc (ContractDrafts) | SRS UC-03/M-03, SDS bảng ContractDrafts |
| sepay-connection.md | Màn Kết nối SePay, PaymentAccount | SDS (API, bảng), SRS A-xx mới |
| sepay-webhook.md | Webhook SePay khớp giao dịch | SDS (job/API), SRS UC mới |
| super-admin.md | Super Admin cũ (nay đã bỏ theo roles-and-settlement) | SRS Actors — kiểm tra có còn đúng không |
| payment-data-model.md | Toàn bộ bảng thanh toán (PaymentRequest, BankTransaction...) | SDS Database Diagram — nguồn chính |
| coord-rules-admin-config.md | CoordinationTaskRules, màn Admin cấu hình | SRS UC mới + A-xx, SDS bảng |
| hall-packages.md | ServicePackages theo sảnh | SRS UC/M-03, SDS bảng |
| combos-categories.md | ServiceCategories thay danh sách cứng | SDS bảng, SRS danh mục |
| catalog-price-frame-sync.md | Đồng bộ giá mặc định trong khung giá | SRS GBR-02, SDS thuật toán |
| A-20-hall-management.md | Quản lý sảnh (Admin) | SRS A-20 mới |
| A-19-account-management.md | Quản lý tài khoản (Admin) | SRS A-19 mới |
| hall-price-contract.md | Tiền sảnh tự thành dòng hợp đồng | SRS UC-17/20, GBR |
| A-11-customer-revenue.md | Doanh thu theo khách ở A-11 | SRS A-11 field table |
| event-terms.md | EventTerms chép chính sách lúc ký | SDS bảng, job |
| SUPPLIER-PAYMENT.md | Nhà cung cấp, chi phí, lợi nhuận dự kiến A-11 (mở rộng hôm nay) | SDS bảng, SRS "ngoài SRS" |
| CATALOG-SUPPLIER-LINK.md | Gắn nhà cung cấp mặc định cho dịch vụ | SDS bảng |
| ACC-CATALOG-ACCESS.md, ACC-POLICIES-SUPPLIERS-ACCESS.md, HALLS-ACCOUNTANT-ACCESS.md | Kế toán xem chỉ đọc nhiều màn Admin | SRS Actors/quyền (GBR-12) |
| RESOURCE-STATUS.md, RESOURCE-GRID.md | Trạng thái tài nguyên, lưới M-21/M-22 | SRS M-21/22 field table, SDS bảng |
| EMAIL-SMTP-real-email.md | Gửi email thật qua SMTP | SDS API-03/04 |
| admin-ui.md | Giao diện Admin (thanh điều hướng ngang) | SRS mockup/Screen Flow |
| bug-discord-1125.md, integration-test-api.md, seed-extra-data.md | Sửa lỗi/test, không phải nghiệp vụ mới | Khả năng không cần sửa SRS/SDS, xác nhận khi đọc |

### 2.7 Trạng thái vẽ lại class/sequence diagram theo UC (13/12/2026)
5 UC bị ảnh hưởng trực tiếp bởi thay đổi tháng 12 đã có class + sequence diagram vẽ lại từ code thật (không
phải chỉ đổi số): **UC-33/34** (Settlement, Kế toán duyệt), **UC-48** (Accept Event Assignment), **UC-49**
(Confirm Stage-2 Adjustment), **UC-50** (Handle Payment Issue), **UC-51** (Reconcile SePay Transactions, gồm cả
webhook và job-12 đối soát bù). 37 cặp file còn lại chỉ mới đổi nhãn số UC (mục 2.6) — nội dung bên trong CHƯA
được rà lại so với code tháng 12.

### 2.8 Sửa lỗi gán số trùng ở mục 2.6 (13/12/2026, phát hiện khi đọc lại bảng UC gốc để soạn docx)
Đọc lại toàn bộ bảng UC-01..47 thật trong `SRS.txt` dòng 603-790 (trước đó chỉ tra cứu từng mã rời rạc) phát hiện
**UC-21 bị gán trùng cho 2 file khác nhau** ở mục 2.6: cả "View Event Overview and Stages" (cũ UC-05) và "View
Manager Dashboard" (cũ UC-31) đều đổi thành UC-21 — lỗi thật, không phải trùng tên tình cờ. Đã sửa 6 chỗ (đổi tên
file trên đĩa, giữ nguyên nội dung bên trong, chỉ sửa thuộc tính `name` và chuỗi tiêu đề lặp lại):

| File (giữ nguyên nội dung) | Nhãn cũ (mục 2.6) | Nhãn đúng (sau khi đọc lại bảng SRS) | Lý do |
|---|---|---|---|
| Adjust Booked Services | UC-08 | **UC-07-08** | SRS UC-07 "Create Change Request Ticket" là UC chính, UC-08 "Select Item and Requested Change" chỉ là sub-UC — gộp cả hai, không chỉ ghi sub-UC |
| Cancel Event | (chưa xác nhận UC) | **(ngoài SRS)** | Rà hết UC-01..47, không có UC nào về hủy sự kiện — khẳng định chắc là ngoài SRS, không còn "chưa xác nhận" |
| Record Stage Note | (ngoài SRS, tạm) | **(ngoài SRS)** | Rà hết bảng, không có UC ghi chú giai đoạn — bỏ "tạm" vì đã rà đủ |
| **View Manager Dashboard** | UC-21 ← **trùng với dòng dưới, lỗi** | **(ngoài SRS)** | SRS không có UC "dashboard" nào cho Manager (chỉ UC-41 cho Admin); UC-21 "Manage Master Roadmap Tasks" khớp hợp lý hơn với "View Event Overview and Stages" |
| Oversee Events | UC-44-45 (tạm, cần xác nhận) | **UC-44-45** | So khớp lại: UC-44 "View Live Proof-Photo Feed" + UC-45 "Receive Overdue Operational Alerts" (cả hai đều Admin) khớp tốt với "Oversee Events" — bỏ nhãn "tạm" |
| Request Resource Exception | (chưa xác nhận UC) | **(ngoài SRS)** | Rà hết bảng, chỉ có UC-47 "Approve Special Exceptions" (Admin duyệt) — không có UC riêng cho Manager "yêu cầu" ngoại lệ |

12 file (6 cặp × class+sequence) đã đổi tên lại, XML đã kiểm tra `[xml]` PowerShell — 12/12 hợp lệ. "View Event
Overview and Stages → UC-21" vẫn giữ nguyên như mục 2.6, nhưng hạ cảnh báo "cần xác nhận" theo đúng ý nghĩa: số
gán được, chỉ nên đọc lại khi Giai đoạn 2 dùng tới vì SRS dùng động từ "Manage" còn diagram dùng "View".

## 4. Bước tiếp theo
- Giai đoạn 1 (Report 4): **xong** (13/12) — dùng mục 2.4 (entity) + 2.5 (kiến trúc) làm nguồn vẽ lại
  Database/Package/Software Architecture; dùng mục 3 để biết file nào phải đọc hết khi vẽ class/sequence diagram
  theo UC.
- Giai đoạn 2 (Report 3): dùng mục 2.1/2.2/2.3 để sửa Actors/UC/bảng mã; mục 2.2 áp số UC mới (UC-48..51,
  JOB-08..10) khi viết vào docx — nêu với người dùng một câu khi làm tới đó, vì đây là lựa chọn số, không phải
  sự thật khách quan. Nội dung cụ thể (văn bản dán vào SRS, quyết định mã màn hình) ở mục 5 dưới.

## 6. Phát hiện mới khi vẽ lại diagram (13/12/2026): `WPSM_Report3_Diagrams.drawio` cũng lệch số UC/mã màn hình như Report 4 — ĐÃ SỬA BF-02/08/09/ERD, CÒN 6 TRANG CHƯA SỬA

Sau khi sửa xong BF-02 (luồng đặt cọc 3 cách + UC-48), BF-08 (luồng tất toán UC-33/34 qua Kế toán duyệt), BF-09
(thêm cấu hình Sảnh/Combo/Danh mục/Quy tắc điều phối/SePay + đọc chung Kế toán), và ERD (thêm 15 bảng mới, khớp
hệt Database Diagram đã vẽ ở Giai đoạn 1) — khi mở trang "UC Admin" để làm mẫu cho "UC Accountant" thì phát hiện
**cùng loại lỗi đã gặp ở Report 4 mục 2.6**: toàn bộ 3 trang UC (Customer, Manager, Admin) và cả 3 trang Screen
Flow (Customer, Manager, Admin) dùng một bộ số UC / mã màn hình **cũ hơn cả bản SRS.txt 29/10/2026**, không phải
lệch do thay đổi tháng 12.

**Trang UC Admin/Customer/Manager — lệch số UC, khớp CHÍNH XÁC bảng đổi số đã lập ở mục 2.6/2.8** (vì cùng nguồn
bản nháp cũ): ví dụ "Manage Service Catalog (UC-32)" thật là UC-37, "Sign Event and Record Deposit (UC-13)"
thật là UC-17-18, "View Manager Dashboard (UC-31)" là ngoài SRS (đúng lỗi trùng UC-21 đã tìm thấy ở mục 2.8).
Có thể áp lại **đúng bảng mục 2.6/2.8** để sửa nhãn (chỉ sửa chữ `value="...(UC-xx)"`, không đổi hình/vị trí).

**Phát hiện thêm, không có trong mục 2.6 (vì đó chỉ nói về Report 4):** vài UC trên trang UC Manager đã **đổi
chủ thể thật** (không chỉ đổi số) — `SaveContractDraft`/`IssueDepositRequest`/`ConfirmDeposit` (đọc code dòng
88-365 `ContractDraftUseCases.cs`) đều tự ghi chú "Use case (accountant)": Manager không còn tự ký/ghi nhận cọc
nữa (đúng mô tả Manager actor mới "The Manager no longer records money"). Vậy "Sign Event and Record Deposit"
và "Record Deposit Bank Receipt" trên trang UC Manager phải **xóa** (chuyển hẳn sang UC Accountant), không chỉ
đổi số. Tương tự "Record Settlement and Issue Receipt (UC-29 cũ)" trên trang Manager phải đổi tên thành "Report
Operations Done (UC-33)" (đúng vai Manager thật trong UC-33: "Manager (reports done), Accountant") — việc
"Record Payments"/ghi tiền chuyển hẳn sang Accountant. Cả 2 UC mới UC-48 (Accept Event Assignment) và UC-49
(Confirm Stage-2 Adjustment) cũng chưa có trên trang Manager/Customer — cần thêm.

**Trang Screen Flow Admin/Manager/Customer — lệch nặng hơn, KHÔNG chỉ lệch số mà dùng hẳn một bộ mã khác hoàn
toàn, không khớp cả `paths.js` thật lẫn SRS.txt field table:** ví dụ Screen Flow Admin dùng "A-06 Hall
Utilization, A-07 Net Revenue, A-08 Addon Statistics" nhưng SRS.txt + `paths.js` thật dùng A-09/A-10/A-11 cho 3
màn báo cáo đó và A-06/07/08 là Policies (NRD Ratio/CR Penalty/hotline) — khác hẳn nội dung. Screen Flow Customer
dùng "C-02 Booked Services and Addon Contracts, C-03 Confirm Addon Contract... C-09 File Complaint" — không khớp
cụm C-02..C-09 thật đã đọc ở mục 5.8, và cũng không khớp cách `customer.event`/`customer.contracts` đã gộp thật.
Screen Flow Manager dùng "M-01..M-17" nhưng thật đã có đủ M-01..M-23 (thiếu hẳn M-18..M-23: Complaints, Resource
Calendar, Conflict, Overdue Alerts — đúng phát hiện cũ ở mục 1 "SRS.txt đã tả nhưng mockup chưa vẽ", hóa ra áp
dụng luôn cho chính trang Screen Flow này, không chỉ `WPSM_Report3_Screens.drawio`). **3 trang Screen Flow này
coi như phải vẽ lại gần như từ đầu** theo đúng `paths.js` thật (mục 5.7/5.8 đã có đủ mã và quyết định), không
phải chỉ sửa nhãn.

**Người dùng chọn: sửa hết cả 6 trang luôn (13/12/2026).** Đã làm xong toàn bộ:
- UC Admin: đổi 12 nhãn theo đúng bảng mục 2.6/2.8 (UC-32→37, UC-33→38, UC-34→39-40 và đổi tên đúng "Configure
  Payment Milestone Ratios", UC-35→41, UC-36→42-43, UC-37→44-45, UC-38→46, UC-39→47, UC-40/41/UC-04/UC-19→ngoài
  SRS); thêm 3 UC ngoài SRS mới (Halls/Combos/Categories, Coordination Task Rules, SePay Connection).
- UC Customer: đổi 9 nhãn theo bảng; thêm UC-49 Confirm Stage-2 Adjustment (mới).
- UC Manager: đổi 11 nhãn theo bảng; **xóa hẳn** 3 ô (Sign Event and Record Deposit, Record Deposit Bank
  Receipt, Send Customer Credentials — đã xác nhận bằng code `ContractDraftUseCases.cs` là các use case này đổi
  chủ thể qua Accountant, không chỉ đổi số); đổi "Record Settlement and Issue Receipt (UC-29)" thành "Report
  Operations Done (UC-33)" (đúng vai Manager thật trong UC-33 mới); thêm UC-48 Accept Event Assignment (mới).
- Thêm trang mới "18. UC Accountant" (11 UC: UC-17-18 x2 bước, UC-33, UC-34, UC-48, UC-50, UC-51, 1 UC ngoài SRS
  đọc chung danh mục) và "19. Screen Flow Accountant" (nhóm theo đúng menu AdminLayout/AccountantLayout thật:
  Danh mục, Thanh toán, Giám sát).
- Vẽ lại hoàn toàn 3 trang Screen Flow (Admin/Manager/Customer) theo đúng `paths.js` thật: Admin theo đúng 4
  nhóm menu thật (Danh mục 10 màn, Thanh toán 7 màn, Giám sát 4 màn, Hệ thống 2 màn) dùng mã A-09..A-34 đã chốt ở
  mục 5.7; Manager theo M-01..M-23 đầy đủ (trước thiếu hẳn M-18..M-23); Customer theo C-01, 2 trang mới
  (Contracts/Event), C-10..C-16, bỏ hẳn C-03/C-04 (mục 5.8 đã chốt xóa).
- Kiểm tra cả 19 trang bằng script Node riêng: không trùng id, không cạnh (edge) nào trỏ tới id không tồn tại,
  `[xml]` PowerShell hợp lệ sau mỗi bước. **File `WPSM_Report3_Diagrams.drawio` coi như xong** cho Giai đoạn 2 —
  chỉ còn chưa mở thật bằng draw.io để xem bằng mắt (máy này không có draw.io cài sẵn).

## 5. Giai đoạn 2 — Nội dung cụ thể dùng để sửa SRS.txt / viết `WPSM_Report3_SRS_v9.docx`

Đã đọc hết 2 đoạn "Đề xuất sửa SRS / SDS" có sẵn ([roles-and-settlement.md](../explain/roles-and-settlement.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4),
[deposit-options.md](../explain/deposit-options.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4)) và toàn bộ
chú thích mã màn hình thật trong `src/Client/src/routes/paths.js`. Mục này chốt: dùng nguyên văn tiếng Anh nào,
áp số nào, và với mỗi màn hình "ngoài SRS" — thêm mã hay giữ nguyên ngoài SRS.

### 5.1 Actors (SRS 4.1) — dán nguyên văn, chỉ đổi 2 dòng Manager/Admin, thêm 1 dòng Accountant
Dùng đúng 3 đoạn tiếng Anh trong `roles-and-settlement.md` (Manager "no longer records money", Accountant mới,
Admin "performs no money operation"). Super Admin bỏ khỏi bảng actors (không còn là vai trò riêng trong code —
xem `super-admin.md`, cần đọc lại để xác nhận không còn sót logic nào tham chiếu, nhưng SRS actors thì chắc chắn bỏ).

### 5.2 UC-33 / UC-34 — thay nội dung, giữ số
Thay toàn bộ nội dung UC-33 "Record Payments and Final Settlement" bằng đoạn primary/secondary actors + 5 bước +
alternative flows trong `roles-and-settlement.md` (Manager "Report operations done" trên M-13 → MSKTT Draft →
Accountant duyệt → SePay/cash → PDF UC-34 → Settled). UC-34 thêm câu: biên nhận do hệ thống tự tạo khi tất toán
được thanh toán (chuyển khoản hoặc tiền mặt); `POST …/settlement/receipt` chỉ còn dành cho Accountant khi không
còn gì phải thu.

### 5.3 UC mới — áp số đã đổi ở mục 2.2 (UC-46→48, UC-47→49, UC-48→50, UC-49→51)
| Số trong `roles-and-settlement.md` | Số dùng trong SRS v9 | Tên |
|---|---|---|
| UC-46 | **UC-48** | Accept Event Assignment (Manager) |
| UC-47 | **UC-49** | Confirm Stage-2 Adjustment (Customer) |
| UC-48 | **UC-50** | Handle Payment Issue (Accountant) |
| UC-49 | **UC-51** | Reconcile SePay Transactions (Accountant, System Scheduler) |

Nội dung 4 UC dán nguyên văn từ `roles-and-settlement.md` (đã trích đủ ở mục 2.2 nguồn), chỉ đổi số hiệu trong
tiêu đề và trong bảng mục lục UC-01..51.

### 5.4 "UC-03 / M-03" — **mã UC trong `deposit-options.md` SAI, đã xác nhận bằng Grep thật, dùng UC-17/UC-18**
`deposit-options.md` tự ghi "SRS – thay UC-03 / M-03 'Record NRD Payment'", nhưng Grep `SRS.txt` dòng 611-614 thì
**UC-03 thật là "View Notifications" (Common)** — không liên quan đặt cọc, hoàn toàn khác chủ đề. "Record NRD
Payment" chỉ là **tên một bước** trong field table "2.2 Initialize Contract Baseline + NRD (M-03)" (dòng 1831,
bước 4, dòng 1837), không phải tên UC. UC thật khớp đúng M-03 là **UC-17 "Initialize Contract Baseline" + UC-18
"Attach NRD Receipt"** (dòng 667-674, UC-18 tự ghi "sub-UC of UC-17") — khớp cả tên bước trong field table và khớp
với mục 2.6 (bảng đổi số diagram Report 4, dòng đã ghi sẵn "UC-13 Sign Event and Record Deposit → UC-17-18",
độc lập tìm ra cùng kết luận. **Dùng UC-17/UC-18, không dùng UC-03**, khi viết SRS v9. Nêu với người dùng: đây là
lỗi đánh máy trong `deposit-options.md` (có thể do bản nháp cũ hơn đánh số khác), không phải do hệ thống đổi số.

Dùng nguyên văn `deposit-options.md` (chỉ sửa số UC trong tiêu đề khi dán, nội dung giữ nguyên): Accountant
(Admin) lập phiếu cọc (MSKDC…) chọn 1 trong 3 cách — (1) tiền mặt tại quầy, (2) chuyển khoản tại quầy (QR SePay),
cả hai giữ sảnh đến hết ngày lập phiếu; (3) chuyển khoản sau tại nhà — bắt buộc ảnh hợp đồng đã ký lúc lập, tạo
tài khoản Customer ngay, giữ sảnh `DEPOSIT_TRANSFER_DAYS` ngày (không quá ngày khóa dịch vụ), nhắc 1 lần trước
hạn 24 giờ. Alternative flows: đổi cách khi chưa có tiền vào; hết hạn giữ → hủy phiếu, nhả sảnh; khách cách 3 vẫn
đăng nhập xem phiếu đã hủy.

UC-39 / A-07 bước 2 thêm trường "deposit transfer days (1–30)"; giá trị ngoài 1–30 bị từ chối — **mã này đúng**,
đã xác nhận UC-39 thật là "Configure Payment Milestone Ratios (NRD & T-30 Ratios)" (dòng 755-758, field table
A-07 ở dòng 2377-2381), đúng nội dung đề xuất thêm trường vào dialog A-07.

### 5.5 Jobs — không đổi số, chỉ thêm/bớt (đã khớp mục 2.2)
Bỏ JOB-06. Thêm JOB-08 (`FileCleanupJob`, ngoài SRS), JOB-09 (`ExpireDepositRequestsJob`, gắn UC-03 ở trên —
cũng là job hết hạn phiếu cọc, không chỉ job hủy giữ sảnh chung), JOB-10 (Remind critical payment issues, UC-50),
JOB-11 (Expire manager assignments, UC-48), JOB-12 (Reconcile SePay, UC-51 — mỗi giờ tại phút 5). Ghi chú thêm:
JOB-01 (lock) cũng làm hết hạn đề xuất điều chỉnh giai đoạn 2 chưa được khách trả lời (UC-49).

### 5.6 GBR-12 — thay nguyên văn
"Admin and Accountant view every event; only the Accountant writes money and contracts. A Manager writes only on
the event they accepted and are in charge of; a co-manager and a not-yet-accepted Manager only view."

### 5.7 Mã màn hình — quyết định cho từng mục "ngoài SRS" trong `paths.js`
Theo đúng cách Report 4 đã làm với Chapter 16 UC-48 (gắn UC thật nhưng ghi rõ "ngoài SRS" khi không có UC gốc):
mỗi màn hình **giữ nguyên nhãn A-xx đã có sẵn trong code** (paths.js tự đặt A-19..A-22 rồi), SRS v9 chỉ ghi nhận
lại đúng nhãn đó kèm dòng "(ngoài SRS, xem `<file explain>`)" ở field table — không tự đặt số mới, không thêm UC
giả cho các màn hình thuần cấu hình (không có "Use cases:" vì không ai thực hiện một quy trình nhiều bước, chỉ
sửa cấu hình):

| Màn hình | Mã | Có UC gắn không | Quyết định |
|---|---|---|---|
| Accounts | A-19 | Không | Ngoài SRS, field table tham chiếu A-19-account-management.md |
| Halls | A-20 | Không | Ngoài SRS, field table tham chiếu A-20-hall-management.md |
| Packages/combo | A-21 | Không | Ngoài SRS, tham chiếu hall-packages.md |
| Service categories | A-22 | Không | Ngoài SRS, tham chiếu combos-categories.md |
| Coordination task rules | (chưa có mã) | Không | Ngoài SRS, đặt mã **A-23** (tiếp số A-22), tham chiếu coord-rules-admin-config.md |
| Audit logs | (chưa có mã) | Không | Ngoài SRS, đặt mã **A-24**, tham chiếu — chưa có file explain riêng, chỉ ghi "who changed what" theo comment code |
| SePay connection | (chưa có mã) | Không | Ngoài SRS, đặt mã **A-25**, tham chiếu sepay-connection.md |
| Contracts (trước đặt cọc) | (dùng chung office) | **UC-03** (mới, mục 5.4) | Có UC — đặt mã **A-26**, Accountant là actor chính (chỉ đọc với Admin) |
| Settlements | (dùng chung office) | **UC-33/34** | Có UC — đặt mã **A-27** |
| Assignments | (dùng chung office) | **UC-48** | Có UC — đặt mã **A-28** |
| Payment issues | (dùng chung office) | **UC-50** | Có UC — đặt mã **A-29** |
| Payment account | (dùng chung office) | Không | Ngoài SRS, đặt mã **A-30** (Admin cấu hình, Accountant chỉ đọc) |
| Payment logs | (dùng chung office) | Không | Ngoài SRS, đặt mã **A-31** |
| Suppliers (danh mục) | (dùng chung office) | Không | Ngoài SRS, tham chiếu SUPPLIER-PAYMENT.md, đặt mã **A-32** |
| Supplier payments (xuyên dự án) | (dùng chung office) | Không | Ngoài SRS, đặt mã **A-33** |
| Resources (kho tài nguyên) | (dùng chung office) | Không | Ngoài SRS, tham chiếu RESOURCE-STATUS.md, đặt mã **A-34** |

Đặt mã A-23..A-34 là **lựa chọn đánh số của tôi để field table có cột tham chiếu thống nhất** (không phải mã đã
tồn tại ở nơi khác) — nêu với người dùng khi viết v9, không tự coi là số chính thức nếu người dùng muốn khác.

### 5.8 Customer: `contracts` và `event` thay C-02..C-09 — đã đọc field table thật, chốt được
Grep + đọc field table C-02..C-09 trong `SRS.txt` dòng 1055-1090 (trước đó chỉ suy đoán qua `paths.js`), cùng xác
nhận bằng code (`ProjectEndpoints.cs` dòng 36: *"the operator proposes the new service lines; they apply only
when the customer confirms"* — Manager đề xuất, Customer chỉ xác nhận; không còn route/endpoint nào cho Customer
tự tạo CR hoặc tự đánh dấu hoàn thành nhiệm vụ). Chốt:

| Mã cũ | Tên cũ | Còn hiệu lực? | Màn mới |
|---|---|---|---|
| C-01 Dashboard | | Còn, không đổi | `customer.overview` |
| C-02 Contract Baseline and Detailed Specification | Xem baseline + đặc tả | Còn, gộp vào | `customer.event` |
| C-03 Master Roadmap (T-90/T-30/T-7/Event Day) | Xem mốc + đếm ngược | Còn nhưng **tên mốc đổi** (không còn T-90/T-30, xem [new-milestone-flow](../explain/)) | `customer.event` |
| C-04 Task Detail / Mark Done (dialog) | Khách tự đánh dấu nhiệm vụ xong | **Mất hẳn** — không còn route/endpoint nào cho Customer tự đánh dấu nhiệm vụ; nhiệm vụ điều phối (UC-30/31) giờ chỉ Manager làm kèm ảnh minh chứng | **Xóa hẳn khỏi SRS v9** (người dùng chốt 13/12/2026 khi được hỏi) — bỏ C-04 và field table liên quan, không ghi "đã bỏ", không giữ dấu vết |
| C-05 Change Request List | Danh sách CR | Còn, đổi hướng (xem dưới) | `customer.event` |
| C-06 Create CR Ticket | Khách tự tạo CR | **Đổi hướng hẳn**: Manager đề xuất (UC-49/mục 5.3), Customer chỉ xác nhận/từ chối — không còn "tạo" | `customer.event`, nội dung UC-06 cũ phải viết lại thành "xem đề xuất", không phải "tạo" |
| C-07 CR Detail and Cost Impact | Chi tiết CR + tiền | Còn, gộp vào | `customer.event` |
| C-08 Approve/Reject CR (dialog) | Duyệt/từ chối CR | Còn — khớp đúng UC-49 "the Customer... confirms... or rejects" | `customer.event` |
| C-09 Contract Addendum | Phụ lục hợp đồng | Còn | `customer.event` (hợp đồng phát sinh/addon contract) |

`customer.contracts` (hợp đồng chờ đặt cọc tại nhà, cách 3 — mục 5.4) là màn **hoàn toàn mới**, không thay mã cũ
nào — gắn UC-17/18 (mục 5.4, khách tự xem phiếu của mình trước khi dự án được tạo).

**Việc cần nêu với người dùng khi viết v9:** C-04 (Customer tự đánh dấu nhiệm vụ) có nên xóa khỏi SRS hẳn, hay
ghi "đã bỏ, lý do: nhiệm vụ điều phối chuyển hẳn sang Manager kèm minh chứng ảnh"? Đây là quyết định nghiệp vụ,
không tự xóa âm thầm.

### 5.9 Accountant — chưa có UC/Screen-flow riêng
`WPSM_Report3_Diagrams.drawio` chỉ có trang "UC Admin"/"Screen Flow Admin" (Customer, Manager cũng có bản riêng).
Quyết định: thêm 2 trang mới "UC Accountant" / "Screen Flow Accountant" theo đúng mẫu trang Admin, danh sách UC
Accountant thực hiện: UC-03 (lập phiếu cọc), UC-33/34 (duyệt tất toán), UC-48 (gán/đổi Manager), UC-50 (xử lý sự
cố thanh toán), UC-51 (đối soát SePay), cộng các màn chỉ đọc dùng chung với Admin (catalog, packages, price
frames, halls, policies, suppliers, service categories, resources — theo `ACC-CATALOG-ACCESS.md`,
`ACC-POLICIES-SUPPLIERS-ACCESS.md`, `HALLS-ACCOUNTANT-ACCESS.md`, cả 3 file này **chưa đọc hết**, cần đọc trước
khi vẽ trang Screen Flow Accountant để không bỏ sót màn nào Accountant có quyền xem).

### 5.10 Còn lại trước khi viết v9 — cập nhật sau khi đọc thêm 9 file explain + Grep SRS.txt thật
**Đã làm xong** (không còn trong "còn lại"):
- Grep + đọc dòng thật trong `SRS.txt`: UC-03 (611, "View Notifications" — **không phải đặt cọc**, xem phát hiện
  mục 5.4), UC-17/18 (667-674), GBR-12 (2730-2734), C-01..C-09 (1055-1090, mục 5.8). **Dòng cũ "UC-33/34 khớp
  đúng không cần đổi số" ở đây SAI — xem mục 7, `SRS.txt` không phải bản xuất của `v8.docx` thật.**
- Đọc hết 3 file `ACC-*-ACCESS.md`, `sepay-connection.md`, `coord-rules-admin-config.md`, `hall-packages.md`
  (đã bị thay bằng combo dùng chung), `combos-categories.md`, `A-19-account-management.md`,
  `A-20-hall-management.md` — xác nhận nhóm màn "Danh mục" dùng chung Admin/Accountant gồm đúng 8 màn (catalog,
  packages, priceFrames, halls, policies, suppliers, serviceCategories, resources), khớp mục 5.7/5.9.
- Phát hiện thêm (không phải mâu thuẫn, chỉ là chữ cũ): `sepay-connection.md` (03/12) viết "chỉ Super Admin" —
  đã lỗi thời, vai trò `IsSuperAdmin` đã bị xóa ở migration `20261207052715_RolesSplit.cs` (sau khi thêm ở
  `20261202185823_SuperAdminFlag.cs`); xác nhận bằng code thật `PaymentAdminEndpoints.cs` dòng 13-14/31-39:
  route `/admin/sepay-connection` hiện chỉ `RequireRole(AdminRole)` (role Admin thường), không có kiểm tra
  SuperAdmin nào còn sót — khớp đúng mô tả Admin mới trong `roles-and-settlement.md` ("the SePay connection and
  receiving account"). SRS v9 viết theo code thật (Admin, không phải Super Admin).

**Còn thật sự chưa làm:**
- Diagram: cập nhật `WPSM_Report3_Diagrams.drawio` (BF-02, BF-08, BF-09, ERD, UC/Screen Flow Accountant mới) và
  `WPSM_Report3_Screens.drawio` (ảnh chụp thật) — cần `tools/e2e/screenshots.js` trước.
- Soạn `WPSM_Report3_SRS_v9.docx` theo đúng nội dung mục 5.1-5.9.
- Chưa đọc: `deposit-flow.md`, `sepay-webhook.md`, `super-admin.md`, `payment-data-model.md`,
  `catalog-price-frame-sync.md`, `hall-price-contract.md`, `A-11-customer-revenue.md`, `event-terms.md`,
  `SUPPLIER-PAYMENT.md`, `CATALOG-SUPPLIER-LINK.md`, `RESOURCE-STATUS.md`, `RESOURCE-GRID.md`,
  `EMAIL-SMTP-real-email.md`, `admin-ui.md` — đọc khi tới đúng phần field table liên quan lúc soạn v9, không đọc
  trước (theo đúng quy tắc mục 3), trừ khi phát sinh thêm mâu thuẫn cần xác nhận.

## 7. PHÁT HIỆN NGHIÊM TRỌNG (13/12/2026 tối): `SRS.txt` không phải bản xuất của `v8.docx` — là một bản thiết
kế CŨ HƠN nhiều, hệ thống khác hẳn

Khi mở `WPSM_Report3_SRS_v8.docx` trực tiếp (bung zip, đọc `word/document.xml` thật — không qua `SRS.txt`) để
sửa UC-33/34 theo mục 5.2, phát hiện danh sách UC thật trong file Word (`4.2 Use Cases (UC)`, đọc nguyên trang)
**hoàn toàn khác** danh sách trong `SRS.txt`:

| | `SRS.txt` (mục 1 ở trên dùng để lập kế hoạch) | `v8.docx` thật (đọc trực tiếp XML) |
|---|---|---|
| UC-05..UC-12 (Customer) | View Master Roadmap, Create CR Ticket, Review Cost Impact/Approve CR, Contract Addendum | View Event Overview, View Booked Services, Confirm Addon Contract, Track Payments |
| UC-13..UC-29 (Manager) | Initialize Contract Baseline, Enter Specification, Create/Negotiate CR, Approve/Freeze BEO at T-7, **Record Payments... NRD/T-30/final (UC-33)** | Sign Event and Record Deposit, Adjust Booked Services, Freeze/Re-approve Coordination Sheet, Manage Addon Contracts, **Record Settlement and Issue Receipt (UC-29)** |
| UC-32..UC-41 (Admin) | Manage Master Service Catalog (UC-37), Configure PriceFrames (UC-38), Configure Payment Milestone Ratios (UC-39) | Manage Service Catalog (**UC-32**), Configure Price Frames (**UC-33**), Configure Event Policy (**UC-34**) |

`SRS.txt` tả một hệ thống dùng **CR ticket + Cost Impact + Contract Addendum + T-30 + Master Roadmap** — mô hình
đã bị thay hẳn bằng **addon contract + stage-2 adjustment + coordination sheet + đặt cọc/tất toán 2 lần** từ lâu
(xem [new-milestone-flow](../explain/new-milestone-flow.md), đã xác nhận lại hôm nay: không có T-30, không có CR
ticket nào trong code/`paths.js`/`v8.docx` thật). `SRS.txt` không hề được xuất lại sau khi mô hình này đổi — nó
cũ hơn rất nhiều so với giả định ban đầu của plan ("bản xuất 29/10/2026"), có lẽ là một bản nháp từ giai đoạn đầu
dự án chưa từng đồng bộ lại.

**Hậu quả:** việc đổi số UC đã làm hôm nay cho 6 trang diagram (`14. UC Admin`, `12. UC Customer`, `13. UC
Manager`, `15/16/17. Screen Flow Customer/Manager/Admin`) và rất có thể cho `WPSM_Report4_SDS_v5.docx` (Giai
đoạn 1) đều dùng số đích lấy từ `SRS.txt` (vd. "UC-32 Catalog → UC-37") — **số đích đó không có thật**, chỉ trùng
tên use case một cách tình cờ với một UC-37 hoàn toàn khác trong bản thiết kế cũ.

**Người dùng đã chọn (13/12/2026, hỏi qua AskUserQuestion): bỏ số của `SRS.txt`, tự đặt số theo đúng `v8.docx`
thật, chèn/tách UC mới nối tiếp từ UC-42.**

### 7.1 Bảng số UC thật của `v8.docx` (đọc trực tiếp XML, UC-01..UC-41, không qua SRS.txt)
Common: UC-01 Login, UC-02 Change Password, UC-03 View Notifications, UC-04 Manage Signed-in Devices.
Customer: UC-05 View Event Overview and Stages, UC-06 View Booked Services, UC-07 Confirm Addon Contract, UC-08
Track Payments, UC-09 View Proof Photos, UC-10 Submit Service Ratings, UC-11 File Complaint, UC-12 Track
Complaint Status.
Manager: UC-13 Sign Event and Record Deposit, UC-14 Send Customer Credentials (sub-UC), UC-15 Record Deposit
Bank Receipt, UC-16 Adjust Booked Services, UC-17 Record Stage Note, UC-18 Cancel Event, UC-19 Manage
Co-managers, UC-20 Manage Addon Contracts, UC-21 Upload Supplier Evidence, UC-22 Freeze/Re-approve Coordination
Sheet, UC-23 Export Department Sheets, UC-24 Manage Coordination Tasks, UC-25 Complete Task with Proof, UC-26
Receive Overdue Alert, UC-27 Manage Resource Calendar, UC-28 Request Resource Exception, UC-29 Record Settlement
and Issue Receipt, UC-30 Handle Customer Complaint, UC-31 View Manager Dashboard.
Admin: UC-32 Manage Service Catalog, UC-33 Configure Price Frames, UC-34 Configure Event Policy, UC-35 View
Executive Dashboard, UC-36 View Reports, UC-37 Oversee Events, UC-38 Resolve Escalated Complaint, UC-39 Decide
Exception Request, UC-40 Manage Accounts, UC-41 View Audit Log.

### 7.2 Quyết định đổi nội dung — giữ số cũ của `v8.docx`, không chèn giữa (tránh dồn số dây chuyền)
- **UC-13/14/15 (đặt cọc)** — đổi chủ thể sang Kế toán, KHÔNG đổi số — **ĐÃ SỬA XONG trong `v9.docx` (13/12/2026
  đêm)**:
  - UC-13 "Sign Event and Record Deposit" → **"Prepare Contract Draft and Issue Deposit Request"** (Kế toán):
    viết lại Primary/Secondary Actors, Description, Preconditions, 5 bước Normal Flow (lập nháp → lưu nháp →
    tạo phiếu → khóa nội dung + mã MSKDC + giữ ca 3 ngày → QR SePay), 3 alternative flows (ca bị giữ, hết hạn
    3 ngày + 2h ân hạn, hủy), Postconditions. Sửa cả dòng tóm tắt Part I và TOC.
  - UC-14 "Send Customer Credentials" (sub-UC, không có Part II riêng — chỉ có dòng tóm tắt Part I) → sửa dòng
    tóm tắt: hệ thống gửi sau khi Kế toán xác nhận cọc (UC-15), không phải sau khi Quản lý ký (UC-13).
  - UC-15 "Record Deposit Bank Receipt" → **"Confirm Deposit Paid; Create Event"** (Kế toán) — trước đây UC-15
    CHƯA từng có Part II riêng trong `v8.docx` (chỉ có dòng tóm tắt Part I); đã **thêm hẳn 1 mục Part II mới**
    (Heading3 + bookmark id 9101, bảng Field/Content, 5 bước Normal Flow gộp 3 cách tiền mặt/chuyển khoản tại
    quầy/chuyển khoản tại nhà qua SePay webhook, 3 alternative flows, Postconditions), chèn ngay trước UC-16.
- **UC-16 (Adjust Booked Services)** → **ĐÃ SỬA XONG**: đổi nội dung Primary/Secondary Actors, Description,
  Preconditions, 5 bước Normal Flow (Quản lý sửa dòng → gửi đề xuất → hệ thống kiểm tra → lưu Pending không đổi
  dữ liệu thật → Khách xác nhận mới đổi thật), 3 alternative flows, Postconditions — Quản lý ĐỀ XUẤT, Khách XÁC
  NHẬN/TỪ CHỐI (UC-43), không tự đổi trực tiếp nữa.
- **UC-29 (Record Settlement and Issue Receipt) → "Report Operations Done and Settle"** — **ĐÃ SỬA XONG** trong
  `v9.docx`: Primary Actors Manager+Accountant, nội dung 5 bước (M-13 → MSKTT Draft → Accountant duyệt → SePay/
  tiền mặt → PDF), 3 alternative flows (trả lại/dưới-trên số tiền/tiền về khi Draft hoặc đồng điều hành), gộp
  "Issue Receipt" vào làm bước cuối (không tách UC riêng, tránh dồn số). Đã sửa cả dòng tóm tắt Part I và TOC.
- **UC mới, số tiếp theo UC-42 (không trùng, không dồn số) — ĐÃ THÊM XONG vào `v9.docx` (13/12/2026 đêm)**: thêm
  hẳn 1 nhóm Heading2 mới "8. Manager Assignment and Payment Operations (new)" ngay trước chương "III. Functional
  Requirements" (cuối Part II, không xáo trộn các UC đã có), gồm 4 mục Part II đầy đủ (Field table + Normal Flow +
  Alternative Flows + Postconditions, cùng khuôn UC-13/UC-29) và 4 dòng tóm tắt Part I mới chèn ngay sau dòng
  UC-41:
  - UC-42 Accept or Refuse Event Assignment (Manager)
  - UC-43 Confirm Stage-2 Adjustment (Customer)
  - UC-44 Handle Payment Issue (Accountant)
  - UC-45 Reconcile SePay Transactions (Accountant, System Scheduler)
  - Nội dung lấy từ bản đề xuất ở [roles-and-settlement.md](../explain/roles-and-settlement.md#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4)
    (file đó đánh số UC-46..UC-49 — chỉ là đề xuất cũ; `v9.docx` dùng đúng số thật 42..45 theo quyết định ở đây).
  - **Chưa làm**: chưa thêm 4 UC này vào Permission Matrix (mục 4.4); TOC không có field code thủ công cho 5 heading
    mới (UC-15 + UC-42..45) — mở bằng Word và bấm "Update Table"/F9 thì TOC tự nhận heading mới (style Heading2/3),
    không cần sửa tay.
- **UC-32..UC-41 (Admin)**: giữ nguyên số và nội dung, không đổi (đã đúng với code thật, Admin không thao tác
  tiền).

### 7.3 Jobs — đã sửa xong trong `v9.docx`, giữ nguyên số (JOB-01..08 không đổi)
Bỏ JOB-06 "Final Settlement" (daily 01:00, tự tính tất toán — không còn đúng với luồng Kế toán duyệt mới). Thêm
JOB-10 (nhắc payment issue), JOB-11 (hết hạn assignment), JOB-12 (đối soát SePay) — đặt số 10/11/12 (bỏ qua
JOB-09, giữ đúng phong cách tài liệu đã có sẵn chỗ trống do JOB-02 bị gỡ). Đã sửa: heading + bảng Trigger/
Purpose/Processing steps/Scenario, dòng tóm tắt "In: JOB-01...", bảng tổng hợp Jobs (Code/Name/Trigger/
Description), TOC. Đã kiểm tra bằng grep: 0 lần "JOB-06" hoặc "Final Settlement" còn sót.

### 7.4 Actors và GBR-12 — đã sửa xong trong `v9.docx` (không liên quan số UC nên không bị ảnh hưởng bởi phát
hiện này)
Bảng Actors chính (4.1, 4 hàng): Customer (sửa chiều CR — Quản lý đề xuất, Khách xác nhận), Manager (bỏ "records
deposits/settlement", thêm accept/refuse 24h + report done + handover), **thêm hàng Accountant mới** (số 3,
Admin dồn xuống số 4), Admin (thêm SePay connection, "performs no money operation"). Cùng sửa 2 bảng glossary/
quick-reference ngắn hơn có nhắc lại mô tả Manager/Admin (tổng cộng sửa ở 2+3+2 = 7 vị trí văn bản). GBR-12: câu
luật đổi từ "Managers access only events they created or co-manage; Admins access all events" thành có Accountant
+ phân biệt co-manager/chưa-accept chỉ xem.

### 7.5 Còn thật sự chưa làm, theo đúng hiện trạng (không nói "xong" khi chưa xong)
**Đã làm xong (13/12/2026 đêm, tiếp theo việc sửa 8 trang diagram): nội dung `v9.docx` cho UC-13/14/15/16 và
UC-42/43/44/45**, cụ thể như mô tả ở mục 7.2 — đã rezip lại `WPSM_Report3_SRS_v9.docx` (84 entry, zip hợp lệ,
~24,7MB). `[xml]` PowerShell hợp lệ sau mỗi bước (có 1 lỗi cấu trúc XML giữa chừng ở UC-13 — thiếu tag `<w:p>` mở
của đoạn "Alternative Flows" do cắt nhầm anchor — phát hiện ngay bằng `[xml]` và sửa tại chỗ, không sót trong file
cuối). Grep cuối: 0 lần "Sign Event and Record Deposit"/"Record Deposit Bank Receipt" còn sót; mã UC-13)..UC-45)
đều xuất hiện đúng số lần kỳ vọng.

Còn thật sự chưa làm:
- TOC của `v9.docx` chưa tự cập nhật hiển thị các heading mới (UC-15, nhóm "8." + UC-42..45) — cần mở bằng Word và
  bấm Update Table/F9; không ảnh hưởng tới nội dung, chỉ ảnh hưởng mục lục hiển thị.
- `tools/e2e/screenshots.js` đã viết, CHƯA chạy được (đang chờ người dùng tự dựng `wpsm_verify` + API, báo lại
  cổng — xem log 13/12 ở `docs/report/REPORT3-4-REFRESH.md`).
- `WPSM_Report3_Screens.drawio` (43 trang mockup cũ) chưa đổi sang ảnh chụp thật — phụ thuộc bước trên.
- `WPSM_Report4_SDS_v5.docx` dùng cùng nguồn số sai (`SRS.txt`) tại thời điểm viết dòng này — **đã sửa xong sau
  đó**, xem mục 7.7 (số UC) và 7.8 (nội dung UC-13/14/15/16).

### 7.6 Permission Matrix + Screen List đã làm xong (13/12/2026 đêm, sau mục 7.5) — phát hiện thêm 1 loại lệch độc lập

**Permission Matrix (mục 4.4 `v9.docx`)**: thay toàn bộ bảng cũ 5 cột (Entity/Action/Admin/Manager/Customer, 36
dòng) bằng bảng mới 6 cột (thêm Accountant), 42 dòng — mọi dòng cũ giữ nguyên ý nghĩa + thêm giá trị cột
Accountant; thêm dòng mới cho hợp đồng cọc/UC-13, xác nhận cọc/UC-15, đồng ý/từ chối điều chỉnh dịch vụ/UC-16,
nhận bàn giao sự kiện/UC-42, báo cáo vận hành xong + tất toán/UC-29 (tách Manager báo cáo / Accountant duyệt),
sự cố thanh toán/UC-44, đối soát SePay/UC-45. Script: `.tmp_scratch/edit_permission_matrix.js`.

**Phát hiện nghiêm trọng thứ 2, độc lập với mục 7 (lệch số UC trong SRS.txt)**: bảng "Screen List" (mục 5.1.b)
trong chính `v8.docx` **cũng lệch** so với mã màn hình thật đang chạy, nhưng đây là lệch do **6.5 tuần code đã đổi
tiếp sau khi chốt v8** (29/10→13/12), không phải do nguồn sai như SRS.txt. Xác nhận bằng cách đọc trực tiếp
comment mã màn hình trong `src/Client/src/routes/paths.js` (nguồn thật duy nhất, không suy từ bảng cũ):
- Customer: C-01 giữ nguyên; C-02/C-03 cũ (Booked Services, Confirm Addon dialog) đã bị thay bằng 2 màn khác hẳn
  → đặt số mới **C-17 Contracts**, **C-18 Event**, **C-19 Confirm Addon Contract (dialog)**; C-04..C-09 cũ đổi số
  liên tục thành **C-10..C-16** (không đổi ý nghĩa, chỉ dịch số).
- Manager: thêm **M-10..M-24** (15 màn mới hoặc đổi số: Coordination Sheet, Department Sheets, version-history
  dialog, Payments, report-operations dialog, Settlement Receipt, Coordination Board, task-detail dialog,
  Complaints, Complaint Detail, resolve dialog, Resource Calendar, Conflict Detail, Overdue Alerts, Event
  Resources). M-03 đổi tên "Create Event"→"Create Addon Contract" (Manager không còn tạo sự kiện mới, Accountant
  làm qua UC-13).
- Admin: thêm **A-03, A-05, A-06-08 gộp, A-20..A-37** (Halls, Packages, Service Categories, Addon Statistics,
  Events, **Contracts (A-25)**, Settlements, Assignments, **Payment Issues (A-28)**, Payment Account, Payment
  Logs, Suppliers, Resources, Supplier Payments, Coordination Task Rules, Audit Log, SePay Connection, Event
  Detail) — nhiều màn này trước đó hoàn toàn không có mã (`coordinationTaskRules`, `auditLogs`,
  `sepayConnection`, `contracts`, `settlements`, `assignments`, `paymentIssues`, `paymentAccount`, `paymentLogs`,
  `suppliers`, `resources`, `supplierPayments`, `addonStatistics`, `projects`, `project` trong `paths.js`).
- **A-25 và A-28 đã bị dùng trước trong văn bản UC-13/UC-15/UC-44/UC-45 (viết trước khi làm lại Screen List)** —
  giữ cố định 2 số này, xếp các số Admin còn lại xoay quanh 2 điểm cố định đó, không đánh số lại từ đầu (tránh
  phải sửa lại UC đã viết).
- Thêm 1 đoạn văn mới "Accountant screens": Accountant không có màn riêng, dùng lại các màn Admin đọc-được
  (A-20..A-33 + A-02..A-11 read-only) dưới root `/accountant/...` qua `useOfficePaths()`; trang chủ là A-25.
- Nguyên tắc xử lý: giống UC — **chỉ thêm số mới, không đánh số lại số đã dùng**, số cũ bị thay ý nghĩa thì để
  trống vĩnh viễn (ví dụ C-02/C-03 không dùng lại).
- Scripts: `.tmp_scratch/edit_customer_screens.js` (11 dòng), `edit_manager_screens.js` (22 dòng),
  `edit_admin_screens.js` (33 dòng), `insert_accountant_screens.js`. Sửa thêm 3 chỗ sót: `(M-22)`→`(M-04)` trong
  UC-42 (M-22 giờ là "Conflict Detail", không phải màn giao việc), `(C-xx)`→`(C-18)` trong UC-43 (placeholder
  chưa điền), 1 đoạn mô tả layout top bar Admin/Accountant.
- Mọi bước `[xml]` PowerShell hợp lệ, không có lỗi cấu trúc XML lần này. Rezip lại `WPSM_Report3_SRS_v9.docx`
  (84 entry). Đã gửi lại bản xác minh (không ảnh) qua Claude Docs, link cũ đã đưa người dùng vẫn dùng được (đã
  cập nhật nội dung tab, không tạo link mới): https://claude.ai/artifact/8QLYLUsfUgksz5UaPW6Frb

Còn thật sự chưa làm (sau mục 7.6):
- TOC của `v9.docx` vẫn cần Update Table/F9 bằng Word (không đổi so với 7.5).
- `tools/e2e/screenshots.js`, `WPSM_Report3_Screens.drawio` vẫn chưa làm, như mục 7.5.
- `WPSM_Report4_SDS_v5.docx` vẫn chưa kiểm tra lại số màn hình theo cùng cách này — rất có thể cũng lệch tương tự
  (SDS viết trước 13/12, paths.js đã đổi từ đó) — người dùng cần quyết định có làm lại không.

### 7.7 Sửa lại số UC của Report 4 (13/12/2026 đêm, sau khi người dùng nói "hoàn thành 2 report")

Đọc lại kỹ bảng "File cũ (số sai)" ở mục 2.6 (bảng đổi số làm hôm qua, dùng đích từ `SRS.txt`) và so với bảng số
thật 7.1 — phát hiện: **tên file GỐC (trước khi tôi đổi ở mục 2.6) đã khớp 100% với số thật của `v8.docx`** cho
toàn bộ 41 trường hợp, kể cả 5 trường hợp trước đó ghi "Thấp — cần xác nhận". Tức là việc đổi số ở mục 2.6 (dùng
`SRS.txt` sai) đã làm hỏng một bộ số đã ĐÚNG từ trước. Không cần suy luận lại từ đầu — chỉ cần lật lại đúng chiều.

**Đã sửa xong**:
- 82 file `.drawio` trong `Report 4/Diagram/Class Diagram` + `Sequence Diagram` (41 UC × 2 loại diagram): đổi lại
  số UC (cả tên file và nội dung `<diagram name>` + mọi tham chiếu chéo "xem UC-xx" bên trong) về đúng số thật
  7.1, dùng 1 dict thay thế 1-lần-duy-nhất (tránh lỗi tầng — xem bài học ở dưới). 9 file trước đây "(ngoài SRS)"
  (Manage Signed-in Devices, Manage Co-managers, View Audit Log, Manage Accounts, Record Stage Note, Cancel
  Event, Request Resource Exception, Upload Supplier Evidence, View Manager Dashboard) hoá ra đều là UC thật
  (UC-04/19/41/40/17/18/28/21/31) — bỏ nhãn "(ngoài SRS)", gắn đúng số UC vào tên file + nội dung.
  - UC-29 (trước đổi nhầm thành "UC-33-34"): giữ nguyên nội dung đã vẽ lại đúng (Giai đoạn 1), chỉ đổi nhãn về
    UC-29, đổi tên hiển thị theo đúng tiêu đề Report 3 đã chốt: "Report Operations Done and Settle".
  - UC-48/49/50/51 (số mới, sai do lấy từ đề xuất cũ trong `roles-and-settlement.md`) → đổi về UC-42/43/44/45
    đúng theo quyết định ở mục 7.2, UC-42 đổi tên thành "Accept or Refuse Event Assignment" khớp Report 3.
  - Bài học áp dụng: 1 lần sửa đã lỡ tay chạy 2 bước nối tiếp trong cùng vòng lặp file (bước gắn số cho file
    "ngoài SRS" rồi bước thay dict số chung) khiến 7 file bị số mới vừa gắn lại bị dict số chung "sửa" tiếp một
    lần nữa sai (ví dụ UC-04 bị dict đổi tiếp thành UC-06) — phát hiện bằng script so khớp tên file với nội dung
    `<diagram name>`, sửa tại chỗ bằng 1 lần thay số chính xác cho đúng 7 file đó. Kiểm tra lại: 0 lệch, UC-01..45
    đủ, không trùng, không thiếu.
  - `[xml]` PowerShell: 93/93 file hợp lệ.
- `WPSM_Report4_SDS_v5.docx`: cùng dict số áp cho `word/document.xml` (222 lần thay số UC đơn/ghép + 2 chỗ đổi
  hẳn tên UC-29/UC-42 trong văn xuôi, cộng 20 lần sửa đường dẫn "Source file" trỏ tới 10 file `.drawio` đã đổi
  tên ở trên). `[xml]` PowerShell hợp lệ. Rezip lại (132 entry, đúng số file gốc).

**Còn thật sự chưa làm (phát hiện khi đọc nội dung UC-13 để kiểm tra, không chỉ đổi số)**: 4 diagram UC-13 "Sign
Event and Record Deposit", UC-14 "Send Customer Credentials", UC-15 "Record Deposit Bank Receipt", UC-16 "Adjust
Booked Services" (8 file, Class+Sequence) **nội dung bên trong vẫn tả mô hình CŨ** (`ProjectEndpoints.POST
/projects` → `BookEvent.HandleAsync` tạo `WeddingProject` ngay — Manager tự đặt sự kiện trực tiếp), không phải mô
hình Kế toán lập hợp đồng nháp + gửi phiếu cọc hiện tại (đã viết đúng trong Report 3's UC-13/14/15/16). Đây là
cùng loại lỗi với UC-29 cũ trước khi được vẽ lại ở Giai đoạn 1 — chỉ đổi số không đủ, cần vẽ lại nội dung thật
(đọc `ContractDraftUseCases.cs`, `ContractDraftEndpoints.cs`, `DepositOptions.cs` để lấy đúng class/route). Đây
là việc còn lại rõ ràng, chưa làm, không gộp vào phần "đã xong" của task này.

**Đã làm xong (13/12/2026 đêm): sửa lại 8 trang diagram theo số thật mục 7.1/7.2**, cụ thể:
- `14. UC Admin`: UC-37→32, UC-38→33, UC-39-40→34 (gộp lại "Configure Event Policy", 1 UC không tách 2), UC-41→35,
  UC-42-43→36 (gộp "View Reports"), UC-44-45→37 (gộp "Oversee Events"), UC-46→38, UC-47→39; 4 ô "ngoài SRS" hoá ra
  là UC thật: Manage Signed-in Devices→UC-04, Manage Co-managers→UC-19, Manage Accounts→UC-40, View Audit Log→
  UC-41 (SRS.txt cũ dùng số khác cho các UC này nên trước đó tưởng không có mã — xác nhận lại bằng bảng 7.1).
- `12. UC Customer`: Manage Signed-in Devices→UC-04; View Event Overview→UC-05 (khớp đúng, bỏ "cần xác nhận");
  UC-04→06 (View Booked Services), UC-09→07 (Addon), UC-12→08 (Payments), UC-13→09 (Photos), UC-14→10 (Ratings),
  UC-15→11 (File Complaint), UC-16→12 (Track Complaint); Confirm Stage-2 Adjustment UC-49→43.
- `13. UC Manager`: Manage Signed-in Devices→UC-04, Record Stage Note→UC-17, Cancel Event→UC-18, Manage
  Co-managers→UC-19, Upload Supplier Evidence→UC-21, View Manager Dashboard→UC-31, Request Resource Exception→
  UC-28 (6 ô trước ghi "ngoài SRS" hoá ra là UC thật); UC-07-08→16, UC-22→20, UC-27-29→22, UC-30→24, UC-25→27,
  UC-28→23, UC-31→25, UC-32→26; "Report Operations Done (UC-33)"→"Report Operations Done and Settle (UC-29)";
  "Accept Event Assignment (UC-48)"→"Accept or Refuse Event Assignment (UC-42)".
- `18. UC Accountant`: UC-17-18 (x2)→UC-13/UC-15 đúng số thật; **gộp 2 ô "Approve Settlement Request (UC-33)" +
  "Issue Settlement Receipt (UC-34)" thành 1 ô "Report Operations Done and Settle (UC-29, shared with Manager)"**
  (xoá hẳn 1 cell + 1 cạnh, vì quyết định không tách UC-29 — xem 7.2); UC-48→"Assign or Reassign Manager (UC-42,
  shared with Manager)"; UC-50→44 (Payment Issue); UC-51→45 (SePay).
- `15. Screen Flow Customer` + `16. Screen Flow Manager`: 2 ghi chú rời (coordination tasks UC-30/31→UC-24/25;
  "Accept or refuse an assignment (UC-48...)"→UC-42).
- 4 mã UC sót trong trang BF (không phải trang UC/Screen Flow): BF nào đó có "Accept within 24h? (UC-48)"→UC-42,
  "Raise payment issue...— UC-50"→UC-44, "resolved (UC-50)"→UC-44, "Review escalation; decide (UC-46)"→UC-38.
- Kiểm tra cuối: script Node quét toàn bộ 19 trang — không trùng id, không cạnh (edge) trỏ tới id không tồn tại;
  quét toàn file — mã UC lớn nhất còn lại là UC-45, không còn mã nào > 45. `[xml]` PowerShell hợp lệ sau mỗi bước.
  `WPSM_Report3_Diagrams.drawio` coi như đúng số thật cho toàn bộ Giai đoạn 2 — vẫn chưa mở bằng draw.io để xem
  bằng mắt (máy này không có draw.io).

### 7.8 Vẽ lại nội dung thật UC-13/14/15/16 của Report 4 (13/12/2026 đêm, tiếp mục 7.7)

Mục 7.7 chỉ đổi SỐ, còn NỘI DUNG 8 file (Class + Sequence của UC-13/14/15/16) vẫn tả mô hình cũ (Manager tự đặt
sự kiện trực tiếp). Đã đọc trực tiếp code để vẽ lại đúng mô hình hiện tại (Kế toán lập hợp đồng nháp, phát hành
phiếu cọc, xác nhận đặt cọc mới tạo sự kiện):
- Đọc: `src/API/Endpoints/ContractDraftEndpoints.cs` (5 route: `POST/PUT /admin/contract-drafts`,
  `/{id}/issue`, `/change-option`, `/cancel`, `/confirm`), `src/Application/UseCases/ContractDrafts/
  ContractDraftUseCases.cs` (`SaveContractDraft`, `IssueDepositRequest`, `ChangeDepositOption`, `DraftConverter`,
  `ConfirmDeposit`, `ConvertPaidDeposit`, `CancelContractDraft`, `DraftCustomerAccount`), `src/Domain/Entities/
  ContractDraft.cs`, `src/Domain/Rules/ContractDraftPolicy.cs`, `src/Domain/Entities/Payments.cs`
  (`PaymentRequest`/`PaymentAccount`/`PaymentEvidence`), `src/Application/UseCases/EventStages/
  ServiceAdjustmentUseCases.cs` (4 use case Propose/Withdraw/Confirm/Reject cho UC-16/UC-43).
- Viết module dùng chung `drawio_helpers.js` (scratchpad) — tự tính chiều cao khung UML theo số dòng thành
  viên, các hàm `classBox`/`useEdge`/`assocEdge` cho class diagram và `lifeline`/`arrow`/`refFrame`/`altFrame`
  cho sequence diagram, theo đúng màu/kiểu đã dùng ở UC-29/UC-43 trước đó (không bịa kiểu mới).
- Kết quả 8 file (đổi tên file cho UC-13/UC-15 để khớp nội dung mới, UC-14/UC-16 giữ tên cũ vì tiêu đề không đổi):
  - `UC-13 - Prepare Contract Draft and Issue Deposit Request.drawio` (Class + Sequence): boundary
    `ContractDraftEndpoints`, control `SaveContractDraft`/`IssueDepositRequest`/`ChangeDepositOption`, entity
    `ContractDraft`/`PaymentRequest`/`PaymentAccount`.
  - `UC-15 - Confirm Deposit Paid, Create Event.drawio` (Class + Sequence): control `ConfirmDeposit`/
    `DraftConverter`/`EventCreator`, sequence có nhánh alt cho SePay tự khớp (→ ref UC-45) và tạo
    `ManagerAssignment` (→ ref UC-42).
  - `UC-14 - Send Customer Credentials.drawio` (Class + Sequence, tên không đổi): control `DraftCustomerAccount`
    (helper nội bộ, được gọi từ UC-13 hoặc UC-15 tuỳ luồng), entity `User`, interface `IPasswordService`/
    `IEventMessages`.
  - `UC-16 - Adjust Booked Services.drawio` (Class, tên không đổi): **phát hiện UC-43 "Confirm Stage-2
    Adjustment" (đã vẽ đúng ở Giai đoạn 1) dùng chung y nguyên mô hình entity/control với UC-16** (Propose/
    Withdraw là phía Manager, Confirm/Reject là phía Customer, cùng 1 bộ `ServiceAdjustment`/`WeddingProject`/
    policy/interface) — copy thẳng nội dung file UC-43, chỉ đổi tên hiển thị + id diagram, không vẽ lại từ đầu.
    Sequence diagram UC-16 vẽ mới (Manager sửa số lượng/thêm dịch vụ → `ProposeServiceAdjustment` → có thể
    `WithdrawServiceAdjustment` trước khi khách trả lời → ref UC-43).
- `[xml]` PowerShell: 8/8 file hợp lệ. **Chưa mở bằng draw.io để xem layout bằng mắt** (máy này không có
  draw.io) — chỉ xác nhận hợp lệ cú pháp XML, không xác nhận hình vẽ không chữ đè chữ.
- `WPSM_Report4_SDS_v5.docx`: sửa tiêu đề + đường dẫn "Source file" cho UC-13/UC-15 (tên file đổi, 2 lần/UC x 2
  loại = 8 chỗ), rồi thêm 1 đoạn chú thích đỏ nghiêng (đúng kiểu đã dùng cho UC-29 trước đó: `<w:i/><w:color
  w:val="C00000"/><w:sz w:val="18"/>`) ngay sau "Source file" của sequence diagram mỗi UC-13/14/15/16, nói rõ
  ảnh nhúng trong file Word vẫn là ảnh CŨ (máy này không có draw.io/LibreOffice để xuất PNG mới), và tóm tắt 1
  câu nội dung đã đổi — người đọc phải mở file `.drawio` nguồn mới thấy đúng. `[xml]` PowerShell hợp lệ, rezip
  lại (132 entry, mở lại bằng `ZipFile::OpenRead` thành công).
- **Việc UC-13/14/15/16 "nội dung stale" nêu ở mục 7.7 — coi như đã xong** theo đúng nghĩa: số đúng + nội dung
  đúng + đã validate XML + đã có chú thích rõ ràng cho phần ảnh Word chưa xuất lại được. Chưa làm: mở bằng
  draw.io để kiểm tra bằng mắt (không có công cụ), chưa xuất lại ảnh PNG nhúng vào docx (không có draw.io/
  LibreOffice), chưa cập nhật field "Table of Contents" của `v5.docx` (phải làm tay trong Word, F9).

## 9. Report 4 — xuất lại ảnh PNG thật và dọn các mục còn treo (14/12/2026, phiên mới)

Phát hiện đầu phiên: máy này **đã có sẵn** `C:\Program Files\draw.io\draw.io.exe` (CLI export) và
`C:\Program Files\LibreOffice` (mới cài 14/12 8:18, dùng để convert docx→PDF kiểm tra bằng mắt) — hai công cụ mà
mục 7.5/7.8/8 (và các dòng "chưa làm" ở `REPORT3-4-REFRESH.md`) từng ghi "máy này không có". Dùng để giải quyết
dứt điểm các việc còn treo của Report 4.

**Đã làm xong:**
- Xuất lại **97/97 file PNG** (scale=2) từ toàn bộ `Report 4/Diagram/` bằng
  `"C:\Program Files\draw.io\draw.io.exe" --export --page-index 1 --format png --scale 2` (mỗi `.drawio` 1 trang).
- Ghép đúng ảnh ↔ hyperlink "Source file" trong `WPSM_Report4_SDS_v5.docx` bằng thứ tự xuất hiện của
  `<a:blip r:embed>`/`<w:hyperlink>` trong `document.xml` (không suy từ rels Target, vì rels Target có thể stale —
  xem phát hiện dưới): **89 ảnh thay thế + 8 ảnh chèn mới = 97, khớp đủ, không ảnh nào dư/thiếu**.
- **Phát hiện lỗi thật** (không phải do phiên này gây ra): 8 hyperlink "Source file" của UC-42/43/44/45 (cả
  class+sequence) có **Target trong `document.xml.rels` vẫn trỏ tên file CŨ** (UC-48/49/50/51 — tên trước khi đổi
  số ở mục 7.7) dù **text hiển thị** đã đúng UC-42/43/44/45 — dead link ẩn, chỉ thấy khi đọc rels, không thấy khi
  đọc văn bản. Đã sửa cả 8 Target.
- Xoá 5 ghi chú đỏ "ảnh nhúng vẫn là ảnh cũ, máy này không có draw.io/LibreOffice" (mục 7.8) — không còn đúng,
  đã xuất ảnh mới cho toàn bộ UC-13/14/15/16/29.
- Sửa câu Change Log cũ mô tả sai hiện trạng ("UC-42..45 chưa có ảnh nhúng, UC-29 ảnh cũ-stale") thành mô tả
  đúng hiện trạng mới; thêm 1 dòng Change Log 14/12/2026 tóm tắt việc đã làm.
- Sửa 2 chỗ caption/text ghi sai **33 bảng** → đúng **48 bảng** (đếm trực tiếp `style="swimlane..."` trong
  `Figure 3 - Database Diagram.drawio` = 48, khớp 33 cũ + 15 mới thêm ở Giai đoạn 1 — câu cũ quên cập nhật số
  sau khi thêm bảng).
- Đóng gói thành `WPSM_Report4_SDS_v6.docx` (140 entry = 132 gốc + 8 media mới, 64.189.711 byte), convert bằng
  LibreOffice ra PDF (139 trang) để xem bằng mắt qua Chrome (máy không có pdftoppm/poppler — PDF.js của Chrome
  thay thế được). **Đã xác nhận bằng mắt**: trang 1 (bìa), 5 (Software Architecture), 7 (Package Diagram), 10
  (Database Diagram, caption "48 tables" đúng), 90/91/95 (UC-15/UC-29/UC-45, không còn ghi chú đỏ), 127/128
  (UC-42 class+sequence, ảnh mới chèn đúng, Source file link đúng UC-42), 134 (Event Status Life Cycle, Figure 87,
  ảnh mới), 139 (trang cuối, cấu trúc nguyên vẹn) — tất cả hiển thị đúng, không đè chữ, không lỗi cấu trúc.
- File chính thức mới: `docs/design/Report 4/Doc/WPSM_Report4_SDS_v6.docx` (giữ nguyên `v5.docx` làm lịch sử,
  không xoá).

**Vẫn còn (không đổi so với mục 7.8, không phụ thuộc công cụ):**
- TOC của `v6.docx` chưa tự refresh hiển thị (mở bằng Word, Ctrl+A rồi F9 — `w:settings.xml` đã có sẵn
  `<w:updateFields w:val="true"/>` nên Word sẽ tự hỏi cập nhật khi mở, không cần làm thủ công thêm).
- Chưa rà lại chữ "UC-xx" nằm rải rác trong NỘI DUNG từng file `.drawio` (mục 7.7 đã ghi chú việc này, chỉ sửa
  tên file/`<diagram name>`/tham chiếu chéo, chưa quét hết mọi nhãn trong thân hình vẽ).

## 10. Đối chiếu lại toàn bộ Report 3 + Report 4 với code thật (14/12/2026, theo yêu cầu "kiểm tra report3-4 và code")

Trước khi sửa tiếp, đã kiểm tra có hệ thống 6 điểm giữa `WPSM_Report3_SRS_v9.docx` (SRS), `WPSM_Report4_SDS_v6.docx`
(SDS) và code thật — **khớp tốt ở cả 6 điểm**, không cần sửa gì thêm:
1. Danh sách UC-01..45 (SRS 4.2) — khớp tên/mô tả với `ContractDraftUseCases`, `ServiceAdjustmentUseCases`,
   `AssignmentEndpoints`, `PaymentIssueUseCases`, `SepayReconcileJob`...
2. Actors (SRS 4.1) — Customer/Manager/Accountant/Admin khớp đúng 4 role thật trong `RequireRole(...)`.
3. Background Jobs (SRS 5.3 + SDS Part IV.2) — JOB-01/03/04/05/07/08/09/10/11/12, lịch cron khớp 100% `Program.cs`.
4. Database Design (SDS, 48 bảng) — đếm `grep -c "DbSet<" src/Infrastructure/Persistence/*.cs` = đúng 48, tên
   khớp từng bảng.
5. Screen Inventory (SRS 5.1.b) — mã G/C/M/A-xx khớp đúng route thật trong `paths.js`, kể cả nhóm Accountant dùng
   chung Admin (A-20..A-37, mục 7.6).
6. GBR-12 — câu luật khớp hành vi code (`/admin/projects/{code}` có thật, Admin xem được chi tiết dự án).

**Kiểm tra sâu hơn bằng script** (`extract_class_names.js`/`verify_class_names.js`,
`extract_seq_names.js`/`verify_seq_names.js` trong scratchpad): trích mọi tên class/interface trong 45 Class
Diagram và mọi lifeline/lệnh gọi trong 48 Sequence Diagram của Report 4, `grep -rlw` từng tên trong `src/` —
**0/0 tên bị thiếu** trên toàn bộ 97 file (vài "missing" là nhiễu artifact font-style như "«DB»DB (SQL)",
"«UI»Browser", không phải tên class thật). Kết luận: nội dung 36 UC "chỉ đổi số, chưa vẽ lại" (mục 2.6/7.7) thực
ra **đã tham chiếu đúng class/method thật đang chạy** — lo ngại trước đó về nội dung lỗi thời phần lớn không còn
đúng; các file gốc (trước đợt đổi số sai 13/12) đã được vẽ chính xác theo code từ khi tạo.

**Phát hiện thật duy nhất** (không phải ở diagram, mà ở VĂN BẢN THÂN `SDS v6.docx`): 9 UC đã có số thật theo mục
7.1 (UC-18 Cancel Event, UC-17 Record Stage Note, UC-31 View Manager Dashboard, UC-21 Upload Supplier Evidence,
UC-28 Request Resource Exception, UC-04 Manage Signed-in Devices, UC-19 Manage Co-managers, UC-40 Manage
Accounts, UC-41 View Audit Log) — tên file `.drawio` và "Source file" link đã đúng số, nhưng **tiêu đề chương,
tiêu đề mục con và caption hình trong văn bản SDS vẫn ghi "(ngoài SRS)" hoặc "(cần xác nhận)"**, không khớp với
`SRS v9.docx` (đã liệt kê đúng cả 9 UC này với số thật ở mục 4.2). Đây là tàn dư từ trước khi mục 7 phát hiện
`SRS.txt` sai nguồn (phần diagram đã sửa số ở mục 7.7, nhưng câu chữ quanh caption trong docx chưa được đồng bộ
theo).

**Đã sửa xong**: 26 vị trí trong `document.xml` của `v6.docx` (14 tiêu đề chương/mục, 20 caption hình `Figure
14/20/21/22/23/24/25/34/35/38/39/78/79/80/81/82/83/84/85`, 2 câu văn xuôi) — thêm đúng số UC, bỏ nhãn "(ngoài
SRS)"/"(cần xác nhận)". Giữ nguyên 1 chỗ "ngoài SRS" hợp lệ (mô tả bảng Suppliers, screen A-31, thật sự không có
UC). `[xml]` PowerShell hợp lệ sau khi sửa. Thêm 1 đoạn vào dòng Change Log 14/12/2026 ghi lại phát hiện và số
chỗ đã sửa. Đóng gói thành `WPSM_Report4_SDS_v7.docx` (140 entry, 64.190.054 byte — gần như không đổi so với v6
vì chỉ sửa chữ, không đổi ảnh). Convert PDF bằng LibreOffice, xác nhận bằng mắt qua Chrome ở 3 trang: 51 (2.3
UC-18 Cancel Event), 122 (Figure 81 UC-19 Manage Co-managers), 123 (15.3 UC-40 Manage Accounts (A-19)) — đúng cả
3. File chính thức mới: `docs/design/Report 4/Doc/WPSM_Report4_SDS_v7.docx` (giữ nguyên v5/v6 làm lịch sử).

## 11. Kiểm tra lại lần nữa (14/12/2026, theo yêu cầu "check lại lần nữa doc 3,4 xem còn lỗi gì không")

Sau khi có `v9.docx`/`v7.docx`, kiểm tra tiếp các phần CHƯA rà ở mục 10 — đối chiếu CHÉO giữa SRS và SDS (không
chỉ từng file với code), GBR-12 câu chữ chính xác, Permission Matrix, nội dung body UC-48..51, TOC staleness:

1. Đối chiếu chéo bảng UC-01..45 giữa SRS v9 (4.2 Use Cases) và SDS v7 — khớp tên/mô tả, kể cả 4 UC mới nhất
   (UC-42 Accept/Refuse Event Assignment, UC-43 Confirm Stage-2 Adjustment, UC-44 Handle Payment Issue, UC-45
   Reconcile SePay Transactions).
2. Bảng "Use cases: previous → current" trong SRS (mục lịch sử đổi số, dòng ~3630-3665, có nhắc UC-46..51) — đây
   là bảng mapping lịch sử hợp lệ, không phải lỗi còn sót.
3. GBR-12 — so câu chữ giữa SRS và SDS: nhất quán, khớp code thật `ProjectRepository.CanAccessAsync` (Admin/
   Accountant full access, Manager theo ManagerId/co-manager/pending handover, Customer theo CustomerId).
4. Permission Matrix (SRS, spot-check vài dòng: Event assignment Accept/refuse/hand over, Contract draft/deposit)
   — khớp đúng role thật trong `AssignmentEndpoints.cs`, `ContractDraftEndpoints.cs`.
5. 5 màn mockup (M-19, M-20, M-22, C-16, C-19) — vẫn có mặt đúng trong Screen List và caption hình của SRS v9,
   đánh dấu đúng "(mockup)", không bị quên.

**Phát hiện lỗi thật (SRS v9, chưa từng sửa ở các lượt trước vì các lượt trước chỉ sửa SDS)**: mục Background
Jobs (Part IV/5.3), job JOB-12 "Reconcile SePay Transactions" — câu mô tả "*Catch transactions the webhook
missed and re-match ones left pending (UC-51)*" dùng **số UC cũ trước đợt renumber 13/12/2026**; đúng phải là
**UC-45** (Reconcile SePay Transactions) — SDS v7 ở đúng vị trí tương ứng (JOB-12) đã ghi đúng "(UC-45)" từ
trước. Lý do bỏ sót: đây là văn bản thân bài (Part IV Background Jobs), không phải caption/tiêu đề chương nên
không nằm trong 26 vị trí đã quét ở mục 10 (phạm vi quét lúc đó chỉ nhắm vào SDS, không nhắm vào SRS).

**Đã sửa**: thay "(UC-51)" → "(UC-45)" tại đúng 1 vị trí (grep xác nhận chuỗi cũ chỉ xuất hiện 1 lần trước khi
sửa). `[xml]` PowerShell hợp lệ sau khi sửa. Đóng gói lại thành `WPSM_Report3_SRS_v10.docx` (162 entry,
35.527.712 byte — gần như không đổi so với v9 vì chỉ sửa 1 cụm số). File chính thức mới:
`docs/design/Report 3/Doc/WPSM_Report3_SRS_v10.docx` (giữ nguyên v9 trở về trước làm lịch sử).

**Chưa kiểm tra hết** (giới hạn phạm vi lượt này, không phải lỗi đã biết mà chưa sửa): chưa rà hết toàn bộ 42
dòng Permission Matrix với code (chỉ spot-check vài dòng); chưa mở bằng mắt qua PDF cho `v10.docx` (chỉ sửa 1
cụm số, không ảnh hưởng layout/ảnh nên không bắt buộc); TOC vẫn cần Word Update Table/F9 như đã biết.

## 12. Rà hết 42/42 dòng Permission Matrix (14/12/2026, theo yêu cầu "rà hết toàn bộ cho tôi")

Giao cho subagent fork đối chiếu từng dòng của bảng "4.4 Permission Matrix" (`v10.docx`) với `RequireRole`/route
group thật trong `src/API/Endpoints/*.cs`. **39/42 dòng khớp đúng** (bao gồm các dòng dễ nhầm: Contract draft
chỉ Accountant ghi, Event assignment accept/refuse=Manager còn reassign=Accountant, Resource calendar chỉ
Manager, Exception request decide chỉ Admin, cách dùng "View only" cho Admin ở dòng Payment issue — khớp đúng
comment trong `PaymentIssueEndpoints.cs:10`).

**3 lệch tìm thấy, đã sửa (người dùng xác nhận "sửa rồi báo cáo lại")** — cả 3 đều là sửa TÀI LIỆU cho khớp hành
vi code thật (đúng tinh thần của task này: đưa docs khớp hệ thống hiện tại, không đổi hành vi hệ thống):

1. **"Stage note | Add / view"** — giá trị Admin="View" không nằm trong thang Full/Restricted/No mà câu mở đầu
   bảng tự định nghĩa ("Rules are enforced on the server"). Đọc code: `EventFlowEndpoints.cs` cho route ghi
   stage note dùng `RequireRole("Manager","Admin")` — server **không chặn** Admin ghi, chỉ `ContractTab.jsx`
   (frontend) ẩn form với Admin. Câu khẳng định "enforced on the server" không đúng cho đúng 1 ngoại lệ này.
   **Đã sửa**: thêm vế ngoại lệ vào câu mở đầu bảng — "Rules are enforced on the server, except stage notes: the
   API lets Admin add them too, only the client hides the form from Admin." (không đổi giá trị cột, vì "View"
   vẫn mô tả đúng trải nghiệm thật của Admin qua giao diện).
2. **"Deposit request | View own (before the event exists)" — Admin="No"** — sai: `ContractDraftEndpoints.cs`
   dòng `office.MapGet("/contract-drafts"...)`/`office.MapGet("/contract-drafts/{id}"...)` cho nhóm `office`
   (Admin+Accountant) đọc **mọi** hợp đồng nháp, không giới hạn theo người tạo — đúng nghĩa "Full" theo định
   nghĩa đầu bảng ("Full = unrestricted"), không phải "No". **Đã sửa**: "No" → "Full".
3. **"Supplier evidence | Upload / view" — Accountant="View"** — sai: route xem minh chứng nhà cung cấp theo sự
   kiện (`EventFlowEndpoints.cs`, `staff.MapGet("/suppliers"...)`) chỉ `RequireRole("Manager","Admin")`, không có
   Accountant (nhóm Accountant có quyền ở `SupplierEndpoints.cs` là cho "Supplier payments" — chi phí trả nhà
   cung cấp — một màn khác, không phải minh chứng ảnh). **Đã sửa**: "View" → "No".

Sửa bằng cách tìm anchor duy nhất là `w14:paraId` của từng cell (paraId Word sinh ra là duy nhất toàn tài liệu,
xác nhận bằng grep đếm = 1 trước khi thay) thay vì thay chuỗi giá trị trần ("No"/"View" xuất hiện hàng nghìn lần
trong văn bản) — tránh sửa nhầm ô khác. `[xml]` PowerShell hợp lệ sau khi sửa; đọc lại 4 ô mỗi dòng bằng script
Node xác nhận đúng giá trị mới, không lệch ô. Đóng gói thành `WPSM_Report3_SRS_v11.docx` (162 entry, 35.527.772
byte). File chính thức mới: `docs/design/Report 3/Doc/WPSM_Report3_SRS_v11.docx` (giữ nguyên v10 trở về trước
làm lịch sử).

**Chưa kiểm tra**: hành vi runtime thật (chỉ đọc route/role tĩnh trong code, chưa chạy app gọi thật để xác nhận
Accountant bị 403 khi gọi `/projects/{id}/suppliers`); chưa mở `v11.docx` bằng mắt qua PDF (chỉ sửa chữ trong 1
câu + 2 ô bảng, không ảnh hưởng layout/ảnh nên không bắt buộc).

## 13. Rà các phần còn lại (GBR đầy đủ, MSG, field-level DB) và sửa lỗi MSG25 trong code (14/12/2026)

Theo yêu cầu "report 3,4 còn vấn đề gì nữa không", giao subagent fork rà nốt các phần chưa từng kiểm tra trong
toàn bộ task này: **GBR-01..20** (SRS v11 có 20 luật, không phải 15 như ghi nhận ban đầu — số đã cập nhật),
**MSG01..28** (28 mã, không phải 27), field-level của 1 bảng DB mẫu (`ContractDrafts`), field table 1 màn hình
mẫu (M-04).

**Kết quả: bản thân SRS v11/SDS v7 không có lỗi mới** — GBR-01..20 và MSG01..28 vẫn đúng với nghiệp vụ hiện tại;
`ContractDrafts` khớp chính xác từng cột với `ContractDraft.cs`; field table M-04 khớp `paths.js`.

**Phát hiện ở phía CODE (không phải docx)**: nhiều comment trong `.cs`/`.jsx` còn gắn số GBR theo một bản SRS cũ
hơn (ít luật hơn) — `ResourceAllocationPolicy.cs`/`ResourceRepository.cs` ghi "GBR-09" (đúng là GBR-15),
`PostEventPolicy.cs`/`Rating.Domain.cs`/`Settlement.Domain.cs` ghi "GBR-10" (đúng là GBR-16),
`CoordinationTaskPolicy.cs` ghi "GBR-06/07" (đúng là GBR-09), `DayOfTask.Domain.cs` ghi "GBR-07" (đúng là
GBR-10), `ReapproveBeoDialog.jsx`/`Beo/index.jsx` ghi "GBR-05" (đúng là GBR-08); GBR-17..20 không có tag nào
trong code dù logic đúng. Đây là lỗi truy vết (traceability) trong comment, không phải lỗi hành vi — **đã báo
người dùng, chưa sửa, chờ quyết định có cần sửa comment hay không** (việc này sửa file `.cs`/`.jsx`, ngoài phạm
vi "sửa Report 3/4").

**Phát hiện và đã sửa (theo yêu cầu "sửa lỗi 2")**: `PostEventPolicy.cs:52`, hàm `ValidateComplaint`, thông báo
lỗi "Vui lòng nhập nội dung mô tả khiếu nại" bị gắn nhầm tag "(MSG25)" — MSG25 theo SRS là toast **thành công**
gửi khiếu nại ("Đã gửi hồ sơ khiếu nại {code} thành công.", khớp đúng `CreateComplaint/index.jsx:61`). Grep lại
`docs/design/SRS.txt` dòng 2146 ("Empty description: refused (MSG02).") và dòng 2762 (định nghĩa MSG02 =
"Required field is empty") xác nhận mã đúng cho validate này là **MSG02**, không trùng với mã nào khác đang dùng
trong code (grep `MSG02` trong `src/` = 0 kết quả trước khi sửa). **Đã sửa**: đổi "(MSG25)" → "(MSG02)" tại dòng
52, đồng thời sửa doc-comment dòng 48 (trước ghi nhầm "(MSG25)" ngay trên hàm validate, nay ghi rõ "On success
the caller raises MSG25" để tránh hiểu nhầm lần sau). Build `src/Domain/Domain.csproj` (`-o` thư mục tạm, vì
process API đang chạy khóa `bin/` thật — đúng lesson L-03) — **0 lỗi**.

**Chưa sửa / chờ quyết định**: 5 nhóm comment GBR lỗi thời ở trên (nêu trong mục này) — cần người dùng xác nhận
trước khi sửa vì đụng vào file `.cs`/`.jsx` thật, không phải docx.
**Chưa kiểm tra**: field-level của 47/48 bảng DB còn lại; field table của các màn hình khác ngoài M-04; mục
"Other Requirements" (phi chức năng); phần lớn MSG01-24/27-28 (chỉ mô tả UI, khó grep trong code).

## 14. Sửa lỗi "Word không mở được Report 4" (14/12/2026)

Người dùng báo: mở `docs/design/Report 4/Doc/` trên Word (laptop) không xem được. Tái hiện lỗi thật bằng Word
COM Automation (`$word.Documents.Open($path, $false, $true)`): `WPSM_Report4_SDS_v5.docx`, `_v6.docx`, `_v7.docx`
đều báo lỗi "Word experienced an error trying to open the file" — chỉ `WPSM_Report4_SDS.docx` (bản gốc),
`_v2.docx`, `_v3.docx`, `_v4.docx` mở được. Lỗi phát sinh từ bước v4→v5 (lúc xuất lại ảnh PNG thật + sửa hyperlink
— mục 9), v6/v7 kế thừa nguyên lỗi đó.

**Đã loại trừ bằng kiểm tra tĩnh** (không phát hiện gì sai): zip integrity (140 entry, không trùng, không thiếu
`[Content_Types].xml`), toàn bộ 42 phần XML well-formed (`[xml]` PowerShell), mọi `r:id`/`r:embed` đều có target
tồn tại trong `.rels` (không thiếu, không trùng), `OpenXmlValidator` (SDK chính thức của Microsoft, bản 3.0.2)
không thấy khác biệt có ý nghĩa giữa v4 (mở được) và v5 (lỗi), cân bằng thẻ `w:tbl`/`w:tr`/`w:tc`/`w:p` giống hệt
nhau giữa v4 và v5 (không lệch mới), số lượng và vị trí `w:sectPr` giống hệt nhau (24 cái, đúng 23 trong `w:pPr`
của đoạn văn + 1 cuối `w:body`), thứ tự entry trong file zip (đã thử sắp lại theo chuẩn OPC, không giải quyết
được). Cô lập được: chỉ 2 phần đổi giữa v4↔v5 là `word/document.xml` và `word/_rels/document.xml.rels`; ghép
`document.xml` của v4 với `.rels` của v5 vẫn mở được → xác nhận lỗi nằm hoàn toàn trong nội dung `document.xml`,
không phải quan hệ tham chiếu.

Dùng bisection nhị phân (`diff -u` sinh 120 hunk giữa `document.xml` v4↔v5, áp từng tập hunk bằng `patch -p0
--fuzz=3`, đóng gói lại thành `.docx` test, mở bằng Word COM để xác nhận OK/FAIL) thu hẹp chính xác xuống **1
hunk duy nhất** — đúng đoạn thay thế mục "6.1 UC-07 Confirm Addon Contract" cũ bằng nội dung mới (15 bảng DB +
4 UC mới, khoảng 12.540 dòng chèn). Không xác định được chính xác byte/thẻ nào trong hunk đó gây lỗi cấu trúc
(không phải lỗi schema XML mà OpenXmlValidator hay "well-formed" bắt được).

**Cách sửa thực tế**: xác nhận LibreOffice (đã cài sẵn trên máy) đọc và convert được cả v5/v6/v7 sang PDF bình
thường — chứng tỏ file không hỏng hoàn toàn, chỉ có 1 kiểu cấu trúc mà bộ đọc của Word (nghiêm ngặt hơn) từ
chối còn LibreOffice bỏ qua được. Dùng `soffice --headless --convert-to docx` cho LibreOffice mở rồi lưu lại
`v7.docx` — thao tác này chuẩn hoá lại cấu trúc OOXML. Kết quả `WPSM_Report4_SDS_v8.docx` (62.857.887 byte):
**đã xác nhận mở được bằng Word COM Automation thật** (140 trang), và xác nhận không mất nội dung qua
`doc.InlineShapes.Count`=98, `doc.Tables.Count`=64, `doc.Content.Text.Length`=98.652 ký tự, còn đủ các tiêu đề
"PaymentIssues", "UC-07", "UC-48", "Change Log", "Confirm Addon Contract".

File chính thức mới: `docs/design/Report 4/Doc/WPSM_Report4_SDS_v8.docx` (giữ nguyên v7 trở về trước làm lịch
sử/bằng chứng debug). **Chưa xác định**: nguyên nhân gốc chính xác ở cấp thẻ XML nào trong hunk gây lỗi (chỉ xác
định đúng vùng, chưa đúng dòng) — không chặn vì đã có bản sửa xác nhận hoạt động thật trên Word.

## 15. Sửa 19 vị trí comment GBR sai số trong code + TOC v8.docx (14/12/2026, theo "tiếp tục sửa")

Mục 13 phát hiện 5 nhóm comment `.cs`/`.jsx` gắn số GBR cũ (chờ quyết định). Trước khi sửa, xác minh lại bằng
cách đọc trực tiếp `WPSM_Report3_SRS_v11.docx` (không dùng `SRS.txt` vì đã biết stale — chỉ 15/20 luật, xuất từ
bản 29/10/2026) qua `unzip -j` lấy `word/document.xml` rồi strip tag bằng Node: xác nhận v11.docx có đúng
**20 luật GBR-01..20**, nội dung GBR-08/09/10/15/16 (mới) khớp chính xác với nội dung code đang gắn nhầm
GBR-05/06-07/07/09/10 (cũ) — xác nhận mục 13 đúng, không phải lỗi của fork trước. Đồng thời xác nhận GBR-01/02/03
(`EventBookingPolicy.cs`), GBR-11/12/14 không cần sửa (số cũ = số mới trùng khớp).

**Đã sửa 26 dòng trong 16 file** (comment/thông báo, không đổi hành vi): `GBR-09`→`GBR-15` (12 lần: `ResourceAllocationPolicy.cs` x2, `ResourceRepository.cs` x2, `OperationsContracts.cs`, `ResourceAllocationUseCases.cs`,
`ResourceAllocation.Domain.cs`, `HallGrid.jsx`, `ResourceGrid.jsx` x2, `ResolveCard.jsx` x2); `GBR-10`→`GBR-16`
(10 lần: `CustomerEndpoints.cs`, `IComplaintRatingRepository.cs`, `PostEventUseCases.cs`, `Ratings/index.jsx`,
`Rating.Domain.cs`, `Settlement.Domain.cs`, `PostEventPolicy.cs` x4); `GBR-06`/`GBR-07`→`GBR-09`/`GBR-10` cùng
lúc trong `CoordinationTaskPolicy.cs` (1 dòng, 2 mã); `GBR-07`→`GBR-10` riêng (2 lần: `DayOfTask.Domain.cs` x2);
`GBR-05`→`GBR-08` (2 lần: `ReapproveBeoDialog.jsx`, `Beo/index.jsx`). Build `dotnet build WPSM.sln` — **0 lỗi**.
Grep lại toàn repo: không còn `GBR-09`/`GBR-10` sai ngữ cảnh sót lại (chỉ còn đúng 2 dòng `GBR-10` mới, nghĩa
overdue, trong `DayOfTask.Domain.cs`).

Đồng thời thử cập nhật TOC (mục lục) của `v8.docx` bằng Word COM Automation (`doc.Fields.Update()`,
`TablesOfContents.Update()`) — **tiến trình Word bị treo** (CPU không tăng trong nhiều phút, nghi do hộp thoại
ẩn khi Word mở lại file do LibreOffice tạo). Bỏ cách này, giữ nguyên: người dùng tự bấm Ctrl+A → F9 khi mở file
(không phải lỗi nội dung). File `v8.docx` không bị ảnh hưởng (mtime không đổi, tiến trình treo chưa kịp Save).

## 16. Sửa 2 lỗi thật phát hiện qua rà sâu field-level (14/12/2026, theo "tiếp tục sửa")

Giao fork rà nốt field-level 47/48 bảng DB còn lại, field table màn hình (không áp dụng cho Report 4 — khái
niệm này chỉ có ở Report 3/SRS), mục "Other Requirements", và các mã MSG còn lại trong `v8.docx`. Kết quả 2 lỗi
thật:

1. **Bảng `3.29 Complaints`**: liệt kê 3 cột không tồn tại trong code — `EscalatedAt`, `ResolvedAt`, `ResolvedBy`.
   `src/Domain/Entities/Complaint.cs` chỉ có `EscalationNote`/`ResolutionNote` (text), không có timestamp/actor
   riêng cho escalate/resolve. Đã xóa đúng 3 dòng bảng (`<w:tr>`) tương ứng trong `document.xml` (tìm bằng Node,
   xác nhận đúng thuộc bảng Complaints qua text "3.29 Complaints" ở gần trước đó, không đụng tới 1 dòng khác
   cùng tên cột `ResolvedAt, ResolvedBy, Resolution` thuộc bảng `PaymentIssues` — bảng này THẬT SỰ có 3 cột đó
   cho việc đóng issue, không phải lỗi).
2. **Mục III.1.2 "Authorization & RBAC Implementation", dòng Roles**: ghi "Admin, Manager, Customer" — thiếu
   **Accountant**. CHECK constraint thật (`RolesSplit.cs:22`) có 4 vai trò: Admin, Accountant, Manager, Customer.
   Đã sửa câu thành "Admin, Accountant, Manager, Customer (...)".

**Kết quả rà soát sạch (không sửa)**: 46/47 bảng DB còn lại khớp đúng; field table theo màn hình không áp dụng
cho Report 4 (SDS không có khái niệm này, chỉ Report 3/SRS có); 8 mã MSG đang dùng trong code (MSG01, 03, 08,
10, 16, 18, 25, 26) khớp đúng SRS v11; các mã MSG còn lại không gắn trong code (chỉ text UI tĩnh), không kiểm
được qua grep.

Sửa xong: validate `[xml]` PowerShell OK, đóng gói lại (233 entry — nhiều hơn 140 vì LibreOffice thêm phần khi
lưu lại ở mục 14 — không phải lỗi), **test mở bằng Word COM Automation thật: OK, 140 trang, 98.578 ký tự** (giảm
đúng ~74 ký tự so với v8 sau khi xóa 3 tên cột + 2 kiểu dữ liệu, thêm "Accountant, " — khớp kỳ vọng, xác nhận
không mất nội dung khác). File chính thức mới: `docs/design/Report 4/Doc/WPSM_Report4_SDS_v9.docx` (giữ nguyên
v8 làm lịch sử).

## 17. Check lại lần nữa toàn bộ doc 3/4 với code (14/12/2026, theo "check lại doc 3,4 code đã khớp nhau chưa")

Grep lại `GBR-` trong `tests/` (chưa rà ở mục 15) — tìm thêm 2 chỗ sót: `tests/Tests/PostEventTests.cs:14`
("GBR-10"→"GBR-16") và `tests/Tests/ResourceAllocationTests.cs:15` ("GBR-09"→"GBR-15"), cùng loại lỗi đã sửa ở
mục 15 nhưng bỏ sót vì lần đó chỉ grep `src/`. Đã sửa cả 2.

**Phát hiện lỗi thật (tự mình gây ra, chưa phát hiện trước đó)**: sau khi chạy `dotnet test WPSM.sln` để xác
nhận không hỏng gì (build `-o` thư mục tạm vì API đang chạy khóa `bin/` — lesson L-03), phát hiện
`Tests.PostEventTests.A_complaint_comes_after_the_event_and_its_code_skips_codes_already_taken` **FAIL**: test
vẫn assert chuỗi lỗi chứa "MSG25", nhưng lượt sửa "MSG25→MSG02" trong `PostEventPolicy.cs` ở mục 13 (theo yêu
cầu "sửa lỗi 2") đã đổi message thật, không cập nhật test — lúc đó tôi chỉ build (0 lỗi), **không chạy
`dotnet test`** nên không phát hiện ngay. Đã sửa assertion test đúng "MSG02". Chạy lại toàn bộ:
**`dotnet test tests/Tests/Tests.csproj` — 353/353 pass, 0 fail.**

**Phát hiện phụ, không sửa (ngoài phạm vi)**: `tests/fe02.specification.ps1` và `tests/fe05.change-request.ps1`
(gốc 18/11/2026) là script test **CŨ cho SQL Server LocalDB** (CR ticket, PriceFrame, Master Roadmap — mô hình
đã bỏ), không nằm trong `tools/e2e/run.ps1` hiện tại (đã chuyển hẳn sang PostgreSQL — lesson L-26) — có vẻ là
test mồ côi (orphan), không còn chạy được/không còn chạy. Giữ nguyên GBR cũ trong 2 file này vì sửa tag không
có ý nghĩa gì khi cả file đã lỗi thời; **chưa quyết định xóa hay giữ** — cần người dùng xác nhận.

Ngoài 2 phát hiện trên, không tìm thêm lệch nào mới giữa doc 3/4 và code — các phần đã rà ở mục 10-16 (UC, GBR,
MSG, Permission Matrix, field-level DB, Other Requirements) vẫn đúng.
