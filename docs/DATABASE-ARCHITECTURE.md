# Kiến Trúc Cơ Sở Dữ Liệu NoSQL & Hướng Dẫn Kỹ Thuật (VietFilm)

Tài liệu này dành cho các thành viên trong nhóm nhằm nắm rõ toàn bộ **4 hệ cơ sở dữ liệu NoSQL** đang được sử dụng trong dự án VietFilm (.NET 8 C# MVC), chi tiết dữ liệu được lưu trữ, vị trí xử lý trong mã nguồn và cách chạy các kịch bản kiểm tra trực tiếp.

---

## 1. Bảng Tổng Quan 4 Hệ CSDL NoSQL

| Hệ CSDL | Mô hình | Dữ liệu lưu trữ chính | Vai trò trong hệ thống |
|---|---|---|---|
| **MongoDB 7** | **Document** (BSON/JSON) | Phim (Movies), Người dùng (Users), Đánh giá (Reviews) | **Nguồn dữ liệu nghiệp vụ chính** (Single Source of Truth) |
| **Redis 7** | **In-Memory Key-Value** | Cache trang chủ, Leaderboard, Lịch sử tìm kiếm, Mã OTP, Token phiên an toàn | **Truy xuất siêu tốc & Dữ liệu có thời hạn (TTL)** |
| **Cassandra 5** | **Wide-Column Store** | Lượt xem theo ngày, Nhật ký hoạt động người dùng, Báo cáo kiểm toán theo tháng | **Dữ liệu lớn theo thời gian (Time-Series / Audit Logs)** |
| **Neo4j 5** | **Graph (Đồ thị)** | Node: User, Movie, Genre, Person. Cạnh: LIKES, VIEWED, RATED, IN_GENRE, ACTED_IN, DIRECTED | **Mạng lưới quan hệ & Công cụ gợi ý phim cá nhân hóa** |

---

## 2. Chi Tiết Dữ Liệu & Vị Trí Lưu Xuống CSDL Trong Code

### A. MongoDB (Document Store)
MongoDB lưu trữ các tài liệu BSON lồng nhau (Embedded Documents), giúp lấy trọn vẹn thông tin phim trong 1 truy vấn mà không cần `JOIN`.

#### 1. Collection `movies`
- **Dữ liệu lưu**:
  - `title`, `slug`, `summary`, `releaseYear`, `runtimeMinutes`, `type` (`movie`/`series`).
  - Mảng thể loại: `genres: ["Tâm lý", "Tình cảm"]`.
  - Mảng diễn viên: `cast: [{ name: "Trần Nghĩa", role: "Ngạn", photoUrl: "..." }]`.
  - `director`, `posterUrl`, `bannerUrl`, `trailerUrl`.
  - Điểm trung bình `averageRating`, số lượng đánh giá `reviewCount`, lượt xem `viewCount`, cờ `published`.
- **File định nghĩa**: `Models/Movie.cs`
- **Nơi thực hiện lưu xuống MongoDB trong code**:
  - `Services/DatabaseInitializer.cs` (`line 130`): Nạp tự động 18 bộ phim kinh điển Việt Nam.
  - `Controllers/AdminController.cs` (`line 73`): `InsertOneAsync` khi Admin tạo phim mới (`POST /admin/phim`).
  - `Controllers/AdminController.cs` (`line 104`): `ReplaceOneAsync` khi Admin sửa phim (`POST /admin/phim/{id}`).
  - `Services/MovieService.cs` (`line 22`): Tự động tính toán lại `averageRating` và `reviewCount` sau khi có review được duyệt.
  - `Controllers/MoviesController.cs` (`line 51`): `UpdateOneAsync` tăng `viewCount` khi xem chi tiết phim.

#### 2. Collection `users`
- **Dữ liệu lưu**:
  - `username`, `email`, mật khẩu băm an toàn `passwordHash` (BCrypt cost 12).
  - `fullName`, `avatarUrl` (ảnh tải lên từ máy tính hoặc link web).
  - `role`: `"user"` hoặc `"admin"`.
  - `status`: `"active"` hoặc `"locked"`.
  - `favoriteMovieIds`: Mảng các `ObjectId` chứa danh sách phim yêu thích của người dùng.
- **File định nghĩa**: `Models/User.cs`
- **Nơi thực hiện lưu xuống MongoDB trong code**:
  - `Controllers/AuthController.cs` (`line 102`): `InsertOneAsync` tạo tài khoản mới sau khi xác thực OTP thành công.
  - `Controllers/AccountController.cs` (`line 80`): Cập nhật họ tên và ảnh avatar do người dùng tải lên từ máy tính.
  - `Controllers/AccountController.cs` (`line 124`): Cập nhật mật khẩu băm mới khi người dùng đổi mật khẩu.
  - `Controllers/MoviesController.cs` (`line 85`): Thêm hoặc xóa phim yêu thích (`$addToSet` / `$pull`).
  - `Controllers/AdminController.cs` (`line 161`): Khóa hoặc mở khóa tài khoản thành viên (`active` $\leftrightarrow$ `locked`).

#### 3. Collection `reviews`
- **Dữ liệu lưu**:
  - `movieId` (`ObjectId`), `userId` (`ObjectId`).
  - Số sao `rating` (1 đến 5), tiêu đề `title`, nội dung `content`.
  - Trạng thái `status`: `"pending"` (chờ duyệt), `"approved"` (đã duyệt công khai), `"hidden"` (đã ẩn).
  - `moderatedBy` (`ObjectId` của admin duyệt), `moderatedAt` (thời điểm duyệt).
  - Có chỉ mục Compound Unique Index `(movieId, userId)` để mỗi người chỉ được viết 1 đánh giá cho mỗi phim.
- **File định nghĩa**: `Models/Review.cs`
- **Nơi thực hiện lưu xuống MongoDB trong code**:
  - `Controllers/MoviesController.cs` (`line 125`): `UpdateOneAsync` với `IsUpsert = true` khi thành viên gửi đánh giá.
  - `Controllers/AdminController.cs` (`line 148`): `FindOneAndUpdateAsync` khi Admin bấm Duyệt hoặc Ẩn đánh giá.

---

### B. Redis (In-Memory Key-Value & Cấu Trúc Dữ Liệu Nâng Cao)
Redis lưu trên RAM với tốc độ đọc/ghi micro-giây, hỗ trợ cơ chế tự động xóa sau thời gian hết hạn (TTL).

#### 1. Cache trang chủ (`cache:home`)
- **Kiểu dữ liệu**: String (JSON string chứa danh sách phim nổi bật và mới nhất).
- **TTL**: 300 giây (5 phút).
- **Mục đích**: Trang chủ tải tức thì mà không cần truy vấn lại MongoDB.
- **Vị trí code**: `Services/CacheService.cs` (`SetHomePublicAsync`).

#### 2. Bảng xếp hạng thời gian thực (`leaderboard:movies`)
- **Kiểu dữ liệu**: **Sorted Set (ZSET)**. Score: số lượt xem; Member: `movieId`.
- **Mục đích**: Tự động xếp hạng top phim xem nhiều nhất mà không cần chạy query `ORDER BY` trong CSDL chính.
- **Vị trí code**: `Services/CacheService.cs` (`SortedSetIncrementAsync("leaderboard:movies", movieId, 1)`).

#### 3. Lịch sử tìm kiếm gần đây (`recent-searches:{userId}`)
- **Kiểu dữ liệu**: **List** (tối đa 10 phần tử).
- **TTL**: 604,800 giây (7 ngày).
- **Mục đích**: Ghi nhớ 10 từ khóa tìm kiếm gần nhất của người dùng.
- **Vị trí code**: `Services/CacheService.cs` (`ListLeftPushAsync` kết hợp `ListTrimAsync(0, 9)`).

#### 4. Xác thực OTP Quên mật khẩu (`otp:{email}`)
- **Kiểu dữ liệu**: String (Mã OTP 6 số ngẫu nhiên).
- **TTL**: 300 giây (5 phút).
- **Mục đích**: Lưu mã OTP gửi qua hòm thư thật để so khớp ở Bước 2.
- **Vị trí code**: `Controllers/AuthController.cs` (`POST /quen-mat-khau`).

#### 5. Phiên đặt lại mật khẩu an toàn (`reset-token:{token}`)
- **Kiểu dữ liệu**: String (Key là token ngẫu nhiên an toàn, Value là email).
- **TTL**: 600 giây (10 phút).
- **Mục đích**: Đảm bảo người dùng chỉ đổi được mật khẩu khi đã nhập đúng OTP; chống bypass và chống replay attack.
- **Vị trí code**: `Controllers/AuthController.cs` (`POST /xac-thuc-otp`).

#### 6. Xác thực OTP Đăng ký (`reg-otp:{email}` & `reg-data:{email}`)
- **Kiểu dữ liệu**: `reg-otp` (String 6 số, TTL 5 phút); `reg-data` (JSON dữ liệu đăng ký tạm, TTL 10 phút).
- **Mục đích**: Tạm giữ thông tin người dùng trên Redis; chỉ tạo User chính thức trên MongoDB khi đã xác nhận mã OTP gửi về hòm thư, loại bỏ hoàn toàn tài khoản rác.
- **Vị trí code**: `Controllers/AuthController.cs` (`POST /dang-ky` & `POST /xac-thuc-dang-ky`).

---

### C. Apache Cassandra (Wide-Column Store - Time-Series)
Cassandra áp dụng nguyên tắc **Query-First** (thiết kế bảng bám sát từng câu truy vấn, tối ưu hóa thông lượng ghi cực lớn và phân tán cao).

#### 1. Bảng `activity_by_user`
- **Partition Key**: `(user_id, event_date)`
- **Clustering Key**: `event_time DESC, event_id ASC`
- **Mục đích**: Truy vấn toàn bộ hành vi của 1 người dùng trong ngày (đăng nhập, xem phim, đánh giá, yêu thích, đổi mật khẩu).
- **Vị trí code**: `Services/ActivityService.cs` (`LogAsync`).

#### 2. Bảng `activity_by_month`
- **Partition Key**: `(month, action)`
- **Clustering Key**: `event_time DESC, event_id ASC`
- **Mục đích**: Phục vụ báo cáo kiểm toán (Audit Log) theo tháng cho từng loại thao tác (ví dụ: thống kê các lần `CREATE_MOVIE` của admin trong tháng 09/2026).
- **Vị trí code**: `Services/ActivityService.cs` (`LogAsync`).

#### 3. Bảng `views_by_movie`
- **Partition Key**: `(movie_id, view_date)`
- **Clustering Key**: `viewed_at DESC, event_id ASC`
- **Mục đích**: Ghi nhận luồng sự kiện lượt xem theo thời gian của từng bộ phim trong ngày mà không gây nghẽn cổ chai cho MongoDB.
- **Vị trí code**: `Services/ActivityService.cs` (`LogViewAsync`).

---

### D. Neo4j (Graph Database - Đồ thị & Gợi ý)
Neo4j biểu diễn các mối quan hệ phức tạp nhiều chiều giữa người dùng, bộ phim, thể loại và các nghệ sĩ.

#### 1. Cấu trúc Node (Đỉnh)
- `(:User {id, username})`: Đỉnh người dùng.
- `(:Movie {id, title, slug})`: Đỉnh bộ phim.
- `(:Genre {name})`: Đỉnh thể loại phim.
- `(:Person {name})`: Đỉnh đạo diễn hoặc diễn viên.

#### 2. Cấu trúc Relationship (Cạnh có hướng)
- `(Movie)-[:IN_GENRE]->(Genre)`: Phim thuộc thể loại.
- `(Person)-[:DIRECTED]->(Movie)`: Đạo diễn của phim.
- `(Person)-[:ACTED_IN]->(Movie)`: Diễn viên đóng trong phim.
- `(User)-[:LIKES]->(Movie)`: Người dùng bấm thích phim.
- `(User)-[:VIEWED]->(Movie)`: Người dùng đã xem chi tiết phim.
- `(User)-[:RATED]->(Movie)`: Người dùng đã gửi đánh giá phim.

#### 3. Thuật toán gợi ý cá nhân hóa (Collaborative Filtering)
- **Truy vấn Cypher**:
  ```cypher
  MATCH (u:User {id:$userId})-[:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
  WHERE NOT (u)-[:LIKES|RATED]->(candidate)
  RETURN candidate.id, candidate.title, count(DISTINCT seen) AS relevance
  ORDER BY relevance DESC LIMIT 10;
  ```
- **Ý nghĩa**: Bắt đầu từ người dùng $\rightarrow$ đi tới các phim người này đã tương tác $\rightarrow$ qua các thể loại chung $\rightarrow$ tìm các phim ứng viên mà người này chưa từng thích/đánh giá $\rightarrow$ xếp hạng độ phù hợp (relevance) theo số lượng điểm chung.
- **Vị trí code**: `Services/GraphService.cs` (`GetRecommendationsAsync`).

---

## 3. Giải Thích Các File Kịch Bản Trong Thư Mục `database/`

Các tệp kịch bản này dùng để kiểm tra độc lập từng CSDL bằng dòng lệnh hoặc công cụ giao diện:

### A. `database/mongodb/queries.mongosh.js`
- **Cách chạy**: 
  ```bash
  docker compose exec mongodb mongosh vietfilm /scripts/queries.mongosh.js
  ```
- **Chức năng các lệnh**:
  - `db.movies.find({ published: true, genres: 'Tình cảm', releaseYear: { $gte: 2019 } })`: Lọc phim đa điều kiện.
  - `db.movies.find({ $text: { $search: 'Victor Vũ' } })`: Tìm kiếm toàn văn (Text Search) theo đạo diễn/diễn viên.
  - `db.movies.aggregate(...)`: Đường ống gom nhóm thể loại, tính số lượng phim, điểm trung bình và tổng lượt xem.
  - `db.reviews.aggregate(...)`: Thực hiện phép nối `$lookup` giữa Review với User và Movie để xuất báo cáo đánh giá.

### B. `database/redis/queries.redis`
- **Cách chạy**: 
  ```bash
  docker compose exec redis redis-cli
  ```
- **Chức năng các lệnh**:
  - `SET cache:home '...' EX 300` / `GET cache:home`: Đọc/ghi cache trang chủ.
  - `ZINCRBY leaderboard:movies 1 {movieId}` / `ZREVRANGE leaderboard:movies 0 9 WITHSCORES`: Quản lý bảng xếp hạng top phim.
  - `LPUSH recent-searches:{userId} "..."` / `LRANGE ...`: Lưu và lấy lịch sử tìm kiếm.
  - `SET otp:{email} 582914 EX 300` / `GET otp:{email}`: Kiểm tra mã OTP quên mật khẩu.
  - `SET reg-otp:{email} ...` / `SET reg-data:{email} ...`: Kiểm tra mã OTP và dữ liệu đăng ký tạm thời.

### C. `database/cassandra/schema-and-queries.cql`
- **Cách chạy**: 
  ```bash
  docker compose exec cassandra cqlsh -u cassandra -p cassandra
  ```
- **Chức năng các lệnh**:
  - `CREATE KEYSPACE vietfilm`: Tạo không gian dữ liệu với hệ số nhân bản 1.
  - `CREATE TABLE activity_by_user ...`: Tạo bảng nhật ký thao tác theo user và ngày.
  - `CREATE TABLE activity_by_month ...`: Tạo bảng nhật ký kiểm toán theo tháng và hành động.
  - `CREATE TABLE views_by_movie ...`: Tạo bảng lưu lượt xem phim theo ngày.
  - Các lệnh `SELECT` mẫu có đầy đủ Partition Key để đọc dữ liệu tối ưu mà không cần quét toàn cụm (`ALLOW FILTERING`).

### D. `database/neo4j/schema-and-queries.cypher`
- **Cách chạy**: Mở trình duyệt web tại `http://localhost:7474` (Tài khoản: `neo4j` / Mật khẩu: `change-me-neo4j`).
- **Chức năng các lệnh**:
  - `CREATE CONSTRAINT ... REQUIRE ... IS UNIQUE`: Đảm bảo tính duy nhất cho Node Id và Name.
  - `MATCH (m:Movie)-[:IN_GENRE]->(g)<-[:IN_GENRE]-(similar:Movie)`: Tìm phim có cùng thể loại.
  - `MATCH (u:User)-[:LIKES|RATED|VIEWED]->...`: Thuật toán gợi ý phim cá nhân hóa đa cấp.
  - `MATCH (u:User)-[:LIKES]->(m)<-[:LIKES]-(other:User)...`: Thuật toán gợi ý phim dựa trên cộng đồng có cùng sở thích (Collaborative Recommendation).

---

## 4. Cơ Chế Phối Hợp Dữ Liệu (Polyglot Persistence)

1. **MongoDB là nguồn sự thật (Single Source of Truth)**: Mọi thao tác ghi nghiệp vụ (thêm phim, sửa phim, đăng ký tài khoản, đánh giá) đều phải thành công trên MongoDB trước.
2. **Đồng bộ hóa tức thì sang các CSDL phụ trợ**:
   - Ghi xong MongoDB $\rightarrow$ gọi `GraphService.SyncMovieAsync` để cập nhật Node/Quan hệ bên Neo4j.
   - Gọi `CacheService.InvalidateHomeAsync` để xóa cache cũ trên Redis.
   - Ghi dấu kiểm toán vào Cassandra qua `ActivityService.LogAsync`.
3. **Tính chịu lỗi cao (Fault Tolerance)**: Nếu Redis hoặc Neo4j gặp sự cố hoặc khởi động lại, toàn bộ dữ liệu cache và đồ thị có thể tái tạo lại 100% từ MongoDB mà không sợ mất mát dữ liệu.
