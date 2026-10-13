# BÁO CÁO TỔNG QUAN TOÀN DIỆN VỀ DỰ ÁN VIETFILM NoSQL
> **Học phần**: Cơ sở dữ liệu NoSQL (Học kỳ 7 - Khoa CNTT)  
> **Đề tài**: Xây dựng Website Giới thiệu, Tìm kiếm, Đánh giá và Gợi ý Phim truyện Việt Nam  
> **Nền tảng**: C# / .NET 8 (ASP.NET Core MVC & Razor Views)  
> **Kiến trúc dữ liệu**: Polyglot Persistence (Đa mô hình NoSQL không sử dụng RDBMS)  
> **Thời gian biên soạn**: Tháng 09/2026

---

## MỤC LỤC

1. [Giới thiệu tổng quan đề tài](#1-giới-thiệu-tổng-quan-đề-tài)
2. [Ngăn xếp công nghệ sử dụng (Tech Stack)](#2-ngăn-xếp-công-nghệ-sử-dụng-tech-stack)
3. [Cấu trúc mã nguồn & thư mục dự án](#3-cấu-trúc-mã-nguồn--thư-mục-dự-án)
4. [Kiến trúc dữ liệu & Chiến lược lưu trữ Polyglot Persistence](#4-kiến-trúc-dữ-liệu--chiến-lược-lưu-trữ-polyglot-persistence)
   - [4.1 MongoDB (Document Store)](#41-mongodb-document-store---nguồn-nghiệp-vụ-chính)
   - [4.2 Redis (In-Memory Key-Value & Caching)](#42-redis-in-memory-key-value--caching)
   - [4.3 Apache Cassandra (Wide-Column Store)](#43-apache-cassandra-wide-column-store---time-series--audit-log)
   - [4.4 Neo4j (Graph Database)](#44-neo4j-graph-database---mạng-lưới-quan-hệ--gợi-ý-phim)
5. [Luồng hoạt động & Quy trình nghiệp vụ cốt lõi](#5-luồng-hoạt-động--quy-trình-nghiệp-vụ-cốt-lõi)
6. [Chiến lược nhất quán dữ liệu (Data Consistency)](#6-chiến-lược-nhất-quán-dữ-liệu-data-consistency)
7. [Phương thức triển khai, Vận hành & Docker](#7-phương-thức-triển-khai-vận-hành--docker)
8. [Cơ chế Sao lưu và Phục hồi (Backup & Disaster Recovery)](#8-cơ-chế-sao-lưu-và-phục-hồi-backup--disaster-recovery)
9. [Chiến lược kiểm thử tự động (Testing Strategy)](#9-chiến-lược-kiểm-thử-tự-động-testing-strategy)
10. [Hướng dẫn cài đặt, chạy thử & Demo nhanh](#10-hướng-dẫn-cài-đặt-chạy-thử--demo-nhanh)
11. [Đánh giá đồ án theo thang điểm học phần](#11-đánh-giá-đồ-án-theo-thang-điểm-học-phần)

---

## 1. GIỚI THIỆU TỔNG QUAN ĐỀ TÀI

### 1.1 Bối cảnh và Mục tiêu
**VietFilm NoSQL** là một hệ thống web hiện đại nhằm số hóa, lưu trữ, tra cứu và đánh giá các tác phẩm điện ảnh Việt Nam. Điểm đặc sắc và cốt lõi nhất của dự án là việc **loại bỏ hoàn toàn các hệ quản trị cơ sở dữ liệu quan hệ truyền thống (RDBMS)** như SQL Server hay MySQL.

Thay vào đó, hệ thống áp dụng triệt để mô hình **Polyglot Persistence** (sử dụng nhiều loại cơ sở dữ liệu NoSQL khác nhau trong cùng một hệ sinh thái), trong đó mỗi hệ cơ sở dữ liệu chịu trách nhiệm cho đúng sở trường cấu trúc dữ liệu và mô hình truy vấn của nó:

1. **Document Database (MongoDB 7)**: Quản lý toàn bộ thực thể nghiệp vụ phức tạp, bán cấu trúc (phim, danh sách diễn viên, hồ sơ người dùng, đánh giá).
2. **Key-Value / In-Memory Store (Redis 7)**: Lưu trữ phiên người dùng (Session), dữ liệu bộ nhớ đệm (Cache), mã OTP và bảng xếp hạng nhanh (Leaderboard).
3. **Wide-Column Store (Apache Cassandra 5)**: Lưu trữ dữ liệu chuỗi thời gian dung lượng lớn, ghi nhanh, không bao giờ sửa/xóa (nhật ký tương tác người dùng, lượt xem theo phim, audit log).
4. **Graph Database (Neo4j 5 Community)**: Mô hình hóa mối quan hệ mạng lưới giữa người dùng, phim, thể loại, đạo diễn, diễn viên và tính toán thuật toán gợi ý phim cá nhân hóa (Recommendation Engine).

### 1.2 Các nhóm tác nhân (Actors)
* **Khách vãng lai (Guest)**: Xem danh sách phim nổi bật/mới nhất, tìm kiếm theo tên phim/đạo diễn/diễn viên, lọc phim theo thể loại/năm phát hành/loại phim, xem chi tiết và trailer.
* **Thành viên đã đăng ký (User)**: Đăng nhập/đăng xuất, chỉnh sửa thông tin cá nhân/avatar, thêm/bỏ phim vào danh sách Yêu thích, gửi đánh giá & bình luận (1 lượt/phim), nhận gợi ý phim theo sở thích cá nhân.
* **Quản trị viên (Admin)**: Xem bảng dashboard thống kê số liệu tổng hợp theo thời gian thực, CRUD phim (thêm, sửa, xóa, xuất bản phim), kiểm duyệt đánh giá (Duyệt / Ẩn), quản lý tài khoản người dùng (Khóa / Mở khóa).
* **Quản trị hệ thống (DevOps/Ops)**: Khởi chạy môi trường qua Docker Compose, chạy script sao lưu/phục hồi dữ liệu, kiểm thử tự động, theo dõi health check.

---

## 2. NGĂN XẾP CÔNG NGHỆ SỬ DỤNG (TECH STACK)

```mermaid
flowchart TD
    Client["Client / Web Browser\n(HTML5, CSS3, SVG Responsive UI)"] -->|HTTP / HTTPS| DotNet["C# / .NET 8 Web Application\n(ASP.NET Core MVC & Razor Views)"]
    
    subgraph Data_Tier ["Hệ sinh thái Polyglot Persistence (4 Cơ sở dữ liệu NoSQL)"]
        MongoDB[("MongoDB 7\n(Document Store)\n- Movies, Users, Reviews\n- Regex Search, Aggregation")]
        Redis[("Redis 7 (Alpine)\n(Key-Value / Cache)\n- Distributed Cache, ZSET Leaderboard\n- Recent Search History (List)")]
        Cassandra[("Apache Cassandra 5\n(Wide-Column Store)\n- Query-First Time-Series\n- Activity Log, Movie Views")]
        Neo4j[("Neo4j 5 (Community)\n(Graph Database)\n- Multi-Hop Graph Traversal\n- Recommendation Engine")]
    end

    DotNet -->|MongoDB.Driver 3.4.3| MongoDB
    DotNet -->|StackExchange.Redis 2.8.31| Redis
    DotNet -->|CassandraCSharpDriver 3.22.0| Cassandra
    DotNet -->|Neo4j.Driver 5.28.1| Neo4j
    MongoDB -.->|Single Source of Truth| Neo4j
```

### 2.1 Backend Core & Web Framework
* **Ngôn ngữ & Runtime**: `C# 12`, `.NET 8 LTS` (phiên bản Long-Term Support hiện đại, hỗ trợ đa luồng thực thụ, tối ưu hóa bộ nhớ và hiệu năng I/O vượt trội).
* **Framework**: `ASP.NET Core MVC` kết hợp `Razor Views` (Server-Side Rendering), hỗ trợ Dependency Injection (DI) bản địa, Data Protection và Cookie Authentication.
* **Xác thực & Phân quyền**: `CookieAuthentication` với HTTP-only, SameSite lax, vòng đời 7 ngày, phân quyền bằng thuộc tính `[Authorize(Roles = "admin")]` tại máy chủ.

### 2.2 Drivers & Thư viện kết nối CSDL NoSQL
* `MongoDB.Driver 3.4.3`: Driver chính thức của MongoDB cho .NET, hỗ trợ BSON Serialization, Strongly-Typed Builders (`Builders<Movie>.Filter`, `Builders<Movie>.Update`), Index Management.
* `StackExchange.Redis 2.8.31`: Client Redis hiệu năng cao số 1 thế giới .NET, quản lý ConnectionMultiplexer dạng Singleton, hỗ trợ Sorted Sets và Lists.
* `CassandraCSharpDriver 3.22.0`: DataStax C# Driver chính thức cho Apache Cassandra, hỗ trợ Prepared Statements, Connection Pooling và cấu hình DC-Aware Round Robin Policy.
* `Neo4j.Driver 5.28.1`: Driver chính thức giao tiếp qua Bolt Protocol với Neo4j Graph Database, quản lý IAsyncSession và Transaction functions.

### 2.3 Tiện ích & Bảo mật (Security & Utilities)
* `BCrypt.Net-Next 4.0.3`: Băm mật khẩu người dùng với cost factor 12 (chống tấn công brute-force).
* `AutoValidateAntiforgeryTokenAttribute`: Bảo vệ chống tấn công CSRF tự động trên tất cả các yêu cầu POST.
* `TextHelper`: Chuẩn hóa chuỗi, loại bỏ thẻ HTML độc hại chống XSS, tạo URL Slug tiếng Việt chuẩn SEO.
* `MediaController`: Trình sinh đồ họa SVG vector động (Poster và Banner) không phụ thuộc link ảnh ngoài, cache trình duyệt 24 giờ (`Cache-Control: public, max-age=86400`).

### 2.4 Kiểm thử & Tự động hóa
* **Framework kiểm thử**: `xUnit 2.9.3` kết hợp `Microsoft.NET.Test.Sdk 17.13.0` (15 unit test tự động bao quát làm sạch chuỗi, slugify và xác thực dữ liệu đầu vào).

---

## 3. CẤU TRÚC MÃ NGUỒN & THƯ MỤC DỰ ÁN

Cấu trúc dự án tuân thủ nghiêm ngặt chuẩn kiến trúc ASP.NET Core MVC:

```text
DA_NoSQL/
├── VietFilm.sln                  # Visual Studio / .NET Solution File
├── VietFilm.csproj               # File cấu hình dự án C# chính và các NuGet package
├── Program.cs                    # Entry Point: cấu hình DI, middleware pipeline, database singletons
├── appsettings.json              # Cấu hình chuỗi kết nối và thông số môi trường
├── Dockerfile                    # Multi-stage Docker build (.NET SDK 8.0 -> ASP.NET Runtime)
├── docker-compose.yml            # Khởi tạo 5 container (app, mongo, redis, cassandra, neo4j)
├── README.md                     # Tài liệu giới thiệu nhanh dự án
├── Controllers/                  # Các bộ điều khiển MVC
│   ├── HomeController.cs         # Trang chủ, xem phim nổi bật, gợi ý, health check, trang lỗi
│   ├── MoviesController.cs       # Danh sách phim, chi tiết phim, yêu thích, gửi review, xóa review
│   ├── AuthController.cs         # Đăng nhập, đăng ký, đăng xuất, cookie auth
│   ├── AccountController.cs      # Hồ sơ cá nhân và danh sách phim đã lưu yêu thích
│   ├── AdminController.cs        # Dashboard thống kê, CRUD phim, duyệt đánh giá, quản lý người dùng
│   └── MediaController.cs        # Sinh ảnh Poster/Banner phim dạng SVG động
├── Infrastructure/               # Tầng hạ tầng kết nối CSDL NoSQL
│   ├── DatabaseSettings.cs       # Cấu hình Options pattern cho 4 CSDL
│   ├── MongoContext.cs           # Quản lý IMongoDatabase và các collection Typed
│   └── CassandraContext.cs       # Quản lý Cluster, Session và khởi tạo DDL Keyspace/Tables
├── Models/                       # Các thực thể dữ liệu MongoDB (BSON Mapped)
│   ├── Movie.cs                  # Model phim và diễn viên nhúng (Person)
│   ├── User.cs                   # Model người dùng, vai trò, mảng ObjectId phim yêu thích
│   └── Review.cs                 # Model đánh giá, điểm số, trạng thái kiểm duyệt
├── Services/                     # Tầng nghiệp vụ (Business Logic Layer)
│   ├── MovieService.cs           # Tìm kiếm, lọc, phân trang, tính điểm rating, gợi ý
│   ├── CacheService.cs           # Giao tiếp Redis (leaderboard, lịch sử tìm kiếm, xóa cache)
│   ├── ActivityService.cs        # Ghi log hoạt động người dùng và lượt xem vào Cassandra
│   ├── GraphService.cs           # Đồng bộ node/quan hệ và chạy Cypher gợi ý trên Neo4j
│   └── DatabaseInitializer.cs    # IHostedService tự động tạo Index, Constraint và seed dữ liệu mẫu
├── Utilities/
│   └── TextHelper.cs             # Hàm làm sạch XSS, tạo slug tiếng Việt, bóc tách danh sách
├── ViewModels/
│   └── SiteViewModels.cs         # ViewModels cho Razor Views và Data Annotations validate
├── Views/                        # Giao diện Razor Views
│   ├── Shared/_Layout.cshtml     # Layout dùng chung, responsive navbar, flash message
│   ├── Shared/_MovieCard.cshtml  # Component hiển thị thẻ phim
│   ├── Shared/Error.cshtml       # Trang hiển thị lỗi thân thiện
│   ├── Home/Index.cshtml         # Trang chủ: banner hero, phim mới, phim gợi ý
│   ├── Movies/Index.cshtml       # Bộ lọc và danh sách phim
│   ├── Movies/Detail.cshtml      # Chi tiết phim, trailer, bình luận và form đánh giá
│   ├── Auth/Login.cshtml         # Giao diện đăng nhập
│   ├── Auth/Register.cshtml      # Giao diện đăng ký
│   ├── Account/Index.cshtml      # Hồ sơ cá nhân và danh sách yêu thích
│   └── Admin/                    # Dashboard, Quản lý phim, Duyệt đánh giá, Quản lý tài khoản
├── wwwroot/                      # Tài nguyên tĩnh phía Client (CSS, JS, Favicon)
│   ├── css/app.css               # Phong cách giao diện dark theme hiện đại
│   └── js/app.js                 # Xử lý tương tác menu mobile, ảnh fallback
├── database/                     # Chứa câu truy vấn mẫu và schema cho 4 CSDL
│   ├── mongodb/queries.mongosh.js
│   ├── redis/queries.redis
│   ├── cassandra/schema-and-queries.cql
│   └── neo4j/schema-and-queries.cypher
├── scripts/                      # PowerShell scripts sao lưu và phục hồi
│   ├── backup.ps1
│   └── restore.ps1
└── tests/                        # Bộ kiểm thử tự động xUnit
    ├── VietFilm.Tests.csproj     # Dự án test
    ├── TextHelperTests.cs        # Kiểm thử xử lý chuỗi và slug
    └── ValidationTests.cs        # Kiểm thử xác thực model đầu vào
```

---

## 4. KIẾN TRÚC DỮ LIỆU & CHIẾN LƯỢC LƯU TRỮ POLYGLOT PERSISTENCE

VietFilm NoSQL được thiết kế để khai thác tối đa thế mạnh của 4 họ cơ sở dữ liệu NoSQL khác nhau:

| Hệ CSDL | Mô hình NoSQL | Trách nhiệm chính trong hệ thống | Lý do lựa chọn kỹ thuật |
|---|---|---|---|
| **MongoDB** | Document Store | Quản lý thông tin Phim, Người dùng, Đánh giá, Yêu thích | Cấu trúc dữ liệu đa tầng, nhúng danh sách diễn viên (1-query read), regex search linh hoạt, tính điểm trung bình qua Aggregation |
| **Redis** | Key-Value / In-Memory | Lưu trữ Session, Cache trang, OTP, Lịch sử tìm kiếm, Bảng xếp hạng | Tốc độ đọc ghi sub-millisecond, cơ chế tự hủy dữ liệu theo thời gian (TTL), cấu trúc Sorted Set và List |
| **Cassandra**| Wide-Column Store | Nhật ký hoạt động người dùng, lịch sử xem phim theo ngày/tháng, audit trail | Khả năng ghi tuần tự cực nhanh (LSM-Tree), mở rộng tuyến tính, mô hình Query-First tối ưu cho dữ liệu thời gian |
| **Neo4j** | Graph Database | Mối quan hệ tương tác (LIKES, VIEWED, RATED) và mạng lưới tri thức điện ảnh | Khả năng duyệt đồ thị đa tầng (multi-hop traversal) với tốc độ cao, tối ưu cho thuật toán gợi ý cá nhân hóa |

---

### 4.1 MongoDB (Document Store) - Nguồn nghiệp vụ chính

MongoDB là **Nguồn sự thật duy nhất (Single Source of Truth)** cho các thực thể kinh doanh chính.

#### Schema Design:
1. **Model `Movie`** (`Models/Movie.cs`):
   * **Embedded Document**: Danh sách diễn viên `List<Person> Cast` được nhúng trực tiếp vào movie. Khi người dùng xem chi tiết phim, toàn bộ thông tin phim và đoàn phim được lấy ra trong **đúng 1 thao tác I/O duy nhất**.
   * **Unique Index**: Chỉ mục duy nhất trên trường `Slug` phục vụ điều hướng URL thân thiện.
2. **Model `User`** (`Models/User.cs`):
   * **Referencing Array**: `List<ObjectId> FavoriteMovieIds` nhúng danh sách ID phim yêu thích vào User. Khi truy vấn hồ sơ, chỉ cần dùng `Builders<Movie>.Filter.In("_id", user.FavoriteMovieIds)` là lấy ngay được danh sách phim yêu thích.
   * **Unique Index**: Trên `Username` và `Email`.
3. **Model `Review`** (`Models/Review.cs`):
   * **Compound Unique Index**: Trên cặp `(MovieId, UserId)` để đảm bảo mỗi người chỉ được viết 1 đánh giá cho mỗi bộ phim.

---

### 4.2 Redis (In-Memory Key-Value & Caching)

Redis đảm nhiệm tầng tăng tốc độ phản hồi:
* **Bảng xếp hạng phim xem nhiều (Leaderboard)**:
  * Key: `leaderboard:movies` (Sorted Set).
  * Mỗi lượt xem: `SortedSetIncrementAsync("leaderboard:movies", movieId, 1)`.
* **Lịch sử tìm kiếm gần đây**:
  * Key: `recent-searches:<userId>` (List).
  * Lưu trữ: `ListLeftPushAsync` $\rightarrow$ `ListTrimAsync(key, 0, 9)` $\rightarrow$ `KeyExpireAsync(7 ngày)`.
* **Cơ chế Cache Invalidation**:
  * Khi cập nhật phim hoặc kiểm duyệt đánh giá: `KeyDeleteAsync(["cache:home", $"cache:movie:{id}"])`.

---

### 4.3 Apache Cassandra (Wide-Column Store) - Time-Series & Audit Log

Sử dụng nguyên lý **Query-First Data Modeling**, tuyệt đối không dùng `ALLOW FILTERING`:

1. **Bảng `activity_by_user`**:
   * *Partition Key*: `(user_id, event_date)` gom hành vi người dùng theo từng ngày (ngăn chặn Unbounded Partition).
   * *Clustering Key*: `event_time DESC, event_id` sắp xếp vật lý mới nhất lên đầu. `event_id` kiểu `timeuuid` chống xung đột.
2. **Bảng `activity_by_month`**:
   * *Partition Key*: `(month, action)`.
3. **Bảng `views_by_movie`**:
   * *Partition Key*: `(movie_id, view_date)`.

---

### 4.4 Neo4j (Graph Database) - Gợi ý phim cá nhân hóa

Thuật toán Cypher Recommendation trong `Services/GraphService.cs`:
```cypher
MATCH (u:User {id:$userId})-[:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
WHERE NOT (u)-[:LIKES|RATED]->(candidate)
OPTIONAL MATCH (candidate)<-[r:RATED]-()
RETURN candidate.id AS id, count(DISTINCT seen)*3 + count(r) AS score
ORDER BY score DESC LIMIT $limit
```
* Duyệt từ phim người dùng đã tương tác $\rightarrow$ lấy thể loại chung $\rightarrow$ tìm phim ứng viên $\rightarrow$ loại bỏ phim đã thích/đánh giá $\rightarrow$ tính điểm trọng số và sắp xếp giảm dần.

---

## 5. LUỒNG HOẠT ĐỘNG & QUY TRÌNH NGHIỆP VỤ CỐT LÕI

1. **Xem phim (`GET /phim/:slug`)**: Đọc phim từ MongoDB; tăng `ViewCount` trên MongoDB; tăng điểm Sorted Set trên Redis; ghi bản ghi `views_by_movie` trên Cassandra; tạo cạnh `(User)-[:VIEWED]->(Movie)` trên Neo4j.
2. **Gửi đánh giá (`POST /phim/:id/danh-gia`)**: Xác thực dữ liệu; upsert vào collection `reviews` (MongoDB) trạng thái `pending`; ghi nhật ký `SUBMIT_REVIEW` vào Cassandra; tạo cạnh `(User)-[:RATED]->(Movie)` trên Neo4j.
3. **Kiểm duyệt đánh giá (`POST /admin/danh-gia/:id/approve`)**: Đổi trạng thái thành `approved`; tính toán lại `AverageRating` và `ReviewCount` trên MongoDB; xóa cache trang chủ và chi tiết phim trên Redis.
4. **Thêm phim mới (`POST /admin/phim`)**: Tạo movie trên MongoDB; tự động tạo các node `Movie`, `Genre`, `Person` và liên kết quan hệ trên Neo4j; ghi audit log vào Cassandra.

---

## 6. CHIẾN LƯỢC NHẤT QUÁN DỮ LIỆU (DATA CONSISTENCY)

* **MongoDB là Single Source of Truth**: Mọi giao dịch chính phải hoàn thành tại MongoDB.
* **Redis và Neo4j là Dữ liệu dẫn xuất (Derived Data)**: Có thể tái sinh bất kỳ lúc nào từ MongoDB.
* **Cassandra là Kho lưu vết bất biến (Append-Only Audit Log)**: Chỉ ghi mới, không bao giờ sửa hoặc xóa.

---

## 7. PHƯƠNG THỨC TRIỂN KHAI, VẬN HÀNH & DOCKER

### 7.1 Multi-Stage Dockerfile
Ứng dụng được biên dịch bằng Multi-stage build nhằm thu gọn kích thước container xuống mức tối thiểu:
* Stage 1 (`build`): Sử dụng `mcr.microsoft.com/dotnet/sdk:8.0` để build và publish file nhị phân.
* Stage 2 (`runtime`): Chỉ sử dụng `mcr.microsoft.com/dotnet/aspnet:8.0` siêu nhẹ để chạy ứng dụng trên cổng 3000.

### 7.2 Docker Compose
Định nghĩa 5 container:
* `app`: Chạy ứng dụng C# .NET 8, tự động khởi động sau khi cả 4 database đạt trạng thái `service_healthy`.
* `mongodb`: Mongo 7 (cổng 27017, volume `mongo_data`).
* `redis`: Redis 7 Alpine (cổng 6379, volume `redis_data`).
* `cassandra`: Cassandra 5 (cổng 9042, giới hạn RAM 512MB, volume `cassandra_data`).
* `neo4j`: Neo4j 5 Community (cổng 7474 và 7687, volume `neo4j_data`).

---

## 8. CƠ CHẾ SAO LƯU VÀ PHỤC HỒI (BACKUP & DISASTER RECOVERY)

* **Sao lưu (`scripts/backup.ps1`)**:
  * MongoDB: `mongodump` nén nhị phân dạng `.archive`.
  * Redis: Snapshot `BGSAVE` lấy file `dump.rdb`.
  * Cassandra: `nodetool snapshot`.
* **Phục hồi (`scripts/restore.ps1`)**:
  * Khôi phục MongoDB bằng `mongorestore --drop`.
  * Khởi động lại ứng dụng VietFilm để `DatabaseInitializer` tự động đồng bộ lại toàn bộ đồ thị Neo4j.

---

## 9. CHIẾN LƯỢC KIỂM THỬ TỰ ĐỘNG (TESTING STRATEGY)

Chạy lệnh kiểm thử đơn vị:
```powershell
dotnet test
```

Bộ kiểm thử xUnit bao gồm **15 test cases** kiểm tra:
* Xử lý chuỗi, cắt tỉa HTML, chống tấn công XSS.
* Tạo URL Slug tiếng Việt không dấu chuẩn xác.
* Xác thực tính hợp lệ của thông tin Đăng ký (email, độ dài mật khẩu, khớp mật khẩu xác nhận).
* Xác thực thông tin Đăng nhập và Form nhập phim mới (khoảng năm phát hành, tóm tắt).

---

## 10. HƯỚNG DẪN CÀI ĐẶT, CHẠY THỬ & DEMO NHANH

### 10.1 Khởi chạy dự án
```powershell
docker compose up --build
```
Ứng dụng sẽ tự động nạp dữ liệu 8 bộ phim mẫu và tạo tài khoản:
* **Admin**: `admin@vietfilm.vn` / `Admin@123`
* **User**: `demo` / `User@123`

### 10.2 Các địa chỉ truy cập
* **Website**: [http://localhost:3000](http://localhost:3000)
* **Neo4j Browser UI**: [http://localhost:7474](http://localhost:7474) (Tài khoản: `neo4j` / Mật khẩu: `change-me-neo4j`)
* **MongoDB**: `mongodb://localhost:27017/vietfilm`
* **Redis**: `localhost:6379`
* **Cassandra**: `localhost:9042`

---

## 11. ĐÁNH GIÁ ĐỒ ÁN THEO THANG ĐIỂM HỌC PHẦN

| Tiêu chí đánh giá môn học | Mức độ đáp ứng trong dự án VietFilm NoSQL | Bằng chứng mã nguồn cụ thể |
|---|---|---|
| **1. Khởi tạo Database & Dữ liệu** | Xuất sắc. Thiết kế chuẩn chỉ cả 4 mô hình NoSQL; tự động seed dữ liệu idempotent qua IHostedService. | `Services/DatabaseInitializer.cs` |
| **2. Truy vấn Cơ bản & Nâng cao** | Đầy đủ: Regex Search, Aggregation, Sorted Sets, CQL Partition Query, Multi-hop Cypher. | Thư mục `database/` |
| **3. Sao lưu & Phục hồi** | Kịch bản PowerShell hoàn chỉnh cho MongoDB, Redis, Cassandra. | `scripts/backup.ps1`, `scripts/restore.ps1` |
| **4. Kết nối ứng dụng thực tế** | Ứng dụng C# .NET 8 MVC kết nối đồng thời và đồng bộ 4 CSDL theo kiến trúc dịch vụ sạch sẽ. | `Services/` (Movie, Cache, Activity, Graph) |
| **5. Phân quyền & Quản trị người dùng** | Cookie Auth với vai trò Admin/User; băm BCrypt cost 12; chức năng khóa/mở khóa tài khoản. | `Controllers/AuthController.cs`, `AdminController.cs` |
| **6. Giao diện & Trải nghiệm** | Giao diện Dark theme responsive; sinh poster/banner SVG tự động. | `Views/`, `Controllers/MediaController.cs` |
| **7. Kiểm thử & Vận hành** | 15 unit test xUnit tự động; Docker Compose đóng gói 5 container có health check. | `tests/`, `docker-compose.yml`, `Dockerfile` |
| **8. Hồ sơ tài liệu kỹ thuật** | Đầy đủ tài liệu đặc tả: SRS, SDS, Testing, Demo Guide, Team Report. | Thư mục `docs/`, `PROJECT_OVERVIEW.md` |

---
*Tài liệu được tổng hợp và đối chiếu tự động từ mã nguồn dự án VietFilm NoSQL (.NET 8).*
