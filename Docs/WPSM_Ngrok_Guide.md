# Hướng dẫn dùng ngrok cho WPSM

Tài liệu này giúp thành viên mở API WPSM chạy trên máy mình ra Internet bằng ngrok. Có như vậy SePay mới gửi được webhook "có tiền vào" về máy, và người khác (điện thoại, thành viên khác) mở được giao diện qua một địa chỉ `https`. Không cần deploy.

> **Tóm tắt:** `npm install -g ngrok` → `ngrok config add-authtoken <token>` → chạy API ở cổng 5128 → `ngrok http 5128` → dán `https://<địa-chỉ-ngrok>/api/wpsm/webhooks/sepay` vào SePay.

## 1. Khi nào cần ngrok

- **Thử webhook SePay thật:** chuyển khoản thật vào tài khoản nhận tiền, SePay gọi về WPSM và phiếu cọc tự chuyển sang "đã thanh toán".
- **Mở WPSM trên điện thoại hoặc máy khác** qua `https` (quét QR, xem màn khách hàng).

Không cần ngrok khi chỉ thử webhook trên máy mình: dùng script giả lập ở mục 7.

## 2. Cài ngrok bằng npm

Cần Node.js và npm (đã có nếu bạn chạy được `src/Client`).

```powershell
npm install -g ngrok
ngrok version
```

Kết quả phải là `ngrok version 3.x` (máy đã thử: gói npm `ngrok@5.0.0-beta.2`, agent `3.39.13`). Gói npm tự tải file `ngrok.exe` về `%APPDATA%\npm\node_modules\ngrok\bin`.

> **Nếu `ngrok version` ra bản 2.x:** máy đang có gói npm cũ. ngrok không còn nhận agent 2.x. Chạy `npm install -g ngrok@latest` rồi kiểm tra lại.
>
> **Nếu Git Bash báo `stdin is not a tty`:** chạy ngrok trong PowerShell hoặc cmd, hoặc gõ `winpty ngrok ...`.

## 3. Đăng ký tài khoản và gắn authtoken (làm một lần)

1. Đăng ký miễn phí tại https://dashboard.ngrok.com/signup.
2. Vào **Getting Started → Your Authtoken**, bấm Copy.
3. Gắn token vào máy (thay `<token>` bằng token của bạn, không gõ dấu `< >`):

   ```powershell
   ngrok config add-authtoken <token>
   ngrok config check
   ```

   Token được lưu trong `%LOCALAPPDATA%\ngrok\ngrok.yml`.

**Mỗi người dùng token của chính mình.** Không gửi token qua chat nhóm, không commit `ngrok.yml`. Tài khoản miễn phí chỉ chạy một agent mỗi lúc.

### Lấy tên miền cố định (nên làm)

Tài khoản miễn phí được một tên miền tĩnh dạng `ten-gi-do.ngrok-free.app`. Vào **Domains** (hoặc **Universal Gateway → Domains**) trên dashboard, nhận tên miền. Dùng tên miền này thì mỗi lần mở ngrok địa chỉ không đổi, khỏi sửa lại URL trong SePay.

## 4. Chạy WPSM trước khi mở ngrok

ngrok chỉ chuyển tiếp vào cổng 5128 của API. API phục vụ cả webhook lẫn giao diện React đã build.

```powershell
cd src/Client; npm run build; cd ../..       # build React vào src/API/wwwroot (bỏ qua nếu chỉ cần webhook)
dotnet run --project src/API/API.csproj --launch-profile http
```

Mở thử http://localhost:5128/login. Trang lên được thì mới mở ngrok.

> Không mở ngrok vào cổng 5173 (Vite dev): Vite chặn tên miền lạ, và proxy `/api` của Vite không cần thiết khi đã có 5128.

## 5. Mở đường hầm

Terminal mới, để chạy suốt thời gian thử:

```powershell
# Có tên miền cố định:
ngrok http --url=ten-gi-do.ngrok-free.app 5128

# Chưa có tên miền cố định (địa chỉ đổi mỗi lần chạy):
ngrok http 5128
```

Màn ngrok hiện dòng `Forwarding  https://xxxx.ngrok-free.app -> http://localhost:5128`. Địa chỉ `https://...` đó là địa chỉ công khai của WPSM.

- Xem từng request đi qua (body, mã trả về, gửi lại một request): mở http://127.0.0.1:4040.
- Dừng: bấm `Ctrl+C` trong terminal ngrok.
- Mở giao diện bằng trình duyệt qua địa chỉ ngrok miễn phí: lần đầu ngrok hiện trang cảnh báo, bấm **Visit Site**. Webhook từ SePay không bị trang này chặn.

WPSM đã xử lý sẵn việc đứng sau ngrok: API đọc IP thật và `https` từ header `X-Forwarded-*` (chỉ tin proxy trên chính máy). Vì vậy nhật ký thanh toán ghi đúng IP của SePay, bạn không cần cấu hình gì thêm.

## 6. Cấu hình webhook bên SePay

Trên https://my.sepay.vn → **Tích hợp WebHooks** → Thêm hoặc sửa webhook:

| Trường | Giá trị |
|---|---|
| Gọi đến URL | `https://<địa-chỉ-ngrok>/api/wpsm/webhooks/sepay` |
| Sự kiện | Có tiền vào |
| Tài khoản | Tài khoản nhận tiền đang dùng trong WPSM |
| Bỏ qua nếu không có mã thanh toán | **Không** (để WPSM ghi được "vấn đề thanh toán") |
| Kiểu chứng thực | **HMAC-SHA256** (hoặc API Key) |

Khóa bí mật nhập ở SePay phải **giống hệt** khóa nhập ở màn **Kết nối SePay** của WPSM (đăng nhập Super Admin). Để "Không chứng thực" thì WPSM luôn trả 401.

Kiểm tra: chuyển một khoản nhỏ có nội dung là mã phiếu (vd. `MSKDC...`), rồi xem:
- Terminal/inspector ngrok có request `POST /api/wpsm/webhooks/sepay` trả `200`.
- Màn **Nhật ký thanh toán** của WPSM có dòng nhận webhook. Bị từ chối thì dòng `WebhookRejected` ghi lý do (sai chữ ký, quá 5 phút...).

## 7. Thử không cần chuyển khoản thật

Script `tools/sepay/simulate-webhook.js` ký request giống hệt SePay:

```powershell
$env:SEPAY_WEBHOOK_SECRET = "<khóa đã lưu ở màn Kết nối SePay>"
node tools/sepay/simulate-webhook.js --code MSKDC00000002TAKB --amount 3600000
# Gửi qua ngrok thay vì localhost:
node tools/sepay/simulate-webhook.js --code <mã phiếu> --amount <số tiền> --base https://<địa-chỉ-ngrok>
```

Tùy chọn khác: `--account <số TK>`, `--content "nội dung"`, `--out` (tiền ra), `--apikey` (chứng thực API Key). Không commit khóa bí mật.

## 8. Lưu ý khi cả nhóm dùng chung

- **SePay chỉ gọi một URL.** Cả nhóm dùng chung database Supabase, nên chỉ cần **một người** chạy API + ngrok để nhận tiền. Thống nhất ai giữ, và ai đổi URL trong SePay thì báo nhóm.
- Webhook đến máy nào thì máy đó ghi vào database chung. Mọi máy phải dùng cùng `Payments__SecretsKey` trong `src/API/.env`, nếu không API này không đọc được khóa SePay do máy khác lưu.
- Muốn link trong email (đăng nhập, phiếu cọc) mở được từ ngoài thì đặt `Wpsm__PublicBaseUrl=https://<địa-chỉ-ngrok>` trong `src/API/.env` rồi chạy lại API. Thử xong nhớ trả về `http://localhost:5128`.
- Khi ngrok đang chạy, **ai có địa chỉ cũng vào được WPSM của bạn**. Thử xong thì `Ctrl+C`, đừng để chạy qua đêm.

## 9. Lỗi thường gặp

| Hiện tượng | Nguyên nhân và cách xử lý |
|---|---|
| `ERR_NGROK_4018` / yêu cầu authtoken | Chưa gắn token: làm lại mục 3 |
| `ERR_NGROK_108` / đã có phiên khác | Tài khoản miễn phí chỉ một agent: tắt ngrok ở máy/terminal khác |
| `ERR_NGROK_121` / agent quá cũ | Đang chạy ngrok 2.x: `npm install -g ngrok@latest` |
| Trang ngrok báo `ERR_NGROK_8012` (không kết nối được localhost) | API chưa chạy hoặc không ở cổng 5128: mở http://localhost:5128/login để kiểm tra |
| SePay báo gửi lỗi, inspector thấy `401` | Khóa ở SePay khác khóa ở màn Kết nối SePay, hoặc chọn sai kiểu chứng thực; xem dòng `WebhookRejected` trong Nhật ký thanh toán |
| `401` khi bấm "Gửi lại" giao dịch cũ trên SePay | Chữ ký có dấu thời gian, quá 5 phút thì WPSM từ chối để chống gửi lại; tạo giao dịch mới để thử |
| Webhook `200` nhưng phiếu không đổi | Nội dung chuyển khoản thiếu mã phiếu, hoặc chuyển thiếu tiền: xem mục "vấn đề thanh toán" trong Nhật ký thanh toán |
| Mở giao diện qua ngrok thấy trang trắng hoặc bản cũ | Chưa `npm run build` trong `src/Client`, hoặc đang mở nhầm cổng 5173 |
