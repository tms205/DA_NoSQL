# VietFilm NoSQL (ASP.NET Core 8 MVC)

Website giới thiệu, tìm kiếm, đánh giá và gợi ý phim truyện Việt Nam. Dự án được thiết kế theo kiến trúc **Polyglot Persistence**, hoàn toàn không sử dụng hệ quản trị cơ sở dữ liệu quan hệ (RDBMS) làm kho dữ liệu chính, mà kết hợp đồng thời **4 hệ CSDL NoSQL**: MongoDB, Redis, Apache Cassandra và Neo4j.

## Kiến trúc dữ liệu

| Hệ CSDL | Vai trò | Dữ liệu tiêu biểu |
|---|---|---|
| **MongoDB 7** | Nghiệp vụ chính dạng tài liệu (Single Source of Truth) | Phim, người dùng, đánh giá, yêu thích |
| **Redis 7** | Dữ liệu truy cập nhanh và có thời hạn (TTL) | Session, cache trang, OTP, lịch sử tìm kiếm, bảng xếp hạng |
| **Cassandra 5** | Dữ liệu lớn phát sinh theo thời gian (Time-Series / Audit) | Lượt xem, nhật ký hoạt động người dùng theo ngày/tháng |
| **Neo4j 5** | Quan hệ đồ thị và gợi ý đa cấp (Recommendation Engine) | Người dùng tương tác phim; phim - thể loại - diễn viên - đạo diễn |

## Chức năng

- **Khách**: Xem phim mới/nổi bật, tìm kiếm theo từ khóa/đạo diễn/diễn viên, lọc thể loại/năm, xem chi tiết và trailer.
- **Thành viên**: Đăng ký/đăng nhập, cập nhật hồ sơ, yêu thích phim, gửi/sửa/xóa đánh giá (1 đánh giá/phim), nhận gợi ý phim theo sở thích cá nhân.
- **Quản trị viên**: Dashboard thống kê thời gian thực, CRUD phim, kiểm duyệt đánh giá (Duyệt/Ẩn), khóa/mở tài khoản người dùng.
- **Dữ liệu**: Cache và Leaderboard Redis, log theo thời gian Cassandra (Query-First), đồng bộ đồ thị và truy vấn gợi ý Neo4j.
- **Vận hành**: Docker Compose, dữ liệu mẫu tự động (DatabaseInitializer), script backup/restore, bộ kiểm thử tự động xUnit.

## Chạy dự án

Yêu cầu: Docker Desktop với tối thiểu 8 GB RAM (khuyến nghị 12-16 GB vì Cassandra và Neo4j chạy đồng thời).

```powershell
docker compose up --build
```

Lần đầu có thể mất vài phút để Cassandra khởi động. Khi log hiển thị ứng dụng sẵn sàng, mở:

- **Website**: http://localhost:3000
- **Neo4j Browser**: http://localhost:7474 (User: `neo4j` / Pass: `change-me-neo4j`)
- **MongoDB**: `mongodb://localhost:27017/vietfilm`
- **Redis**: `localhost:6379`
- **Cassandra**: `localhost:9042`

Tài khoản mẫu đã được seed sẵn:

| Quyền | Tài khoản | Mật khẩu |
|---|---|---|
| **Admin** | `admin@vietfilm.vn` | `Admin@123` |
| **Thành viên** | `demo` | `User@123` |

## Lệnh thường dùng

Chạy kiểm thử xUnit:
```powershell
dotnet test
```

Sao lưu và phục hồi:
```powershell
.\scripts\backup.ps1
.\scripts\restore.ps1 -MongoArchive .\backups\mongodb-YYYYMMDD-HHMMSS.archive
```

Theo dõi log hoặc tắt container:
```powershell
docker compose logs -f app
docker compose down
```

## Cấu trúc thư mục

```text
Controllers/         Bộ điều khiển MVC (Home, Movies, Auth, Account, Admin, Media)
Infrastructure/      Kết nối và cấu hình 4 CSDL (MongoContext, CassandraContext, DatabaseSettings)
Models/              Document schema MongoDB (Movie, User, Review)
Services/            Nghiệp vụ (MovieService, CacheService, ActivityService, GraphService, DatabaseInitializer)
Utilities/           Xử lý chuỗi, slug tiếng Việt, lọc XSS (TextHelper)
ViewModels/          View models và quy tắc validate dữ liệu (Data Annotations)
Views/               Giao diện Razor Views responsive (Layout, Movies, Admin, Auth...)
wwwroot/             Tài nguyên tĩnh (CSS, JS)
database/            Schema và truy vấn minh họa mẫu cho từng CSDL
scripts/             Kịch bản sao lưu và phục hồi (PowerShell)
tests/               Bộ kiểm thử tự động xUnit (TextHelperTests, ValidationTests)
docs/                Tài liệu đặc tả SRS, SDS, kiểm thử và phân công
```

## Tài liệu đồ án

- [Cẩm nang toàn bộ truy vấn & câu lệnh 4 CSDL NoSQL](TRUY_VAN_CSDL_NOSQL.md) ⭐ **(Rất quan trọng cho báo cáo & vấn đáp)**
- [Kiến trúc và hướng dẫn 4 CSDL NoSQL](docs/DATABASE-ARCHITECTURE.md)
- [Báo cáo tổng quan chi tiết](PROJECT_OVERVIEW.md)
- [Đặc tả yêu cầu SRS](docs/SRS.md)
- [Đặc tả thiết kế SDS](docs/SDS.md)
- [Kế hoạch và kết quả kiểm thử](docs/TESTING.md)
- [Hướng dẫn demo theo thang điểm](docs/DEMO-GUIDE.md)
- [Báo cáo hoạt động nhóm](docs/TEAM-REPORT.md)
- [Ghi chú chuyển đổi từ Node.js sang C#](MIGRATION-NOTES.md)

## File nộp đã chuẩn bị

- `output/BaoCao_DoAn_VietFilm_NoSQL_CSharp.docx`: báo cáo 57 trang, nội dung khớp mã nguồn C#.
- `output/Slide_DoAn_VietFilm_NoSQL_CSharp_Final.pptx`: slide thuyết trình 10 trang.
- `output/VietFilm_NoSQL_Final_CSharp.zip`: gói source và tài liệu nộp cuối cùng.
