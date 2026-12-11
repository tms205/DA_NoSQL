-- ============================================================================
-- VIETFILM NoSQL - TỔNG HỢP TOÀN BỘ DDL & TRUY VẤN APACHE CASSANDRA (CQL)
-- Kết nối: 127.0.0.1:9042 | Keyspace: vietfilm | User/Pass: cassandra/cassandra
-- Cách chạy trên Docker:
--   docker compose exec -T cassandra cqlsh < database/cassandra/schema-and-queries.cql
-- ============================================================================

-- ----------------------------------------------------------------------------
-- PHẦN 1: HEALTH PING, KEYSPACE & 3 BẢNG TIME-SERIES (CÓ TTL 90 NGÀY)
-- ----------------------------------------------------------------------------

-- 1.1. Ping kiểm tra node cục bộ & cluster metadata (CassandraContext.PingAsync)
SELECT cluster_name, data_center, release_version, now() FROM system.local;

-- 1.2. Khởi tạo Keyspace với SimpleStrategy (RF=1 cho môi trường single-node)
CREATE KEYSPACE IF NOT EXISTS vietfilm
WITH replication = {'class': 'SimpleStrategy', 'replication_factor': 1};

USE vietfilm;

-- 1.3. Bảng 1: Lịch sử hoạt động theo người dùng & ngày (truy vấn trang /tai-khoan)
-- Composite Partition Key: (user_id, event_date) -> giới hạn kích thước partition theo ngày
-- Clustering Key: (event_time DESC, event_id) -> sự kiện mới nhất đọc tuần tự ở đầu
CREATE TABLE IF NOT EXISTS activity_by_user (
  user_id text,
  event_date date,
  event_time timestamp,
  event_id timeuuid,
  action text,
  movie_id text,
  metadata text,
  PRIMARY KEY ((user_id, event_date), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC)
  AND default_time_to_live = 7776000;

-- 1.4. Bảng 2: Nhật ký hệ thống theo tháng & loại hành động (truy vấn trang /admin/he-thong)
CREATE TABLE IF NOT EXISTS activity_by_month (
  month text,
  action text,
  event_time timestamp,
  event_id timeuuid,
  user_id text,
  movie_id text,
  metadata text,
  PRIMARY KEY ((month, action), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC)
  AND default_time_to_live = 7776000;

-- 1.5. Bảng 3: Lượt xem chi tiết theo từng phim & ngày (thống kê 7 ngày ở /phim/{slug})
CREATE TABLE IF NOT EXISTS views_by_movie (
  movie_id text,
  view_date date,
  viewed_at timestamp,
  event_id timeuuid,
  user_id text,
  PRIMARY KEY ((movie_id, view_date), viewed_at, event_id)
) WITH CLUSTERING ORDER BY (viewed_at DESC)
  AND default_time_to_live = 7776000;

-- Bảo đảm bảng đã tồn tại trước đó cũng được cập nhật TTL 90 ngày
ALTER TABLE activity_by_user WITH default_time_to_live = 7776000;
ALTER TABLE activity_by_month WITH default_time_to_live = 7776000;
ALTER TABLE views_by_movie WITH default_time_to_live = 7776000;

-- Xem định nghĩa schema trong keyspace
DESCRIBE KEYSPACE vietfilm;

-- ----------------------------------------------------------------------------
-- PHẦN 2: GHI DỮ LIỆU VỚI LOGGED BATCH & CONSISTENCY LEVEL (ActivityService)
-- ----------------------------------------------------------------------------

-- 2.1. Cấu hình Consistency Level tường minh (khớp LocalOne trong ActivityService.cs)
CONSISTENCY LOCAL_ONE;

-- 2.2. LOGGED BATCH nguyên tử giữ đồng bộ 2 bảng phi chuẩn hóa activity_by_user & activity_by_month
BEGIN BATCH
  INSERT INTO activity_by_user (user_id, event_date, event_time, event_id, action, movie_id, metadata)
  VALUES ('demo-cql-user', '2026-12-11', toTimestamp(now()), now(), 'VIEW_MOVIE', 'demo-cql-movie', '{"source":"cql-script"}');
  INSERT INTO activity_by_month (month, action, event_time, event_id, user_id, movie_id, metadata)
  VALUES ('2026-12', 'VIEW_MOVIE', toTimestamp(now()), now(), 'demo-cql-user', 'demo-cql-movie', '{"source":"cql-script"}');
APPLY BATCH;

-- 2.3. Ghi sự kiện xem phim vào bảng views_by_movie (ActivityService.LogMovieViewAsync)
INSERT INTO views_by_movie (movie_id, view_date, viewed_at, event_id, user_id)
VALUES ('demo-cql-movie', '2026-12-11', toTimestamp(now()), now(), 'demo-cql-user');

-- 2.4. Ghi thêm một sự kiện LOGIN để minh họa phân bố theo action
BEGIN BATCH
  INSERT INTO activity_by_user (user_id, event_date, event_time, event_id, action, movie_id, metadata)
  VALUES ('demo-cql-user', '2026-12-11', toTimestamp(now()), now(), 'LOGIN', '', '{"source":"cql-script"}');
  INSERT INTO activity_by_month (month, action, event_time, event_id, user_id, movie_id, metadata)
  VALUES ('2026-12', 'LOGIN', toTimestamp(now()), now(), 'demo-cql-user', '', '{"source":"cql-script"}');
APPLY BATCH;

-- ----------------------------------------------------------------------------
-- PHẦN 3: TRUY VẤN ĐÚNG COMPOSITE PARTITION KEY (KHÔNG DÙNG ALLOW FILTERING)
-- ----------------------------------------------------------------------------

-- 3.1. Đọc lịch sử hoạt động của 1 user trong 1 ngày UTC (AccountController.Index -> GetUserActivitiesAsync)
SELECT event_time, action, movie_id, metadata, TTL(metadata) AS remaining_ttl_sec
FROM activity_by_user
WHERE user_id = 'demo-cql-user' AND event_date = '2026-12-11'
LIMIT 20;

-- 3.2. Đọc nhật ký theo tháng & loại hành động cụ thể (AdminController.SystemHealth -> GetRecentActivitiesAsync)
SELECT event_time, action, user_id, movie_id, metadata
FROM activity_by_month
WHERE month = '2026-12' AND action = 'VIEW_MOVIE'
LIMIT 25;

-- 3.3. Truy vấn lát cắt thời gian trên Clustering Key (Range Slice)
SELECT event_time, user_id, movie_id
FROM activity_by_month
WHERE month = '2026-12'
  AND action = 'VIEW_MOVIE'
  AND event_time >= '2026-12-01 00:00:00+0000'
  AND event_time <= '2026-12-31 23:59:59+0000'
LIMIT 50;

-- 3.4. Đọc chi tiết lượt xem của 1 phim trong ngày (views_by_movie)
SELECT viewed_at, user_id, WRITETIME(user_id) AS write_micros
FROM views_by_movie
WHERE movie_id = 'demo-cql-movie' AND view_date = '2026-12-11'
LIMIT 50;

-- ----------------------------------------------------------------------------
-- PHẦN 4: TRUY VẤN THỐNG KÊ / PHÂN TÍCH TRONG PHẠM VI 1 PARTITION
-- ----------------------------------------------------------------------------

-- 4.1. Đếm lượt xem của 1 phim trong 1 ngày (MovieService.DetailAsync -> GetMovieViewsByDaysAsync)
SELECT count(*) AS daily_views
FROM views_by_movie
WHERE movie_id = 'demo-cql-movie' AND view_date = '2026-12-11';

-- 4.2. Đếm số lượng sự kiện theo từng hành động trong tháng (AdminController.SystemHealth -> GetMonthlyActionBreakdownAsync)
SELECT count(*) AS total_views_in_month
FROM activity_by_month
WHERE month = '2026-12' AND action = 'VIEW_MOVIE';

SELECT count(*) AS total_logins_in_month
FROM activity_by_month
WHERE month = '2026-12' AND action = 'LOGIN';

-- ----------------------------------------------------------------------------
-- PHẦN 5: DỌN DỮ LIỆU DEMO & LỆNH TRACING / BACKUP THAM KHẢO
-- ----------------------------------------------------------------------------

DELETE FROM activity_by_user WHERE user_id = 'demo-cql-user' AND event_date = '2026-12-11';
DELETE FROM views_by_movie WHERE movie_id = 'demo-cql-movie' AND view_date = '2026-12-11';

-- Ghi chú thao tác trên cqlsh tương tác (khi demo trực tiếp):
--   TRACING ON;
--   SELECT * FROM vietfilm.activity_by_month WHERE month = '2026-12' AND action = 'VIEW_MOVIE' LIMIT 10;
--   TRACING OFF;
--   COPY vietfilm.activity_by_user TO '/tmp/activity_by_user.csv' WITH HEADER = TRUE;
--   COPY vietfilm.activity_by_user FROM '/tmp/activity_by_user.csv' WITH HEADER = TRUE;
