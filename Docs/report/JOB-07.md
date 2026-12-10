# [JOB-07] Dispatch notification emails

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
| 2026-10-30 23:36 | EmailDispatchJob chạy trên Hangfire | Commit `916aa43` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Lịch chạy | BackgroundService hoặc Hangfire | Hangfire theo SDS |
| Thử lại | `AutomaticRetry` hoặc tự quản lý | Tự quản lý để đúng 3 lần, cách 5 phút |

## Vấn đề gặp phải
Không có.

## Kết quả kiểm tra
Hangfire thật trên database test: gửi, hẹn lại +5 phút, bỏ cuộc sau 3 lần.

## Việc còn lại
Không; gửi qua SMTP thật theo dõi ở API-03.

Giải thích code: [api03-04-job07-email.md](../explain/api03-04-job07-email.md)
