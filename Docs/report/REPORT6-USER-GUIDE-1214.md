# [REPORT6-USER-GUIDE-1214] Report 6 – Software User Guides

| Mục | Nội dung |
|---|---|
| Phụ trách | Cả nhóm (Claude soạn) |
| Iteration / Độ khó | Cuối kỳ / Trung bình |
| Trạng thái | ✅ Xong bản v1 |
| Tiến độ | 100% (bản v1; có thể cập nhật thêm khi có màn hình mới) |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-14 20:45 / 2026-12-14 21:10 |
| Thời gian thực tế | khoảng 0.5 giờ |
| Git | chưa commit (file .docx trong `Doc/` bị `.gitignore` dòng `doc/` loại khỏi theo dõi, giống Report 3/5) |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: đọc template `Docs/design/Report 6/Template/Report-6_Software User Guides.docx` (Change Log, Installation Guides, User Manual theo từng vai trò)
- [x] Nội dung xong: viết đủ 4 vai trò (Customer, Manager, Accountant, Admin) dựa trên code thật, không bịa
- [x] Build 0 lỗi: script Node (`docx` npm) dựng file, không lỗi
- [x] Chạy với phụ thuộc thật: mở file bằng Word COM thật, xác nhận mở được, đếm trang, đối chiếu toàn bộ nội dung trích xuất
- [x] Có file giải thích: không áp dụng (đây là tài liệu, không phải code; xem mục "Vấn đề gặp phải")

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 20:45 | Đọc template Report 6 bằng Word COM (trích text vì không có pandoc) | Xác nhận cấu trúc: Change Log; I. Installation Guides (System Requirements, Installation Instruction); II. User Manual → 1. Getting Started (Browsers, Access, Create Account, Sign In, Cannot Sign In, Sign Out, Change Password), rồi một mục riêng cho mỗi vai trò (Dashboard + các workflow chính) |
| 20:47 | Hỏi người dùng ngôn ngữ viết | Chọn tiếng Anh, khớp Report 3/4/5 Doc (SRS, Test Documentation) |
| 20:48–21:00 | Đọc code thật để lấy nội dung chính xác: `routes/paths.js`, `AppRoutes.jsx`, toàn bộ `pages/customer/*`, nhiều trang `pages/manager/*` (Dashboard, CreateProject, ProjectHub, Specification, Addons, Suppliers, Beo, DayOfBoard, Payments, SettlementReceipt), `pages/admin/*` (Contracts/ContractEditor/ContractDetail, Settlements/SettlementDetail, PaymentIssues, Assignments, Accounts, Dashboard, Policies, PaymentAccount, ExceptionRequests), `AuthEndpoints.cs`, `AccountUseCases.cs`, `AccountPolicy.cs`, `layouts/PortalShell.jsx`, `Login/SupportDialog.jsx` | Lấy đúng tên màn hình, nhãn nút, câu thông báo tiếng Việt thật (vd. thông báo đăng nhập sai, 3 cách đặt cọc, luồng tất toán, quy tắc mật khẩu) thay vì đoán |
| 21:00–21:07 | Viết script Node dùng thư viện `docx` (cài vào scratchpad, chưa có sẵn) dựng file theo đúng cấu trúc template, có Change Log, TOC (field Word), 5 heading level, bảng cho field/workflow/trạng thái | Build ra file .docx |
| 21:07 | Mở thử bằng Word COM thật | **Lỗi: Word báo "Word experienced an error trying to open the file"** dù LibreOffice convert PDF vẫn chạy được |
| 21:07–21:09 | Bisect từng phần nội dung để tìm nguyên nhân (xem mục Vấn đề gặp phải) | Tìm ra lỗi: `bullets([...])` và `numbered([...], ref)` trả về mảng Paragraph nhưng bị đặt thẳng vào mảng `children` mà không trải (`...`) ra — tạo một phần tử là Array lồng trong mảng, Word từ chối mở dù LibreOffice vẫn chấp nhận |
| 21:09 | Sửa toàn bộ 27 chỗ gọi `bullets(`/`numbered(` trong 6 file nội dung bằng `sed`, build lại | Word mở được, 18 trang |
| 21:10 | Trích toàn bộ `Content.Text` qua Word COM, đọc lại hết để soát câu chữ, số liệu, nhãn nút | Khớp đúng nội dung đã viết, không chỗ nào bị cắt hay lặp |
| 21:10 | Copy file vào `Docs/design/Report 6/Doc/WPSM_Report6_Software_User_Guides_v1.docx` | `git check-ignore` xác nhận bị `.gitignore:135` (`doc/`) loại, giống Report 3/5 — không phải lỗi |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Không có pandoc để đọc template .docx | Python (không có), LibreOffice convert, Word COM | Word COM `Content.Text` — đã dùng thành công nhiều lần trong Report 5 |
| Ngôn ngữ viết tài liệu (tiếng Anh hay tiếng Việt) | Theo CLAUDE.md "tài liệu bằng tiếng Việt" vs khớp các Report trước (toàn tiếng Anh) | Hỏi người dùng qua AskUserQuestion; chọn tiếng Anh để khớp Report 3/4/5 Doc, trích nguyên văn tiếng Việt của UI trong ngoặc kép khi cần |
| File Word mở được bằng LibreOffice nhưng không mở được bằng Word thật | Nghi ngờ style/border/numbering config | Bisect từng phần nội dung bằng Word COM thật (không tin LibreOffice vì nó khoan dung hơn Word) — tìm đúng dòng gây lỗi |

## Vấn đề gặp phải
**Bài học kỹ thuật mới (chưa có trong `.claude/rules/lessons-learned.md`, đề xuất nếu được yêu cầu thêm):** khi dùng thư viện `docx` (npm) để dựng file Word bằng Node, các hàm tự viết trả về mảng `Paragraph[]` (ví dụ một hàm `bullets(items)` lặp qua danh sách rồi trả về mảng) phải được **trải ra bằng `...`** khi đặt vào mảng `children`/`sections[].children` — nếu không, phần tử đó là một `Array` lồng bên trong mảng thay vì từng `Paragraph`, và kết quả là file `.docx` **LibreOffice vẫn mở và convert PDF được bình thường, nhưng Microsoft Word thật từ chối mở** ("Word experienced an error trying to open the file"), không có thông báo lỗi nào chỉ ra dòng sai. Cách phát hiện: không tin cậy việc LibreOffice chấp nhận file; luôn mở thử bằng Word COM thật trước khi giao. Cách tìm nguyên nhân khi Word không chỉ rõ lỗi: bisect — build dần từng phần nội dung bằng script Node riêng, thử mở bằng Word COM, thu hẹp dần tới đoạn gây lỗi.

Không có lỗi do hiểu sai nghiệp vụ (không cần thêm bài học vào lessons-learned.md về nghiệp vụ).

## Kết quả kiểm tra
- Đã build file `.docx` 0 lỗi cú pháp (XML hợp lệ ở mọi part: `document.xml`, `styles.xml`, `numbering.xml`, `settings.xml`).
- Đã mở thật bằng Word COM (không chỉ validate XML tĩnh): mở thành công, không ReadOnly, 18 trang.
- Đã trích toàn bộ `Content.Text` qua Word COM và đọc lại 100% nội dung để đối chiếu với code — không dùng dữ liệu giả, mọi tên màn hình/nút/thông báo lấy từ code thật (`paths.js`, các trang React, `AuthEndpoints.cs`, `AccountPolicy.cs`...).
- **Chưa làm**: chưa có người ngoài (giảng viên/thành viên khác) đọc duyệt nội dung; trường "System Requirements" phần cấu hình (SMTP/Cloudinary/SePay) viết theo hiểu biết chung về kiến trúc, chưa đối chiếu lại với `appsettings*.json`/`.env` thật dòng theo dòng.
- **Chưa chạy**: không có bước "chạy" cho một tài liệu Word; không áp dụng `dotnet test`/`run.ps1`.

## Việc còn lại
- Cập nhật Report 6 khi có màn hình mới hoặc đổi luồng (vd. nếu luồng thanh toán ở `payment-flow-plan` còn thay đổi tiếp bước 3–7 theo ghi chú ngày 2026-12-07).
- Nếu muốn file này được `git` theo dõi, cần `git add -f` (do `.gitignore` dòng `doc/`), hoặc sửa `.gitignore` — chưa làm vì chưa được yêu cầu commit.
- Có thể thêm ảnh chụp màn hình thật vào tài liệu (hiện chỉ có chữ) nếu hội đồng yêu cầu minh họa trực quan.
