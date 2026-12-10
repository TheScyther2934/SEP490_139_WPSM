# [DB-LOCALHOST] Chuyển API sang SQL Server đầy đủ (localhost)

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 (Claude thực hiện) |
| Iteration / Độ khó | Ngoài WBS / Dễ |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | - |
| Bắt đầu / Kết thúc | 2026-11-16 22:38 / 2026-11-16 22:43 |
| Thời gian thực tế | khoảng 0,1 giờ |
| Git | Không có thay đổi code (cấu hình nằm trong User Secrets của máy) |

## Tiến độ theo mốc
- [x] Đối chiếu: API đọc `ConnectionStrings:WpsmDb` (appsettings.Development.json trỏ LocalDB); Hangfire dùng chung chuỗi này
- [x] Thực hiện: backup/restore, đặt User Secrets
- [x] Kiểm tra: số dòng khớp, API chạy, Hangfire heartbeat trên localhost
- [x] Chạy với phụ thuộc thật
- [x] Giải thích: không có code mới, ghi trong báo cáo này

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 22:38 | Kiểm tra: `localhost` là SQL Server 2022 Enterprise, LocalDB là 2019 Express; `WPSM_DB` trên localhost có 23 bảng, 0 dòng | Restore được, ghi đè an toàn |
| 22:40 | Dừng API, `BACKUP ... COPY_ONLY, CHECKSUM` từ LocalDB ra `C:\Users\Public\WPSM_DB_localdb_copy.bak` | 8,9 MB |
| 22:41 | `RESTORE ... REPLACE` vào localhost (MOVE vào thư mục DATA của MSSQL16) | SQL Server nâng định dạng 904 → 957; một phiên đang mở trên DB trống bị ngắt |
| 22:42 | `dotnet user-secrets set ConnectionStrings:WpsmDb "Server=localhost;Database=WPSM_DB;Trusted_Connection=True;TrustServerCertificate=True;"` | |
| 22:43 | So số dòng, build API, chạy lại ở 5128 | Users 19, Projects 16, Spec 164, Payments 21, Policies 7, Emails 19, Hangfire jobs 289: hai bên bằng nhau; API 200, Hangfire heartbeat ở localhost |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Chuyển dữ liệu | Chạy schema + seed; chép từng bảng; backup/restore | Backup/restore: giữ đủ dữ liệu, identity, Hangfire, không lỗi thứ tự khóa ngoại |
| Nơi đặt chuỗi kết nối | Sửa appsettings.Development.json; User Secrets | User Secrets: chỉ áp dụng máy này, không đổi cấu hình của nhóm |

## Vấn đề gặp phải
Không có.

## Kết quả kiểm tra
Số dòng khớp ở 7 bảng chính; API khởi động không lỗi; Hangfire của process mới ghi heartbeat vào localhost; LocalDB không còn server Hangfire hoạt động.

## Việc còn lại
- `WPSM_DB` trên LocalDB vẫn còn nhưng không còn được cập nhật. File backup ở `C:\Users\Public` giữ làm bản dự phòng.
- e2e (`run.ps1`) vẫn dùng LocalDB `WPSM_E2E_Test`, không bị ảnh hưởng.
- Muốn quay lại LocalDB: `dotnet user-secrets remove ConnectionStrings:WpsmDb --project src/API/API.csproj`.
