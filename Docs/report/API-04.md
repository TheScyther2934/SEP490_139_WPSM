# [API-04] Delivery status

| Mục | Nội dung |
|---|---|
| Phụ trách | Cuongnq |
| Iteration / Độ khó | Iteration 1 / Simple |
| Trạng thái | ⚠️ Xong phía WPSM |
| Tiến độ | 80% |
| Ước lượng WBS | 1 PD (1 PD = 4 giờ) |
| Bắt đầu / Kết thúc | 2026-10-30 (sau 23:11) / 2026-10-30 23:36 |
| Thời gian thực tế | Không đo trực tiếp. Git chỉ ghi lúc commit, nên chưa có số giờ thật cho task này. |
| Git | Đã push ở `916aa43` |

## Tiến độ theo mốc
- [x] Đối chiếu tài liệu
- [x] Code xong, build 0 lỗi
- [x] Test tự động đạt
- [ ] Chạy với phụ thuộc thật
- [x] Có file giải thích

## Nhật ký thực hiện
| Thời gian | Việc | Kết quả |
|---|---|---|
| 2026-10-30 23:36 | Webhook HMAC, sửa proxy chuyển chữ ký | Commit `916aa43` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Trạng thái Delivered | Thêm giá trị Status hoặc cột riêng | Cột `DeliveredAt`, giữ đúng CHECK trong SDS |

## Vấn đề gặp phải
I-007

## Kết quả kiểm tra
Trong `tools/e2e/integration.js`, bằng yêu cầu giả lập.

## Việc còn lại
Chọn nhà cung cấp có webhook và đặt `Smtp:WebhookSecret`.

Giải thích code: [api03-04-job07-email.md](../explain/api03-04-job07-email.md)
