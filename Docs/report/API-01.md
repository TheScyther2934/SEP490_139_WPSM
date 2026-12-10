# [API-01] Upload file

| Mục | Nội dung |
|---|---|
| Phụ trách | Cuongnq |
| Iteration / Độ khó | Iteration 1 / Simple |
| Trạng thái | ⚠️ Xong trên ổ local |
| Tiến độ | 80% |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-10-30 (sau 23:11) / 2026-10-30 23:52 |
| Thời gian thực tế | Không đo trực tiếp. Git chỉ ghi lúc commit, nên chưa có số giờ thật cho task này. |
| Git | Đã push ở `916aa43, 5d64240` |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt
- [ ] Chạy với phụ thuộc thật
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-10-30 23:36 | Bảng StoredFiles, FileService, chuyển NRD sang đây | Commit `916aa43` |
| 2026-10-30 23:52 | Xóa metadata JPG/PNG | Commit `5d64240` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Xóa metadata | Mã hóa lại ảnh bằng thư viện hoặc cắt đoạn metadata | Cắt đoạn, không thêm thư viện và không giảm chất lượng |
| Nơi lưu | S3 ngay hoặc ổ local | Ổ local sau interface `IFileStorage`, vì chưa có bucket |

## Vấn đề gặp phải
I-011, I-012

## Kết quả kiểm tra
Trong `tools/e2e/integration.js`.

## Việc còn lại
S3/Azure Blob khi nhóm chốt nơi lưu.

Giải thích code: [api01-02-file-service.md](../explain/api01-02-file-service.md)
