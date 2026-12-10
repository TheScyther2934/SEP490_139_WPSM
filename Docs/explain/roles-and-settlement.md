# [ROLES-PAYMENT] Bốn vai trò và phiếu tất toán

**Trạng thái:** ✅ Xong bước 3–7, đã test thủ công trên Chrome cả 9 luồng theo kế hoạch 2026-12-07 trên database chính (qua API test riêng cổng 5310), log ở `tools/e2e/manual-runs/`. Cả 6/6 điểm phát hiện lúc test đã sửa 09/12 (mục "Sửa 09/12" ở dưới) · **Ngày:** 2026-12-08, sửa bug 2026-12-09 · **Tài liệu:** UC-33, UC-34, JOB-06, M-12, M-13, C-10, A-19, GBR-12, SRS 4.1 Actors (luồng mới chưa có trong SRS/SDS, đoạn dán vào docx ở mục [Đề xuất sửa SRS / SDS](#đề-xuất-sửa-srs--sds-dán-vào-report-3-và-4))

## Chức năng này làm gì
Hệ thống có bốn vai trò:
- **Admin**: quản lý hệ thống, tài khoản, danh mục và giá; xem hợp đồng và tiền nhưng không thao tác.
- **Kế toán**: lập hợp đồng, phiếu cọc, phiếu tất toán; thu tiền.
- **Quản lý**: điều hành sự kiện.
- **Khách hàng**.

"Super Admin" (cờ `IsSuperAdmin`) đã bỏ.

Tất toán không còn do job tự phát hành theo ngày, và Quản lý không còn ghi tiền:
1. Quản lý phụ trách bấm **Báo đã điều hành xong**.
2. Hệ thống lập phiếu tất toán `MSKTT…` ở trạng thái Nháp.
3. Kế toán **duyệt**, khi đó khách nhận phiếu kèm mã QR SePay. Hoặc kế toán **trả lại** kèm lý do.
4. Khách chuyển khoản (SePay tự khớp) hoặc trả tiền mặt (chỉ kế toán ghi).
5. Sự kiện chuyển sang Đã tất toán, có biên nhận PDF.

## Luồng xử lý
```text
Quản lý (M-13) ─POST /projects/{code}/settlement/report-done─▶ ReportOperationsDone ─▶ PaymentRequest(Kind=Settlement, Draft) + báo Kế toán
Kế toán (/accountant/settlements/{id}) ─POST /admin/settlements/{id}/approve─▶ ApproveSettlementRequest ─▶ Issued (chép tài khoản nhận tiền),
        SettlementInvoice + dòng Payments "Due", thông báo + email QR cho khách
                                       ─POST …/return {reason}─▶ ReturnSettlementRequest ─▶ Cancelled ("Kế toán trả lại: …"), báo Quản lý
SePay ─POST /webhooks/sepay─▶ MatchBankTransaction (đủ tiền ⇒ Paid, thừa ⇒ vấn đề Overpaid, thiếu ⇒ vấn đề Underpaid)
        ─▶ MatchResult.PaidSettlementRequestId ─▶ CompletePaidSettlement (scope riêng)
Kế toán ─POST /admin/settlements/{id}/cash (multipart)─▶ CollectSettlementCash ─▶ ConfirmCash ─▶ SettlementCompletion
SettlementCompletion: lưu biên nhận PDF trước ─▶ Payments "Paid" (có ReceiptFilePath) ─▶ hóa đơn Paid ─▶ sự kiện Settled ─▶ báo mọi bên, SignalR
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/AccountPolicy.cs` | Bốn vai trò, `ParseStaffRole`, `EnsureCanChangeRole`, `EnsureCanLock` | Không ai tự đổi vai trò hay tự khóa mình. Admin hoạt động cuối cùng không bị hạ quyền hay khóa (`otherActiveAdmins`). |
| `src/Infrastructure/Persistence/Migrations/20261207052715_RolesSplit.cs` | CHECK `CK_Users_Role` có thêm `Accountant`; Admin cũ không có cờ chuyển thành Accountant; bỏ cột `IsSuperAdmin` | `Down` khôi phục cờ. Đã thử Up → Down → Up trên `wpsm_verify`. |
| `src/Infrastructure/Identity/AdminBootstrap.cs` | Khi chưa có Admin hoạt động: nâng Kế toán có email `Wpsm:AdminEmail` (hoặc `Wpsm:SuperAdminEmail` cũ) thành Admin | Đã có Admin thì cấu hình này không làm gì, nên không tạo Admin ngầm được. |
| `src/API/Endpoints/EndpointHelpers.cs`, `*Endpoints.cs` | `Office = [Admin, Accountant]` cho màn cả hai cùng đọc | URL API giữ nguyên, chỉ đổi quyền. Hợp đồng: GET cho Office, ghi chỉ Kế toán. |
| `src/Client/src/routes/paths.js` (`office(root)`), `hooks/useOfficePaths.js`, `layouts/AccountantLayout.jsx` | Kế toán có khu `/accountant/...` dùng chung trang với `/admin/...` | Trang dùng `useOfficePaths()` để link đúng khu; `useIsAccountant()` ẩn nút thao tác với Admin. Nhánh `/admin` không có trang lập/sửa hợp đồng. |
| `src/Domain/Rules/SettlementRequestPolicy.cs` | Ai báo xong, khi nào; duyệt cần tài khoản nhận tiền; trả lại cần lý do ≥ 5 ký tự; tiền mặt chỉ cho phiếu đã gửi, đúng số tiền | Người đồng điều hành chỉ xem, nên không báo được (`project.ManagerId == userId`). |
| `src/Domain/Entities/Payments.Domain.cs` | `NewSettlementDraft`, `ApproveSettlement`, `ReturnSettlement` | Phiếu bị trả lại lưu là `Cancelled` để chỉ mục `UQ_PaymentRequests_OpenPerKind` cho phép báo lại. |
| `src/Application/UseCases/Settlement/SettlementRequestUseCases.cs` | 5 use case và `SettlementCompletion` | Lúc duyệt tính lại số tiền, nhật ký ghi cả số lúc báo xong nếu khác. |
| `src/Infrastructure/UseCases/SettlementStore.cs` (`StorePaidSettlementReceiptAsync`) | Biên nhận PDF có khoản đang thu | **L-31**: `CK_Payment_Paid` đòi chuyển khoản có `ReceiptFilePath` ngay lần lưu "Paid" đầu tiên. Vì vậy PDF được lưu khi dòng còn "Due", sau đó mới ghi "Paid" kèm khóa tệp. |
| `src/Application/UseCases/Payments/BankWebhookUseCases.cs` | `MatchResult(PaidDraftId, PaidSettlementRequestId)` | Phiếu chưa duyệt (Nháp) mà có tiền vào thì ghi vấn đề, không tự khớp. Thừa tiền dùng chung `FlagOverpaid` với phiếu cọc. |
| `src/API/Endpoints/SepayWebhookEndpoints.cs` | `CompleteSettlementAsync` chạy trong scope riêng | Lỗi lúc tất toán không làm hỏng giao dịch đã khớp, và SePay vẫn nhận `success`. |
| `src/Infrastructure/Persistence/Repositories/SettlementRequestReads.cs` | Danh sách, chi tiết (số tiền, QR, nhật ký), phiếu mới nhất của sự kiện | Khách chỉ thấy phiếu đã gửi; QR chỉ có khi phiếu `Issued`. |
| `src/Client/src/pages/admin/Settlements`, `SettlementDetail` | Màn Tất toán (Kế toán thao tác, Admin xem) | `CashDialog` bắt gõ lại số tiền. Trang tự cập nhật qua `usePaymentEvents` (SignalR). |
| `src/Client/src/pages/manager/Payments/components/SettlementRequestCard.jsx` | Thẻ phiếu tất toán ở M-13 | Đã bỏ nút "Ghi nhận tất toán" và `RecordPaymentDialog`. |
| `src/Client/src/pages/customer/Payments/components/SettlementTransferCard.jsx` | C-10: QR, tài khoản, nội dung chuyển khoản | Trang tự chuyển sang "Đã tất toán" khi SePay báo. |

Đã bỏ:
- `RecordSettlement` và `POST /projects/{code}/payments/record`;
- `IssueSettlementInvoices`, `FinalSettlementJob` (JOB-06), `IFinalSettlementService`;
- lịch Hangfire `job-06-final-settlement`, nay được xóa khi API khởi động;
- nút phát hành biên nhận của Quản lý. `POST /settlement/receipt` giờ chỉ dành cho Kế toán, dùng khi không còn khoản phải thu.

## Bước 4: vấn đề thanh toán
Khi đối chiếu giao dịch SePay gặp chuyện bất thường (không có mã phiếu, chuyển thiếu, chuyển thừa, tiền vào phiếu đã hủy), hệ thống mở một **vấn đề thanh toán**. Kế toán xử lý ở màn `/accountant/payment-issues`; Admin chỉ xem ở `/admin/payment-issues`.

Kế toán làm được:
- **Nhận xử lý**: vấn đề chuyển sang "Đang xử lý", hiện tên người xử lý để hai người không làm trùng.
- **Thêm chứng từ**: ảnh hoặc PDF (sao kê, ảnh khách gửi). Tệp lưu theo sự kiện nếu có, nếu chưa có sự kiện thì lưu ở `payment-issues/{id}`.
- **Gán vào phiếu**: khách gõ sai mã hoặc chuyển hai lần. Gộp được nhiều giao dịch chưa khớp, tổng phải đủ số tiền của phiếu (không nhận trả từng phần). Thừa thì phiếu vẫn được trả và hệ thống mở vấn đề "Khách chuyển thừa". Sau khi gán, phiếu cọc tạo sự kiện (nếu đã có hợp đồng ký), phiếu tất toán chuyển sự kiện sang Đã tất toán, giống khớp tự động.
- **Đã hoàn tiền**: chuyển trả khách từ ngân hàng rồi ghi lại, bắt buộc có chứng từ và gõ đúng số tiền phải hoàn. Tiền thừa của phiếu: phiếu chuyển sang "đã hoàn". Tiền không thuộc phiếu nào: giao dịch được để riêng (`Ignored`).
- **Đóng vấn đề**: ghi cách xử lý ít nhất 10 ký tự (`CK_PaymentIssues_Resolved`). Vấn đề đã đóng không mở lại.
- **Mở vấn đề tay**: chỉ các loại khách báo hoặc kế toán tự thấy (khách báo đã chuyển mà chưa thấy tiền, lệch số tiền, giao dịch bị hoàn, xác nhận tay chưa thấy tiền, tiền vào chưa khớp). Các loại hệ thống tự mở thì không mở tay được.

Vấn đề **nghiêm trọng** chưa đóng sau 24 giờ được nhắc mọi kế toán, mỗi ngày tối đa một lần (job Hangfire `job-10-payment-issue-reminders`, chạy mỗi giờ).

Code:
- `src/Domain/Rules/PaymentIssuePolicy.cs`: nhãn loại, loại mở tay, điều kiện gán, hoàn tiền, nhắc.
- `src/Domain/Entities/Payments.Domain.cs`: `PaymentIssue.Open/Resolve/Take`, `PaymentRequest.PayByAssignedTransfers/MarkRefunded`.
- `src/Application/UseCases/Payments/PaymentIssueUseCases.cs`: `OpenPaymentIssue`, `TakePaymentIssue`, `AddPaymentIssueEvidence`, `ResolvePaymentIssue`, `AssignTransferToRequest`, `RecordPaymentRefund`, `RemindCriticalPaymentIssues`.
- `src/Infrastructure/UseCases/PaymentIssueStore.cs` (store, thông báo), `Persistence/Repositories/PaymentIssueReads.cs` (danh sách, chi tiết), `Jobs/PaymentIssueReminderJob.cs`.
- `src/API/Endpoints/PaymentIssueEndpoints.cs`: `/admin/payment-issues` (GET cho Admin và Kế toán; POST mở, take, evidence, resolve, assign, refund chỉ Kế toán).
- Client: `pages/admin/PaymentIssues`, `pages/admin/PaymentIssueDetail` (dùng chung hai khu, nút chỉ hiện với Kế toán).

## Bước 6: khách xác nhận điều chỉnh giai đoạn 2
Trước đây Quản lý sửa dịch vụ là áp dụng ngay. Nay việc sửa chỉ tạo **đề xuất điều chỉnh** (bảng mới `ServiceAdjustments`, migration `20261207063627_ServiceAdjustments`):
- Quản lý sửa dịch vụ như cũ ở màn Dịch vụ, bấm "Gửi đề xuất cho khách" và ghi chú. Dịch vụ của sự kiện **chưa đổi**. Khách nhận thông báo và email.
- Mỗi sự kiện chỉ có một đề xuất đang chờ (chỉ mục duy nhất `UX_ServiceAdjustments_Pending`). Gửi đề xuất mới thì đề xuất cũ chuyển "Đã rút lại". Quản lý cũng rút lại được.
- Khách xem ở trang Dịch vụ đã đặt: từng dòng ghi Thêm / Bỏ / Sửa (kèm số cũ) và tổng cũ → mới. Bấm "Tôi đồng ý điều chỉnh" thì hệ thống kiểm tra lại (còn trong hạn, dịch vụ còn bán, giá trong khung, không dưới mức sàn) rồi mới đổi dịch vụ, ghi ghi chú giai đoạn (tổng trước/sau), báo người phụ trách và **mọi kế toán** (tổng cũ → mới). Không đồng ý thì phải ghi lý do (ít nhất 5 ký tự), dịch vụ giữ nguyên.
- Đề xuất khách chưa trả lời **hết hiệu lực ở ngày khóa**: job khóa (JOB-01) chuyển sang "Hết hiệu lực"; khách bấm xác nhận vào ngày khóa trở đi cũng bị từ chối.
- URL giữ nguyên: `PUT /projects/{code}/specification` giờ tạo đề xuất. Mới: `GET /projects/{code}/adjustments` (Quản lý, Admin, Kế toán), `POST /projects/{code}/adjustments/withdraw` (Quản lý), `GET /customer/adjustments`, `POST /customer/adjustments/{id}/confirm|reject` (Khách).

Code: `Domain/Entities/ServiceAdjustment.cs`, `Domain/Rules/ServiceAdjustmentPolicy.cs`, `Application/UseCases/EventStages/ServiceAdjustmentUseCases.cs` (thay `AdjustServices`), `Infrastructure/UseCases/ServiceAdjustmentStore.cs`, `Persistence/Repositories/ServiceAdjustmentReads.cs`; client `components/AdjustmentLines.jsx`, `pages/manager/Specification/components/ProposalPanel.jsx`, `pages/customer/BookedEvent/components/AdjustmentProposals.jsx`.

Email báo khách dùng loại `Reminder` và thông báo dùng `Stage reminder`, vì CHECK `CK_EmailOutbox_Kind` / `CK_Notifications_Type` chỉ nhận các giá trị có sẵn (L-30).

## Bước 5: quản lý nhận sự kiện trong 24 giờ, bàn giao
Khi khách đặt cọc xong và sự kiện được tạo, quản lý mà kế toán chọn **chưa phụ trách ngay**: họ nhận một yêu cầu (bảng mới `ManagerAssignments`, migration `20261207065519_ManagerAssignments`) và có **24 giờ** để nhận hoặc từ chối. Cột mới `WeddingProjects.AwaitingManagerSince`: có giá trị là còn chờ người nhận, `null` là đã có người nhận.
- **Trước khi nhận**, sự kiện chỉ xem được. Mọi thao tác ghi (POST/PUT/DELETE) của Quản lý trên `/projects/{code}/...` bị chặn 403 kèm lý do, ở một middleware trong `src/API/Program.cs` (gọi `IOperatorGate`). Riêng `/assignment` và `/handover` không bị chặn.
- **Từ chối** phải ghi lý do (ít nhất 5 ký tự). Từ chối, hoặc quá 24 giờ (job `job-11-manager-assignments` chạy 15 phút một lần), thì yêu cầu đóng lại và mọi kế toán được báo. Kế toán vào màn **Phân công** (`/accountant/assignments`) chọn quản lý khác; người mới lại có 24 giờ. Kế toán chỉ giao lại được khi chưa ai nhận; Admin chỉ xem màn này.
- **Bàn giao sau khi đã nhận**: chỉ người phụ trách làm được, phải ghi lý do và chọn người nhận. Người nhận cũng có 24 giờ để nhận. Trong lúc chờ, người cũ vẫn phụ trách và rút lại được. Người nhận đồng ý thì `ManagerId` chuyển sang họ; dòng Primary cũ ở `ProjectManagers` đổi thành CoManager rồi đóng lại (vì `CK_ProjectManagers_PrimaryKept` không cho đóng dòng Primary), và người cũ mất quyền.
- **Người đồng điều hành** chỉ xem: banner ghi rõ, các thao tác ghi bị chặn như trên.
- Giao diện: banner trên đầu trang sự kiện (`components/AssignmentBanner.jsx`: Nhận, Từ chối, Bàn giao, Rút yêu cầu); thẻ "Chờ bạn nhận" trên bảng điều khiển Quản lý; màn Phân công của Kế toán (`pages/admin/Assignments`, dùng chung `components/HandoverDialog.jsx`).
- Dữ liệu cũ và sự kiện seed có `AwaitingManagerSince = null`, tức coi như đã nhận, nên không bị chặn.

Code: `Domain/Entities/ManagerAssignment.cs` (kèm `WeddingProject.ChangeManagerInCharge`), `Domain/Rules/ManagerAssignmentPolicy.cs`, `Application/UseCases/Assignments/ManagerAssignmentUseCases.cs` (`AcceptManagerAssignment`, `RefuseManagerAssignment`, `ReassignManager`, `RequestHandover`, `CancelHandover`, `ExpireManagerAssignments`), `Infrastructure/UseCases/ManagerAssignmentStore.cs`, `Persistence/Repositories/ManagerAssignmentReads.cs`, `Jobs/ManagerAssignmentJob.cs`, `API/Endpoints/AssignmentEndpoints.cs`. Phiếu cọc chuyển thành sự kiện (`DraftConverter`) tạo yêu cầu đầu tiên.

## Bước 3: đối soát SePay mỗi giờ
Webhook SePay có thể bị lỡ (máy chủ tắt, mạng lỗi quá 8 lần gửi lại). Job `job-12-sepay-reconcile` chạy phút thứ 5 mỗi giờ, hỏi SePay các giao dịch 48 giờ gần nhất trên từng tài khoản nhận tiền:
- Giao dịch chưa có (so theo mã giao dịch SePay) được lưu như webhook, ghi `Source = Reconcile`, rồi khớp phiếu như thường. Phiếu cọc thì tạo sự kiện, phiếu tất toán thì tất toán. Chạy lại không thêm gì.
- Giao dịch đã lưu nhưng còn `Pending` hơn 5 phút (khớp bị lỗi sau webhook) cũng được khớp lại.
- Mỗi lần chạy ghi một dòng `ReconcileRun` vào nhật ký thanh toán. Thiếu token hoặc SePay không trả lời thì ghi "không chạy được" và lý do.
- Kế toán bấm **Đối soát ngay** ở màn Vấn đề thanh toán; màn này hiện lần chạy gần nhất cho cả Admin (Admin không có nút).
- Khớp và các bước sau đó dùng chung `Infrastructure/Payments/BankTransactionProcessor.cs` cho webhook, job và nút bấm. Mỗi bước chạy trong scope riêng, nên lỗi lúc tạo sự kiện không làm hỏng giao dịch đã khớp.

Code: `Application/UseCases/Payments/ReconcileSepay.cs`, `ISepayClient.GetTransactionsAsync` trong `Infrastructure/Payments/SepayInfrastructure.cs` (`GET transactions?account_number=&transaction_date_min=`, tối đa 5 trang × 100), `BankTransactionStore` (`IReconcileStore`), `Jobs/SepayReconcileJob.cs`, `POST|GET /admin/payment-issues/reconcile`, client `pages/admin/PaymentIssues/components/ReconcileBar.jsx`.

## Quy tắc nghiệp vụ và quyền
| Việc | Admin | Kế toán | Quản lý | Khách |
|---|---|---|---|---|
| Tài khoản, nhật ký hệ thống, danh mục, giá, chính sách, kết nối SePay, đổi tài khoản nhận tiền | ✔ | ✘ | ✘ | ✘ |
| Xem hợp đồng, phiếu tất toán, nhật ký thanh toán, tài khoản nhận tiền, sự kiện, báo cáo | ✔ | ✔ | ✘ | ✘ |
| Lập/sửa hợp đồng, phiếu cọc, duyệt/trả lại tất toán, thu tiền mặt | ✘ | ✔ | ✘ | ✘ |
| Xử lý vấn đề thanh toán (gán tiền, hoàn tiền, đóng, mở tay) | ✘ (chỉ xem) | ✔ | ✘ | ✘ |
| Gửi / rút lại đề xuất điều chỉnh giai đoạn 2 | ✘ | ✘ | người điều hành | ✘ |
| Xác nhận / từ chối đề xuất điều chỉnh | ✘ | ✘ | ✘ | ✔ (của mình) |
| Báo đã điều hành xong | ✘ | ✘ | người phụ trách | ✘ |
| Nhận / từ chối sự kiện được giao (24 giờ) | ✘ | ✘ | người được giao | ✘ |
| Giao sự kiện cho quản lý khác khi chưa ai nhận | ✘ (chỉ xem) | ✔ | ✘ | ✘ |
| Bàn giao sau khi đã nhận | ✘ | ✘ | người phụ trách đã nhận | ✘ |
| Sửa sự kiện (mọi thao tác ghi) | ✘ | ✘ | chỉ người phụ trách đã nhận; đồng điều hành chỉ xem | ✘ |
| Đối soát SePay ngay | ✘ (xem lần gần nhất) | ✔ | ✘ | ✘ |
| Xem phiếu tất toán đã gửi, QR | | | | ✔ (của mình) |

- Báo xong: từ ngày tổ chức; sự kiện đã khóa (Locked/Completed); chưa có phiếu đang chờ hoặc đã trả; còn khoản phải thu.
- Không trả nhiều lần: chuyển thiếu thì ghi vấn đề `Underpaid`, phiếu vẫn chờ. Chuyển thừa thì phiếu được trả, ghi vấn đề `Overpaid` để hoàn tiền thủ công.
- Mọi bước đều ghi nhật ký thanh toán (`ApprovalRequested`, `Approved`, `RequestIssued`, `Rejected`, `CashCollected`, `TransactionMatched`, `Paid`).

## Cách kiểm tra
- Đã chạy:
  - `dotnet build WPSM.sln`: 0 lỗi.
  - `dotnet test`: 307/307. Gồm 7 test tất toán mới trong `ManagerPaymentRepositoryTests` và 5 test vai trò trong `AccountRoleTests`.
- E2e trên PostgreSQL thật, database tạm `wpsm_verify` (L-26), API Development cổng 5310:
  - `tools/e2e/roles.js`: quyền chéo bốn vai trò cả API lẫn giao diện, menu, route 403 hai chiều, form tài khoản, đổi tài khoản nhận tiền.
  - `tools/e2e/settlement.js`: Quản lý báo xong bằng giao diện, trả lại, báo lại, Kế toán duyệt bằng giao diện, khách thấy QR; SePay chuyển thiếu (ghi vấn đề) rồi chuyển đủ. Kiểm tra sự kiện Đã tất toán, dòng Payments có biên nhận (`CK_Payment_Paid`), tải PDF, trang tự cập nhật.
  - Đều đạt cả: `deposit-flow`, `deposit-options`, `webhook`, `halls`, `hall-price`, `combos`, `event-terms`, `bug-reports`, `customer-revenue`, `admin-dashboard`, `price-frame-sync`.
  - `tools/e2e/payment-issues.js`: hai giao dịch không mã gộp vào phiếu cọc bằng giao diện, phần thừa hoàn tiền có chứng từ bằng giao diện, tiền không thuộc phiếu nào hoàn cả, mở tay có tệp, đóng cần cách xử lý, Admin chỉ xem, Quản lý bị chặn (33 kiểm tra đạt).
  - Unit test thêm 5 test vấn đề thanh toán trong `SepayWebhookTests`.
  - `tools/e2e/adjustments.js`: đề xuất không đổi tổng, khách xác nhận bằng giao diện (dịch vụ và tổng đổi, kế toán được báo), Quản lý gửi và rút lại bằng giao diện, khách từ chối có lý do, quyền chéo (25 kiểm tra đạt). Unit test thêm 5 test đề xuất trong `EventStageFlowTests` (gồm hết hiệu lực ở ngày khóa).
  - `tools/e2e/assignments.js`: Quản lý thấy yêu cầu trên bảng điều khiển, bị chặn sửa khi chưa nhận, từ chối bằng giao diện; Kế toán giao lại bằng giao diện (Admin 403); người mới nhận bằng giao diện; Kế toán không giao lại được sau khi đã nhận; đồng điều hành chỉ xem; bàn giao bằng giao diện, người nhận đồng ý thì sự kiện chuyển và người cũ hết quyền (31 kiểm tra đạt). Unit test `ManagerAssignmentTests` (7 test, gồm quá 24 giờ).
  - `tools/e2e/reconcile.js`: Admin và Quản lý không chạy được, không có token thì báo lý do và ghi nhật ký, nút trên giao diện của Kế toán, Admin chỉ thấy lần gần nhất (10 kiểm tra đạt). Lưu giao dịch bị lỡ, chạy lại không thêm, khớp lại giao dịch Pending: 3 unit test trong `SepayWebhookTests` với SePay giả.
- `settlement.js` dùng sự kiện seed `WPSM-DEMO-03`, nên chỉ chạy được một lần trên database mới.
- Test thủ công bằng Chrome DevTools MCP trên **database chính** (API test riêng cổng 5310, `Wpsm__SeedDevelopmentData=false`, không phải `wpsm_verify`), cả 9 luồng theo kế hoạch 2026-12-07: Luồng 1 (hợp đồng/cọc/tất toán), 2 (nhận/từ chối/giao lại/bàn giao), 3 (khách đăng nhập lần đầu), 4 (điều chỉnh giai đoạn 2, gồm gọi `fetch()` trực tiếp bỏ qua UI để xác nhận server tự chặn), 5 (BEO/điều phối, nhà cung cấp), 6 (ngày cưới, khiếu nại, đánh giá), 7 (tất toán: báo xong → kế toán duyệt → gửi QR SePay → thu tiền mặt → Settled), 8 (SePay/vấn đề thanh toán/đối soát, không giả mạo chữ ký webhook), 9 (Admin, quyền chéo 4 vai trò). Đạt hết, không có lỗi chặn nghiệp vụ; 4 điểm cần sửa ở mục "Phát hiện 08/12" trên. Log từng bước: `tools/e2e/manual-runs/log-luong2-20261208.xlsx`, `log-luong3-4-20261208.xlsx`, `log-luong5-6-7-20261208.xlsx`, `log-luong8-20261208.xlsx`, `log-luong9-20261208.xlsx`.

## Sửa 08/12: nhãn sai lúc đóng dialog xác nhận cọc (I-039)
Phát hiện khi test thủ công luồng 1 (lập hợp đồng và đặt cọc) trên database chính bằng Chrome, lặp lại 2/2 lần (tiền mặt và chuyển khoản tại quầy). Dialog "Xác nhận đã nhận cọc" (`src/Client/src/pages/admin/ContractDetail/components/ConfirmDepositDialog.jsx`) đổi nhãn thành "Tạo sự kiện · đã nhận ... qua SePay" ngay trong khung hình nó tự đóng lại, dù SePay chưa đối chiếu gì — do `ContractDetail/index.jsx` truyền `bankPaid={data.deposit.status === "Paid"}`, đọc trực tiếp dữ liệu đang sống của trang; chính yêu cầu `/confirm` vừa gọi đổi `status` thành "Paid" cùng lúc đóng dialog, nên trong khung hình thoát (MUI Dialog fade) dialog hiện sai nhãn. Dữ liệu lưu đúng (đã kiểm `PaymentRequests.PaidMethod`, số tiền, người thu), chỉ là chữ hiển thị sai một khắc. Sửa: chụp `bankPaid` một lần lúc bấm mở dialog (`bankPaidAtOpen`), không đọc lại theo state sống. Xem L-35.

## Phát hiện 08/12: test thủ công Luồng 5–8 (chưa sửa)
Phát hiện khi test thủ công Luồng 5 (giám sát vận hành), 6 (ngày cưới/khiếu nại/đánh giá), 7 (tất toán) trên sự kiện mới WPSM-2026-032, database chính, qua Chrome. Chi tiết từng bước ở `tools/e2e/manual-runs/log-luong5-6-7-20261208.xlsx`.

1. **Đồng điều hành chỉ xem được, dù dialog uỷ quyền nói sẽ thao tác như người điều hành.** `ProjectOperators.jsx` (dialog "Ủy quyền") ghi người được uỷ quyền "sẽ... thao tác như người điều hành", nhưng `AssignmentBanner.jsx` (`data.isCoOperator`) chỉ hiện banner "chỉ xem", và server chặn đúng (403: "Bạn chỉ xem được sự kiện này..."). `CoOperatorPolicy.CanManage` chỉ quyết định ai được thêm/xoá đồng điều hành, không liên quan quyền ghi của chính đồng điều hành đó — quyền ghi được quyết định riêng ở middleware `IOperatorGate` (xem Bước 5). Không phải lỗi logic (server chặn đúng), chỉ là lời mô tả trong dialog sai với hành vi thực — nên sửa lại copy.
2. **Hạng mục `RequiresSupplier` đặt qua hợp đồng phát sinh không được theo dõi minh chứng nhà cung cấp.** `ServicesMissingSupplierEvidence()` (`src/Domain/Entities/EventStages.Domain.cs`) chỉ quét `SpecItems` (đặc tả trước khoá), không quét `AddonContract`. Một hạng mục catalog có `RequiresSupplier=true` nhưng được thêm sau khi khoá (hợp đồng phát sinh, khách xác nhận) sẽ không bao giờ hiện trong danh sách "cần minh chứng nhà cung cấp" ở tab Nhà cung cấp, dù vẫn hiện đúng trong Phiếu điều phối (BEO) và trong bảng đối chiếu khiếu nại. Khoảng trống giám sát thật — nên gộp cả `AddonContract` đã xác nhận vào hàm kiểm tra.
3. **Bảng "Hai lần thanh toán" ở trang khách không cập nhật đúng lúc.** `/customer/payments` có 2 khối đọc trạng thái tất toán từ 2 nguồn khác nhau: bảng lịch thanh toán (kế hoạch) và khối "Hoá đơn tất toán"/QR (phiếu tất toán thật). Sau khi kế toán duyệt và gửi phiếu, khối hoá đơn cập nhật đúng ngay ("Chờ thanh toán"), nhưng dòng Tất toán trong bảng lịch vẫn hiện "Chưa phát hành"/"—" dù đã tải lại trang (F5) — chỉ tự đúng khi có thanh toán thật được ghi. Cần tìm đúng điều kiện render của bảng lịch ở khoảng giữa "đã gửi phiếu" và "đã thu tiền" (có thể đang đọc nhầm trạng thái của bản ghi lịch gốc thay vì trạng thái phiếu tất toán hiện tại).
4. **Tổng giá trị hợp đồng ở trang "Sau tiệc" thiếu phần phát sinh.** Khối "Tình trạng Tài chính & Khiếu nại" ở `/customer/post-event`: "Tổng giá trị hợp đồng cuối" chỉ lấy `ContractValue` (sau điều chỉnh giai đoạn 2), không cộng hợp đồng phát sinh đã xác nhận, nên hiện 3.000đ thay vì 453.000đ — lệch với "Tổng số tiền đã thanh toán" (453.000đ) ngay bên dưới trong cùng khối. Nên dùng cùng công thức "hợp đồng + phát sinh" như trang Thanh toán.

Luồng 8 (SePay/vấn đề thanh toán/đối soát) và Luồng 9 (Admin, quyền chéo) không phát hiện lỗi mới; log ở `log-luong8-20261208.xlsx` và `log-luong9-20261208.xlsx`.

## Sửa 08/12: quản lý được bàn giao không mở được trang để nhận (I-042)
Phát hiện khi test thủ công Luồng 2 (quản lý nhận, từ chối, giao lại, bàn giao) trên database chính bằng Chrome. Bấm "Nhận" cho yêu cầu **Giao mới** thì vào trang bình thường, nhưng yêu cầu **Bàn giao** thì trang báo "Không tìm thấy sự kiện trong phạm vi tài khoản" (404 ở `GET /bootstrap`) — người được bàn giao không vào được trang sự kiện để bấm Nhận/Từ chối, dù thẻ "Chờ bạn nhận" trên bảng điều khiển của họ vẫn hiện đúng yêu cầu. Nguyên nhân: `RequestHandover` chỉ ghi dòng `ManagerAssignments` (Kind=Handover, Status=Pending), cố ý chưa đổi `WeddingProjects.ManagerId` cho tới khi bên nhận đồng ý (đúng thiết kế "người cũ vẫn phụ trách trong lúc chờ" — xem Bước 5 ở trên). Nhưng `ProjectRepository.GetProjectsAsync`/`CanAccessAsync` (bộ lọc dự án của Manager, dùng bởi `/bootstrap` và `/projects`) chỉ xét `ManagerId == userId` hoặc đồng điều hành, chưa xét có yêu cầu Handover đang chờ nhắm vào mình. Giao mới (`ReassignManager`) không gặp lỗi này vì nó đổi `ManagerId` sang người được giao ngay cả khi họ chưa bấm Nhận. Sửa: thêm `db.ManagerAssignments.Any(a => a.ProjectId == x.ProjectId && a.ManagerId == userId && a.Status == Pending)` vào cả hai bộ lọc, viết lặp lại trực tiếp trong từng truy vấn (gọi qua một hàm dùng chung bị EF Core báo "could not be translated" — L-21). Xem I-042.

## Phát hiện 08/12: script tự động `beo-suppliers.js` và `complaints-ratings.js` trên database tạm `wpsm_verify` (I-047, I-048)
Theo yêu cầu chuyển sang viết kịch bản test tự động từng luồng (thay test tay bằng Chrome), đã viết hai script chạy thuần qua API (không qua Chrome — bản build API test tạm không phục vụ `wwwroot`) trên database tạm `wpsm_verify` (tạo riêng trên cùng Supabase, migrate đủ 15 migration, seed lại từ đầu, xoá sau khi dùng — không chạm database chính):
- `tools/e2e/beo-suppliers.js` (Flow 5: BEO/điều phối, hợp đồng phát sinh, nhà cung cấp, nhiệm vụ điều phối), dùng sự kiện mẫu `WPSM-DEMO-02`. 27 kiểm tra, 24 đạt, 3 lỗi có chủ đích (I-047, I-048, I-044 xác nhận lại) — xác nhận ổn định qua 2 lần chạy trên database tạo lại từ đầu.
- `tools/e2e/complaints-ratings.js` (Flow 6: khiếu nại, đánh giá sau tiệc), dùng sự kiện mẫu `WPSM-DEMO-03` (đẩy lên Settled bằng đường tiền mặt của phiếu tất toán trong script, không cần webhook SePay). 39/39 kiểm tra đạt, không phát hiện lỗi mới — các ràng buộc trạng thái (GBR-10 chỉ đánh giá sau tất toán, chỉ khiếu nại sau khi sự kiện diễn ra), vòng đời khiếu nại (Open → Resolved | Escalated → Resolved bởi Admin), biên dữ liệu (số sao 1–5, đủ 4 hạng mục, độ dài mô tả/ghi chú, không sửa được đánh giá đã gửi) đều đúng thiết kế.

Kết quả của `beo-suppliers.js`, 3 lỗi có chủ đích (không phải lỗi script):

1. **I-047 — Dòng hợp đồng phát sinh không kiểm tra khung giá.** Tạo được dòng phát sinh gắn `catalogItemId` có khung giá (PriceFrame) với đơn giá 1đ (khung chuẩn 1.200.000–1.800.000đ) mà server chấp nhận (201). `AddonContractPolicy.ValidateContent` chỉ kiểm tra `Quantity > 0 && UnitPrice > 0`, không tra `PriceFrame` như lúc đặt sự kiện (giai đoạn 1) hay điều chỉnh giai đoạn 2 (`EnsureWithinFrame`). Khác với I-044 (khoảng trống giám sát minh chứng), đây là khoảng trống dữ liệu: người lập hợp đồng phát sinh (quản lý) có thể vô ý hoặc cố ý ghi sai giá mà không bị chặn.
2. **I-048 — Chốt lại phiếu điều phối (BEO) khi không có gì thay đổi vẫn tăng version.** Gọi `POST /beo/freeze` hai lần liên tiếp trên cùng sự kiện (không có phát sinh mới được khách xác nhận ở giữa) tạo v2 từ v1 thay vì coi là no-op. `CoordinationSheetPolicy.Freeze`: khi `latestStatus != Draft`, luôn trả `NewVersion=true` — không kiểm tra `TurnsStaleOnConfirmedAddon` trước khi quyết định có cần version mới hay không. Quản lý bấm lại nút duyệt (double-submit, hoặc "duyệt lại cho chắc") sẽ tạo thêm bản BEO giống bản cũ, gửi nhầm cho 4 bộ phận.

Các trường hợp biên đã thử và đều đúng như thiết kế (không phải lỗi): tiêu đề phát sinh <3 ký tự, số lượng = 0, khách khác xác nhận hộ (404), vai trò Quản lý gọi API xác nhận của khách (403), xác nhận hai lần (400), loại minh chứng không hợp lệ, tên nhà cung cấp 1 ký tự, `specItemId` của sự kiện khác, kế toán chốt phiếu điều phối (403, chỉ Quản lý), nhiệm vụ cần ảnh hoàn thành với 0 hoặc 4 ảnh (400, giới hạn 1–3), hoàn thành lại nhiệm vụ đã Done (400). Có một quy ước ánh xạ dễ nhầm khi viết test tương tự sau này: dòng hợp đồng phát sinh gắn `catalogItemId` thì tên hiện trong BEO (`items[].name`) là tên hạng mục catalog, không phải mô tả tự do của dòng phát sinh (`BeoRepository.cs`: `i.CatalogItem?.Name ?? i.Description`).

## Test hiệu năng 08/12: `tools/e2e/perf-projects.js` (I-040 không bị tái phát)
Theo yêu cầu "test hiệu năng", viết `tools/e2e/perf-projects.js`: tạo thêm 40 sự kiện cho `manager@test.local` bằng chính luồng thật (kế toán lập hợp đồng → phát hành cọc → xác nhận tiền mặt, qua `lib/book.js`, không chèn thẳng SQL để không bỏ qua CHECK/trigger), rồi đo `GET /projects` và `/bootstrap` trước/sau. Kết quả trên `wpsm_verify`: `GET /projects` từ 969ms (12 sự kiện có sẵn) lên 1229ms (52 sự kiện, 32 sự kiện mới lọt ngưỡng 90 ngày đặt trước — 8 sự kiện còn lại rơi ngoài khung ngày hợp lệ của test, không phải lỗi), tức ~24ms/sự kiện tăng thêm — không có dấu hiệu N+1 tái phát (sửa ở I-040: `ProjectReadModel.MapProjectsAsync` nạp chính sách/thư cấp tài khoản/nhiệm vụ một lần cho cả danh sách). `/bootstrap` 1776ms, dưới ngưỡng 3 giây. Có thể chạy lại sau mỗi lần sửa `ProjectReadModel`/`GetProjectsAsync` để bắt sớm nếu ai vô tình đưa truy vấn vào vòng lặp (L-36).

## Sửa 09/12: 5/6 lỗi tìm thấy ở Luồng 5–7 (I-043, I-044, I-046, I-047, I-048)
Theo yêu cầu, sửa 6 lỗi ghi trong `ISSUE_TRACKER.md` từ đợt test thủ công và test tự động 08/12. 5 đã sửa, 1 (I-045) điều tra không tái hiện được.

- **I-043** (đồng điều hành chỉ xem nhưng dialog nói sẽ thao tác được): sửa câu mô tả trong `ProjectOperators.jsx` đúng theo hành vi `IOperatorGate`. Chỉ đổi chữ hiển thị, không có logic để viết test API.
- **I-046** (tổng giá trị hợp đồng cuối ở trang Sau tiệc thiếu phát sinh đã xác nhận): `ComplaintRatingRepository.MapPostEventSummary` cộng thêm `confirmedAddonTotal` vào `FinalContractTotal`, cùng công thức `CustomerDashboardRepository` đang dùng cho trang Thanh toán. Regression: `complaints-ratings.js` đã có chỗ kiểm tra tổng hậu-event dùng `post-event` endpoint.
- **I-047** (dòng phát sinh không kiểm tra khung giá): thêm `IAddonContractStore.GetServicesWithFramesAsync(catalogItemIds, today)` (tra tên + khung `PriceFrames` hiện hành, giống `IEventWorkStore.GetFramesInForceAsync`); `CreateAddonContract.HandleAsync` gọi `EventStagePolicy.EnsureWithinFrame` cho mỗi dòng có `CatalogItemId`, sau khi đã qua `AreCatalogItemsActiveAsync`. Regression: `beo-suppliers.js` (dòng giá 1đ cho catalogItemId=7 giờ trả 400).
- **I-048** (chốt lại BEO không đổi gì vẫn tăng version): `CoordinationSheetDecision` thêm cờ `AlreadyFrozen`. `CoordinationSheetPolicy.Freeze` trả `AlreadyFrozen=true` (không tăng version) khi bản mới nhất đang `Frozen` (chưa chuyển `Stale`); chỉ tăng version khi trạng thái thật sự là `Stale` (có phát sinh mới được khách xác nhận từ lần chốt trước). `FreezeCoordinationSheet.HandleAsync` trả nguyên BEO hiện tại ngay khi thấy cờ này, không gọi `SaveChanges` hay gửi thông báo cho khách — một lần bấm lại nút duyệt không tạo thêm bản, không gửi thêm email. Regression: `beo-suppliers.js` (chốt 2 lần liên tiếp vẫn v1).
- **I-044** (hạng mục `RequiresSupplier` đặt qua hợp đồng phát sinh không được theo dõi minh chứng): cân nhắc 2 hướng — (a) tái dùng id âm thuần ở lớp đọc, như `BeoRepository` đã làm cho dòng hiển thị BEO, không đổi schema; (b) thêm cột thật để lưu được minh chứng gắn với dòng phát sinh. Chọn (b) vì `SupplierEvidences.SpecItemId` có FK thật tới `SpecItems` — không ghi được giá trị âm "giả" vào đó (vi phạm FK), nên để minh chứng *lưu* được cho một dòng phát sinh cần một cột tham chiếu riêng, không chỉ một DTO tính toán lúc đọc. Migration mới `20261209014809_SupplierEvidenceAddonItem`: thêm `SupplierEvidences.AddonItemId` (nullable, FK tới `AddonContractItems`). Ở lớp dùng (API/DTO) vẫn giữ đúng quy ước id âm đã có: `SupplierChecklistLine`/`SupplierEvidenceCommand`/`SupplierEvidenceView` không đổi hình dạng — dòng phát sinh hiện với id `-AddonItemId`, upload minh chứng gửi `specItemId: -addonItemId`, use case tách thành `SpecItemId`/`AddonItemId` thật trước khi lưu. `WeddingProject.ServicesMissingSupplierEvidence()` (dùng cho job nhắc nhà cung cấp, JOB-01) và `SupplierEvidenceRepository.GetBoardAsync()` (bảng Nhà cung cấp) đều quét thêm `AddonContracts` đã `Confirmed` có `RequiresSupplier=true`. Regression: `beo-suppliers.js` (dòng phát sinh "Tiết mục văn nghệ" xuất hiện trong `/suppliers`, upload minh chứng tăng đúng `EvidenceCount`).
  - **Đã chạy migration trên `wpsm_verify`, chưa chạy trên database chính** — cần báo nhóm và `dotnet ef database update --project src/Infrastructure --startup-project src/API` khi đẩy lên production (theo quy tắc database của CLAUDE.md).
- **I-045** (bảng "Hai lần thanh toán" ở trang khách không cập nhật đúng lúc): dựng lại nguyên luồng `report-done` → `settlement/request` → `admin/payment-account` → `approve` → `cash` trên `wpsm_verify` (WPSM-DEMO-03), in `GET /customer/payments` sau mỗi bước — cột **"Trạng thái"** luôn đúng (`Due` ngay sau `report-done`, rồi `Paid` sau `cash`, khớp `invoice.status`). Đọc lại đúng dòng code của cột **"Biên nhận"** (`PaymentMilestonesTable.jsx` dòng 88, và bản sao ở `pages/manager/Payments/index.jsx` dòng 257) thì tìm ra lỗi thật: cột này chỉ phân 2 trường hợp — `status==="Paid"` → "Chưa tải lên"; mọi trường hợp khác (cả `Upcoming` lẫn `Due`) → "Chưa phát hành". Chữ "Chưa phát hành" đúng cho `Upcoming` (chưa đến hạn, chưa có gì), nhưng SAI cho `Due` (phiếu tất toán đã được kế toán duyệt và gửi khách — không còn đúng nghĩa "chưa phát hành" nữa, dù biên nhận thật đúng là chưa có vì chưa thu tiền) — đây chính là điều người test thấy và mô tả đúng, chỉ là lỗi ở cột khác với cột ban đầu nghi. Sửa: thêm nhánh `m.status === "Due"` → "Chưa thu tiền", giữ "Chưa phát hành" cho `Upcoming`, ở cả hai trang. Xác nhận bằng Chrome DevTools trên `wpsm_verify` (chạy `dotnet run` để API phục vụ đúng bản React mới build, theo L-20): dòng Tất toán hiện đúng "Chưa thu tiền" ngay khi kế toán duyệt+gửi phiếu.
- Phát hiện thêm lúc sửa: `complaints-ratings.js` chạy một mình trên database mới bị FAIL giả ở kiểm tra "beoId của sự kiện khác" (I-049, lỗi thứ tự chạy script, không phải lỗi app — script dùng chung `WPSM-DEMO-02` với `beo-suppliers.js`, phải chạy `beo-suppliers.js` trước). Đã ghi chú đầu file `complaints-ratings.js`.
- Kiểm tra lại toàn bộ sau khi sửa: `dotnet build WPSM.sln` 0 lỗi, `dotnet test` 327/327, `beo-suppliers.js` 29/29, `complaints-ratings.js` 39/39 (chạy đúng thứ tự, database tạo lại từ đầu).

## Hạn chế và việc còn lại
- Thu tiền mặt tất toán mới thử bằng unit test (InMemory, không có CHECK). Trên PostgreSQL đã thử cách chuyển khoản, là cách CHECK chặt hơn.
- Chưa có giao diện cho trường hợp không còn gì phải thu (kế toán gọi `POST /projects/{code}/settlement/receipt`).
- Chưa có job nhắc khách quá hạn tất toán.
- Job nhắc vấn đề nghiêm trọng mới thử bằng unit test (Hangfire tắt khi chạy e2e).
- Hết hiệu lực ở ngày khóa mới thử bằng unit test (job khóa chạy hằng ngày, Hangfire tắt khi chạy e2e).
- Đối soát chưa thử với SePay thật: tên trường của API danh sách giao dịch (`amount_in`, `transaction_content`, `reference_number`…) lấy theo tài liệu SePay, cần kiểm tra lại khi có token thật.
- Quá 24 giờ chưa nhận mới thử bằng unit test (Hangfire tắt khi chạy e2e).
- ~~`GET /projects` và `/bootstrap` chậm theo số sự kiện~~: đã sửa 08/12 (I-040). `ProjectReadModel.MapProjectsAsync` nạp chính sách, thư cấp tài khoản và nhiệm vụ có ảnh một lần cho cả danh sách: 50 sự kiện từ 9,2 giây còn 1,1 giây, JSON giống hệt bản cũ.
- `react.js` còn 3 kiểm tra cũ hỏng từ trước: số mục menu Admin, chữ màn chính sách, form "Xác nhận & tạo dự án" đã bỏ ở bước 2.
- SRS/SDS chưa mô tả vai trò Kế toán và luồng tất toán mới (UC-33 cũ: Quản lý ghi tiền; JOB-06 cũ: tính tất toán theo ngày). Đoạn đề xuất ở mục dưới; nhóm dán vào Report 3 và 4 rồi xuất lại `SRS.txt`/`SDS.txt`.
- Cả 6/6 điểm phát hiện lúc test Luồng 5–7 đã sửa 09/12 (I-043 đến I-048 — mục "Sửa 09/12" trên).
- **Migration `SupplierEvidenceAddonItem` (I-044) chỉ mới áp vào `wpsm_verify`, chưa áp vào database chính** — cần báo nhóm trước khi đẩy code lên production.
- Script tự động đã có Flow 5 (`beo-suppliers.js`, 29/29 sau khi sửa) và Flow 6 (`complaints-ratings.js`, 39/39); test hiệu năng và các luồng còn lại (1, 2, 3, 4, 7, 8, 9) vẫn chỉ có log test tay, chưa có script tự động.

## Đề xuất sửa SRS / SDS (dán vào Report 3 và 4)
Đối chiếu ngày 08/12 với `Docs/design/SRS.txt` (4.1 Actors, UC-33, UC-34, JOB-06, GBR-12) và `SDS.txt` (Role policies, Hangfire jobs, FE-10, payment API). Mã UC/JOB mới (UC-46…UC-49, JOB-10…JOB-12) là đề xuất, nhóm đổi số nếu docx đã dùng.

**SRS – 4.1 Actors, thay dòng Manager và Admin, thêm Accountant:**
> **Manager** – Venue Operations Manager. Accepts or refuses an event assigned to them within 24 hours, operates the accepted event (specification, stage-2 adjustment proposals, BEO, event-day execution with photo proof, complaints), hands an event over to another Manager, and reports when operations are done. A co-manager only views. The Manager no longer records money.
> **Accountant** – Prepares contract drafts and deposit requests, confirms deposits, assigns or reassigns the Manager of a new event, approves or returns settlement requests, collects cash, handles payment issues (assign transfers, refunds) and runs SePay reconciliation.
> **Admin** – Venue Executive Administrator. Manages accounts, the service catalog, PriceFrames, policies and the SePay connection and receiving account; views contracts, payments and reports but performs no money operation.

**SRS – thay UC-33 "Record Payments and Final Settlement":**
> Primary actors: Manager (reports done), Accountant. Secondary: Customer, SePay, Email Service.
> 1. From the event date, the Manager in charge of a Locked/Completed event with an outstanding balance chooses *Report operations done* on M-13. 2. The system creates a settlement request (code MSKTT…) in Draft with the amount (base value + confirmed addons − paid) and notifies every Accountant. 3. The Accountant reviews it and approves: the system recomputes the amount, issues the settlement invoice with the receiving account and a SePay QR, and notifies and emails the Customer. 4. The Customer pays by transfer; when SePay reports the exact amount the request becomes Paid. Alternatively the Accountant records cash, retyping the amount. 5. The system stores the PDF receipt (UC-34), marks the event Settled and notifies every party.
> Alternative flows: Step 3 – the Accountant returns the request with a reason (≥ 5 characters); the Manager may report again. Step 4 – underpaid: the request stays open and a payment issue *Underpaid* is raised; overpaid: the request is paid and an issue *Overpaid* is raised for a manual refund. Money arriving for a Draft request is not matched; an issue is raised. A co-manager cannot report done.

**SRS – UC-34:** the receipt is generated by the system when the settlement is paid (transfer or cash); `POST …/settlement/receipt` is kept for the Accountant only, when nothing is left to collect.

**SRS – UC mới:**
> **UC-46 Accept Event Assignment (Manager).** When a deposit becomes an event, the Manager chosen by the Accountant has 24 hours to accept or refuse (reason ≥ 5 characters). Until accepted, every write on the event is refused. Refusal or expiry notifies every Accountant, who assigns another Manager (Assignments screen); the new Manager again has 24 hours. Handover: the Manager in charge picks another Manager and a reason; the receiver has 24 hours to accept; meanwhile the sender stays in charge and may withdraw. On acceptance the event moves to the receiver and the sender loses access.
> **UC-47 Confirm Stage-2 Adjustment (Customer).** In stage 2 the Manager edits services and sends a proposal; the event's services do not change. The Customer sees each line (added / removed / changed, old and new total) and confirms, which re-checks the deadline, catalog status, PriceFrames and the decrease floor before applying it and notifies the Manager and every Accountant; or rejects with a reason. One pending proposal per event; a new one withdraws the old one. A proposal not answered by the lock date expires.
> **UC-48 Handle Payment Issue (Accountant).** Issues are raised for transfers without a code, underpaid, overpaid or paid to a cancelled request, or opened manually for customer-reported cases. The Accountant takes the issue, attaches evidence, assigns one or several unmatched transfers to a request (the total must cover it), records a refund with evidence and the exact amount, and resolves it with a note (≥ 10 characters). Admin views only.
> **UC-49 Reconcile SePay Transactions (Accountant, System Scheduler).** Every hour, or when the Accountant chooses *Reconcile now*, the system fetches the last 48 hours of transactions of each receiving account, stores the ones missed by the webhook and matches them like the webhook, and re-matches transactions left Pending for more than 5 minutes. Each run is logged; a missing token or a SePay error is logged with its reason.

**SRS – Jobs:** bỏ **JOB-06** (không còn tính tất toán theo ngày). Thêm:
> **JOB-10** Remind critical payment issues – hourly; reminds every Accountant of critical issues open for more than 24 hours, at most once a day. **JOB-11** Expire manager assignments – every 15 minutes; closes requests not answered within 24 hours and notifies every Accountant. **JOB-12** Reconcile SePay – hourly at minute 5 (UC-49). JOB-01 (lock) also expires unanswered stage-2 proposals.

**SRS – GBR-12:** Admin and Accountant view every event; only the Accountant writes money and contracts. A Manager writes only on the event they accepted and are in charge of; a co-manager and a not-yet-accepted Manager only view.

**SDS – sửa:**
> Role policies: Customer, Manager, Accountant, Admin (`CK_Users_Role`); `IsSuperAdmin` removed. Office policy = Admin + Accountant for shared read screens; client areas `/admin/...` and `/accountant/...`. Hangfire: remove `FinalSettlementJob`; add `PaymentIssueReminderJob` (JOB-10), `ManagerAssignmentJob` (JOB-11), `SepayReconcileJob` (JOB-12). A middleware calls `IOperatorGate` and refuses Manager writes on `/projects/{code}/...` until accepted.
> New tables: `ServiceAdjustments` (ProjectId, Status Pending | Confirmed | Rejected | Withdrawn | Expired, Lines JSON, NoteType, Note, TotalBefore, TotalAfter, ProposedBy, ProposedAt, ExpiresOn = lock date, RespondedBy, RespondedAt, ResponseNote; one Pending per event), `ManagerAssignments` (ProjectId, Kind Assignment | Handover, ManagerId = receiver, FromManagerId, Status Pending | Accepted | Refused | Expired | Cancelled, RequestedBy, RequestedAt, DueAt, Note, RespondedAt, ResponseNote). `WeddingProjects.AwaitingManagerSince`. `PaymentRequests.Kind` adds `Settlement`. `BankTransactions.Source` adds `Reconcile`.
> API: `POST /projects/{code}/settlement/report-done`; `GET /projects/{code}/settlement/request`, `GET /customer/settlement-request`; `GET /admin/settlements`, `GET /admin/settlements/{id}`, `POST /admin/settlements/{id}/approve|return|cash`; `GET|POST /admin/payment-issues…` (take, evidence, assign, refund, resolve), `GET|POST /admin/payment-issues/reconcile`; `GET /projects/{code}/assignment`, `GET …/assignment/managers`, `POST …/assignment/accept|refuse`, `POST …/assignment/reassign` (Accountant), `POST /projects/{code}/handover`, `POST …/handover/cancel`, `GET /admin/assignments`, `GET /manager/assignments`; `GET /projects/{code}/adjustments`, `POST …/adjustments/withdraw`, `GET /customer/adjustments`, `POST /customer/adjustments/{id}/confirm|reject`. Removed: `POST /payments/{id}/record` (Manager).
