# [DEPOSIT-OPTIONS] Ba cách đặt cọc

**Trạng thái:** ✅ Xong code và kiểm tra trên PostgreSQL tạm; migration chưa lên database chính · **Ngày:** 2026-12-04 · **Tài liệu:** ngoài SRS. SRS UC-03, M-03 và UC-39 (A-07) còn mô tả luồng cũ; đoạn đề xuất sửa ở cuối file. Nối tiếp [deposit-flow.md](deposit-flow.md), [sepay-webhook.md](sepay-webhook.md). Bài học: L-27, L-30, L-31, L-32.

## Chức năng này làm gì
Khi tạo phiếu cọc cho một hợp đồng nháp, kế toán chọn một trong ba cách khách đặt cọc:

1. **Tiền mặt tại quầy.** Sảnh được giữ đến hết ngày tạo phiếu. Kế toán thu tiền, tải ảnh hợp đồng đã ký, bấm xác nhận thì sự kiện được tạo.
2. **Chuyển khoản tại quầy.** Màn hình hiện mã QR SePay để khách quét ngay. Sảnh được giữ đến hết ngày tạo phiếu. SePay báo tiền về thì phiếu thành "đã thu", rồi kế toán tải ảnh hợp đồng để tạo sự kiện.
3. **Về nhà chuyển khoản.** Kế toán phải tải ảnh hợp đồng đã ký ngay lúc tạo phiếu. Hệ thống tạo tài khoản khách ngay (mật khẩu tạm gửi qua email, hoặc hiện trên màn hình khi chưa cấu hình email), báo Quản lý phụ trách, và giữ sảnh trong số ngày Admin đặt ở chính sách (`DEPOSIT_TRANSFER_DAYS`, 1–30, mặc định 3). Khách đăng nhập thấy hợp đồng, mã QR và mã chuyển khoản. Tiền về qua SePay thì sự kiện **tự tạo**, không cần kế toán bấm.

Kế toán chọn nhầm thì sửa được bằng nút "Đổi cách đặt cọc": phải ghi lý do và vẫn giữ mã chuyển khoản cũ. Khi tiền đã về thì không đổi được nữa.

Hết hạn mà chưa có tiền: phiếu bị hủy, sảnh được nhả. Khách cách 3 vẫn đăng nhập được để xem hợp đồng "đã hủy do quá hạn" và liên hệ trung tâm. 24 giờ trước hạn, khách cách 3 được nhắc một lần.

## Luồng xử lý
```text
Kế toán (React ContractDetail -> DepositOptionDialog) -> POST /api/wpsm/admin/contract-drafts/{id}/issue (multipart: option, signedContract, note)
  -> IssueDepositRequest: kiểm tra slot -> ContractDraft.Issue (cách, ngày giữ) -> PaymentRequest MSKDC
     cách 3: gắn tài khoản khách TRƯỚC lần lưu đầu (CK_ContractDrafts_LaterTransfer) -> lưu ảnh hợp đồng vào contract-drafts/{id}/ -> báo khách + Quản lý
SePay -> POST /webhooks/sepay -> MatchBankTransaction (trả về draftId nếu phiếu cọc vừa đủ tiền)
  -> SepayWebhookEndpoints: scope mới -> ConvertPaidDeposit (có ảnh hợp đồng thì tạo sự kiện) | lỗi -> RecordAutoConvertFailure (ghi nhật ký, kế toán xử lý tay)
  -> PaymentHub: nhóm "accountants" + user:{khách} + user:{quản lý}
Hangfire hằng ngày -> ExpireDepositRequestsJob: RemindDepositTransfers (24h trước hạn) rồi ExpireDepositRequests
Khách: /customer/contracts (GET /customer/contracts) · Quản lý: thẻ trên /manager/dashboard (GET /manager/pending-contracts)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/ContractDraftPolicy.cs` | `DepositOptions`, `HoldUntil`, `NeedsReminder`, `EnsureCanChangeOption` | Hàm thuần. Cách 1 và 2 giữ đến 0h ngày hôm sau (giờ VN). Cách 3 giữ `min(ngày tạo + số ngày, ngày bắt đầu khóa dịch vụ)`, nhưng không sớm hơn hết ngày tạo phiếu |
| `src/Domain/Entities/ContractDraft.cs`, `Payments.Domain.cs` | Cột `PaymentOption`, `TransferDays`, `CustomerUserId`, `TransferRemindedAt`; `Issue`, `ChangeOption`, `MoveHold` | `TransferDays` chốt lúc tạo phiếu: Admin đổi chính sách sau đó không làm đổi hạn của phiếu đang chờ |
| `src/Domain/Services/EventStageRules.cs` | `EventPolicy.DepositTransferDays` | Không đưa vào `Stamp()`: đây không phải điều khoản của sự kiện, đưa vào thì mọi sự kiện cũ bị coi là "theo điều khoản cũ" |
| `src/Application/UseCases/ContractDrafts/ContractDraftUseCases.cs` | `IssueDepositRequest`, `ChangeDepositOption`, `ConfirmDeposit`, `ConvertPaidDeposit`, `ExpireDepositRequests`, `RemindDepositTransfers` | `DraftConverter` là bước "tạo sự kiện từ hợp đồng nháp" dùng chung cho xác nhận tay và tự tạo khi SePay báo tiền. Chuyển khoản thì gọi `RecordBankReceipt` sau khi lưu tệp (L-31) |
| `src/API/Endpoints/SepayWebhookEndpoints.cs` | Tự tạo sự kiện | Chạy trong scope riêng, sau khi giao dịch đã lưu. Nếu tạo lỗi thì webhook vẫn trả thành công cho SePay, lỗi được ghi `AutoConvertFailed` để kế toán xử lý |
| `src/Infrastructure/Files/FileService.cs` | `StoreForDraftAsync`, `GetSignedUrlAsync` | Tệp chưa có dự án nằm dưới `contract-drafts/{id}/`. Khách chỉ mở được tệp minh chứng của phiếu có `CustomerUserId` là chính mình (GBR-12). Khi sự kiện được tạo, tệp được gắn sang dự án |
| `src/API/Hubs/PaymentHub.cs` | SignalR | Mở cho Admin, Customer, Manager. Mỗi người vào nhóm `user:{id}`; kế toán vào nhóm `accountants` |
| `Repositories/ContractDraftRepository.cs` | Danh sách, chi tiết, màn khách, màn Quản lý | Bộ lọc `AwaitingTransfer` = đã tạo phiếu và chọn cách 3, sắp theo hạn |
| `Migrations/20261204042618_DepositOptions.cs` | Schema | Thêm 4 cột, 3 CHECK và FK. Phiếu cũ được gán `CounterTransfer`. Thay `CK_Policy_Type` để nhận `DEPOSIT_TRANSFER_DAYS` (L-30) |
| `src/Client/src/pages/admin/ContractDetail/components/DepositOptionDialog.jsx` | Hộp chọn cách / đổi cách | Cách 3 khóa nút cho đến khi chọn ảnh hợp đồng; khi đổi cách thì bắt buộc nhập lý do |
| `src/Client/src/pages/customer/PendingContracts/` | Màn "Hợp đồng chờ đặt cọc" của khách | QR, mã chuyển khoản, hạn, ảnh hợp đồng. Nghe SignalR nên tự đổi sang "Đã cọc, sự kiện đã tạo" mà không cần tải lại |
| `src/Client/src/pages/manager/Dashboard/components/PendingContracts.jsx` | Thẻ của Quản lý | Hợp đồng được giao đang chờ khách chuyển khoản |

Vì sao cách 3 chưa tạo sự kiện: sự kiện (WeddingProject) giữ ca sảnh vĩnh viễn và mở các giai đoạn sau. Chưa có tiền thì chỉ giữ hợp đồng nháp (nội dung gói, giá đã chốt lúc tạo phiếu) cùng ảnh hợp đồng đã ký. Tiền về thì `DraftConverter` tạo sự kiện từ đúng dữ liệu đó.

## Quy tắc nghiệp vụ và quyền
- Chỉ Admin (kế toán) tạo phiếu, đổi cách, xác nhận. Super Admin vẫn là Admin.
- Admin đặt `DEPOSIT_TRANSFER_DAYS` (1–30) ở màn Chính sách. Quản lý gọi API đổi chính sách thì bị 403.
- Hạn giữ sảnh của cách 3 không vượt quá ngày bắt đầu khóa dịch vụ (`LOCK_DAYS` trước ngày cưới).
- Đổi cách: phải có lý do, phải khác cách hiện tại, chỉ khi phiếu còn chờ tiền. Chọn cách 3 phải có ảnh hợp đồng (đã có hoặc tải kèm). Thời gian giữ sảnh tính lại từ lúc tạo phiếu. Mọi lần đổi được ghi nhật ký thanh toán `OptionChanged`.
- Tiền về cho cách 2 thì vẫn chờ kế toán tải ảnh hợp đồng; cách 3 thì tự tạo sự kiện.
- Khách chỉ thấy hợp đồng có `CustomerUserId` là mình; Quản lý chỉ thấy hợp đồng giao cho mình (GBR-12).

## Cách kiểm tra
- `dotnet build WPSM.sln` 0 lỗi; `dotnet test` 319/319 (có 8 test mới trong `tests/Tests/ContractDraftTests.cs`).
- Database tạm `wpsm_verify` trên Supabase, migration áp đủ, chạy cả `Down` rồi `Up` lại; API Development cổng 5310, không có Smtp/Cloudinary (L-22, L-26):
  - `tools/e2e/deposit-options.js` (bộ mới): đạt hết. Gồm chính sách, các trường hợp bị từ chối, tạo tài khoản, hạn giữ, Quản lý được báo, khách xem QR và ảnh, khách khác bị chặn, đổi cách, SePay tự tạo sự kiện kèm màn khách tự đổi, chuyển khoản tại quầy vẫn chờ kế toán, màn kế toán, bộ lọc, màn chính sách, thẻ của Quản lý.
  - Các bộ cũ: `super-admin.js`, `deposit-flow.js`, `webhook.js`, `event-terms.js`, `bug-reports.js`, `admin-dashboard.js` đạt.
- Chạy: `REACT_BASE=http://localhost:5310 TEST_PW=... node tools/e2e/deposit-options.js` (chạy `super-admin.js` trước để có tài khoản nhận tiền).

## Hạn chế và việc còn lại
- Migration `DepositOptions` chưa áp lên database chính (Pending). Phải chạy `dotnet ef database update` trước khi nhóm kéo code (L-27).
- Chưa thử với SePay thật và email thật: webhook được giả lập bằng `tools/sepay/simulate-webhook.js` có chữ ký, email ghi vào outbox.
- Không làm link QR công khai cho khách: khách xem QR sau khi đăng nhập (tài khoản đã có ngay ở cách 3).
- Hạn giữ của cách 1 và 2 cố định đến hết ngày tạo phiếu, Admin không cấu hình được.
- `tools/e2e/react.js` còn 3 kiểm tra cũ hỏng từ trước (menu Admin 9 mục, chữ "Tỷ lệ các đợt thanh toán", `#penaltyCard`), không liên quan đến thay đổi này.
- Sơ đồ drawio chưa vẽ lại.

## Đề xuất sửa SRS / SDS (dán vào Report 3 và 4)
**SRS – thay UC-03 / M-03 "Record NRD Payment":**
> The Accountant (Admin) prepares the contract draft and issues a deposit request (code MSKDC…) choosing one payment option: (1) Cash at the counter, or (2) Bank transfer at the counter with the SePay QR shown on screen. For both, the hall slot is held until the end of the issue day. (3) Transfer later from home: the signed contract photo is required at issue; the system creates the Customer account at once, notifies the assigned Manager, and holds the slot for `DEPOSIT_TRANSFER_DAYS` days (never past the service lock date). When SePay reports the exact amount, the Wedding Project is created automatically for option 3. For option 2, the Accountant uploads the signed contract to create it.
> Alternative flows: wrong option chosen → the Accountant changes the option with a reason while no money has arrived (same payment code, the hold is recomputed from the issue time). Hold expired without payment → the request is cancelled and the slot released. An option-3 Customer can still log in to see the cancelled contract. 24 hours before expiry, the option-3 Customer is reminded once.

**SRS – UC-39 / A-07, bước 2 thêm:**
> … and the deposit transfer days (1–30): how long a hall slot is held for a Customer who transfers the deposit from home. Alternative flow: a value outside 1–30 is rejected.

**SDS – bảng dữ liệu:** `ContractDrafts` thêm `PaymentOption` (Cash | CounterTransfer | LaterTransfer), `TransferDays`, `CustomerUserId` (FK Users), `TransferRemindedAt`; `PolicyConfigs.PolicyType` thêm `DEPOSIT_TRANSFER_DAYS`. API mới: `POST /admin/contract-drafts/{id}/change-option`, `GET /customer/contracts`, `GET /manager/pending-contracts`; `POST …/issue` nhận multipart `option`, `signedContract`, `note`. Job hết hạn cọc chạy thêm bước nhắc trước 24 giờ.
