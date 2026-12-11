# TÀI LIỆU MÔ TẢ CHI TIẾT CÁC TỆP CƠ SỞ DỮ LIỆU (`database/`)

Thư mục `database/` chứa toàn bộ **script cấu trúc (DDL/Constraints/Validators), dữ liệu mẫu JSON và hệ thống truy vấn từ cơ bản đến nâng cao** cho **4 hệ quản trị CSDL NoSQL** của đồ án **VietFilm** (MongoDB 7, Redis 7, Apache Cassandra 5, Neo4j 5 Community).

Tất cả 4 tệp truy vấn đều đã được kiểm chứng thực thi trực tiếp trên 4 container Docker (`0 lỗi`) và đồng bộ 100% với mã nguồn ASP.NET Core 8 MVC.

---

## 1. Tổng quan 5 tệp trong thư mục `database/`

| STT | Tệp | Hệ CSDL | Số dòng | Chức năng chính | Công cụ GUI / CLI dùng để chạy |
|---|---|---|---:|---|---|
| 1 | [`mongodb/queries.mongosh.js`](mongodb/queries.mongosh.js) | MongoDB 7 | 296 | Kiểm tra Health/Schema/11 Indexes, `$jsonSchema` Validator, CRUD, Atomic Update, Upsert, Tìm lọc/Phân trang/`$text`, **6 Aggregation Pipeline** (`$match`, `$unwind`, `$group`, `$facet`, `$lookup`), `explain("executionStats")`. | MongoDB Compass (`localhost:27018`) hoặc `mongosh` |
| 2 | [`mongodb/sample-movies.json`](mongodb/sample-movies.json) | MongoDB 7 | 68 | Dữ liệu phim Việt Nam mẫu chuẩn JSON (nhúng `genres`, `cast`) dùng để demo `mongoimport`, Import trên Compass hoặc nút **Nhập JSON** tại `/admin/du-lieu`. | MongoDB Compass, `mongoimport`, Web `/admin/du-lieu` |
| 3 | [`redis/queries.redis`](redis/queries.redis) | Redis 7 | 130 | Giám sát RAM/Keys, đủ **4 kiểu dữ liệu** (String, Hash, ZSET, List): Cache-Aside + TTL, xóa cache chọn lọc `cache:*`, Hash đo Hit Rate `metrics:cache`, ZSET Leaderboard, `MULTI/EXEC` lịch sử tìm kiếm, OTP/Token + `GETDEL`, Rate Limiting, Persistence. | TablePlus (`127.0.0.1:6379`) hoặc `redis-cli` |
| 4 | [`cassandra/schema-and-queries.cql`](cassandra/schema-and-queries.cql) | Cassandra 5 | 156 | Health Ping `system.local`, DDL Keyspace `vietfilm` + 3 bảng Time-Series có **TTL 90 ngày**, `CONSISTENCY LOCAL_ONE`, **`LOGGED BATCH`** ghi nguyên tử 2 bảng, truy vấn đúng Composite Partition Key (**không `ALLOW FILTERING`**), Range Slice, thống kê `count(*)`, `TTL()`/`WRITETIME()`, lệnh `TRACING` & `COPY` CSV. | TablePlus (`127.0.0.1:9042`) hoặc `cqlsh` |
| 5 | [`neo4j/schema-and-queries.cypher`](neo4j/schema-and-queries.cypher) | Neo4j 5 | 163 | Ping, 4 Unique Constraints, tạo đủ 4 loại Node & 6 loại Relationship bằng `MERGE`/`FOREACH`, `DETACH DELETE`, truy vấn cơ bản, **2-hop Explainable Related Movies**, **3-hop + 4-hop Hybrid Recommendation**, **`shortestPath`**, **Degree Centrality**, Co-Collaboration và `PROFILE`. | Neo4j Browser (`http://localhost:7474`) hoặc `cypher-shell` |

---

## 2. Chi tiết từng tệp CSDL

### 2.1. MongoDB — [`mongodb/queries.mongosh.js`](mongodb/queries.mongosh.js) (296 dòng)

**Tệp này làm gì?**
Minh họa toàn bộ vòng đời thao tác Document Database trên database `vietfilm` (3 collections: `movies`, `users`, `reviews`), từ kiểm tra ràng buộc schema mức server, chỉ mục, CRUD nguyên tử cho đến các pipeline tổng hợp dữ liệu và đo kế hoạch thực thi (`IXSCAN`). Tệp tự dọn bản ghi demo sau khi chạy Phần 2 nên **không làm rác dữ liệu thật**.

**Cấu trúc chi tiết bên trong:**

| Phần | Mục con | Nội dung thực hiện cụ thể | Kỹ thuật NoSQL & Ánh xạ mã nguồn C# |
|---|---|---|---|
| **PHẦN 1**<br>*Cấu trúc, Health, Validator & 11 Indexes* | `1.1` – `1.5` | • `db.adminCommand({ ping: 1 })`, `db.stats()`<br>• `db.getCollectionInfos(...)` xem `$jsonSchema` đã gắn trên 3 collection<br>• `collMod` áp dụng `$jsonSchema` validator (`rating` 1..5, `status` enum, `validationAction: 'error'`)<br>• `getIndexes()` trên `movies`, `users`, `reviews`<br>• `countDocuments({})` thống kê tổng bản ghi | Server-side Schema Validation, Unique/Compound/Weighted Text Index.<br>→ `Infrastructure/MongoContext.cs`, `Services/DatabaseInitializer.cs` |
| **PHẦN 2**<br>*CRUD & Atomic Operators* | `2.1` – `2.5` | • **Create:** `insertOne` phim mới có mảng nhúng `genres` và `cast`<br>• **Read:** `findOne` theo `slug` kết hợp Projection<br>• **Atomic Update:** `$inc` tăng `viewCount`; `$addToSet`/`$pull` mảng `users.favoriteMovieIds`<br>• **Upsert & Moderation:** `updateOne(..., { upsert: true })` với `$setOnInsert` cho `createdAt`; `findOneAndUpdate(..., { returnDocument: 'after' })`<br>• **Clean Delete:** xóa `reviews`, `$pull` khỏi `users.favoriteMovieIds`, `deleteOne` phim demo | Document Atomicity, Embedded Array Update, Upsert chống trùng theo Unique Compound Index `{movieId, userId}`.<br>→ `Controllers/MoviesController.cs`, `Controllers/AdminController.cs` |
| **PHẦN 3**<br>*Tìm kiếm, Lọc, Phân trang & `$text`* | `3.1` – `3.6` | • Top 5 phim nổi bật (`sort averageRating DESC, reviewCount DESC`)<br>• 8 phim mới cập nhật (`sort createdAt DESC`)<br>• Lọc đa điều kiện (`genres`, `releaseYear >= 2019`, `$or` Regex 3 trường, `skip`/`limit 12`)<br>• `distinct('genres')`<br>• **Full-Text Search:** `$text: { $search: 'Victor Vũ' }` sắp theo `$meta: 'textScore'`<br>• Batch lookup theo mảng `ObjectId` với `$in` | Pagination, Distinct, Weighted Full-Text Search (trọng số `title:10, director:5, cast.name:4, summary:1`), tránh N+1 query.<br>→ `Controllers/HomeController.cs`, `Services/MovieService.cs` |
| **PHẦN 4**<br>*6 Aggregation Pipelines nâng cao* | `4.1` – `4.6` | • `4.1 [APP]`: Tính `avgRating` & `reviewCount` của phim từ review `approved` (`$match` → `$group`)<br>• `4.2 [APP]`: Thống kê theo thể loại (`$match` → `$unwind '$genres'` → `$group` → `$addFields $round` → `$sort`)<br>• `4.3 [APP]`: Phân bố điểm 1★–5★ (`$match` → `$group` → `$sort`)<br>• `4.4 [APP]`: Phân trang + ghép 3 collection trang Admin (`$facet` + `$lookup users` + `$lookup movies` + `$unwind preserveNullAndEmptyArrays` + `$project`)<br>• `4.5`: Top 10 Đạo diễn theo tổng lượt xem & điểm TB (`$group` + `$push`)<br>• `4.6`: Thống kê số lượng & điểm TB review theo từng `status` | Aggregation Framework thực thi trên server MongoDB thay vì xử lý RAM ở ứng dụng.<br>→ `MovieService.RecalculateRatingAsync`, `GetGenreStatsAsync`, `GetRatingDistributionAsync`, `GetAdminReviewsViaLookupAsync` |
| **PHẦN 5**<br>*Kế hoạch thực thi (`explain`)* | `5.1` – `5.3` | • `explain('executionStats')` cho `$text` search<br>• `explain('executionStats')` cho sort nổi bật theo compound index<br>• `explain('executionStats')` cho lọc review `approved` theo `{movieId, status, createdAt}` | Chứng minh truy vấn dùng `IXSCAN` (quét chỉ mục) thay vì `COLLSCAN` (quét toàn bảng), đối chiếu `totalKeysExamined` và `totalDocsExamined`. |

**Cách chạy nhanh:**
```powershell
cmd /c "docker compose exec -T mongodb mongosh --quiet < database\mongodb\queries.mongosh.js"
```

---

### 2.2. Dữ liệu mẫu JSON MongoDB — [`mongodb/sample-movies.json`](mongodb/sample-movies.json) (68 dòng)

**Tệp này làm gì?**
Cung cấp tệp JSON mẫu độc lập gồm **3 bộ phim Việt Nam tiêu biểu** (*Mắt Biếc*, *Mai*, *Bố Già*) theo đúng cấu trúc BSON document của `Models/Movie.cs` (đầy đủ `title`, `slug`, `summary`, `releaseYear`, `runtimeMinutes`, `type`, mảng `genres`, mảng đối tượng nhúng `cast`, `posterUrl`, `bannerUrl`, `trailerUrl`, `published`, `averageRating`, `reviewCount`, `viewCount`).

**Mục đích sử dụng:**
- Đáp ứng yêu cầu *"Có dữ liệu mẫu dạng JSON"* của giảng viên cho MongoDB.
- Dùng để demo trực tiếp tính năng **Nhập dữ liệu (Import JSON)** trên giao diện quản trị `/admin/du-lieu` hoặc dùng công cụ `mongoimport` / **Add Data → Import JSON** trên MongoDB Compass.

---

### 2.3. Redis — [`redis/queries.redis`](redis/queries.redis) (130 dòng)

**Tệp này làm gì?**
Tổng hợp toàn bộ câu lệnh tương tác trực tiếp với **Redis In-Memory Store** (Database `0`), bao phủ trọn vẹn **4 kiểu dữ liệu** (`String`, `Hash`, `Sorted Set`, `List`) và **6 nhóm ứng dụng thực tế** đang chạy trong VietFilm. Các lệnh tạo key thử nghiệm đều tự `DEL` sau đó và không ghi đè key đang hoạt động (`cache:home`).

**Cấu trúc chi tiết bên trong:**

| Phần | Kiểu dữ liệu & Key Pattern | Lệnh cụ thể trong tệp | Mục đích & Ánh xạ mã nguồn C# |
|---|---|---|---|
| **PHẦN 1**<br>*Giám sát hệ thống* | Server / Admin | `PING`, `DBSIZE`, `INFO memory`, `INFO stats`, `INFO persistence`, `SCAN 0 COUNT 50` | Đo độ trễ, đếm số key, kiểm tra RAM (`used_memory_human`), xác nhận bật AOF (`aof_enabled:1`), duyệt key an toàn bằng `SCAN` thay cho `KEYS *`.<br>→ `CacheService.PingAsync`, `GetRedisStatsAsync` |
| **PHẦN 2**<br>*Cache-Aside & TTL* | **String (JSON)**<br>`cache:home` (300s)<br>`cache:movie:{id}` (180s) | `GET`, `TTL`, `TYPE`, `SET ... EX 300`, `DEL`, `SCAN 0 MATCH cache:*` | Cache dữ liệu trang chủ và danh sách gợi ý từng phim (có khóa chống Cache Stampede trong C#); vô hiệu cache có chọn lọc theo prefix `cache:*` để không làm mất OTP/Leaderboard.<br>→ `HomeController.Index`, `CacheService.GetOrCreateAsync`, `ClearCacheKeysAsync` |
| **PHẦN 3**<br>*Telemetry Hit/Miss* | **Hash**<br>`metrics:cache` | `TYPE`, `HGETALL metrics:cache`, `HGET ... hits`, `HGET ... misses`, `HINCRBY` | Lưu bộ đếm `hits` và `misses` thời gian thực để tính **Cache Hit Rate (%)** trên `/admin/he-thong`.<br>→ `CacheService.SafeRecordMetricAsync`, `GetCacheMetricsAsync` |
| **PHẦN 4**<br>*Bảng xếp hạng phim* | **Sorted Set (ZSET)**<br>`leaderboard:movies` | `ZCARD`, `ZREVRANGE 0 9 WITHSCORES`, `ZINCRBY`, `ZSCORE`, `ZREVRANK`, `ZREM`, `ZADD` | Cộng lượt xem độ phức tạp $O(\log N)$, lấy Top 10 phim xem nhiều nhất tức thì, dọn member mồ côi khi xóa phim.<br>→ `MoviesController.Detail`, `CacheService.RecordMovieViewAsync`, `SyncLeaderboardAsync` |
| **PHẦN 5**<br>*Lịch sử tìm kiếm* | **List + TTL 7 ngày**<br>`recent-searches:{userId}` | `MULTI` → `LREM` → `LPUSH` → `LTRIM 0 9` → `EXPIRE 604800` → `EXEC`; `LRANGE`, `LLEN`, `TTL` | Giao dịch nguyên tử (`MULTI/EXEC`) xóa từ khóa trùng, đưa lên đầu, giới hạn tối đa 10 mục và tự hủy sau 7 ngày.<br>→ `CacheService.RememberSearchAsync`, `GetRecentSearchesAsync` |
| **PHẦN 6**<br>*OTP & Reset Token* | **String + TTL ngắn**<br>`reg-otp:*`, `reg-data:*`, `otp:*`, `reset-token:*` | `SET ... EX 300/600`, `GET`, `TTL`, `DEL`, **`GETDEL reset-token:...`** | Lưu mã OTP 5 phút và dữ liệu đăng ký tạm 10 phút; dùng `GETDEL` tiêu thụ token đặt lại mật khẩu nguyên tử 1 lần duy nhất (gọi lần 2 trả `nil`).<br>→ `AuthController`, `CacheService.ConsumeResetTokenAsync` |
| **PHẦN 7**<br>*Rate Limiting & Cooldown* | **String Counter + TTL**<br>`otp-cooldown:*`, `otp-attempts:*`, `login-attempts:*` | `SET ... EX 60`, `TTL`, `INCR` + `EXPIRE 300/900` | Chặn spam gửi lại OTP 60s, hủy OTP sau 5 lần nhập sai, khóa tạm đăng nhập sau 10 lần sai mật khẩu trong 15 phút.<br>→ `CacheService.IncrementOtpAttemptsAsync`, `RecordFailedLoginAsync` |
| **PHẦN 8**<br>*Sao lưu Persistence* | RDB / AOF | `LASTSAVE`, chú thích `SAVE` / `BGSAVE` | Kiểm tra mốc lưu RDB gần nhất phục vụ `scripts/backup.ps1`. |

**Cách chạy nhanh:**
- Mở TablePlus kết nối `127.0.0.1:6379` → mở Console (`Ctrl + K`) và dán từng nhóm lệnh để quan sát kết quả trực quan.

---

### 2.4. Apache Cassandra — [`cassandra/schema-and-queries.cql`](cassandra/schema-and-queries.cql) (156 dòng)

**Tệp này làm gì?**
Định nghĩa đầy đủ schema Keyspace `vietfilm` và **3 bảng Time-Series phi chuẩn hóa theo hướng truy vấn (Query-Driven Data Modeling)**, kèm quy trình ghi nguyên tử bằng `LOGGED BATCH`, truy vấn đúng Composite Partition Key không dùng `ALLOW FILTERING`, thống kê lượt xem/hành động và dọn dữ liệu demo.

**Cấu trúc chi tiết bên trong:**

| Phần | Mục con | Nội dung thực hiện cụ thể | Kỹ thuật NoSQL & Ánh xạ mã nguồn C# |
|---|---|---|---|
| **PHẦN 1**<br>*Health & DDL 3 bảng có TTL* | `1.1` – `1.5` | • Ping `SELECT cluster_name, data_center, release_version, now() FROM system.local`<br>• `CREATE KEYSPACE vietfilm` (`SimpleStrategy`, `RF=1`)<br>• Tạo 3 bảng + `ALTER TABLE` bảo đảm `default_time_to_live = 7776000` (90 ngày):<br>  1. `activity_by_user`: `PRIMARY KEY ((user_id, event_date), event_time, event_id)`<br>  2. `activity_by_month`: `PRIMARY KEY ((month, action), event_time, event_id)`<br>  3. `views_by_movie`: `PRIMARY KEY ((movie_id, view_date), viewed_at, event_id)`<br>• `DESCRIBE KEYSPACE vietfilm` | Composite Partition Key chia bucket ngày/tháng chống wide-partition; Clustering `DESC` + `timeuuid` sắp sẵn mới nhất lên đầu; Table-level TTL tự xóa log quá hạn.<br>→ `Infrastructure/CassandraContext.cs` |
| **PHẦN 2**<br>*Ghi `LOGGED BATCH` & Consistency* | `2.1` – `2.4` | • `CONSISTENCY LOCAL_ONE`<br>• `BEGIN BATCH ... APPLY BATCH` ghi đồng thời cùng 1 sự kiện vào cả `activity_by_user` và `activity_by_month` (cho `VIEW_MOVIE` và `LOGIN`)<br>• `INSERT INTO views_by_movie` ghi nhận lượt xem theo phim & ngày | Tunable Consistency (`LOCAL_ONE`), Atomic `LOGGED BATCH` giữ nhất quán các bảng phi chuẩn hóa (mẫu chuẩn của Apache Cassandra).<br>→ `Services/ActivityService.cs` (`LogAsync`, `LogMovieViewAsync`) |
| **PHẦN 3**<br>*Truy vấn đúng Partition Key* | `3.1` – `3.4` | • Đọc lịch sử user trong ngày kèm `TTL(metadata)` (`WHERE user_id = ? AND event_date = ?`)<br>• Đọc nhật ký theo tháng & hành động (`WHERE month = ? AND action = ?`)<br>• Range Slice theo khoảng `event_time` trên Clustering Key<br>• Đọc lượt xem phim kèm `WRITETIME(user_id)` (`WHERE movie_id = ? AND view_date = ?`) | **0% `ALLOW FILTERING`** — mọi truy vấn đều chỉ định đầy đủ Partition Key nên định tuyến trực tiếp đến đúng partition.<br>→ `ActivityService.GetRecentActivitiesAsync`, `GetUserActivitiesAsync` |
| **PHẦN 4**<br>*Thống kê trong Partition* | `4.1` – `4.2` | • `SELECT count(*) FROM views_by_movie WHERE movie_id = ? AND view_date = ?`<br>• `SELECT count(*) FROM activity_by_month WHERE month = ? AND action = 'VIEW_MOVIE' / 'LOGIN'` | Đếm phân bố lượt xem 7 ngày (trang chi tiết phim) và phân bố hành động tháng (trang `/admin/he-thong`).<br>→ `ActivityService.GetMovieViewsByDaysAsync`, `GetMonthlyActionBreakdownAsync` |
| **PHẦN 5**<br>*Dọn demo, Tracing & Backup* | — | • `DELETE` dọn 2 partition demo<br>• Ghi chú lệnh `TRACING ON/OFF` soi đường đi truy vấn và `COPY TO/FROM` CSV cho Backup/Restore | Khớp quy trình sao lưu CSV của `scripts/backup.ps1` và `scripts/restore.ps1`. |

**Cách chạy nhanh:**
```powershell
cmd /c "docker compose exec -T cassandra cqlsh < database\cassandra\schema-and-queries.cql"
```

---

### 2.5. Neo4j — [`neo4j/schema-and-queries.cypher`](neo4j/schema-and-queries.cypher) (163 dòng)

**Tệp này làm gì?**
Tổng hợp toàn bộ câu lệnh Cypher cho **Đồ thị tri thức điện ảnh Việt Nam** với **4 loại Node** (`Movie`, `Genre`, `Person`, `User`) và **6 loại Relationship** (`IN_GENRE`, `DIRECTED`, `ACTED_IN`, `LIKES`, `RATED`, `VIEWED`), bao gồm từ khởi tạo constraint, đồng bộ idempotent đến 6 thuật toán duyệt đồ thị nâng cao đang chạy trực tiếp trên website.

**Cấu trúc chi tiết bên trong:**

| Phần | Mục con | Nội dung thực hiện cụ thể | Kỹ thuật Graph & Ánh xạ mã nguồn C# |
|---|---|---|---|
| **PHẦN 1**<br>*Health, Constraints & Thống kê* | `1.1` – `1.3` | • `RETURN 1 AS ok`<br>• Tạo 4 Unique Constraints (`movie_id`, `user_id`, `genre_name`, `person_name`)<br>• `SHOW CONSTRAINTS`<br>• Đếm số lượng Node theo `labels(n)` và cạnh theo `type(r)` | Đảm bảo tính duy nhất và tạo index tìm kiếm tức thì cho khóa chính của 4 nhãn Node.<br>→ `DatabaseInitializer.StartAsync`, `GraphService.PingAsync`, `GetGraphMetricsAsync` |
| **PHẦN 2**<br>*Tạo/Xóa Node & 6 Relationship* | `2.1` – `2.2` | • Tạo phim demo và nối đủ 6 loại cạnh bằng `MERGE` + `FOREACH` (tách đồng đạo diễn `['Trấn Thành', 'Vũ Ngọc Đãng']`, gán thuộc tính `rating: 5`, `updatedAt: datetime()`)<br>• Xóa cạnh riêng lẻ `LIKES`/`RATED` và xóa toàn vẹn node bằng `DETACH DELETE` | Ghi idempotent chống trùng lặp node/cạnh; quản lý vòng đời quan hệ sạch sẽ.<br>→ `GraphService.SyncMovieAsync`, `RecordPreferenceAsync`, `RemoveLikeAsync`, `RemoveRatingAsync`, `DeleteMovieAsync` |
| **PHẦN 3**<br>*Truy vấn cơ bản* | `3.1` – `3.4` | • Trực quan hóa mạng lưới 80 quan hệ phim–thể loại–nhân sự<br>• Liệt kê toàn bộ phim của nghệ sĩ *Trấn Thành* (cả `DIRECTED` lẫn `ACTED_IN`)<br>• Tìm phim cùng thể loại với *Mắt Biếc*<br>• Thống kê số lượng phim theo từng thể loại | Pattern Matching cơ bản, gom mảng `collect(DISTINCT ...)`, thích hợp để chụp ảnh đồ thị trực quan trên Neo4j Browser. |
| **PHẦN 4**<br>*6 truy vấn đồ thị nâng cao* | `4.1` – `4.6` | • `4.1 [APP - 2-hop Explainable]`: Gợi ý phim liên quan cho *Mai* kèm lý do ưu tiên (`Cùng đạo diễn` > `Cùng diễn viên` > `Liên quan` > `Cùng thể loại`)<br>• `4.2 [APP - 3-hop + 4-hop Hybrid]`: Gợi ý cá nhân kết hợp thể loại từ phim đã xem/thích/đánh giá tốt (`rating >= 3`) + lọc cộng tác cộng đồng bạn cùng sở thích (`count(DISTINCT seen)*3 + count(DISTINCT peer)*4 + count(DISTINCT r)`)<br>• `4.3 [APP - Shortest Path]`: Tìm chuỗi kết nối ngắn nhất giữa *Phương Anh Đào* và *Lê Giang* (`shortestPath`, tối đa 10 bước)<br>• `4.4 [APP - Degree Centrality]`: Top 10 Nghệ sĩ kết nối nhiều phim nhất (tách vai trò Đạo diễn / Diễn viên)<br>• `4.5`: Top 10 cặp nghệ sĩ hợp tác chung nhiều phim nhất (Co-Collaboration)<br>• `4.6`: Lọc cộng tác thuần 4-hop (`User-[:LIKES]->Movie<-[:LIKES]-Other-[:LIKES]->Rec`) | Multi-hop Traversal, Hybrid Content + Collaborative Filtering, Graph Pathfinding (`shortestPath`), Centrality Analytics.<br>→ `GraphService.GetRelatedMoviesViaGraphAsync`, `RecommendAsync`, `FindShortestPathAsync`, `GetTopInfluencersAsync` (`/kham-pha-do-thi`) |
| **PHẦN 5**<br>*Phân tích hiệu năng* | — | • Câu lệnh mẫu `PROFILE MATCH ...` để soi `DB Hits` và `NodeUniqueIndexSeek` trên Neo4j Browser | Minh chứng tối ưu truy vấn đồ thị khi trình bày báo cáo. |

**Cách chạy nhanh:**
```powershell
cmd /c "docker compose exec -T neo4j cypher-shell -u neo4j -p change-me-neo4j < database\neo4j\schema-and-queries.cypher"
```

---

## 3. Bảng tra cứu nhanh khi Demo & Bảo vệ trước Giảng viên

| Tiêu chí chấm điểm | Chọn chạy mục nào trong 4 tệp trên để chứng minh |
|---|---|
| **Tạo DB, Schema, Index, Constraint** | MongoDB `1.2–1.4` (`$jsonSchema` + 11 indexes) · Cassandra `1.2–1.5` (Keyspace + 3 bảng TTL 90 ngày) · Neo4j `1.2–1.3` (4 constraints) · Redis `1` (`INFO persistence` AOF) |
| **CRUD & Ghi dữ liệu đặc thù NoSQL** | MongoDB `2.1–2.5` (Atomic `$inc`/`$addToSet`/`$pull`, Upsert `$setOnInsert`) · Redis `5–6` (`MULTI/EXEC`, `GETDEL`) · Cassandra `2.2` (`LOGGED BATCH`) · Neo4j `2.1–2.2` (`MERGE`/`FOREACH`/`DETACH DELETE`) |
| **Truy vấn cơ bản trên GUI Tool** | MongoDB `3.1–3.4` · Redis `2`, `4` · Cassandra `3.1–3.4` · Neo4j `3.1–3.4` |
| **Truy vấn nâng cao trên GUI Tool** | MongoDB `3.5` (`$text`) + `4.1–4.6` (`$facet`/`$lookup`/`$unwind`/`$group`) · Redis `3` (Hash Hit Rate) + `7` (Rate Limit) · Cassandra `3.3` + `4.1–4.2` (0% `ALLOW FILTERING`) · Neo4j `4.1–4.6` (2-hop, 3-hop+4-hop, `shortestPath`, Degree Centrality) |
| **Phân tích hiệu năng / Kế hoạch thực thi** | MongoDB `5.1–5.3` (`explain('executionStats')`) · Cassandra `5` (`TRACING ON`) · Neo4j `5` (`PROFILE`) · Redis `1` + `3` (`INFO stats` & `HGETALL metrics:cache`) |
| **Import/Export & Backup/Restore** | `mongodb/sample-movies.json` + Web `/admin/du-lieu` + `scripts/backup.ps1` & `scripts/restore.ps1` (phủ đủ 4 kho) |
