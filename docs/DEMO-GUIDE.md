# Hướng dẫn demo theo thang điểm

## 1 Chuẩn bị

Khởi động `docker compose up`, mở sẵn website, MongoDB Compass, Redis CLI, `cqlsh` và Neo4j Browser. Đăng nhập tài khoản demo ở một cửa sổ và admin ở cửa sổ ẩn danh.

## 2 Kịch bản trình bày 15 phút

1. Nêu bài toán và kiến trúc polyglot persistence; giải thích vì sao mỗi loại dữ liệu thuộc một CSDL.
2. MongoDB: mở ba collection, chỉ mục và chạy tìm kiếm/aggregation cơ bản, nâng cao.
3. Redis: cho xem session, leaderboard, recent searches và TTL.
4. Cassandra: mở schema query-first, thực hiện xem phim rồi truy vấn log theo user/ngày và phim/ngày.
5. Neo4j: hiển thị graph Movie-Genre-Person, thao tác yêu thích, chạy truy vấn gợi ý nhiều cấp.
6. Demo người dùng: tìm/lọc, xem chi tiết, yêu thích, gửi đánh giá, hồ sơ và gợi ý.
7. Demo admin: thống kê, CRUD phim, duyệt đánh giá, khóa/mở user.
8. Chạy test, backup MongoDB và giải thích phục hồi/đồng bộ Neo4j.

## 3 Đối chiếu thang điểm

| Tiêu chí | Bằng chứng trong dự án |
|---|---|
| Tạo database và dữ liệu đầy đủ | `Services/DatabaseInitializer.cs`, schema Mongo và ba kho còn lại |
| Truy vấn cơ bản và nâng cao | thư mục `database/` |
| Import export backup restore | `scripts/backup.ps1`, `scripts/restore.ps1`, seed idempotent |
| Kết nối ứng dụng | `Infrastructure/` (MongoContext, CassandraContext) và các service C# |
| Quản trị người dùng | admin user list, khóa/mở, phân quyền server-side |
| Thao tác CSDL | CRUD phim, review, cache invalidation, graph sync |
| Chức năng bài toán | tìm phim, chi tiết, yêu thích, đánh giá, gợi ý, thống kê |
| Hỗ trợ khác | responsive UI, health check, test tự động, audit log |

## 4 Câu hỏi thường gặp

**Vì sao không lưu tất cả vào MongoDB?** Mỗi kho giải quyết một kiểu truy cập: Redis có TTL và sorted set, Cassandra ghi log lớn theo thời gian, Neo4j truy vấn quan hệ nhiều cấp. Việc tách giúp minh họa đúng bản chất của các mô hình NoSQL.

**Kho nào là nguồn sự thật?** MongoDB là nguồn nghiệp vụ. Redis là dữ liệu tạm/dẫn xuất; Neo4j có thể đồng bộ lại; Cassandra là audit log append-oriented.

**Có bảo đảm ACID xuyên bốn CSDL không?** Không có distributed transaction. Hệ thống dùng ghi chính vào MongoDB rồi đồng bộ dữ liệu dẫn xuất; thao tác phụ có thể retry. Đây là lựa chọn nhất quán cuối cùng phù hợp ứng dụng review.
