# Kế hoạch và kết quả kiểm thử VietFilm NoSQL

## 1 Kiểm thử tự động

Chạy `dotnet test` (hoặc `docker compose exec app dotnet test tests/VietFilm.Tests.csproj`). Bộ test xUnit hiện kiểm tra làm sạch đầu vào, bóc tách danh sách, tạo slug tiếng Việt, xác thực hợp lệ/không hợp lệ cho Đăng ký, Đăng nhập và Thêm phim mới. Test không phụ thuộc dữ liệu bên ngoài nên lặp lại ổn định.

## 2 Kịch bản kiểm thử tích hợp

| ID | Kịch bản | Dữ liệu hoặc thao tác | Kết quả mong đợi |
|---|---|---|---|
| AUTH01 | Đăng nhập admin đúng | admin@vietfilm.vn / Admin@123 | Tạo cookie xác thực được bảo vệ, chuyển `/admin` |
| AUTH02 | Sai mật khẩu | mật khẩu bất kỳ | HTTP 401, không tạo session đăng nhập |
| AUTH03 | User vào admin | đăng nhập demo rồi mở `/admin` | HTTP 403 |
| MOV01 | Tìm toàn văn | `Victor Vũ` | Trả phim có đạo diễn tương ứng |
| MOV02 | Lọc kết hợp | thể loại Tình cảm, năm 2019 | Chỉ phim thỏa cả hai điều kiện |
| FAV01 | Thêm yêu thích | demo bấm Yêu thích | MongoDB có id; Neo4j có `LIKES`; nút đổi trạng thái |
| REV01 | Gửi đánh giá mới | 5 sao, nội dung hợp lệ | Review `pending`, chưa hiển thị công khai |
| REV02 | Gửi lại cùng phim | sửa thành 4 sao | Cập nhật document cũ, không tạo bản ghi trùng |
| MOD01 | Duyệt đánh giá | Admin bấm Duyệt | Review công khai; điểm phim được tính lại |
| MOD02 | Ẩn đánh giá | Admin bấm Ẩn | Review biến khỏi trang phim; điểm tính lại |
| ADM01 | Thêm phim | nhập đủ trường bắt buộc | MongoDB tạo movie; Neo4j tạo Movie/Genre/Person và quan hệ |
| ADM02 | Xóa phim | xác nhận xóa | Xóa movie, review, node graph và cache; giữ audit log |
| LOG01 | Xem phim | mở trang chi tiết | Cassandra có activity và view; Redis leaderboard tăng |
| USER01 | Khóa tài khoản | Admin bấm Khóa | User không thể đăng nhập đến khi mở khóa |
| OPS01 | Health check | GET `/health` | HTTP 200 và JSON `status=ok` |

## 3 Kiểm tra trực tiếp từng CSDL

- MongoDB: chạy file `database/mongodb/queries.mongosh.js` và xác minh truy vấn text cùng aggregation.
- Redis: dùng `redis-cli`, kiểm tra `TTL`, list và sorted set theo file mẫu.
- Cassandra: chạy các SELECT có đầy đủ partition key trong `cqlsh`.
- Neo4j: chạy truy vấn gợi ý trong Neo4j Browser và xem graph node/relationship.

## 4 Tiêu chí hoàn thành

Mọi test tự động phải pass; dự án C# build không có lỗi; bốn dịch vụ đạt health; tất cả kịch bản quyền hạn, CRUD và kiểm duyệt đạt; dữ liệu được ghi đúng kho; giao diện không tràn ở 360, 768 và 1280 px.
