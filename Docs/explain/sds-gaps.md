# [SDS-GAPS] Các chức năng còn thiếu theo Report 4

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-05 · **Tài liệu:** Report 4 (SDS) II.1–II.3, III.1–III.3, IV.1–IV.5; SRS UC-03, UC-07..UC-16, UC-21..UC-40, UC-47; GBR-01..GBR-10, GBR-12..GBR-15; MSG01, MSG06, MSG08..MSG11, MSG16..MSG26; JOB-01..JOB-06; API-02

## Chức năng này làm gì
Phần này hoàn thiện các màn còn là trang giữ chỗ sau khi chuyển sang React. Khách hàng và Manager thương lượng yêu cầu thay đổi (CR) có tính chi phí và phí phạt, rồi hệ thống sinh phụ lục PDF. Manager chốt BEO ở T-7 kèm 4 file PDF cho các bộ phận, điều phối ngày cưới bằng ảnh minh chứng, ghi nhận thanh toán và quyết toán. Khách hàng đánh giá dịch vụ và gửi khiếu nại sau khi quyết toán. Manager phân bổ tài nguyên dùng chung và hệ thống chặn khi vượt sức chứa. Admin sửa/tắt dịch vụ, xem lịch sử khung giá và đặt bảng phạt theo nhiều khoảng T-day. Sáu job nền chạy theo giờ Việt Nam.

## Luồng xử lý
```text
React (src/Client) -> services/operationsService.js -> /api/wpsm/... (OperationsEndpoints.cs)
  -> filter GBR-12 cho /projects/{id}/... (WpsmApiEndpoints) -> Repository -> SQL Server
  -> IFileService.StoreAsync (PDF, ảnh, chứng từ) -> ổ đĩa riêng; tải về qua URL ký 5 phút (API-02)
Hangfire (giờ Asia/Ho_Chi_Minh) -> OperationsJobs -> cùng repository (JOB-01..JOB-06)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Application/Persistence/OperationsContracts.cs` | DTO và interface của mọi nhóm mới | Một file cho các use case thêm cùng đợt, chia vùng theo màn |
| `src/API/Endpoints/OperationsEndpoints.cs` | Endpoint | Route dự án dùng `{id}` để filter GBR-12 tự kiểm tra; xung đột tài nguyên trả 409 kèm danh sách |
| `Repositories/OperationsSupport.cs` | Hàm dùng chung | Giờ VN, công thức GBR-03, sinh mã `CR-0001`, link thông báo theo URL React, mẫu lịch trình ngày cưới (SDS IV.4.3) |
| `Repositories/ChangeRequestRepository.cs` | UC-07..UC-11, UC-22..UC-24 | Duyệt khi đủ hai bên; tính phí theo ngày duyệt; tạo Spec Item phiên bản mới; tạo phụ lục; BEO Draft hoặc Stale |
| `Repositories/BeoRepository.cs` | UC-27..UC-29, JOB-03 | Nội dung BEO được biên dịch từ Spec Item mới nhất và phụ lục; render đủ 4 PDF rồi mới lưu |
| `Repositories/DayOfRepository.cs` | UC-30..UC-32, JOB-04, JOB-05 | Kiểm tra 1–3 ảnh JPG/PNG trước khi lưu; Overdue chỉ mất khi hoàn thành; trễ = `CompletedAt > DeadlineTime` |
| `Repositories/PaymentRepository.cs` | UC-12, UC-33, UC-34, JOB-02, JOB-06 | Số dư = tổng hiện tại − đã thu; quyết toán phải sau tiệc và bằng đúng số dư, sau đó phát hành biên nhận và chuyển Settled |
| `Repositories/FeedbackRepository.cs` | UC-14..UC-16, UC-35, UC-36 | Chỉ mở sau Settled; mỗi hạng mục đánh giá một lần |
| `Repositories/ResourceRepository.cs` | UC-25, UC-26 | Truy vấn chồng giờ + `sp_getapplock` theo tài nguyên; dòng đang chờ ngoại lệ hoặc bị từ chối không tính |
| `Repositories/ConfigurationAdminRepository.cs` | UC-37, UC-38, UC-40 | Bộ quy tắc phạt được phiên bản theo ngày hiệu lực |
| `Repositories/ManagerWorkRepository.cs`, `NotificationRepository.cs` | M-01, M-06, M-23, G-04 | Chỉ dữ liệu của chính người dùng |
| `src/Infrastructure/Pdf/QuestPdfGenerator.cs` | PDF | Một bố cục A4 cho phụ lục, BEO, biên nhận; font Arial để có dấu tiếng Việt |
| `src/Infrastructure/Jobs/OperationsJobs.cs` | JOB-01..JOB-06 | Mỗi job chỉ chọn dòng còn ở trạng thái cần đổi, chạy lại không sinh trùng |
| `src/Client/src/components/changeRequests/` | Phần CR dùng chung C-05..C-08, M-07..M-09 | Form tạo CR gọi preview sau 400 ms (SDS III.2.2), không lưu |
| `src/Client/src/pages/<role>/<Trang>/` | Các màn mới | Thay toàn bộ trang giữ chỗ; `ScreenPlaceholder` đã xóa |

**Vì sao phí phạt tính lại khi duyệt?** GBR-03 lấy tỷ lệ phạt theo ngày duyệt. Màn tạo CR và chi tiết CR chỉ hiện ước tính theo hôm nay. Khi bên thứ hai duyệt, `FinalizeAsync` tính lại, lưu `CostImpact`, `PenaltyRate`, `PenaltyFee`. Nếu Admin đã duyệt miễn phạt thì phí bằng 0.

**Vì sao Spec Item có phiên bản mới thay vì sửa dòng cũ?** Baseline (phiên bản 1) không được sửa sau khi chốt (GBR-01, trigger `TR_SpecItems_BaselineImmutable`). CR đã duyệt thêm dòng phiên bản kế tiếp. "Đặc tả hiện hành" là phiên bản lớn nhất của mỗi hạng mục.

**Vì sao không có bảng `SettlementReceipts`?** SDS có bảng này, nhưng schema hiện tại thì chưa. Biên nhận quyết toán được lưu thành `StoredFile` với Purpose `SettlementReceipt`, mỗi dự án một file. Cách này không phải đổi schema của `WPSM_DB`.

**Vì sao dòng đang chờ ngoại lệ vẫn có trạng thái `Reserved`?** CHECK của bảng `ResourceAllocations` không có `PendingException`. Truy vấn xung đột bỏ qua dòng có yêu cầu ngoại lệ chưa được duyệt. Khi Admin từ chối, `AdminRepository` chuyển dòng đó sang `Released`.

**Vì sao ảnh minh chứng lưu đường dẫn tuyệt đối?** Các endpoint ảnh cũ (A-13, C-11, PhotoLinks) phục vụ theo `ImageFilePath`. Ảnh mới đi qua `FileService` (kiểm tra chữ ký file, xóa EXIF), rồi ghi đường dẫn local vào `ImageFilePath`, nên không phải sửa các endpoint cũ.

## Quy tắc nghiệp vụ và quyền
- CR chỉ tạo khi baseline đã chốt và tiệc chưa diễn ra. Đơn giá mới phải nằm trong khung giá (MSG06). Duyệt khi đủ khách hàng và Manager (GBR-04). Yêu cầu ngoại lệ đang chờ thì chặn duyệt. Manager từ chối phải ghi lý do; khách hàng thì không bắt buộc (tối đa 300 ký tự). Đề xuất lại xóa cả hai lượt duyệt.
- BEO chỉ đóng băng từ T-7 và khi không còn CR đang thương lượng (GBR-05). CR được duyệt sau khi đóng băng làm BEO lỗi thời. Duyệt lại tạo phiên bản mới; bản cũ giữ nguyên.
- Công việc ngày cưới cần ảnh thì phải có 1–3 ảnh (GBR-06, MSG10). JOB-05 đánh dấu quá hạn và báo Manager (MSG21).
- Thanh toán không vượt số dư (MSG11). Ngày thanh toán không ở tương lai. Chuyển khoản bắt buộc chứng từ. Quyết toán chỉ sau ngày tiệc.
- Đánh giá và khiếu nại chỉ mở sau khi quyết toán. Đánh giá không sửa được (GBR-10).
- Phân bổ tài nguyên không vượt `TotalQuantity` trong khoảng giờ chồng nhau (GBR-09, MSG08), trừ khi Admin duyệt ngoại lệ.
- Khoảng T-day không được chồng lấn (MSG23).
- Quyền: Customer và Manager chỉ xem dự án của mình (filter `/projects/{id}`). BEO, ngày cưới, ghi thanh toán, phân bổ tài nguyên: chỉ Manager. Đánh giá và gửi khiếu nại: chỉ Customer. Cấu hình: chỉ Admin.

## Lệch so với tài liệu
| Tài liệu | Code | Lý do |
|---|---|---|
| SDS 3.24 bảng `SettlementReceipts`, 3.29 `AuditLogs` | Biên nhận là `StoredFile`; chưa có AuditLogs | Không đổi schema `WPSM_DB` khi chưa được đồng ý |
| SDS: `GenerateAddendumPdfJob` chạy Hangfire | Render ngay sau khi commit; lỗi thì lần đọc sau render lại | Cùng kết quả, ít phụ thuộc vào job server |
| SDS 3.19 `ContentJson` của BEO | Nội dung biên dịch lại khi đọc; bản đã chốt nằm ở 4 PDF | Bảng `BEOs` hiện chỉ có `Notes` |
| UC-30 precondition "ngày cưới" | Manager tải lịch trình từ T-1 | Để chuẩn bị trước; JOB-04 vẫn tải lúc 00:00 ngày cưới |
| Thông báo cho Admin khi quá hạn | Chỉ báo Manager; Admin xem ở A-01/A-15 | Admin không có màn thông báo (G-04 chỉ cho Customer và Manager) |

## Cách kiểm tra
`powershell -File tools/e2e/run.ps1`, phần "Report 4 operations" (`tools/e2e/operations.js`). Suite này tạo dự án thật, chốt baseline, đổi mật khẩu khách, rồi kiểm tra:
- **CR:** C-06 tạo qua form; M-08 bắt buộc lý do khi từ chối, Manager duyệt; C-08 khách duyệt. Kiểm tra số liệu GBR-03 trong database, Spec Item phiên bản 2, PDF phụ lục tải được, bản ký. Miễn phạt qua A-18 (UC-47). GBR-12 trả 404.
- **G-04:** danh sách chưa đọc; bấm để mở màn liên quan; đánh dấu tất cả đã đọc.
- **Tài nguyên:** phân bổ trong sức chứa; vượt sức chứa trả 409 (MSG08); hai khung giờ nối tiếp không bị coi là xung đột; gửi ngoại lệ; dòng đang chờ ngoại lệ không bị tính; Admin từ chối thì phân bổ được giải phóng. M-21 và M-22 hiển thị đúng.
- **BEO:** chặn trước T-7; M-10 đóng băng tạo 4 PDF; CR đang thương lượng chặn đóng băng; CR duyệt muộn làm BEO lỗi thời; M-12 tạo v2, v1 vẫn giữ.
- **Thanh toán:** chuyển khoản thiếu chứng từ; vượt số dư (MSG11); T-30 kèm chứng từ; quyết toán bị chặn trước ngày tiệc; M-14 ghi quyết toán qua dialog; M-15 có biên nhận; dự án chuyển Settled; C-10 hiện link biên nhận.
- **Ngày cưới:** tải mẫu lịch trình; thiếu ảnh (MSG10); quá 3 ảnh; M-17 tải ảnh thật; C-11 có URL ký; JOB-05 thật đánh dấu Overdue; M-23 hiện cảnh báo; hoàn thành trễ có cờ trễ.
- **Đánh giá, khiếu nại:** C-13 chấm sao (MSG26), không sửa lại được; C-15 (MSG25); M-19 bắt buộc nội dung phản hồi rồi giải quyết; C-16 hiện kết quả.
- **M-01, M-06, Admin:** M-01 có "Việc của tôi"; M-06 đánh dấu xong. A-02 sửa và bật/tắt dịch vụ; A-04 xem lịch sử; A-06 hiện bảng phạt; A-08 báo chồng lấn trên form (MSG23).

## Hạn chế và việc còn lại
- JOB-01..JOB-06 có unit test ở `tests/Tests/OperationsJobsTests.cs` (EF InMemory, mỗi job chạy hai lần để chắc không sinh trùng). Chỉ JOB-05 đã chạy thật qua lịch Hangfire trong e2e.
- PDF tiếng Việt: test sinh file mẫu (đặt biến `WPSM_PDF_SAMPLE` để lưu ra đĩa); đã mở bằng mắt, dấu hiển thị đúng với font Arial.
- Chưa có `AuditLogs` (SDS 3.29).
- Thông báo cho Admin khi quá hạn (MSG21) chưa có vì Admin không có màn thông báo.
