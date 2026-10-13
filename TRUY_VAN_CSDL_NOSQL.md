# TỔNG HỢP TOÀN BỘ TRUY VẤN VÀ CÂU LỆNH THAO TÁC CƠ SỞ DỮ LIỆU NOSQL
## DỰ ÁN: VIETFILM - NỀN TẢNG THÔNG TIN VÀ ĐÁNH GIÁ PHIM TRUYỆN VIỆT NAM

---

## MỤC LỤC
1. [TỔNG QUAN KIẾN TRÚC ĐA MÔ HÌNH (POLYGLOT PERSISTENCE)](#1-tổng-quan-kiến-trúc-đa-mô-hình-polyglot-persistence)
2. [MONGODB - CSDL TÀI LIỆU (DOCUMENT DATABASE)](#2-mongodb---csdl-tài-liệu-document-database)
   - 2.1. [Thiết kế Lược đồ & Schema các Collections](#21-thiết-kế-lược-đồ--schema-các-collections)
   - 2.2. [Khởi tạo Chỉ mục (Indexes) Tối ưu hóa](#22-khởi-tạo-chỉ-mục-indexes-tối-ưu-hóa)
   - 2.3. [Các thao tác CRUD trong nghiệp vụ ứng dụng](#23-các-thao-tác-crud-trong-nghiệp-vụ-ứng-dụng)
   - 2.4. [Tìm kiếm toàn văn (Full-Text Search Engine)](#24-tìm-kiếm-toàn-văn-full-text-search-engine)
   - 2.5. [Đường ống xử lý dữ liệu phức hợp (Aggregation Framework)](#25-đường-ống-xử-lý-dữ-liệu-phức-hợp-aggregation-framework)
   - 2.6. [Sao lưu & Khôi phục dữ liệu (Backup, Restore & BulkWrite)](#26-sao-lưu--khôi-phục-dữ-liệu-backup-restore--bulkwrite)
3. [REDIS - CSDL BỘ NHỚ TRONG & KHÓA-GIÁ TRỊ (IN-MEMORY / KEY-VALUE)](#3-redis---csdl-bộ-nhớ-trong--khóa-giá-trị-in-memory--key-value)
   - 3.1. [Bộ nhớ đệm (Caching) & Cơ chế hết hạn (TTL)](#31-bộ-nhớ-đệm-caching--cơ-chế-hết-hạn-ttl)
   - 3.2. [Xác thực mã OTP & Giới hạn tần suất gửi (Rate Limiting)](#32-xác-thực-mã-otp--giới-hạn-tần-suất-gửi-rate-limiting)
   - 3.3. [Bảng xếp hạng thời gian thực bằng Sorted Set (ZSET)](#33-bảng-xếp-hạng-thời-gian-thực-bằng-sorted-set-zset)
   - 3.4. [Lịch sử tìm kiếm người dùng bằng List](#34-lịch-sử-tìm-kiếm-người-dùng-bằng-list)
   - 3.5. [Lệnh Quản trị & Giám sát tài nguyên máy chủ](#35-lệnh-quản-trị--giám-sát-tài-nguyên-máy-chủ)
4. [APACHE CASSANDRA - CSDL CỘT RỘNG & CHUỖI THỜI GIAN (WIDE-COLUMN / TIME-SERIES)](#4-apache-cassandra---csdl-cột-rộng--chuỗi-thời-gian-wide-column--time-series)
   - 4.1. [Định nghĩa Keyspace & Bảng dữ liệu](#41-định-nghĩa-keyspace--bảng-dữ-liệu)
   - 4.2. [Cấu trúc Khóa phân vùng (Partition Key) & Khóa cụm (Clustering Key)](#42-cấu-trúc-khóa-phân-vùng-partition-key--khóa-cụm-clustering-key)
   - 4.3. [Ghi nhận Nhật ký sự kiện thời gian thực (Time-Series Write)](#43-ghi-nhận-nhật-ký-sự-kiện-thời-gian-thực-time-series-write)
   - 4.4. [Truy vấn Lịch sử hoạt động & Lọc dữ liệu hệ thống (ALLOW FILTERING)](#44-truy-vấn-lịch-sử-hoạt-động--lọc-dữ-liệu-hệ-thống-allow-filtering)
5. [NEO4J - CSDL ĐỒ THỊ (GRAPH DATABASE & CYPHER)](#5-neo4j---csdl-đồ-thị-graph-database--cypher)
   - 5.1. [Ràng buộc duy nhất (Unique Constraints) & Chỉ mục đồ thị](#51-ràng-buộc-duy-nhất-unique-constraints--chỉ-mục-đồ-thị)
   - 5.2. [Đồng bộ Nút (Nodes) & Mối quan hệ (Relationships)](#52-đồng-bộ-nút-nodes--mối-quan-hệ-relationships)
   - 5.3. [Thuật toán Gợi ý phim thông minh (Recommendation Systems)](#53-thuật-toán-gợi-ý-phim-thông-minh-recommendation-systems)
   - 5.4. [Đo lường & Phân tích quy mô đồ thị (Graph Metrics)](#54-đo-lường--phân-tích-quy-mô-đồ-thị-graph-metrics)
6. [HƯỚNG DẪN TRUY CẬP VÀ CHẠY LỆNH TRỰC TIẾP QUA CLI (DOCKER)](#6-hướng-dẫn-truy-cập-và-chạy-lệnh-trực-tiếp-qua-cli-docker)

---

## 1. TỔNG QUAN KIẾN TRÚC ĐA MÔ HÌNH (POLYGLOT PERSISTENCE)

Hệ thống VietFilm áp dụng mô hình lưu trữ đa hệ CSDL NoSQL (Polyglot Persistence). Mỗi hệ CSDL đảm nhận một vai trò độc lập, khai thác tối đa ưu thế kiến trúc của từng loại công nghệ:

| Hệ CSDL NoSQL | Phân loại | Công nghệ | Cổng mặc định | Vai trò chính trong VietFilm |
| :--- | :--- | :--- | :--- | :--- |
| **MongoDB** | Document-oriented | MongoDB 7 | `27017` | **Cơ sở dữ liệu cốt lõi (Source of Truth)**: Lưu thông tin phim, tài khoản người dùng, bài đánh giá/bình luận, phân quyền. |
| **Redis** | Key-Value / In-Memory | Redis 7 | `6379` | **Tăng tốc & Thời gian thực**: Cache trang chủ, cache chi tiết phim, lưu mã OTP hết hạn (TTL), bảng xếp hạng lượt xem tức thời (ZSET), lịch sử tìm kiếm (List). |
| **Cassandra** | Wide-Column / Time-Series | Apache Cassandra 5 | `9042` | **Dữ liệu lớn dòng thời gian (Big Data Time-Series)**: Ghi log mọi hành vi người dùng (đăng nhập, xem phim, đổi hồ sơ, viết review). Tối ưu ghi phân tán cực cao. |
| **Neo4j** | Graph Database | Neo4j 5 Community | `7474` (HTTP) / `7687` (Bolt) | **Mạng tri thức & Gợi ý thông minh (Graph AI)**: Mô hình hóa mạng lưới quan hệ giữa Phim, Đạo diễn, Diễn viên, Thể loại và Người dùng để gợi ý phim chuẩn xác. |

```
                                ┌──────────────────────────────────────────────┐
                                │             VIETFILM WEB APP (.NET 8)        │
                                └──────────────────────┬───────────────────────┘
                     ┌──────────────────┬──────────────┴─────┬──────────────────┐
                     ▼                  ▼                    ▼                  ▼
            ┌─────────────────┐ ┌───────────────┐ ┌────────────────────┐ ┌──────────────┐
            │  MongoDB        │ │  Redis        │ │  Cassandra         │ │  Neo4j       │
            │  (Document)     │ │  (In-Memory)  │ │  (Column / Time)   │ │  (Graph)     │
            │                 │ │               │ │                    │ │              │
            │ • Movies        │ │ • HTML Cache  │ │ • Activity Log     │ │ • Nodes      │
            │ • Users         │ │ • OTP & Limit │ │ • Movie Views Time │ │ • Edges      │
            │ • Reviews       │ │ • Leaderboard │ │ • Audit Trail      │ │ • Cypher Recs│
            └─────────────────┘ └───────────────┘ └────────────────────┘ └──────────────┘
```

---

## 2. MONGODB - CSDL TÀI LIỆU (DOCUMENT DATABASE)

### 2.1. Thiết kế Lược đồ & Schema các Collections

Hệ thống sử dụng database có tên là `vietfilm`, bao gồm 3 collections chính:

#### Collection `movies`
```json
{
  "_id": ObjectId("6ab1f45be36e5cdcc233b403"),
  "title": "Mưa đỏ",
  "slug": "mua-do",
  "director": "Đặng Thái Huyền",
  "cast": ["Đỗ Nhật Hoàng", "Hạ Anh", "Phương Anh Đào"],
  "genres": ["Chiến tranh", "Chính kịch", "Lịch sử"],
  "releaseYear": 2024,
  "durationMinutes": 125,
  "summary": "Tác phẩm điện ảnh tái hiện khúc tráng ca 81 ngày đêm bảo vệ Thành cổ Quảng Trị...",
  "bannerUrl": "/media/banner/mua-do.jpg",
  "posterUrl": "/media/poster/mua-do.jpg",
  "trailerUrl": "https://www.youtube.com/watch?v=0kF_yU-H9iI",
  "viewCount": NumberLong(30),
  "averageRating": 4.8,
  "reviewCount": 12,
  "published": true,
  "createdAt": ISODate("2026-09-22T08:00:00Z"),
  "updatedAt": ISODate("2026-09-30T07:12:00Z")
}
```

#### Collection `users`
```json
{
  "_id": ObjectId("670000000000000000000001"),
  "username": "admin",
  "email": "admin@vietfilm.vn",
  "passwordHash": "$2a$12$e8vKk...",
  "fullName": "Quản trị VietFilm",
  "role": "admin",
  "avatarUrl": "/media/avatar/default.png",
  "bio": "Quản trị viên hệ thống VietFilm",
  "createdAt": ISODate("2026-09-22T08:00:00Z")
}
```

#### Collection `reviews`
```json
{
  "_id": ObjectId("670000000000000000000002"),
  "movieId": ObjectId("6ab1f45be36e5cdcc233b403"),
  "userId": ObjectId("670000000000000000000001"),
  "rating": 5,
  "content": "Một bộ phim lịch sử đầy xúc động và hào hùng của điện ảnh Việt Nam!",
  "status": "approved",
  "createdAt": ISODate("2026-09-23T09:48:23Z")
}
```

---

### 2.2. Khởi tạo Chỉ mục (Indexes) Tối ưu hóa

Được thực thi tự động khi ứng dụng khởi chạy (`DatabaseInitializer.cs`) hoặc khởi tạo thủ công qua `mongosh`:

```javascript
use('vietfilm');

// 1. Chỉ mục Unique cho User
db.users.createIndex({ username: 1 }, { unique: true });
db.users.createIndex({ email: 1 }, { unique: true });

// 2. Chỉ mục Unique & Tra cứu phim
db.movies.createIndex({ slug: 1 }, { unique: true });
db.movies.createIndex({ published: 1, releaseYear: -1 });
db.movies.createIndex({ published: 1, viewCount: -1 });
db.movies.createIndex({ genres: 1 });

// 3. Chỉ mục Tìm kiếm toàn văn (Full-Text Search Index)
db.movies.createIndex(
  {
    title: "text",
    director: "text",
    cast: "text",
    summary: "text"
  },
  {
    weights: {
      title: 10,
      director: 5,
      cast: 3,
      summary: 1
    },
    default_language: "none",
    name: "MovieTextSearchIndex"
  }
);

// 4. Chỉ mục Đánh giá (Ngăn chặn 1 người đánh giá 2 lần 1 phim)
db.reviews.createIndex({ movieId: 1, userId: 1 }, { unique: true });
db.reviews.createIndex({ movieId: 1, status: 1, createdAt: -1 });
```

---

### 2.3. Các thao tác CRUD trong nghiệp vụ ứng dụng

#### ① Lọc phim theo Thể loại, Năm phát hành và Sắp xếp có phân trang (Catalog)
* **Câu lệnh MQL (MongoDB Shell)**:
```javascript
db.movies.find({
  published: true,
  genres: "Tình cảm",
  releaseYear: { $gte: 2020 }
})
.sort({ releaseYear: -1, averageRating: -1 })
.skip(0)
.limit(12);
```
* **Mã lệnh C# Driver (`MovieService.cs`)**:
```csharp
var filter = Builders<Movie>.Filter.Eq(m => m.Published, true)
           & Builders<Movie>.Filter.AnyEq(m => m.Genres, "Tình cảm")
           & Builders<Movie>.Filter.Gte(m => m.ReleaseYear, 2020);

var movies = await db.Movies.Find(filter)
    .SortByDescending(m => m.ReleaseYear)
    .ThenByDescending(m => m.AverageRating)
    .Skip(0)
    .Limit(12)
    .ToListAsync();
```

#### ② Tăng lượt xem phim nguyên tử ($inc Atomic Update)
Khi người dùng bấm vào xem chi tiết một bộ phim:
* **Câu lệnh MQL**:
```javascript
db.movies.updateOne(
  { _id: ObjectId("6ab1f45be36e5cdcc233b403") },
  { $inc: { viewCount: NumberLong(1) } }
);
```
* **Mã lệnh C# Driver**:
```csharp
await db.Movies.UpdateOneAsync(
    m => m.Id == movieId,
    Builders<Movie>.Update.Inc(m => m.ViewCount, 1)
);
```

#### ③ Cập nhật điểm đánh giá trung bình sau khi duyệt bài (Recalculate Rating)
* **Câu lệnh MQL**:
```javascript
// Tính lại trung bình cộng số sao và tổng số review
var stats = db.reviews.aggregate([
  { $match: { movieId: ObjectId("6ab1f45be36e5cdcc233b403"), status: "approved" } },
  { $group: {
      _id: "$movieId",
      avgScore: { $avg: "$rating" },
      count: { $sum: 1 }
  }}
]).toArray();

if (stats.length > 0) {
  db.movies.updateOne(
    { _id: ObjectId("6ab1f45be36e5cdcc233b403") },
    { $set: { averageRating: stats[0].avgScore, reviewCount: stats[0].count } }
  );
}
```

#### ④ Cập nhật mật khẩu & hồ sơ người dùng
* **Câu lệnh MQL**:
```javascript
db.users.updateOne(
  { _id: ObjectId("670000000000000000000001") },
  {
    $set: {
      fullName: "Nguyễn Trọng Mạnh (Admin)",
      bio: "Đam mê điện ảnh nước nhà",
      passwordHash: "$2a$12$newHashedPassword..."
    }
  }
);
```

---

### 2.4. Tìm kiếm toàn văn (Full-Text Search Engine)

Truy vấn tìm kiếm thông minh có xếp hạng theo độ khớp (Relevance Score) qua trọng số đã đặt:

* **Câu lệnh MQL**:
```javascript
db.movies.find(
  {
    published: true,
    $text: { $search: "Victor Vũ Mắt Biếc" }
  },
  {
    score: { $meta: "textScore" },
    title: 1,
    director: 1,
    releaseYear: 1
  }
)
.sort({ score: { $meta: "textScore" } })
.limit(10);
```
* **Mã lệnh C# Driver**:
```csharp
var textFilter = Builders<Movie>.Filter.Text(query);
var finalFilter = Builders<Movie>.Filter.Eq(m => m.Published, true) & textFilter;

var results = await db.Movies.Find(finalFilter)
    .Sort(Builders<Movie>.Sort.MetaTextScore("score"))
    .Limit(10)
    .ToListAsync();
```

---

### 2.5. Đường ống xử lý dữ liệu phức hợp (Aggregation Framework)

#### ① Thống kê Phim theo Thể loại: Số lượng, Điểm trung bình và Tổng lượt xem
* **Mục đích**: Phục vụ biểu đồ thống kê thị trường phim trên trang quản trị.
* **Câu lệnh MQL**:
```javascript
db.movies.aggregate([
  { $match: { published: true } },
  { $unwind: "$genres" },
  {
    $group: {
      _id: "$genres",
      totalMovies: { $sum: 1 },
      avgRating: { $avg: "$averageRating" },
      totalViews: { $sum: "$viewCount" }
    }
  },
  {
    $project: {
      _id: 0,
      genre: "$_id",
      totalMovies: 1,
      avgRating: { $round: ["$avgRating", 1] },
      totalViews: 1
    }
  },
  { $sort: { totalViews: -1 } }
]);
```

#### ② Nâng cao: Ghép 3 Collections ($lookup) - Đánh giá, Người dùng và Phim
* **Mục đích**: Truy xuất danh sách đánh giá hoàn chỉnh cho Admin duyệt mà không cần join client-side.
* **Câu lệnh MQL**:
```javascript
db.reviews.aggregate([
  { $match: { status: "pending" } },
  {
    $lookup: {
      from: "users",
      localField: "userId",
      foreignField: "_id",
      as: "author"
    }
  },
  {
    $lookup: {
      from: "movies",
      localField: "movieId",
      foreignField: "_id",
      as: "movie"
    }
  },
  { $unwind: "$author" },
  { $unwind: "$movie" },
  {
    $project: {
      _id: 1,
      rating: 1,
      content: 1,
      createdAt: 1,
      authorName: "$author.fullName",
      authorEmail: "$author.email",
      movieTitle: "$movie.title",
      movieSlug: "$movie.slug"
    }
  },
  { $sort: { createdAt: -1 } }
]);
```

---

### 2.6. Sao lưu & Khôi phục dữ liệu (Backup, Restore & BulkWrite)

Khôi phục dữ liệu an toàn với kiểm tra trùng lặp khóa (tránh mã lỗi `DuplicateKey 11000`):

```csharp
// Sử dụng InsertManyOptions { IsOrdered = false } để tiếp tục chèn các bản ghi hợp lệ
var insertOptions = new InsertManyOptions { IsOrdered = false };

// Lọc trùng lặp qua HashSet trên cặp khóa tổng hợp
var seenReviewKeys = new HashSet<string>();
var validReviews = new List<Review>();

foreach (var r in snapshot.Reviews)
{
    var key = $"{r.MovieId}_{r.UserId}";
    if (seenReviewKeys.Add(key))
    {
        validReviews.Add(r);
    }
}

if (validReviews.Count > 0)
{
    await db.Reviews.InsertManyAsync(validReviews, insertOptions);
}
```

---

## 3. REDIS - CSDL BỘ NHỚ TRONG & KHÓA-GIÁ TRỊ (IN-MEMORY / KEY-VALUE)

### 3.1. Bộ nhớ đệm (Caching) & Cơ chế hết hạn (TTL)

#### ① Cache Dữ liệu Trang chủ (TTL: 5 phút = 300s)
* **Lệnh redis-cli**:
```redis
# Ghi đệm danh sách phim trang chủ dưới dạng JSON
SET cache:home '{"featuredMovies":[...],"latestMovies":[...],"trending":[...]}' EX 300

# Đọc đệm
GET cache:home

# Xóa đệm khi có phim mới được thêm hoặc cập nhật (Invalidation)
DEL cache:home
```
* **Mã lệnh C# StackExchange.Redis (`CacheService.cs`)**:
```csharp
// Đọc cache
var cachedData = await _db.StringGetAsync("cache:home");

// Ghi cache với TimeSpan 5 phút
await _db.StringSetAsync("cache:home", jsonContent, TimeSpan.FromMinutes(5));

// Hủy cache
await _db.KeyDeleteAsync("cache:home");
```

#### ② Cache Chi tiết Phim (TTL: 10 phút = 600s)
* **Lệnh redis-cli**:
```redis
SET cache:movie:6ab1f45be36e5cdcc233b403 '{"id":"...","title":"Mưa đỏ",...}' EX 600
GET cache:movie:6ab1f45be36e5cdcc233b403
DEL cache:movie:6ab1f45be36e5cdcc233b403
```

---

### 3.2. Xác thực mã OTP & Giới hạn tần suất gửi (Rate Limiting)

#### ① OTP Quên mật khẩu & Token phục hồi
* **Lệnh redis-cli**:
```redis
# 1. Lưu mã OTP 6 chữ số có hiệu lực 5 phút (300s)
SET otp:user@vietfilm.vn "849201" EX 300

# 2. Kiểm tra thời gian còn lại của mã OTP
TTL otp:user@vietfilm.vn

# 3. Lấy mã để đối chiếu
GET otp:user@vietfilm.vn

# 4. Khi nhập đúng OTP, xóa OTP và cấp Reset Token (hiệu lực 10 phút = 600s)
DEL otp:user@vietfilm.vn
SET reset-token:a1b2c3d4e5f6 "user@vietfilm.vn" EX 600

# 5. Khi hoàn tất đổi mật khẩu, hủy token ngay lập tức
DEL reset-token:a1b2c3d4e5f6
```

#### ② Chống spam gửi liên tục (Rate Limiting Cooldown - 60s)
Ngăn chặn người dùng bấm gửi lại mã OTP liên tục làm quá tải hệ thống email:
* **Lệnh redis-cli**:
```redis
# Đặt cờ khóa nếu chưa tồn tại (NX) trong 60 giây
SET otp-cooldown:user@vietfilm.vn "1" EX 60 NX

# Nếu trả về (nil), từ chối gửi mã và báo người dùng đợi
```
* **Mã lệnh C#**:
```csharp
bool canSend = await _db.StringSetAsync(
    $"otp-cooldown:{email}", "1", TimeSpan.FromSeconds(60), When.NotExists
);
if (!canSend) {
    throw new Exception("Vui lòng đợi 60 giây trước khi yêu cầu mã OTP mới.");
}
```

---

### 3.3. Bảng xếp hạng thời gian thực bằng Sorted Set (ZSET)

Key: `leaderboard:movies` (Score = Tổng lượt xem, Member = ID phim).

#### ① Tăng lượt xem tức thời (ZINCRBY - O(log N))
Mỗi khi người dùng xem phim, lệnh này tăng điểm trong RAM ngay lập tức mà không cần query nặng:
* **Lệnh redis-cli**:
```redis
ZINCRBY leaderboard:movies 1 "6ab1f45be36e5cdcc233b403"
```
* **Mã lệnh C#**:
```csharp
await _db.SortedSetIncrementAsync("leaderboard:movies", movieId, 1);
```

#### ② Lấy Top 10 phim được xem nhiều nhất (ZREVRANGE)
* **Lệnh redis-cli**:
```redis
# Lấy từ hạng 1 đến hạng 10 kèm số lượt xem (Score)
ZREVRANGE leaderboard:movies 0 9 WITHSCORES
```
* **Mã lệnh C#**:
```csharp
var topItems = await _db.SortedSetRangeByRankWithScoresAsync(
    "leaderboard:movies", 0, 9, Order.Descending
);
```

#### ③ Dọn rác mã phim mồ côi khỏi Bảng xếp hạng (ZREM)
Khi xóa phim trong MongoDB, xóa ngay lập tức khỏi ZSET để không gây lỗi hiển thị:
* **Lệnh redis-cli**:
```redis
ZREM leaderboard:movies "6ab1f45be36e5cdcc233b403"
```
* **Mã lệnh C#**:
```csharp
await _db.SortedSetRemoveAsync("leaderboard:movies", movieId);
```

#### ④ Đồng bộ danh sách lượt xem vào ZSET (ZADD)
* **Lệnh redis-cli**:
```redis
ZADD leaderboard:movies 30 "id_mua_do" 28 "id_mat_biec" 16 "id_lam_giau"
```

---

### 3.4. Lịch sử tìm kiếm người dùng bằng List

Mỗi người dùng có một danh sách riêng lưu tối đa 10 từ khóa tìm kiếm gần nhất (TTL: 7 ngày):
* **Lệnh redis-cli**:
```redis
# Đẩy từ khóa mới vào đầu danh sách
LPUSH recent-searches:user123 "Phim chiến tranh Việt Nam"

# Cắt giữ tối đa 10 phần tử gần nhất
LTRIM recent-searches:user123 0 9

# Gia hạn thời gian tồn tại 7 ngày
EXPIRE recent-searches:user123 604800

# Lấy toàn bộ lịch sử ra màn hình gợi ý
LRANGE recent-searches:user123 0 -1
```

---

### 3.5. Lệnh Quản trị & Giám sát tài nguyên máy chủ

```redis
# 1. Đếm tổng số key đang có trong Redis
DBSIZE

# 2. Xem thông tin RAM sử dụng chi tiết
INFO memory

# 3. Lấy đúng trường dung lượng RAM người đọc được (VD: 1.38M)
# Chạy trong bash: redis-cli INFO memory | grep used_memory_human

# 4. Xóa toàn bộ bộ nhớ đệm
FLUSHDB
```

---

## 4. APACHE CASSANDRA - CSDL CỘT RỘNG & CHUỖI THỜI GIAN (WIDE-COLUMN / TIME-SERIES)

### 4.1. Định nghĩa Keyspace & Bảng dữ liệu

Khởi tạo trong Keyspace `vietfilm` với chiến lược phân tán bản sao:

```sql
CREATE KEYSPACE IF NOT EXISTS vietfilm
WITH replication = {
  'class': 'SimpleStrategy',
  'replication_factor': 1
};

USE vietfilm;
```

---

### 4.2. Cấu trúc Khóa phân vùng (Partition Key) & Khóa cụm (Clustering Key)

#### ① Bảng Nhật ký hoạt động theo Tháng (`activity_by_month`)
* **Mục đích**: Lưu trữ toàn bộ Audit Trail của người dùng theo từng tháng.
* **Cấu trúc khóa**:
  - **Khóa phân vùng (Partition Key)**: `(month, action)` - Phân bổ đều dữ liệu trên cluster.
  - **Khóa phân cụm (Clustering Key)**: `event_time DESC, event_id` - Tự động sắp xếp thời gian giảm dần trên đĩa vật lý (SSTable).

```sql
CREATE TABLE IF NOT EXISTS vietfilm.activity_by_month (
    month text,
    action text,
    event_time timestamp,
    event_id timeuuid,
    user_id text,
    movie_id text,
    metadata text,
    PRIMARY KEY ((month, action), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC);
```

#### ② Bảng Nhật ký hoạt động theo Người dùng (`activity_by_user`)
```sql
CREATE TABLE IF NOT EXISTS vietfilm.activity_by_user (
    user_id text,
    event_date date,
    event_time timestamp,
    event_id timeuuid,
    action text,
    movie_id text,
    metadata text,
    PRIMARY KEY ((user_id, event_date), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC);
```

#### ③ Bảng Lượt xem phim theo Ngày (`views_by_movie`)
```sql
CREATE TABLE IF NOT EXISTS vietfilm.views_by_movie (
    movie_id text,
    view_date date,
    viewed_at timestamp,
    event_id timeuuid,
    user_id text,
    PRIMARY KEY ((movie_id, view_date), viewed_at, event_id)
) WITH CLUSTERING ORDER BY (viewed_at DESC);
```

---

### 4.3. Ghi nhận Nhật ký sự kiện thời gian thực (Time-Series Write)

Cassandra được tối ưu hóa ghi tuần tự xuống CommitLog và Memtable nên đạt tốc độ hàng chục nghìn lượt ghi/giây:

#### Ghi nhận hành động người dùng:
* **Câu lệnh CQL**:
```sql
INSERT INTO vietfilm.activity_by_month (
    month, action, event_time, event_id, user_id, movie_id, metadata
) VALUES (
    '2026-09',
    'LOGIN',
    toTimestamp(now()),
    now(),
    '670000000000000000000001',
    '',
    '{"ip":"127.0.0.1","device":"Chrome Desktop"}'
);
```

* **Mã lệnh C# Driver (`ActivityService.cs`)**:
```csharp
var stmt = await session.PrepareAsync(
    "INSERT INTO vietfilm.activity_by_month " +
    "(month, action, event_time, event_id, user_id, movie_id, metadata) " +
    "VALUES (?, ?, toTimestamp(now()), now(), ?, ?, ?)"
);
await session.ExecuteAsync(stmt.Bind(month, action, userId, movieId, metadataJson));
```

---

### 4.4. Truy vấn Lịch sử hoạt động & Lọc dữ liệu hệ thống (ALLOW FILTERING)

#### ① Giám sát hệ thống: Lấy 25 hoạt động mới nhất trong tháng (Trang `/admin/he-thong`)
Do bảng có partition key là `(month, action)`, khi quản trị viên muốn xem tất cả hoạt động trong tháng bất kể action nào, Cassandra yêu cầu chỉ thị `ALLOW FILTERING` được đặt sau mệnh đề `LIMIT`:

* **Câu lệnh CQL**:
```sql
SELECT action, event_time, user_id, movie_id, metadata
FROM vietfilm.activity_by_month
WHERE month = '2026-09'
LIMIT 25
ALLOW FILTERING;
```

#### ② Truy vấn lịch sử hoạt động của 1 người dùng cụ thể trong ngày:
* **Câu lệnh CQL**:
```sql
SELECT event_time, action, movie_id, metadata
FROM vietfilm.activity_by_user
WHERE user_id = '670000000000000000000001'
  AND event_date = '2026-09-30'
LIMIT 50;
```

#### ③ Thống kê lượt xem của 1 bộ phim theo ngày:
* **Câu lệnh CQL**:
```sql
SELECT viewed_at, user_id
FROM vietfilm.views_by_movie
WHERE movie_id = '6ab1f45be36e5cdcc233b403'
  AND view_date = '2026-09-30'
LIMIT 100;
```

---

## 5. NEO4J - CSDL ĐỒ THỊ (GRAPH DATABASE & CYPHER)

### 5.1. Ràng buộc duy nhất (Unique Constraints) & Chỉ mục đồ thị

Khởi tạo các ràng buộc tính duy nhất trên các nhãn Node để đảm bảo tính toàn vẹn và tối ưu tốc độ `MERGE`:

```cypher
CREATE CONSTRAINT movie_id IF NOT EXISTS FOR (m:Movie) REQUIRE m.id IS UNIQUE;
CREATE CONSTRAINT user_id IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE;
CREATE CONSTRAINT genre_name IF NOT EXISTS FOR (g:Genre) REQUIRE g.name IS UNIQUE;
CREATE CONSTRAINT person_name IF NOT EXISTS FOR (p:Person) REQUIRE p.name IS UNIQUE;
```

---

### 5.2. Đồng bộ Nút (Nodes) & Mối quan hệ (Relationships)

Được tự động gọi qua `GraphService.cs` mỗi khi có phim mới, cập nhật phim hoặc đánh giá:

#### ① Đồng bộ Nút Phim, Thể loại, Đạo diễn và Diễn viên
```cypher
// 1. Tạo hoặc cập nhật Node Phim
MERGE (m:Movie {id: $movieId})
SET m.title = $title,
    m.slug = $slug,
    m.rating = $rating,
    m.year = $year

// 2. Tạo Node Thể loại & Quan hệ [:IN_GENRE]
WITH m
UNWIND $genres AS gName
MERGE (g:Genre {name: gName})
MERGE (m)-[:IN_GENRE]->(g)

// 3. Tạo Node Đạo diễn & Quan hệ [:DIRECTED]
WITH m
MERGE (d:Person {name: $director})
MERGE (d)-[:DIRECTED]->(m)

// 4. Tạo Node Diễn viên & Quan hệ [:ACTED_IN]
WITH m
UNWIND $cast AS aName
MERGE (a:Person {name: aName})
MERGE (a)-[:ACTED_IN]->(m);
```

#### ② Đồng bộ Hành vi Tương tác của Người dùng
```cypher
// Khi người dùng đánh giá phim (Rating)
MERGE (u:User {id: $userId})
MERGE (m:Movie {id: $movieId})
MERGE (u)-[r:RATED]->(m)
SET r.score = $score, r.ratedAt = datetime();

// Khi người dùng yêu thích phim (Likes)
MERGE (u:User {id: $userId})
MERGE (m:Movie {id: $movieId})
MERGE (u)-[:LIKES]->(m);
```

---

### 5.3. Thuật toán Gợi ý phim thông minh (Recommendation Systems)

#### ① Gợi ý phim cùng thể loại (Content-Based Recommendation)
Tìm các phim có độ tương đồng thể loại cao nhất với bộ phim hiện tại:
* **Mã truy vấn Cypher**:
```cypher
MATCH (current:Movie {id: $movieId})-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(other:Movie)
WHERE current <> other
RETURN other.id AS id,
       other.title AS title,
       other.slug AS slug,
       collect(g.name) AS sharedGenres,
       count(g) AS similarityScore
ORDER BY similarityScore DESC, other.rating DESC
LIMIT 6;
```

#### ② Gợi ý phim theo Gu người dùng đa cấp (Multi-Hop Graph Traversal)
Khám phá phim dựa trên sự kết hợp giữa **Thể loại** và **Đạo diễn** mà người dùng từng thích:
* **Mã truy vấn Cypher**:
```cypher
MATCH (u:User {id: $userId})-[:LIKES|RATED]->(seen:Movie)
MATCH (seen)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(rec:Movie)
OPTIONAL MATCH (seen)<-[:DIRECTED]-(d:Person)-[:DIRECTED]->(rec)
WHERE NOT (u)-[:LIKES|RATED]->(rec)
WITH rec, count(DISTINCT g) AS genrePoints, count(DISTINCT d) AS directorPoints
RETURN rec.id AS id,
       rec.title AS title,
       (genrePoints * 2 + directorPoints * 5) AS relevanceScore
ORDER BY relevanceScore DESC, rec.rating DESC
LIMIT 8;
```

#### ③ Gợi ý cộng tác từ cộng đồng có cùng sở thích (Collaborative Filtering)
*“Những người thích các phim bạn thích cũng rất thích xem phim này”:*
* **Mã truy vấn Cypher**:
```cypher
MATCH (me:User {id: $userId})-[:LIKES|RATED]->(common:Movie)<-[:LIKES|RATED]-(peer:User)
WHERE me <> peer
MATCH (peer)-[:LIKES]->(suggested:Movie)
WHERE NOT (me)-[:LIKES|RATED]->(suggested)
RETURN suggested.id AS id,
       suggested.title AS title,
       count(DISTINCT peer) AS peerAgreement
ORDER BY peerAgreement DESC, suggested.rating DESC
LIMIT 6;
```

---

### 5.4. Đo lường & Phân tích quy mô đồ thị (Graph Metrics)

Hiển thị trực tiếp trên trang Dashboard Giám sát (`/admin/he-thong`):
```cypher
// Đếm tổng số Nodes
MATCH (n) RETURN count(n) AS totalNodes;

// Đếm tổng số Quan hệ (Edges / Relationships)
MATCH ()-[r]->() RETURN count(r) AS totalRelationships;
```

---

## 6. HƯỚNG DẪN TRUY CẬP VÀ CHẠY LỆNH TRỰC TIẾP QUA CLI (DOCKER)

Bạn có thể mở cửa sổ PowerShell / Terminal trên máy và chạy các câu lệnh dưới đây để tương tác trực tiếp với từng CSDL:

### ① Truy cập MongoDB qua mongosh:
```powershell
docker exec -it da_nosql-mongodb-1 mongosh vietfilm
```
*Lệnh thử nghiệm nhanh:*
```javascript
db.movies.countDocuments();
db.movies.find({}, { title: 1, viewCount: 1 }).limit(5);
```

### ② Truy cập Redis qua redis-cli:
```powershell
docker exec -it da_nosql-redis-1 redis-cli
```
*Lệnh thử nghiệm nhanh:*
```redis
KEYS *
ZREVRANGE leaderboard:movies 0 9 WITHSCORES
INFO memory
```

### ③ Truy cập Cassandra qua cqlsh:
```powershell
docker exec -it da_nosql-cassandra-1 cqlsh -k vietfilm
```
*Lệnh thử nghiệm nhanh:*
```sql
SELECT action, event_time, user_id FROM activity_by_month LIMIT 10 ALLOW FILTERING;
```

### ④ Truy cập Neo4j qua Web Browser hoặc cypher-shell:
* **Giao diện trực quan Web Browser**: Mở trình duyệt truy cập `http://localhost:7474`
  - *Username*: `neo4j`
  - *Password*: `change-me-neo4j`
* **Giao diện Console CLI**:
```powershell
docker exec -it da_nosql-neo4j-1 cypher-shell -u neo4j -p change-me-neo4j
```
*Lệnh thử nghiệm nhanh:*
```cypher
MATCH (m:Movie) RETURN m.title, m.rating LIMIT 5;
```

---
*Tài liệu được cập nhật đồng bộ cho đồ án tốt nghiệp VietFilm - C# .NET 8 & NoSQL Polyglot Persistence.*
