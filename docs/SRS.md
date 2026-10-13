# Đặc tả yêu cầu phần mềm VietFilm NoSQL

## 1 Mục đích và phạm vi

VietFilm NoSQL là nền tảng tập trung thông tin phim truyện Việt Nam, cho phép khán giả tra cứu, lưu phim yêu thích, đánh giá và nhận gợi ý. Hệ thống cung cấp phân hệ quản trị để kiểm soát dữ liệu phim, thành viên và nội dung cộng đồng. Phiên bản này thay toàn bộ SQL Server bằng bốn mô hình NoSQL có vai trò độc lập.

## 2 Tác nhân

- Khách chưa đăng nhập: duyệt, tìm kiếm, lọc và xem chi tiết phim.
- Thành viên: có toàn bộ quyền của khách, đồng thời quản lý hồ sơ, yêu thích và đánh giá.
- Quản trị viên: quản lý phim, trạng thái người dùng, kiểm duyệt đánh giá và xem thống kê.
- Quản trị hệ thống: cài đặt, sao lưu, phục hồi và theo dõi bốn dịch vụ dữ liệu.

## 3 Yêu cầu chức năng

| Mã | Chức năng | Tác nhân | Tiêu chí chấp nhận |
|---|---|---|---|
| FR01 | Đăng ký | Khách | Kiểm tra tên, email duy nhất; mật khẩu băm BCrypt; tự tạo phiên đăng nhập |
| FR02 | Đăng nhập đăng xuất | Thành viên Admin | Kiểm tra trạng thái tài khoản; tái tạo session; điều hướng đúng vai trò |
| FR03 | Tra cứu phim | Tất cả | Tìm toàn văn theo phim, đạo diễn, diễn viên; lọc thể loại, năm, loại; phân trang |
| FR04 | Xem chi tiết | Tất cả | Hiển thị poster, tóm tắt, trailer, đoàn phim, điểm và bình luận đã duyệt |
| FR05 | Yêu thích | Thành viên | Thêm hoặc bỏ phim; không trùng; cập nhật quan hệ LIKES trong Neo4j |
| FR06 | Đánh giá | Thành viên | Mỗi người một đánh giá mỗi phim; lần sau cập nhật; trạng thái chờ duyệt |
| FR07 | Hồ sơ | Thành viên | Cập nhật họ tên và avatar; xem danh sách yêu thích |
| FR08 | Gợi ý phim | Thành viên | Neo4j tìm phim chung thể loại với các phim đã xem, thích hoặc đánh giá |
| FR09 | CRUD phim | Admin | Thêm, xem, sửa, xóa và công bố phim; đồng bộ graph; xóa đánh giá liên quan |
| FR10 | Kiểm duyệt | Admin | Duyệt hoặc ẩn; tính lại điểm trung bình từ các đánh giá đã duyệt |
| FR11 | Quản lý người dùng | Admin | Xem danh sách; khóa và mở khóa; tài khoản bị khóa không đăng nhập được |
| FR12 | Thống kê | Admin | Tổng phim, thành viên, đánh giá, chờ duyệt; phân bố thể loại; top lượt xem |
| FR13 | Nhật ký | Hệ thống | Ghi đăng ký, đăng nhập, xem phim, đánh giá và CRUD theo người/ngày/tháng |
| FR14 | Backup restore | Quản trị hệ thống | Sao lưu MongoDB, Redis; snapshot Cassandra; tái đồng bộ Neo4j từ MongoDB |

## 4 Quy tắc nghiệp vụ

1. Một email và tên đăng nhập chỉ thuộc một tài khoản.
2. Mật khẩu có tối thiểu 8 ký tự và chỉ lưu dạng BCrypt hash.
3. Một thành viên chỉ có một đánh giá trên mỗi phim; gửi lại là cập nhật và chuyển về chờ duyệt.
4. Chỉ đánh giá `approved` được hiển thị và đưa vào điểm trung bình.
5. Chỉ phim `published=true` xuất hiện ở phía người dùng.
6. Mọi đường quản trị phải kiểm tra role ở máy chủ, không chỉ ẩn nút trên giao diện.
7. Dữ liệu log Cassandra được ghi theo mô hình query-first; không truy vấn bằng `ALLOW FILTERING`.

## 5 Yêu cầu phi chức năng

- Hiệu năng: danh sách tối đa 24 phim/trang; cache ngắn hạn và leaderboard đặt ở Redis; chỉ mục text và các trường lọc ở MongoDB.
- Bảo mật: antiforgery token cho thao tác ghi, cookie HttpOnly và SameSite, BCrypt cost 12, Data Protection, HSTS ở production, giới hạn request 1 MB, whitelist quan hệ Cypher và làm sạch dữ liệu text.
- Khả dụng: giao diện responsive từ 360 px; thông báo rõ cho trạng thái rỗng/lỗi; health endpoint.
- Dễ bảo trì: tách route, model, service, view; biến môi trường; Docker Compose; seed idempotent.
- Khả năng mở rộng: mỗi kho dữ liệu scale theo tải riêng; log thời gian không làm phình document nghiệp vụ.

## 6 Dữ liệu khác loại

Hệ thống xử lý tối thiểu bốn nhóm dữ liệu: document nghiệp vụ, key-value có TTL, wide-column/time-series và graph quan hệ. Ngoài ra có văn bản tìm kiếm toàn văn, ảnh URL, điểm số số học và dữ liệu phiên.
