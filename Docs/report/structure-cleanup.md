# [Repo] Dọn cấu trúc dự án

| Mục | Nội dung |
|---|---|
| Phụ trách | cuongnqhe173086 |
| Iteration / Độ khó | Dọn dẹp |
| Trạng thái | ⚠️ Xong phần chắc chắn, còn chờ quyết định |
| Tiến độ | 60% |
| Ước lượng WBS | Không có trong WBS |
| Bắt đầu / Kết thúc | 2026-11-03 21:20 / 2026-11-03 21:38 |
| Thời gian thực tế | khoảng 0,3 giờ |
| Git | Chưa commit (thay đổi đang staged) |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu: sơ đồ package của SDS (backend và Web)
- [x] Code xong, build 0 lỗi, 0 cảnh báo
- [x] Test tự động đạt: `dotnet test WPSM.sln` 20/20
- [ ] Chạy với phụ thuộc thật: không cần (không đổi hành vi)
- [ ] Có file giải thích: không cần (không có code mới)

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-11-03 21:20 | Kiểm kê cấu trúc | 16 thư mục chỉ có `.gitkeep`, 4 `.gitkeep` thừa, 3 file chết, project test nằm ngoài solution, project `Domain` rỗng, 2 bản Developer Guide khác nhau, package JwtBearer không dùng |
| 2026-11-03 | Xóa placeholder và file chết, thêm `tests/Tests` vào solution | Build 0 lỗi, unit test 20/20 |
| 2026-11-03 21:38 | Hỏi người dùng về Domain, Developer Guide và JwtBearer | Người dùng dừng lại, muốn xem phương án React trước |
| 2026-11-03 22:02 | Chẩn đoán IDE báo 77 lỗi CS0246 (I-015) | C# Dev Kit nạp tên cũ `WPSM.*.csproj` từ cache `.vs/ProjectEvaluation`; sửa lệnh cũ trong CLAUDE.md, README; thêm L-16. Người dùng tự xóa cache và mở lại VS Code |
| 2026-11-03 22:08 | Xóa 15 file restore mang tên cũ (`obj/WPSM.*.csproj.nuget.*`) ở 5 project, chạy `dotnet restore`; đối chiếu `Projects.log` | Cache trong `obj/` đã sạch; lỗi IDE vẫn còn tới khi xóa `.vs/ProjectEvaluation` (người dùng làm, cần đóng VS Code) |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Thư mục rỗng theo sơ đồ SDS | Giữ `.gitkeep` / xóa | Xóa; git không lưu thư mục rỗng, khi có code đầu tiên thì tạo lại theo sơ đồ. Khôi phục được bằng `git restore --staged src && git checkout -- src` |
| `WPSM.API.csproj.user` đã lỡ commit | Xóa file / chỉ bỏ khỏi git | Chỉ bỏ khỏi git; file vẫn ở máy, `.gitignore` đã có `*.csproj.user` |
| Project `Domain` rỗng, Developer Guide trùng, JwtBearer | Tự quyết / hỏi | Hỏi, vì đụng tới kiến trúc theo SDS và tài liệu chung của nhóm |

## Vấn đề gặp phải
Lệnh xóa dùng `rmdir` với biến tính từ `dirname` bị cơ chế an toàn chặn; đã làm lại bằng `git rm` với đường dẫn ghi rõ từng file.

## Kết quả kiểm tra
Build Release 0 lỗi, 0 cảnh báo; `dotnet test WPSM.sln` đạt 20/20. Đã xóa `src/API/WpsmPortalStore.cs`, `src/API/WPSM.API.http` và 20 file `.gitkeep`.

## Việc còn lại
- **Chờ quyết định:** giữ hay xóa project `Domain`; gộp `Dev guide/` và `Docs/` thành một bản Developer Guide; gỡ package `Microsoft.AspNetCore.Authentication.JwtBearer`.
- **Test JavaScript lỗi:** `node --test tests/*.cjs` có 1 test lỗi, chưa xem.
- **Có thể thay đổi lớn:** nếu chuyển giao diện sang React (đang xem trước), cấu trúc `WPSM.Web` sẽ đổi.
