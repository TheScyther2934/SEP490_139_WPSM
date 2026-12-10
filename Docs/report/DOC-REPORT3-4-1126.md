# [DOC-REPORT3-4-1126] Cập nhật thiết kế Report 3 và vẽ lại class diagram Report 4

| Mục | Nội dung |
|---|---|
| Phụ trách | Cường (Claude hỗ trợ) |
| Iteration / Độ khó | Tài liệu / Trung bình |
| Trạng thái | ⚠️ Report 3 v6 và Report 4 v4 khớp code (Word và sơ đồ); chờ người dùng mở bằng Word kiểm tra bố cục |
| Tiến độ | 75% |
| Ước lượng WBS | 1.5 PD |
| Bắt đầu / Kết thúc | 2026-11-26 14:15 / 2026-11-26 15:59 (Report 3 tạm dừng theo yêu cầu) |
| Thời gian thực tế | khoảng 1,75 giờ |
| Git | chưa commit |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: Report 3 v4 (SRS) và Report 4 (SDS) với code hiện tại
- [x] Sơ đồ Report 4: Figure 4, 7, 10 vẽ lại trong draw.io
- [x] Word Report 4: bản `WPSM_Report4_SDS_v2.docx` (chèn 3 hình, ghi chú quy ước, bảng lớp, nhật ký thay đổi); Word mở được, 52 trang
- [ ] Report 3: viết văn bản Word v5 (change log, entity, use case, màn hình, GBR, MSG)
- [ ] Người dùng duyệt

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 14:15 | Đọc Report 3 v4, liệt kê chỗ cần thêm: EventTerms, cờ "cần nhà cung cấp", xóa minh chứng, mở lại nhiệm vụ, lịch sử phiếu, PDF bộ phận, quy tắc số điện thoại | Danh sách mục cần sửa |
| 14:30 | Report 3: ERD thêm `EVENT_TERMS`; BF-02, BF-03, BF-06, BF-09; 9 mockup (A-02, A-04, M-03, M-04, M-07, M-08, M-10, A-10, A-15) | Render kiểm tra, sửa 2 chỗ đè (M-07 lớp mờ, M-08 ghi chú) |
| 14:50 | Người dùng chuyển sang Report 4; làm bản xem trước Figure 4 | Người dùng duyệt quy ước |
| 15:00 | Vẽ lại Figure 4, 7, 10 bằng bố cục tay (không cắt đường) | Hình đủ thuộc tính, bội số, hợp thành |
| 15:12 | Tạo Word v2, mở thử bằng Word, xuất PDF | 52 trang, không lỗi |
| 15:20 | Người dùng yêu cầu: activation bar cho sequence, class diagram theo từng feature, rà lại doc | Bắt đầu |
| 15:25 | Thêm activation bar vào bộ sinh sequence (đóng ở trả lời, ở lời gọi kế tiếp, ở cuối khối alt/opt) | 44 sơ đồ sinh lại; trước đó kiểm tra file cũ khớp từng byte với bộ sinh (không ai sửa tay) |
| 15:30 | Cập nhật nội dung sequence theo code: UC-13 (stamp, EventTerms), UC-16, UC-05, UC-21 (xóa minh chứng), UC-22 (lịch sử), UC-23 (PDF có nhiệm vụ, bỏ QuestPDF), UC-24 (mở lại), UC-32 (cờ nhà cung cấp), UC-34, UC-40 | Xong |
| 15:40 | Đọc thành viên lớp thẳng từ mã C#; bộ xếp hình theo tầng có trục gộp; 15 class diagram | Ghi vào Diagram/Class Diagram, bỏ 3 file Figure cũ (đã sao lưu); sau đó thay bằng 41 hình theo use case |
| 15:50 | Word v3: Part II theo 15 feature (class + sequence từng UC), hình 1–63, sửa đường dẫn nguồn, III.1.1 và IV.3 có sơ đồ dùng chung, bảng EventTerms (3.33) và Figure 3 có EventTerms | Word mở được, 100 trang, 64 hình |
| 16:25 | Người dùng yêu cầu sequence diagram nền trắng: mọi lifeline và activation bar màu trắng, bỏ chú thích màu (tầng vẫn ghi bằng stereotype) | 44 sơ đồ sinh lại, Word v3 dựng lại, mở được 100 trang |
| 16:43 | Người dùng chọn cách 1: mỗi use case một class diagram, ghép với sequence diagram. Suy từ spec feature, lọc hàm theo những gì use case thực sự gọi trong code | 41 class diagram (Class Diagram/<feature>/UC-xx...), Word v3: 128 trang, 90 hình |
| 2026-11-27 14:25 | Report 3: tách Context Diagram theo nhóm dữ liệu (người dùng duyệt phương án: Figure 1 tổng quan + Figure 1a–1h cho D1–D8) | Sinh bằng script từ danh sách luồng đã đối chiếu code (email thật, job đăng ký trong `Program.cs`); render 9 trang, sửa 2 lần chỗ nhãn đè. Chưa ghi vào file gốc vì file đang mở trong draw.io; bản dựng và sao lưu ở scratchpad `context/` |
| 2026-11-27 14:39 | Rà khớp Report 3: Word v4 với draw.io và code | Khớp: 17 hình, mã UC/màn hình/GBR/MSG/JOB, danh sách job. Lệch: Word v4 thiếu EventTerms, ảnh ERD/BF-02/03/06/09 và 9 mockup là bản cũ, bảng Data flows gom chung và thiếu Scheduler, đồng điều hành; ghi chú mã màn hình trong `paths.js` còn số cũ |
| 2026-11-27 14:43 | Người dùng đóng draw.io; ghi Context Diagram mới vào `WPSM_Report3_Diagrams.drawio` | 25 trang (17 cũ + 1a–1h), giống hệt bản đã duyệt; file gốc không đổi kể từ lúc sao lưu |
| 2026-11-27 14:49 | Word v5: dựng từ bản sao của v4 (v4 đang mở trong Word) bằng script | Thay toàn bộ 17 hình và 43 màn hình bằng ảnh render mới từ draw.io (tỷ lệ theo ảnh thật); chèn Figure 1a–1h; bảng Data flows theo D1–D8 và nhóm kỹ thuật; Event Terms vào bảng quan hệ và bảng thực thể; dòng change log 27/11; đặt Word tự cập nhật mục lục khi mở |
| 2026-11-27 14:50 | Kiểm tra v5 | Lần đầu: gói zip có 83 tên dùng dấu `\` (.NET Framework) và dòng Event Terms rơi vào bảng thuật ngữ; sửa script đóng gói và điểm neo, dựng lại: 0 tên lỗi, XML hợp lệ, 25 hình, 68 ảnh, các dòng nằm đúng bảng. Chưa mở bằng Word (tự động hóa Word bị treo trên máy này) |
| 2026-11-27 15:04 | Rà khớp Report 3 v5 với Report 4 v3 (và code) bằng script | Khớp: 41/41 use case có class + sequence ở Report 4, tên use case (UC-22 chỉ khác "/" và "or"), mã màn hình, GBR dùng đúng nghĩa, MSG, JOB và lịch chạy, 33/33 bảng giữa Report 4 và code, số liệu chính sách. Lệch: thời điểm đánh giá / khiếu nại (Report 3 GBR-16, UC-10, UC-11 không ghi; Report 4 dòng ratings and complaints after the event mâu thuẫn chính nó); JOB-04 ở cả hai ghi "sự kiện hôm nay" nhưng code lấy hôm nay đến +3 ngày và cần phiếu đã chốt; Report 4 chưa vẽ `SaveCoordinationSheetDraft`, `IssueSettlementReceipt`, `UpdateProfile` |
| 2026-11-27 15:10 | Rà Report 3 với code (người dùng yêu cầu sửa cho khớp code, cả Word và sơ đồ) | Lệch: thời điểm đánh giá / khiếu nại (GBR-16, GBR-17, UC-10, UC-11), GBR-10 và UC-26 không ghi "sự kiện hôm nay", JOB-04, 7 dòng thực thể (vòng đời phân bổ thiếu PendingException, phiếu bộ phận lưu đường dẫn PDF, hóa đơn tất toán, khiếu nại, đồng điều hành, minh chứng nhà cung cấp xóa được, nhiệm vụ mở lại được), chữ chưa có cờ "cần nhà cung cấp" / xóa minh chứng / mở lại nhiệm vụ (mockup đã có), 3 chỗ trích sai GBR (C-04, C-07, M-10) |
| 2026-11-27 15:16 | Report 3: sửa BF-06, BF-08 trong draw.io; dựng Word v6 từ v5 (v5 đang mở trong Word) | 32 chỗ sửa bằng script (mỗi chỗ phải khớp đúng đoạn cũ, không khớp thì dừng); thay Figure 7, 9; XML hợp lệ, gói đúng |
| 2026-11-27 15:20 | Report 4 với code: tên lớp 36/36, tên hàm 127/127, 149 route đều có endpoint, 33/33 bảng | Lệch: UC-22 thiếu SaveCoordinationSheetDraft, UC-29 thiếu IssueSettlementReceipt; bảng giai đoạn 5 sai thời điểm đánh giá; JOB-04; câu hạn chế biên nhận đặt cọc sai (JOB-08 không xóa tệp còn dòng StoredFiles). Thêm 2 lớp «control» và dòng thành viên vào class diagram (định tuyến lại cho không cắt hộp, bỏ đường tới interface theo quy ước), ghi chú thao tác thứ hai dưới 2 sequence diagram; Word v4 từ v3: 10 chỗ sửa, thay Figure 26, 27, 54, 55 |
| 2026-11-27 20:30–20:54 | Report 3 v8: Context Diagram vẽ lại theo cụm chức năng, đối chiếu với toàn bộ endpoint | Quét 121 route trong `src/API/Endpoints` (theo vai trò được phép) và 7 job Hangfire: cả 41 use case đều thuộc một cụm. Mỗi cụm một cặp mũi tên (liền = vào WPSM, đứt = ra): Customer C1–C2, Manager M1–M4, Admin A1–A3, Scheduler, File Storage, Email; đăng nhập/hồ sơ/thông báo ghi một lần cho mọi vai trò. Sắp lại bố cục 3 lần cho không còn đường cắt nhau. Word v8 từ v7: bảng luồng dữ liệu viết lại theo 13 cụm kèm use case, câu cách đọc hình, ảnh Figure 1, nhật ký. Phát hiện API cho Admin ghi tất toán, xuất biên nhận và ghi chú giai đoạn (giao diện Admin ẩn, Report 3 ghi chỉ Manager) → ghi lỗi D-24 ở Report 5, chưa sửa code |
| 2026-11-27 19:50–20:10 | Report 3: vẽ lại 43 màn hình theo khung giao diện React (`src/Client/src/layouts`) và gộp Context Diagram thành một hình | Lỗi cũ: script vẽ mọi vai trò bằng thanh ngang kiểu Admin. Sửa: Manager/Customer có sidebar trái + thanh trên (chuông, avatar; khách có mã sự kiện), trang sự kiện của Manager có breadcrumb, thẻ đầu trang và 8 tab gạch chân, Admin có chuông và "Quản trị viên ▾", A-10 đúng 5 tab, 11 tiêu đề theo code, nút chính màu theme. Context Diagram: bỏ Figures 1a–1h và mã D1–D8, bảng luồng dữ liệu theo chủ đề. Word v7 từ v6: 67 chỗ sửa (thay 43 ảnh màn hình, Figure 1, xóa 8 hình con, câu mô tả bố cục giao diện, tab A-10, nhật ký thay đổi). Giữ thứ tự trang M-15 trước M-14 mà draw.io đã lưu lúc 19:58 |
| 2026-11-27 15:23 | Rà lại Report 3 v6, Report 4 v4 và code | Không còn mã chỉ có ở Report 4; thời điểm đánh giá / khiếu nại và JOB-04 thống nhất; 0 chỗ trích sai GBR; lớp chưa vẽ chỉ còn 4 tác vụ nền (mô tả ở bảng job phần IV) và UpdateProfile (chỉ có API, giao diện không dùng) |
| 16:47 | Rà khớp Word v3 với thư mục Diagram bằng script (liên kết, file, tiêu đề hình, số hình, ảnh, tên lớp trong bảng, bảng database) | Phát hiện 82 dòng Source file của Part II hỏng (lỗi chuỗi trong script dựng Word) và file vòng đời còn tên Figure 14; sửa, dựng lại: 89 liên kết đều mở được |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Code JOB-05 chỉ xét sự kiện hôm nay, khác ý của GBR-09 (nhiệm vụ mở từ lúc khóa) | Ghi tài liệu theo ý định / theo code | Theo code (người dùng yêu cầu khớp code); lỗi của code vẫn ghi ở việc còn lại của CLEAN-ARCH |
| Report 4 thiếu 2 thao tác ghi trong sequence diagram | Vẽ lại sequence từ đầu / thêm ghi chú | Ghi chú dưới sơ đồ: bộ sinh sequence của phiên 26/11 không còn; class diagram thì thêm đủ lớp và đường |
| Context Diagram gom dữ liệu không liên quan trên một mũi tên | Tách mũi tên trong một hình / tách theo vai trò / tổng quan + hình con theo nhóm dữ liệu | Tổng quan + 8 hình con D1–D8 (người dùng duyệt): một hình vẫn đủ đọc, mỗi hình con chỉ có dữ liệu liên quan; tách theo vai trò thì hình Manager vẫn gom 9 loại dữ liệu |
| File draw.io và Word v4 đang mở | Ghi đè / làm trên bản sao | Dựng trên bản sao, chỉ ghi draw.io khi người dùng đã đóng; Word lưu bản mới v5, giữ v4 |
| Hình trong Word lệch với draw.io | Chỉ thay các hình biết là đã đổi / render lại tất cả | Render lại cả 60 hình và màn hình để chắc chắn Word khớp draw.io |
| Class diagram thiếu thuộc tính | Sửa nguồn Mermaid cũ | Viết bộ vẽ draw.io riêng, xếp tay theo tầng: Mermaid tự xếp làm đường cắt qua hộp |
| Nhiều đường use case → interface | Vẽ hết | Phụ thuộc tiêm qua constructor ghi thành thuộc tính `-store: ...`; đường chỉ vẽ cho endpoint → use case → policy/entity, hiện thực và quan hệ giữa entity. Ghi rõ trong đoạn quy ước |
| Nhiều use case cùng gọi một lớp | Mỗi đường một lối | Gom về một trục chung (Figure 7, 10) |
| File Word v1 đang mở trong Word | Ghi đè | Lưu bản mới `_v2.docx`, giữ nguyên v1 |
| Chữ trong hình nhỏ khi vừa khổ A4 | Trang ngang | Hình độ phân giải cao (rộng ~4000 px) để phóng to; trang ngang để người dùng quyết định |

## Vấn đề gặp phải
- Bộ render draw.io cắt mép hình rộng hơn 2000 px (khung trình duyệt nhỏ); đã nới khung lên 4000 px.

## Kết quả kiểm tra
- Render từng hình và xem bằng mắt: không đường cắt qua hộp, bội số nằm ngoài hộp, hàm static gạch chân.
- Word mở được bản v2 (chỉ đọc), xuất PDF 52 trang; chữ mới có trong PDF.
- Chưa kiểm tra: in thử khổ giấy thật.

## Rà nội dung Report 4 (lần 2)
| Chỗ sai | Sửa |
|---|---|
| Đường dẫn "Source file" trỏ tới file không còn (Figure 5…13) | Trỏ tới file thật, giữ dạng hyperlink |
| III.1.1 trỏ "Sign-in and Token Refresh" không có file | Dùng sơ đồ dùng chung Request Authentication and Authorization (các sequence đều ghi "see III.1.1") |
| UC-23 và bảng package ghi PDF tạo bằng QuestPDF | Code không dùng QuestPDF (chỉ còn trong bin cũ); PDF do BeoRepository tạo |
| Database Design: 32 bảng, thiếu EventTerms; Figure 3 thiếu bảng | 33 bảng, 72 CHECK, mục 3.33 EventTerms, dòng quan hệ, Figure 3 có EventTerms |
| Class diagram cũ chia theo 3 nhóm, không khớp sequence | 15 class diagram theo đúng 15 thư mục sequence |

## Vấn đề gặp phải (bổ sung)
- Lần dựng Word theo use case để lọt lỗi: đường dẫn nguồn ghi nguyên văn `${s.folder}` do thoát ký tự sai trong script. Chỉ phát hiện khi chạy script đối chiếu; bài học: luôn chạy check.js sau khi dựng Word.

## Việc còn lại
- Thư mục Database Design còn file sao lưu của draw.io `.$Figure 3 - Database Diagram.drawio.bkp` (tạo 25/11), không thuộc tài liệu; chờ người dùng quyết định xóa.
- Mở Report 3 v6 và Report 4 v4 bằng Word để kiểm tra bố cục, chọn cập nhật mục lục khi Word hỏi.
- Cập nhật ghi chú mã màn hình trong `src/Client/src/routes/paths.js` theo cách đánh số của Report 3.
- Report 4: hình Figure 3 (database) giữ kiểu vẽ cũ, có đường nối chạy qua bảng.
- Bản sao lưu: draw.io gốc Report 3 ở `scratchpad/r3v5/backup`, Report 4 ở `scratchpad/r4/classgen/backup`.
