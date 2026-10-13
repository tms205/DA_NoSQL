# Tự đánh giá VietFilm theo thang điểm NoSQL

Ngày kiểm tra: 22/09/2026.

## Kết luận

Phần kỹ thuật của dự án đã đủ bằng chứng để hướng tới điểm tối đa. Tuy nhiên chưa thể cam kết 10/10 vì các mục trình bày miệng, nộp đúng hạn và đóng góp từng thành viên chỉ được giảng viên xác nhận trong buổi chấm. Bản hiện tại nên xem là khoảng 9/10 về mức độ sẵn sàng; trần 10/10 nếu nhóm hoàn tất checklist cuối.

## Đối chiếu tiêu chí

| Tiêu chí | Điểm tối đa | Trạng thái | Bằng chứng |
|---|---:|---|---|
| Thiết kế database và tăng cường chức năng thay mục GUI Tool | 2,0 | Đạt về kỹ thuật | Bốn mô hình NoSQL, cache, log, graph recommendation, moderation và dashboard |
| Tạo database, dữ liệu mẫu, truy vấn cơ bản và nâng cao | 2,0 | Đạt | `DatabaseInitializer`, `database/`, dữ liệu mẫu trong bốn kho |
| Import, export, backup và restore | 0,5 | Đạt về quy trình | `scripts/backup.ps1`, `scripts/restore.ps1`; backup đã chạy thành công |
| Truy vấn cơ bản và nâng cao trên công cụ quản trị | 1,0 | Sẵn sàng demo | Script MongoDB, Redis, Cassandra và Neo4j; cần chạy trực tiếp trước giảng viên |
| Database kết nối phần mềm | 0,5 | Đạt | ASP.NET Core kết nối và ghi dữ liệu vào bốn hệ NoSQL |
| Demo ứng dụng | 2,0 | Đạt về chức năng | Quản trị người dùng, CRUD phim, review, cache, log, graph, dashboard |
| Báo cáo đúng nội dung và định dạng | 0,5 | Gần đạt | Báo cáo 57 trang, Times New Roman 13, giãn dòng 1.5; cần điền thành viên và thêm ảnh demo thật |
| Trình bày và trả lời câu hỏi | 0,5 | Chưa thể chấm trước | Có slide và kịch bản 15 phút; phụ thuộc người trình bày |
| Nộp đúng hạn, đủ Word, PowerPoint, source | 0,5 | Đủ file | Gói ZIP cuối có source, Word, PowerPoint và tài liệu kỹ thuật; đúng hạn phụ thuộc thời điểm nộp |
| Phân chia và hoàn thành công việc nhóm | 0,5 | Cần hoàn thiện | `docs/TEAM-REPORT.md` còn chỗ trống, phải điền đúng đóng góp thật |

## Checklist bắt buộc trước khi nộp

1. Điền họ tên, MSSV và lớp trên bìa báo cáo cùng slide đầu.
2. Điền phân công thật và xác nhận từng tuần trong `docs/TEAM-REPORT.md`.
3. Chèn ảnh chụp giao diện và kết quả truy vấn trực tiếp từ MongoDB Compass, Redis CLI, cqlsh và Neo4j Browser vào báo cáo.
4. Thử phục hồi trên một bản sao dữ liệu hoặc môi trường demo riêng. Không chạy `restore.ps1` trên dữ liệu cần giữ.
5. Đổi các mật khẩu mẫu trước khi dùng trên mạng chung.
6. Luyện kịch bản trong `docs/DEMO-GUIDE.md` và chuẩn bị trả lời về partition key, TTL, eventual consistency và graph traversal.
