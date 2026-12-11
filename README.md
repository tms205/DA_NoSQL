# VietFilm NoSQL

VietFilm là website giới thiệu, tìm kiếm, đánh giá và gợi ý phim Việt Nam, được xây dựng bằng **ASP.NET Core 8 MVC**. Dự án minh họa kiến trúc **Polyglot Persistence** với bốn hệ quản trị NoSQL chạy đồng thời bằng Docker Compose.

## Công nghệ và vai trò dữ liệu

| Thành phần | Vai trò |
|---|---|
| ASP.NET Core 8 MVC | Backend, Razor Views và xác thực Cookie |
| MongoDB 7 | Nguồn dữ liệu chính: phim, tài khoản, đánh giá và yêu thích |
| Redis 7 | Cache, OTP, lịch sử tìm kiếm và bảng xếp hạng |
| Cassandra 5 | Lưu lượt xem và nhật ký hoạt động theo thời gian |
| Neo4j 5 Community | Mô hình quan hệ và gợi ý phim |
| xUnit | Kiểm thử tự động |

## Chức năng chính

- Xem danh sách, tìm kiếm, lọc và xem chi tiết phim; phát trailer YouTube trực tiếp.
- Đăng ký, đăng nhập, xác thực OTP, cập nhật hồ sơ và đặt lại mật khẩu.
- Thành viên có thể yêu thích phim và gửi, sửa hoặc xóa đánh giá.
- Gợi ý phim theo quan hệ người dùng, thể loại và nội dung tương tác.
- Quản trị phim, người dùng, đánh giá, thống kê và tình trạng bốn CSDL NoSQL.
- Nhập/xuất JSON, tạo bản sao lưu và phục hồi dữ liệu phim.
- Tự động tạo dữ liệu mẫu khi chạy lần đầu.

## Yêu cầu

- Docker Desktop đang chạy.
- Khuyến nghị tối thiểu 8 GB RAM vì Cassandra và Neo4j khởi động cùng lúc.
- Nếu chạy không qua Docker: .NET SDK 8 và bốn CSDL tương ứng phải có sẵn.

## Chạy nhanh bằng Docker

1. Sao chép cấu hình mẫu nếu cần đổi tài khoản mặc định hoặc bật gửi email:

   ```powershell
   Copy-Item .env.example .env
   ```

   File `.env` chỉ dùng trên máy cá nhân và đã được loại khỏi Git. Để gửi OTP, đặt `SMTP_EMAIL` và `SMTP_APP_PASSWORD` trong `.env`, hoặc cấu hình `EmailSettings:SenderEmail` và `EmailSettings:SenderPassword` trong `appsettings.json`. Các biến SMTP có giá trị sẽ được ưu tiên; biến để trống không ghi đè cấu hình trong `appsettings.json`. Với Gmail, dùng mật khẩu ứng dụng (App Password). Khi đổi `appsettings.json`, chạy lại `docker compose up --build -d app` để cập nhật container.

2. Khởi động toàn bộ hệ thống:

   ```powershell
   docker compose up --build -d
   ```

   Trên Windows cũng có thể chạy `CHAY_DU_AN.bat`.

3. Mở các địa chỉ:

   - Website: http://localhost:3000
   - Neo4j Browser: http://localhost:7474
   - MongoDB: `mongodb://localhost:27017/vietfilm`
   - Redis: `localhost:6379`
   - Cassandra: `localhost:9042`

4. Tắt hệ thống:

   ```powershell
   docker compose down
   ```

   Hoặc chạy `DUNG_DU_AN.bat`.

Lần khởi động đầu tiên có thể mất vài phút để Cassandra sẵn sàng.

## Tài khoản mẫu

| Quyền | Tài khoản | Mật khẩu mặc định |
|---|---|---|
| Quản trị viên | `admin@vietfilm.vn` | `Admin@123` |
| Thành viên | `demo` | `User@123` |

Hãy đổi các giá trị `ADMIN_EMAIL`, `ADMIN_PASSWORD` và `NEO4J_PASSWORD` trong `.env` trước khi triển khai ra môi trường công khai.

## Kiểm thử

```powershell
dotnet test
```

## Sao lưu và phục hồi

```powershell
.\scripts\backup.ps1 -OutputDirectory "D:\duong-dan-backup"
.\scripts\restore.ps1 -MongoArchive "D:\duong-dan-backup\mongodb-YYYYMMDD-HHMMSS.archive"
```

Chức năng sao lưu trong trang quản trị tạo file JSON ở thư mục `backups/`. Thư mục này là dữ liệu phát sinh khi chạy và không được đưa lên Git.

## Cấu trúc mã nguồn

```text
Controllers/       Điều phối request MVC và các chức năng quản trị
Infrastructure/    Cấu hình, kết nối MongoDB và Cassandra
Models/            Mô hình Movie, User, Review và ActivityRecord
Services/          Nghiệp vụ, cache, đồ thị, email, backup và seed dữ liệu
Utilities/         Hàm xử lý văn bản và URL YouTube
ViewModels/        Dữ liệu đầu vào/đầu ra của giao diện
Views/             Razor Views cho khách, thành viên và quản trị viên
wwwroot/           CSS, JavaScript, poster và banner phim
database/          Truy vấn mẫu cho MongoDB, Redis, Cassandra và Neo4j
scripts/           Script PowerShell sao lưu/phục hồi
tests/             Bộ kiểm thử xUnit
```

## Ghi chú bảo mật

- Không commit `.env`, mật khẩu SMTP, khóa API hoặc file backup dữ liệu.
- Các thông tin trong `.env.example` chỉ là giá trị mẫu cho môi trường phát triển.
- Khi triển khai thật, dùng secret manager hoặc biến môi trường của máy chủ.
