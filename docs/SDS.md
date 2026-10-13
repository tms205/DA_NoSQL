# Đặc tả thiết kế hệ thống VietFilm NoSQL

## 1 Kiến trúc tổng thể

```mermaid
flowchart LR
  B[Trình duyệt] --> E[ASP.NET Core MVC / Razor Views]
  E --> M[(MongoDB)]
  E --> R[(Redis)]
  E --> C[(Cassandra)]
  E --> N[(Neo4j)]
  M -->|nguồn nghiệp vụ| N
  E --> V[Giao diện người dùng và Admin]
```

ASP.NET Core thực hiện mô hình MVC phía máy chủ kết hợp Razor Views. MongoDB là nguồn dữ liệu nghiệp vụ chính. Các dịch vụ chuyên biệt được gọi qua lớp service để Controller không phụ thuộc chi tiết driver.

## 2 Thiết kế MongoDB

### users

`username`, `email`, `passwordHash`, `fullName`, `avatarUrl`, `role`, `status`, `favoriteMovieIds[]`, timestamps. Yêu thích được nhúng dưới dạng mảng tham chiếu vì thường đọc cùng hồ sơ và quy mô mỗi người hữu hạn.

### movies

`title`, `slug`, `summary`, `releaseYear`, `runtimeMinutes`, `type`, `genres[]`, `director`, `cast[]`, media URL, trạng thái, các số liệu tổng hợp. Diễn viên được nhúng để trang chi tiết chỉ cần một lần đọc; đồng thời được đồng bộ thành node Neo4j cho truy vấn quan hệ.

### reviews

`movieId`, `userId`, `rating`, `title`, `content`, `status`, thông tin kiểm duyệt, timestamps. Unique compound index `(movieId,userId)` thực thi quy tắc một đánh giá mỗi người mỗi phim.

## 3 Thiết kế Redis

- `cache:home`, `cache:movie:<id>`: JSON cache, TTL 5 phút.
- `leaderboard:movies`: sorted set, score là lượt xem nhanh.
- `recent-searches:<userId>`: list tối đa 10 phần tử, TTL 7 ngày.

Phiên đăng nhập dùng cookie được ASP.NET Core ký và mã hóa bằng Data Protection; Redis chỉ lưu cache, lịch sử tìm kiếm và leaderboard.

## 4 Thiết kế Cassandra

Ba bảng được thiết kế theo truy vấn:

- `activity_by_user`: partition `(user_id,event_date)`, clustering theo thời gian giảm dần. Trả lời “hôm nay người dùng đã làm gì”.
- `activity_by_month`: partition `(month,action)`. Trả lời “trong tháng có các sự kiện loại X nào”.
- `views_by_movie`: partition `(movie_id,view_date)`. Trả lời “ai xem phim này trong ngày”.

Chia partition theo ngày/tháng ngăn partition tăng vô hạn. `timeuuid` giải quyết nhiều sự kiện cùng timestamp.

## 5 Thiết kế Neo4j

Node: `User`, `Movie`, `Genre`, `Person`. Quan hệ: `LIKES`, `VIEWED`, `RATED`, `IN_GENRE`, `ACTED_IN`, `DIRECTED`. Các trường id/name có unique constraint. Gợi ý đi từ người dùng đến phim đã tương tác, qua thể loại chung đến phim ứng viên, rồi loại phim đã thích hoặc đánh giá.

## 6 Luồng dữ liệu chính

### Xem phim

1. Đọc movie và review đã duyệt từ MongoDB.
2. Tăng `viewCount` ở MongoDB và score trong Redis.
3. Ghi lượt xem và activity vào Cassandra.
4. Nếu đã đăng nhập, tạo quan hệ `VIEWED` trong Neo4j.

### Gửi và duyệt đánh giá

1. Upsert review theo cặp movie-user ở MongoDB, trạng thái `pending`.
2. Ghi activity Cassandra và quan hệ `RATED` Neo4j.
3. Admin chuyển sang `approved` hoặc `hidden`.
4. Aggregate review đã duyệt để cập nhật `averageRating` và `reviewCount` của movie.

### Thêm sửa phim

MongoDB ghi trước và Neo4j đồng bộ sau. Cache liên quan bị xóa. Mọi thao tác được ghi Cassandra. MongoDB là nguồn để chạy lại seed/đồng bộ graph khi cần phục hồi.

## 7 Chỉ mục và nhất quán

- MongoDB: unique `username`, `email`, `slug`; text index; index cho trạng thái, năm, loại, thể loại và khóa tham chiếu.
- Redis và các số liệu đồ thị có thể nhất quán cuối cùng; mất cache không mất nghiệp vụ.
- Điểm trung bình là dữ liệu dẫn xuất và được tính lại sau kiểm duyệt hoặc xóa review.
- Xóa phim thực hiện dọn review MongoDB, node Neo4j và cache. Log Cassandra được giữ cho mục đích kiểm toán.

## 8 Triển khai

Docker Compose dựng năm container trong một network mặc định. Dữ liệu của bốn CSDL nằm trong named volume. Ứng dụng chờ kết nối, tạo keyspace/table/constraint còn thiếu, seed idempotent rồi phục vụ cổng 3000.
