# [DEPOSIT-FLOW] Kế toán lập hợp đồng và thu cọc

**Trạng thái:** ✅ Xong (bước 2 luồng thanh toán) · **Ngày:** 2026-12-03 · **Tài liệu:** ngoài SRS. UC-03 và M-03 mô tả Quản lý ký hợp đồng và ghi cọc; luồng mới chốt với người dùng ngày 2026-12-03. Liên quan [payment-data-model.md](payment-data-model.md), [super-admin.md](super-admin.md), [sepay-connection.md](sepay-connection.md), L-18, L-21, L-27, L-30.

## Chức năng này làm gì
- **Kế toán (Admin) lập hợp đồng** ở menu **Hợp đồng**. Form giống màn Tạo hợp đồng cũ (khách, sảnh, ngày, ca, số bàn, combo, dịch vụ), thêm tiền cọc, Quản lý điều hành và ghi chú.
  - **Lưu nháp:** chưa giữ sảnh, chưa tạo sự kiện, chưa tạo tài khoản khách. Bản nháp vẫn được kiểm tra đủ quy tắc như lúc ký, nên luôn tạo phiếu được.
- **Tạo phiếu cọc:**
  - nội dung hợp đồng bị khóa;
  - cấp mã chuyển khoản `MSKDC…`;
  - chép tài khoản nhận tiền vào phiếu;
  - **giữ ca sảnh 3 ngày**. Ca đang giữ hiện là đã kín ở mọi màn chọn sảnh. Phiếu khác trên cùng ca bị từ chối.
- **Xác nhận đã nhận cọc:** thu đủ một lần.
  - **Tiền mặt:** Kế toán là người thu và chịu trách nhiệm.
  - **Chuyển khoản:** bắt buộc ảnh xác nhận chuyển khoản; khoản này ghi là "chờ đối chiếu SePay".
  - Cả hai cách đều **bắt buộc ảnh hợp đồng khách đã ký**.
  - Xác nhận xong thì **mới tạo sự kiện** (giao cho Quản lý đã chọn) và **tài khoản khách** (email mật khẩu tạm), ghi cọc là đã thu, lưu chứng từ.
- **Mã QR SePay trên phiếu cọc** (thêm 2026-12-03 12:52): ảnh `https://qr.sepay.vn/img?acc=…&bank=…&amount=…&des=<mã phiếu>` do SePay tạo, chứa sẵn tài khoản, số tiền, nội dung; có nút mở ảnh và in phiếu. Chỉ hiện khi phiếu đang chờ thanh toán. Hàm thuần `PaymentQrPolicy.SepayImageUrl` (dùng tên ngân hàng theo SePay), trả qua `PaymentRequestView.QrUrl`. Unit test `PaymentQrTests` (5 ca).
- **Hủy:** hủy bản nháp, hoặc hủy phiếu và nhả sảnh, bắt buộc ghi lý do. Không có thao tác xóa.
- **Job mỗi 15 phút:** phiếu quá 3 ngày cộng 2 giờ ân hạn mà chưa thanh toán thì tự hủy và nhả sảnh. Ân hạn có vì tiền chuyển giữa các ngân hàng có thể về muộn.
- **Quản lý không còn tạo sự kiện mới:** `POST /projects` đã bỏ. Màn của Quản lý đổi thành **Hợp đồng phát sinh**. Quản lý chỉ thấy sự kiện khi khách đã cọc.
- Mọi bước tiền đều ghi vào nhật ký thanh toán: tạo phiếu, thu tiền mặt hoặc xác nhận tay, đã thanh toán, hủy, hết hạn.

## Luồng xử lý
```text
Kế toán: /admin/contracts/new -> POST /admin/contract-drafts -> SaveContractDraft (EventBookingPlanner kiểm tra, không giữ gì)
         /admin/contracts/:id -> POST .../issue   -> IssueDepositRequest (kiểm tra lại, ca trống, mã MSKDC, giữ 3 ngày, PaymentRequest)
                               -> POST .../confirm -> ConfirmDeposit (multipart: phương thức, ảnh hợp đồng, ảnh chuyển khoản)
                                    -> EventBookingPlanner (giá và cọc chốt theo ngày tạo phiếu) -> EventCreator (khách + sự kiện + cọc đã thu)
                                    -> chứng từ (StoredFiles "PaymentEvidence") -> nhật ký -> email tài khoản khách
                               -> POST .../cancel  -> CancelContractDraft
Hangfire job-09 (15 phút) -> ExpireDepositRequests
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Entities/ContractDraft.cs` | Entity | Bản nháp: form lưu dạng JSON (`Payload`) cùng các cột cần cho danh sách, việc giữ ca và tiền cọc. `PriceDay`: ngày chốt giá |
| `src/Domain/Rules/ContractDraftPolicy.cs` | Quy tắc | Trạng thái Nháp → Chờ cọc → Đã cọc / Đã hủy; giữ 3 ngày, ân hạn 2 giờ; điều kiện sửa, tạo phiếu, xác nhận, hủy |
| `src/Domain/Entities/Payments.Domain.cs` | Hành vi | `PaymentRequest.NewDeposit`, `ConfirmCash`, `ConfirmTransferByHand`, `Cancel`; `ContractDraft.Issue`, `MarkConverted`, `Cancel` |
| `src/Domain/Entities/WeddingProject.Domain.cs` | Hành vi | `Book(..., createdBy, paid)`: người tạo là Kế toán, cọc ghi là đã thu (`PaidDeposit`) |
| `src/Application/UseCases/EventBooking/EventBookingUseCases.cs` | Use case | `BookEvent` tách thành `EventBookingPlanner` (kiểm tra) và `EventCreator` (tạo tài khoản và sự kiện). Hành vi của `BookEvent` giữ nguyên (các test cũ vẫn đạt) |
| `src/Application/UseCases/ContractDrafts/ContractDraftUseCases.cs` | Use case | `SaveContractDraft`, `IssueDepositRequest`, `ConfirmDeposit`, `CancelContractDraft`, `ExpireDepositRequests` |
| `src/Infrastructure/UseCases/ContractDraftStore.cs`, `Repositories/ContractDraftRepository.cs` | Hạ tầng | Lấy số thứ tự mã từ sequence `PaymentCodeSerial`; danh sách và chi tiết (sắp xếp, phân trang trên entity rồi mới chiếu sang record, L-21) |
| `src/Infrastructure/Persistence/WpsmDbContext.Payments.cs` | Ánh xạ | `UQ_ContractDrafts_HeldSlot`: một ca chỉ một phiếu đang giữ (hai người tạo phiếu cùng lúc thì người sau lỗi). `CK_PaymentRequests_Owner`: phiếu cọc phải thuộc một bản nháp, phiếu tất toán phải thuộc một sự kiện |
| `Migrations/20261203043943_ContractDraftsAndDeposits.cs` | Migration | Bảng `ContractDrafts`, `PaymentRequests.ProjectId` cho phép trống, thêm `ContractDraftId`; thêm loại tệp `PaymentEvidence` vào `CK_StoredFiles_Purpose` (L-30); trigger chặn xóa; RLS |
| `src/API/Endpoints/ContractDraftEndpoints.cs` | Endpoint | `/admin/contract-drafts` (Admin): danh sách, quản lý, chi tiết, tạo, sửa, tạo phiếu, xác nhận (multipart), hủy |
| `src/API/Endpoints/ProjectEndpoints.cs` | Endpoint | Bỏ `POST /projects`; `GET /halls` cho cả Admin |
| `src/Infrastructure/Repositories/ProjectRepository.cs` | Đọc | Ca đang bị phiếu cọc giữ hiện là đã kín |
| `src/Infrastructure/Files/FileService.cs` | Tệp | Loại tệp `PaymentEvidence`; Admin được xem link các tệp thanh toán |
| `src/Client/src/pages/admin/Contracts/`, `ContractEditor/`, `ContractDetail/` | Màn mới | Danh sách (lọc theo trạng thái, tìm theo khách, mã phiếu, mã sự kiện), Lập/Sửa (dùng lại các khối của màn Tạo hợp đồng cũ), Chi tiết (phiếu cọc, xác nhận, hủy, chứng từ) |
| `src/Client/src/pages/manager/CreateProject/index.jsx` | Màn sửa | Chỉ còn hợp đồng phát sinh |
| `tools/e2e/lib/book.js` | Test | Ký sự kiện theo luồng mới cho các bộ e2e (nháp → phiếu → cọc tiền mặt) |

**Vì sao hợp đồng trước khi cọc nằm ở bảng riêng:** sự kiện và tài khoản khách chỉ có khi đã cọc, đúng nghiệp vụ "nhận cọc mới có hợp đồng". Nếu thêm trạng thái "Nháp" vào `WeddingProjects`, hàng chục màn và truy vấn đang đọc bảng này (danh sách của Quản lý, của khách, báo cáo, job khóa) sẽ phải lọc lại; và lúc chưa có khách vẫn phải có `CustomerId`.

**Vì sao giá chốt theo ngày tạo phiếu:** trong 3 ngày chờ, khung giá hoặc chính sách có thể đổi. Lúc xác nhận, hệ thống kiểm tra lại theo ngày tạo phiếu và dùng đúng số tiền cọc đã in trên phiếu, nên khách trả đúng số đã được báo.

## Quy tắc nghiệp vụ và quyền
| Việc | Kế toán / Super Admin | Quản lý |
|---|---|---|
| Lập, sửa nháp, tạo phiếu, xác nhận, hủy | ✅ | ❌ 403 |
| Tạo sự kiện mới (`POST /projects`) | không còn | không còn (404) |
| Thấy sự kiện | mọi sự kiện | chỉ sự kiện được giao, sau khi đã cọc |
| Hợp đồng phát sinh | — | ✅ (như cũ) |

- Không trả nhiều lần: xác nhận là đủ số tiền trên phiếu. Khách trả một phần tiền mặt, một phần chuyển khoản thì ghi là tiền mặt.
- Không còn kiểm tra "dấu phiên bản chính sách" của form: khi lưu nháp, tiền cọc được tính lại theo chính sách hiện hành.

## Cách kiểm tra
- Unit `tests/Tests/ContractDraftTests.cs` (6 ca):
  - bản nháp không giữ gì, không tạo tài khoản, sửa được; quản lý đã nghỉ bị từ chối;
  - tạo phiếu thì khóa nội dung, giữ ca, có mã và bản sao tài khoản; phiếu thứ hai cùng ca bị từ chối;
  - không có tài khoản nhận tiền thì không tạo phiếu được;
  - xác nhận tiền mặt: thiếu ảnh hợp đồng thì từ chối, đủ thì tạo sự kiện, tài khoản và cọc đã thu;
  - chuyển khoản: lưu ảnh và ghi là chờ đối chiếu;
  - hủy và hết hạn đều nhả ca.
- Toàn bộ unit test: 296/296; các test cũ của `BookEvent` vẫn đạt.
- E2E `tools/e2e/deposit-flow.js` (33 kiểm tra) trên database tạm, bản build React thật, Chrome. Gồm:
  - qua API: Quản lý không còn ký và không vào được màn hợp đồng; nháp không chiếm ca và chưa tạo tài khoản; tạo phiếu có mã và giữ 3 ngày; nháp đã tạo phiếu không sửa được; phiếu thứ hai cùng ca bị từ chối; thiếu ảnh hợp đồng hoặc ảnh chuyển khoản bị từ chối; xác nhận tiền mặt tạo sự kiện cho đúng Quản lý; có tài khoản khách; nhật ký đủ 3 dòng; xác nhận lần hai bị từ chối; hủy cần lý do;
  - trên giao diện: Quản lý chỉ còn hợp đồng phát sinh; Kế toán điền form, lưu nháp, tạo phiếu, xác nhận với ảnh hợp đồng; chứng từ hiện ra; lọc danh sách.
- Các bộ đã chuyển sang luồng mới, đều đạt: `combos` 35, `hall-price` 13, `halls` 24, `event-terms` 17, `bug-reports` 22 (lần chạy thứ hai; lần đầu vẫn lỗi 3 kiểm tra xóa minh chứng như trước đây). Các bộ khác chạy lại đều đạt: `super-admin` 39, `sepay` 24, `customer-revenue` 18, `price-frame-sync` 24, `admin-dashboard`.

## Hạn chế và việc còn lại
- Đã có mã QR SePay. Chưa có link xem phiếu cho khách, webhook tự xác nhận và báo thanh toán thời gian thực (SignalR): phần còn lại của bước 3.
- Quản lý được giao ngay, chưa có bước bấm "Nhận" hay chuyển giao. Đó là bước 5.
- Sửa bản nháp: dòng combo đã bỏ tick không được lưu, nên mở lại sẽ không thấy dòng gạch ngang.
- Gỡ migration (Down) trên một database đã có phiếu cọc thì sẽ không áp lại được, vì phiếu mất liên kết tới bản nháp. Database chính lúc áp migration chưa có phiếu nào.
- `operations.js` và `react.js` (bộ e2e cũ, viết theo luồng cũ) vẫn gọi tạo sự kiện kiểu cũ, chưa sửa.
