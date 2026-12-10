# [API] Tách endpoint khỏi Program.cs

**Trạng thái:** ✅ Xong · **Ngày:** 2026-11-03 · **Tài liệu:** quyết định nhóm dùng Minimal API (CLAUDE.md). SDS mục 16 mô tả Controller; nhóm không chuyển sang Controller.

## Chức năng này làm gì
Không đổi hành vi. 43 endpoint trước đây nằm chung trong `src/API/Program.cs` (555 dòng) được chia theo nhóm chức năng, để mỗi người sửa một file và ít conflict khi merge. `Program.cs` còn 158 dòng, chỉ gồm cấu hình và một dòng gọi `app.MapWpsmApi()`.

## Luồng xử lý
```text
Program.cs -> app.MapWpsmApi() (WpsmApiEndpoints.cs: nhóm /api/wpsm + bộ lọc chung)
           -> MapProjectEndpoints, MapFileEndpoints, MapConfigurationEndpoints,
              MapAdminEndpoints, MapAuthEndpoints, MapCustomerEndpoints
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/API/Endpoints/WpsmApiEndpoints.cs` | Tạo nhóm `/api/wpsm`, gắn bộ lọc chung | Bộ lọc chặn tài khoản chưa đổi mật khẩu và chặn truy cập dự án ngoài phạm vi (GBR-12); gắn trên nhóm nên áp cho mọi endpoint |
| `AuthEndpoints.cs` | Đăng nhập, đăng xuất, `/auth/me`, đổi mật khẩu, hồ sơ | |
| `ProjectEndpoints.cs` | Bootstrap, dự án, đặc tả, đóng băng, NRD, sảnh, phụ lục | |
| `FileEndpoints.cs` | API-01, API-02, webhook API-04 | |
| `ConfigurationEndpoints.cs` | Catalog, khung giá, chính sách | |
| `AdminEndpoints.cs` | A-01, A-09..A-18 | Cả nhóm `/admin` chỉ cho role Admin |
| `CustomerEndpoints.cs` | `/customer/*` | Endpoint ảnh nhận `IWebHostEnvironment` qua tham số thay vì lấy từ biến `app` |
| `EndpointHelpers.cs` | `UserId`, `VerifyPassword`, `PasswordVersion`, `PhotoFile`… | Dùng bằng `using static`, nên thân endpoint giữ nguyên |
| `Requests.cs` | Các record request | Đặt trong `API.Endpoints` để không bị nhầm với record cùng tên, khác trường trong `API` (`WpsmPortalStore.cs`, hiện không còn ai dùng) |

**Thêm endpoint mới:** viết vào file của nhóm tương ứng. Nhóm mới thì tạo file `XxxEndpoints.cs` với hàm `MapXxxEndpoints(this RouteGroupBuilder api)` và gọi thêm trong `WpsmApiEndpoints.cs`.

## Quy tắc nghiệp vụ và quyền
Không đổi: đường dẫn, phân quyền theo role và bộ lọc chung giữ nguyên như cũ.

## Cách kiểm tra
- **Đối chiếu route:** so danh sách route trước và sau, đủ 33 route cũ cộng 10 route Admin.
- **Build:** 0 lỗi, 0 cảnh báo.
- **E2E:** `run.ps1` cho kết quả giống hệt trước khi tách: `G-01`, Admin và quét màn hình đạt; `integration`, `C-09`, `SMTP`, `M-05` vẫn lỗi như cũ.

## Hạn chế và việc còn lại
- **Dễ conflict khi merge:** nhánh khác đang sửa `Program.cs` (ví dụ bản sửa Hangfire ở `origin/vietnh`). Ai đã thêm endpoint vào `Program.cs` thì khi merge cần chuyển endpoint đó sang file nhóm tương ứng.
- **Có thể xóa `WpsmPortalStore.cs`:** file không còn được dùng.
