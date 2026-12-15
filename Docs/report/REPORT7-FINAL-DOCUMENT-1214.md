# [REPORT7-FINAL-DOCUMENT-1214] Report 7 – Final Project Document

| Mục | Nội dung |
|---|---|
| Phụ trách | Cả nhóm (Claude soạn) |
| Iteration / Độ khó | Cuối kỳ / Khó (gộp Report 1–6, thêm 3 chương mới) |
| Trạng thái | ⚠️ Xong bản v1, còn phần cần nhóm bổ sung |
| Tiến độ | 85% (nội dung kỹ thuật xong; thông tin nhóm/RACI/pilot còn placeholder) |
| Ước lượng WBS | 1.5 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-12-14 21:31 / 2026-12-14 21:49 |
| Thời gian thực tế | khoảng 1.2 giờ (gồm thời gian hỏi và chờ người dùng quyết định) |
| Git | chưa commit (file `.docx` trong `Doc/` bị `.gitignore` dòng `doc/` loại khỏi theo dõi, giống Report 3/5/6) |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: đọc template `Docs/design/Report 7/Template/Report-7_Final Project Document.docx` (28 trang: Chapter 1 Introduction → Chapter 6 Conclusion)
- [x] Nội dung xong: viết đủ 6 chương, tái sử dụng số liệu thật từ Report 3 (SRS)/Report 4 (SDS) không khả dụng trực tiếp/Report 5 (Test)/Report 6 (User Guide) và từ `docs/design/SRS.txt`, git log, `docs/report/README.md`, `.claude/rules/lessons-learned.md`
- [x] Build 0 lỗi: script Node (`docx` npm) dựng file, không lỗi
- [x] Chạy với phụ thuộc thật: mở file bằng Word COM thật, 40 trang, đối chiếu toàn bộ nội dung trích xuất khớp 100%
- [ ] Có file giải thích: không áp dụng (tài liệu, không phải code) — **còn thiếu phần thông tin chỉ nhóm mới có** (xem "Việc còn lại")

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 21:31 | Đọc template Report 7 bằng Word COM (trích text, 44828 ký tự) | Xác nhận cấu trúc 6 chương: Introduction, Project Management Plan, Requirements Analysis, System Design, Delivery Package, Conclusion and Future Work — đây là tài liệu tổng hợp lớn nhất, gộp cả Report 1–6 |
| 21:33 | Tìm Report 1 (Project Introduction)/Report 2 (Project Management Plan) đã làm chưa | Không có bản đã điền trong repo, chỉ có template rỗng trong `docs/doc/Template` — nghĩa là nhóm chưa từng làm Report 1/2 riêng |
| 21:34–21:37 | Hỏi người dùng 3 điểm không có dữ liệu thật: (1) tên/mã SV thành viên cho cover page + RACI, (2) quy trình thủ công thật trước khi có WPSM (As-Is), (3) có pilot thật với khách hàng chưa | Người dùng chọn: (1) để placeholder, nhóm tự điền; (2) dùng giả định ngành chung, ghi rõ là giả định; (3) chưa pilot, ghi trung thực là chưa đo |
| 21:38 | Grep `docs/design/SRS.txt` lấy số liệu thật: đếm UC/GBR/MSG/màn hình | Kết quả: 47 UC (không phải 45 như Report 5 ghi), 15 GBR (không phải 20), 27 MSG, 57 màn hình (23 Manager + 18 Admin/Accountant + 16 Customer) |
| 21:40 | Đọc sâu phần Business Rules (GBR-01..15) và Main Business Flow (BF-01..09) của `SRS.txt` | **Phát hiện lỗi tài liệu quan trọng**: các mục GBR-01..05, 08, 09, 14 và BF-01..05 vẫn mô tả thiết kế CŨ (Change Request/CR, mốc T-90/T-30/T-7, "NRD ratio", và GBR-08 còn ghi thẳng "No payment gateway in version 1") — không khớp code hiện tại (hợp đồng phát sinh, Accountant, SePay thật). Đã xử lý bằng cách KHÔNG chép lại nguyên văn các mục này, viết lại theo code thật, và gắn cờ cảnh báo rõ ràng trong Chapter 3, Chapter 5 §5.2, Chapter 6 §2.2 và báo cáo này |
| 21:41 | Đọc lại `docs/design/SDS.txt` (phần đầu) | Xác nhận đúng như CLAUDE.md đã cảnh báo: SDS.txt vẫn mô tả kiến trúc cũ (Razor Pages "Wpsm.Web", .NET 9, MediatR, SQL Server) — không dùng làm nguồn cho Chapter 4, viết lại từ CLAUDE.md + code thật |
| 21:42 | Đọc lại `Docs/design/Report 5/Doc` bản v3 đã cache từ phiên trước (`report5_v3_text.txt`) | Lấy đúng số liệu test thật: 353/353 unit test, 30/30 integration, hệ thống round 1 (85 ca, 6 lỗi không phải lỗi phần mềm), round 2 (22/22), 24 lỗi tổng (7 mở, 17 đóng) |
| 21:43 | Web search 2 lần (tiếng Anh + tiếng Việt) tìm sản phẩm tương tự thật | Tìm được 4 sản phẩm thật có nguồn: ACMan, Sapo FnB (Việt Nam), Tripleseat, HoneyBook (quốc tế) — dùng cho mục "Related/Comparable Products", trích rõ nguồn, không bịa |
| 21:44 | Kiểm tra git log/remote lấy dữ liệu thật cho lịch sử dự án | Repo thật `github.com/TheScyther2934/SEP490_139_WPSM`, commit đầu 2026-10-22, 114 commit, nhánh cá nhân từng thành viên (cuongnq, longtb, vietnh, minhld...) — dùng cho Chapter 2 mục Process/Methodology và Project Schedule thay vì bịa kế hoạch sprint |
| 21:45–21:48 | Viết 8 file nội dung (`content_cover.js`, `content_ch1..ch6.js`) + `index.js`, tái dùng `build.js` đã verify từ Report 6 | Áp dụng đúng bài học Report 6: luôn `...` trước `bullets(`/`numbered(` — đã tự kiểm bằng grep trước khi build, không có chỗ nào thiếu |
| 21:49 | Build (`node index.js`) → mở bằng Word COM thật → trích `Content.Text` đối chiếu | Mở OK, 40 trang, 10462 từ; nội dung trích xuất khớp 100% với nội dung đã viết, không cắt/lặp |
| 21:49 | Copy file vào `Docs/design/Report 7/Doc/WPSM_Report7_Final_Project_Document_v1.docx` | `git check-ignore` xác nhận bị `.gitignore:135` (`doc/`) loại, giống Report 3/5/6 — không phải lỗi |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Thiếu tên/mã SV thành viên, tên giảng viên | Tự bịa tên giả / để placeholder rõ ràng | Để placeholder `[Member name]`/`[Supervisor name]` kèm dòng cảnh báo đỏ "NEEDS TEAM INPUT" ở cover page và RACI — không bịa thông tin cá nhân |
| Không có khảo sát As-Is thật của một trung tâm tiệc cưới cụ thể | Bịa số liệu khảo sát / dùng giả định ngành chung có ghi chú | Theo quyết định người dùng: viết giả định ngành chung (trích nguồn ACMan làm căn cứ một phần), ghi rõ "ASSUMPTION, NOT A VERIFIED SURVEY" ngay đầu mục |
| Chưa có pilot thật để viết "Business/Organizational Evaluation" | Suy diễn kết quả pilot giả định / ghi trung thực chưa pilot | Theo quyết định người dùng: ghi rõ "Honest statement" — chưa pilot, đánh giá chỉ dựa trên test nội bộ |
| GBR/BF trong SRS.txt mâu thuẫn với code thật (CR/NRD cũ vs Accountant/SePay/addon contract mới) | Tự sửa lại Report 3 (ngoài phạm vi task) / lặng lẽ viết theo code mà không nói gì / nêu rõ mâu thuẫn theo CLAUDE.md mục 2 | Nêu rõ mâu thuẫn (không tự sửa Report 3), viết Chapter 3 theo code thật, gắn cờ cảnh báo ở 3 chỗ (Chapter 3, Chapter 5 §5.2, Chapter 6 Future Work) để nhóm biết cần làm lại Report 3 |
| Report 1/2 không tồn tại bản đã điền trong repo | Giả vờ như có / ghi nhận trung thực trong bảng Project Documentation | Ghi trung thực: "không áp dụng" / "covered by this report's Chapter 1/2" |

## Vấn đề gặp phải
**Phát hiện mâu thuẫn tài liệu quan trọng (không phải lỗi của task này, nhưng cần nhóm biết):** `docs/design/SRS.txt` — nguồn mà CLAUDE.md mục 2 chỉ định dùng để tra mã chức năng — có phần Business Rules (GBR-01 đến GBR-05, GBR-08, GBR-09, GBR-14) và Main Business Flow (BF-01 đến BF-05) vẫn mô tả thiết kế thanh toán CŨ: cơ chế "Change Request (CR)", mốc T-90/T-30/T-7, tỷ lệ đặt cọc gọi là "NRD ratio", và GBR-08 còn ghi nguyên văn "No payment gateway in version 1 (LI-07)". Trong khi đó code thật hiện tại đã có: hợp đồng phát sinh (addon contract) thay cho CR, vai trò Accountant, chính sách khóa/tất toán do Admin cấu hình, và SePay là payment gateway thật đang chạy. Phần UC/GBR/MSG đếm số lượng (47 UC, 15 GBR, 27 MSG) có vẻ đã được cập nhật, nhưng nội dung chi tiết của business rules/flows thì chưa. Đây đúng là trường hợp CLAUDE.md mục 2 dặn: "Nếu tài liệu và yêu cầu mâu thuẫn, nêu ra thay vì tự đoán" — đã nêu rõ trong Report 7 (3 chỗ) thay vì tự sửa Report 3 hoặc lặng lẽ viết theo code mà không nói gì.

Không có lỗi kỹ thuật mới cần thêm vào `lessons-learned.md` (bài học về spread operator `...` cho thư viện `docx` đã áp dụng đúng ngay từ đầu, đã tự kiểm bằng grep trước khi build).

## Kết quả kiểm tra
- Đã build file `.docx` 0 lỗi.
- Đã mở thật bằng Word COM: mở thành công, không ReadOnly, 40 trang, 10462 từ.
- Đã trích toàn bộ `Content.Text` (72360 ký tự) và đọc lại 100% để đối chiếu — khớp đúng nội dung đã viết, không cắt/lặp.
- Số liệu test/code dùng trong báo cáo lấy từ nguồn thật: `docs/design/SRS.txt` (grep trực tiếp), `docs/design/Report 5/Doc` bản v3, `docs/report/README.md`, `.claude/rules/lessons-learned.md`, `git log`/`git remote`, và 2 lượt web search có trích nguồn cho mục so sánh sản phẩm.
- **Chưa làm**: chưa có người ngoài (giảng viên/thành viên khác) đọc duyệt; chưa điền thông tin nhóm thật (tên, mã SV, RACI); chưa chạy pilot thật.
- **Chưa chạy**: không áp dụng `dotnet test`/`run.ps1` cho một tài liệu Word.

## Việc còn lại
- **Bắt buộc trước khi nộp**: nhóm điền tên thật, mã sinh viên, vai trò từng thành viên và tên giảng viên hướng dẫn vào cover page và bảng RACI (Chapter 2 §5.3) — hiện đang là placeholder có đánh dấu đỏ "NEEDS TEAM INPUT".
- Viết lại Acknowledgements bằng lời thật của nhóm (hiện là đoạn mẫu có đánh dấu cần thay).
- Làm việc với nhóm để xác nhận hoặc sửa phần "Process/Methodology" (Chapter 2 §3) nếu thực tế nhóm có quy trình Scrum/sprint khác với mô tả dựa trên bằng chứng git/docs/report đã dùng ở đây.
- Chạy Report 5 vòng 3 (60 ca hệ thống + 15 ca chấp nhận) rồi cập nhật lại Chapter 5 §1 và Chapter 6 §2.1 với số liệu thật.
- Làm lại phần Business Rules/Business Flow của Report 3 (SRS) cho khớp code hiện tại (xem "Vấn đề gặp phải" ở trên) — việc này nằm ngoài phạm vi Report 7, chỉ được nêu ra ở đây.
- Nếu nhóm chạy được pilot thật với một trung tâm tiệc cưới, thay Chapter 1 §2–3.1 (giả định ngành) và Chapter 6 §1 (chưa pilot) bằng số liệu đo thật.
