# [SEPAY-CONNECTION] Kết nối SePay và đối chiếu tài khoản nhận tiền

**Trạng thái:** ✅ Xong · **Ngày:** 2026-12-03 · **Tài liệu:** ngoài SRS; người dùng chốt ngày 2026-12-03 (chỉ dùng tài khoản SePay theo dõi được, Super Admin tự đổi token trên màn hình). Liên quan [super-admin.md](super-admin.md), [payment-data-model.md](payment-data-model.md), L-22, L-27, L-30.

## Chức năng này làm gì
- **Màn Kết nối SePay** (`/admin/sepay-connection`, chỉ Super Admin, trong nhóm menu Thanh toán):
  - nhập token API và khóa bí mật webhook của SePay;
  - token mới được **thử với SePay trước khi lưu**: SePay từ chối thì không lưu;
  - hai khóa được **mã hóa** trước khi lưu vào database, màn chỉ hiện dạng che (`3DQV••••DAMW`);
  - nút **Kiểm tra kết nối** liệt kê các tài khoản ngân hàng mà SePay đang theo dõi cho token này;
  - mỗi lần đổi ghi nhật ký thanh toán (giá trị đã che) và gửi email cho mọi Super Admin.
- **Đối chiếu tài khoản nhận tiền:** khi đã có token, chỉ lưu được tài khoản **đã liên kết vào cùng công ty SePay** và đang bật.
  - Tên chủ tài khoản lấy từ SePay, không theo chữ gõ tay.
  - Tài khoản được đánh dấu "Đã đối chiếu SePay" (`ProviderVerifiedAt`).
  - SePay lỗi hoặc không trả lời thì không lưu; báo thử lại sau.
- **Chưa có token:** vẫn lưu được nhưng ghi là "chưa đối chiếu SePay", trên màn lẫn trong nhật ký.
- **Nút "Đối chiếu với SePay"** (Super Admin, chỉ hiện khi đã kết nối mà tài khoản đang dùng chưa đối chiếu): kiểm tra tài khoản đã lưu trước khi có token, không phải nhập lại (`POST /admin/payment-account/verify`, use case `VerifyPaymentAccount`). Tên chủ tài khoản được sửa theo SePay và ghi nhật ký `BankAccountVerified`. Lưu lại đúng tài khoản đang dùng thì vẫn báo "không có gì thay đổi" và chỉ sang nút này.
- **Khung "Theo dõi tiền về: SePay"** trên màn Tài khoản nhận tiền: Kế toán cũng thấy đang dùng bên nào theo dõi tiền về, và đã kết nối hay chưa.

**Vì sao chặn tài khoản không liên kết:** token chỉ thấy các tài khoản của chính công ty SePay đó. Tài khoản liên kết ở công ty SePay khác thì tiền vào sẽ được báo cho webhook của công ty kia, không bao giờ về hệ thống này. Vì vậy "token không thấy" nghĩa là "hệ thống sẽ không biết tiền đã về".

## Luồng xử lý
```text
PUT /admin/sepay-connection (SuperAdmin) -> SetSepayConnection
    -> SepayPolicy.EnsureToken -> SepayClient GET https://userapi.sepay.vn/v2/bank-accounts (thử token)
    -> AesGcmSecretProtector.Protect -> SystemSettings "Sepay.ApiToken" / "Sepay.WebhookSecret"
    -> PaymentLog (che) -> email Super Admin
PUT /admin/payment-account (SuperAdmin) -> SetPaymentAccount
    -> có token: SepayClient -> SepayPolicy.EnsureWatched (cùng BIN + số tài khoản, đang bật) -> tên chủ theo SePay, ProviderVerifiedAt
    -> chưa có token: lưu, ghi "chưa đối chiếu SePay"
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Domain/Rules/SepayPolicy.cs` | Quy tắc | Kiểm tra token và khóa webhook, `Mask`, `EnsureWatched` (thông báo nói rõ phải làm gì) |
| `src/Domain/Rules/PaymentAccountPolicy.cs` | Quy tắc | Thêm `SepayName` (tham số `bank` của ảnh QR SePay); bỏ Nam A Bank và SHB vì SePay ghi là chưa hỗ trợ |
| `src/Application/UseCases/Payments/SepayUseCases.cs` | Use case | Các cổng `ISecretProtector`, `ISepaySettingsStore`, `ISepayClient`; `SetSepayConnection`, `TestSepayConnection` |
| `src/Application/UseCases/Payments/PaymentAccountUseCases.cs` | Use case | `SetPaymentAccount` đối chiếu với SePay khi có token |
| `src/Infrastructure/Payments/SepayInfrastructure.cs` | Hạ tầng | `AesGcmSecretProtector` (AES-256-GCM, dạng lưu `v1:` + base64); `SepaySettingsStore` (giá trị nhập trên màn ưu tiên hơn `.env`; báo khi có giá trị đã lưu mà máy này không giải mã được); `SepayClient` (HttpClient, timeout 10 giây, 401/403 là token bị từ chối) |
| `src/API/Endpoints/PaymentAdminEndpoints.cs` | Endpoint | `GET`/`PUT /admin/sepay-connection`, `POST /admin/sepay-connection/test` (SuperAdmin). Không bao giờ trả token đầy đủ |
| `Migrations/20261202195625_PaymentAccountProviderVerified.cs` | Migration | Cột `PaymentAccounts.ProviderVerifiedAt` |
| `src/Client/src/pages/admin/SepayConnection/` | Màn mới | Trạng thái (đã có hay chưa, lấy từ đâu, lần đổi gần nhất), form đổi khóa (ô mật khẩu), bảng tài khoản SePay |
| `src/Client/src/pages/admin/PaymentAccount/` | Màn sửa | Khung "Theo dõi tiền về", nhãn "Đã đối chiếu SePay" / "Chưa đối chiếu SePay" |
| `src/Client/src/layouts/AdminLayout.jsx` | Menu | Mục con có `superAdmin: true` ẩn với Kế toán, kể cả khi nằm trong nhóm |

**Vì sao không dùng ASP.NET Data Protection:** cả nhóm chạy API trên máy riêng nhưng dùng chung một database Supabase. Data Protection giữ khóa giải mã trên từng máy, nên token lưu từ máy này thì máy khác không đọc được. Dùng một khóa chủ chung `Payments__SecretsKey` trong `.env` thì database bị lộ cũng không đọc được token, và mọi máy có cùng khóa đều đọc được.

## Cấu hình
| Biến (`src/API/.env`) | Ý nghĩa |
|---|---|
| `Payments__SecretsKey` | Khóa chủ 32 byte (base64). **Cả nhóm phải dùng chung một giá trị.** Thiếu thì không lưu khóa SePay từ màn hình được |
| `Sepay__ApiToken`, `Sepay__WebhookSecret` | Không bắt buộc: dùng khi chưa nhập gì trên màn hình |

**Thử webhook trên máy local (ngrok):** `npm install -g ngrok`, sau đó chạy `ngrok config add-authtoken <mã của tài khoản ngrok>` một lần cho mỗi máy (cần tài khoản ngrok miễn phí). Nhận tên miền miễn phí một lần ở dashboard.ngrok.com/domains (nút New Domain); chưa nhận thì ngrok báo `ERR_NGROK_15013`. Chạy `ngrok http 5128` (trỏ vào API, không phải Vite 5173). Địa chỉ ở dòng `Forwarding` là gốc của webhook SePay. Chỉ bật tunnel khi đã có webhook có kiểm tra chữ ký và các tài khoản Admin dùng mật khẩu mạnh, vì khi tunnel chạy thì trang đăng nhập mở ra internet.

## Cách kiểm tra
- Unit `tests/Tests/SepayTests.cs` (5 ca):
  - mã hóa rồi giải mã đúng với cùng khóa; khác khóa thì không đọc được; thiếu khóa thì báo chưa sẵn sàng;
  - token mới được thử trước khi lưu; lưu ở dạng mã hóa; nhật ký chỉ ghi dạng che; có email;
  - giá trị nhập trên màn ưu tiên hơn `.env`; giá trị không giải mã được thì được báo;
  - tài khoản không liên kết, khác ngân hàng, đang tắt, hoặc SePay lỗi đều bị chặn; tài khoản liên kết lấy tên từ SePay;
  - chưa có token thì lưu kèm ghi chú "chưa đối chiếu SePay".
- `SepayTests` thêm ca: tài khoản lưu trước khi có token được đối chiếu tại chỗ, tên sửa theo SePay; tài khoản đã bị gỡ khỏi SePay thì bị từ chối. Toàn bộ unit test: 290/290.
- E2E `sepay.js` có thêm bước: lưu tài khoản khi chưa có token, nhập token, bấm nút Đối chiếu, Kế toán nhận 403, lưu lại tài khoản đang dùng thì báo không có gì thay đổi. Kết quả 24/24 (2026-12-03 11:18).
- E2E `tools/e2e/sepay.js` (24 kiểm tra) gọi **API SePay thật** (chỉ đọc), token truyền qua biến `SEPAY_TOKEN`. Chạy trên database tạm, bản build React thật, Chrome, sau `super-admin.js` (39/39). Gồm:
  - Kế toán và Quản lý nhận 403;
  - token sai bị từ chối;
  - lưu token qua form, token hiện dạng che, có danh sách tài khoản SePay;
  - menu của Kế toán không có mục Kết nối SePay;
  - tài khoản chưa liên kết bị chặn kèm lý do;
  - tài khoản liên kết lưu được, tên chủ lấy từ SePay, có nhãn đã đối chiếu;
  - nhật ký thanh toán có đủ hai dòng thay đổi.

## Hạn chế và việc còn lại
- Danh sách tài khoản SePay lấy tối đa 100 tài khoản (một trang).
- Token đã dán vào cuộc trò chuyện. Khi thử xong nên tạo token mới trên SePay rồi nhập lại ở màn này.
- Khóa bí mật webhook mới được lưu; bước webhook sẽ dùng nó để kiểm tra chữ ký.
