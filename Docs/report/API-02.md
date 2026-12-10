# [API-02] Get file URL

| Mục | Nội dung |
|---|---|
| Phụ trách | Cuongnq |
| Iteration / Độ khó | Iteration 1 / Medium |
| Trạng thái | ✅ Xong |
| Tiến độ | 100% |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-10-30 (sau 23:11) / 2026-10-30 23:36 |
| Thời gian thực tế | Không đo trực tiếp. Git chỉ ghi lúc commit, nên chưa có số giờ thật cho task này. |
| Git | Đã push ở `916aa43` |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt
- [x] Chạy với phụ thuộc thật
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-10-30 23:36 | Link ký HMAC 5 phút, kiểm tra quyền, sửa proxy | Commit `916aa43` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Bảo vệ file | Kiểm tra cookie khi tải hoặc link có chữ ký | Link có chữ ký theo SDS, hết hạn sau 5 phút |

## Vấn đề gặp phải
I-001

## Kết quả kiểm tra
Trong `tools/e2e/integration.js`: sửa chữ ký, đổi hạn, ẩn danh, sai vai trò.

## Việc còn lại
Không.

Giải thích code: [api01-02-file-service.md](../explain/api01-02-file-service.md)
