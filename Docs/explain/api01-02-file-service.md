# [API-01, API-02] Lưu và tải file

**Trạng thái:** ✅ Xong trên ổ local · **Ngày:** 2026-10-30 · **Tài liệu:** API-01, API-02, GBR-12, MSG17, SDS 3.27

## Chức năng này làm gì
Lưu biên nhận, ảnh và PDF vào thư mục riêng. Người dùng chỉ tải được qua link có chữ ký, hết hạn sau 5 phút, sau khi đã kiểm tra quyền.

## Luồng xử lý
```text
Upload: POST /files -> FileService.UploadAsync -> LocalDiskFileStorage + bảng StoredFiles
Tải:    GET /files/{id} (kiểm tra quyền) -> URL có chữ ký -> GET /files/{id}/content (kiểm tra chữ ký)
```

## Giải thích code
| File | Vai trò | Điểm cần hiểu |
|---|---|---|
| `src/Infrastructure/Files/FileService.cs` | Nghiệp vụ file | Kiểm tra quyền, loại file, ký URL |
| `src/Infrastructure/Files/LocalDiskFileStorage.cs` | Ghi đĩa | Chặn đường dẫn thoát khỏi thư mục gốc |
| `src/Infrastructure/Files/ImageMetadataStripper.cs` | Xóa EXIF/GPS | Bỏ đoạn metadata, không mã hóa lại ảnh |
| `WPSM.Web/Program.cs` | Proxy | Chuyển `Content-Disposition` và `nosniff` |

**Vì sao xem magic bytes?** Đuôi file và Content-Type do người gửi quyết định, còn vài byte đầu mới cho biết file thật.

**Vì sao endpoint content cho ẩn danh?** Link đã mang chữ ký HMAC và thời hạn; quyền được kiểm tra lúc cấp link. Đổi `expires` làm chữ ký sai nên không gia hạn được.

**Vì sao ghi đĩa trước, DB sau?** Nếu ghi DB lỗi, code xóa file vừa ghi để không sót file rác.

## Quy tắc nghiệp vụ và quyền
- Tối đa 10 MB; chỉ JPG, PNG, PDF hợp lệ (MSG17).
- Chỉ Manager phụ trách dự án được upload. Khách của dự án và Manager phụ trách được tải; Admin thì không.

## Cách kiểm tra
`tools/e2e/integration.js`: file giả, quá dung lượng, sửa chữ ký, đổi hạn, ẩn danh, sai vai trò, xóa metadata.

## Hạn chế và việc còn lại
Chưa có S3/Azure Blob. Muốn thêm thì cài `IFileStorage` mới. Production bắt buộc đặt `Files:SigningKey`.
