# [API-03] Send email

| Mục | Nội dung |
|---|---|
| Phụ trách | Cuongnq |
| Iteration / Độ khó | Iteration 1 / Simple |
| Trạng thái | ⚠️ Xong code |
| Tiến độ | 80% |
| Ước lượng WBS | 0.5 PD (1 PD = 4 giờ) |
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
| 2026-10-30 23:36 | SmtpEmailSender, outbox, email credentials và freeze | Commit `916aa43` |
| 2026-10-30 23:52 | Ẩn mật khẩu khi có SMTP, MSG27, gửi lại | Commit `5d64240` |

## Hướng giải quyết
| Vấn đề | Hướng đã cân nhắc | Hướng chọn và lý do |
|---|---|---|
| Gửi email | Gửi trực tiếp hoặc qua outbox | Outbox, để email và dữ liệu cùng commit |
| Dev chưa có SMTP | Báo lỗi hoặc ghi file | Ghi `.eml` để vẫn test được |

## Vấn đề gặp phải
I-011

## Kết quả kiểm tra
Qua `.eml`, và `tools/e2e/smtp.js` kiểm tra ẩn mật khẩu.

## Việc còn lại
Cấu hình `Smtp:*` và test gửi thật.

Giải thích code: [api03-04-job07-email.md](../explain/api03-04-job07-email.md)
