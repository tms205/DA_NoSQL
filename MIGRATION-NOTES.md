# Ghi chú chuyển đổi VietFilm sang C#

## Phạm vi đã chuyển đổi

- Thay backend Node.js, Express và EJS bằng C# 12, .NET 8, ASP.NET Core MVC và Razor Views.
- Giữ nguyên hướng đồ án hoàn toàn NoSQL với MongoDB, Redis, Cassandra và Neo4j.
- Chuyển toàn bộ luồng khách, thành viên và quản trị sang controller, service, model và view C#.
- Chuyển dữ liệu mẫu sang `DatabaseInitializer`, chạy idempotent khi ứng dụng khởi động.
- Thay bộ test JavaScript bằng xUnit cho xử lý chuỗi, slug và Data Annotations.
- Chuyển Dockerfile sang multi-stage build .NET 8 và cập nhật Docker Compose.

## Hoàn thiện sau chuyển đổi

- Bổ sung cache trang chủ Redis với TTL 5 phút, lịch sử tìm kiếm TTL 7 ngày và leaderboard.
- Bổ sung index MongoDB phục vụ định danh, lọc, sắp xếp, tìm kiếm và kiểm duyệt review.
- Chỉ cho phép thay đổi trạng thái review quản trị bằng POST có antiforgery token.
- Lưu khóa ASP.NET Core Data Protection trong volume Docker.
- Giới hạn request body 1 MB, dùng BCrypt cost 12 và phân quyền server-side.
- Nâng các phụ thuộc gián tiếp có cảnh báo bảo mật lên phiên bản an toàn tương thích.
- Cập nhật README, SRS, SDS, kiểm thử, báo cáo Word và PowerPoint theo mã nguồn C#.

## Kết quả xác minh

- `dotnet build -c Release`: 0 lỗi, 0 cảnh báo.
- `dotnet test`: 15/15 test đạt.
- `dotnet list package --vulnerable --include-transitive`: không còn gói có cảnh báo bảo mật từ các nguồn NuGet hiện tại.
- Docker Compose: app, MongoDB, Redis, Cassandra và Neo4j hoạt động.
- Smoke test: trang chủ, kho phim, chi tiết phim, đăng nhập, đăng ký và health check trả HTTP 200.
- Responsive: không tràn ngang tại các mốc CSS 360, 768 và 1280 px.

## Tệp Node.js đã loại bỏ

Các thư mục `src`, `node_modules`, các test JavaScript, `package.json`, lockfile và script seed JavaScript không còn cần thiết sau khi chuyển đổi. File `database/mongodb/queries.mongosh.js` được giữ lại vì đây là script truy vấn MongoDB dùng để demo, không phải mã nguồn ứng dụng Node.js.
