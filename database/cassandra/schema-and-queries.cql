CREATE KEYSPACE IF NOT EXISTS vietfilm WITH replication = {'class':'SimpleStrategy','replication_factor':1};
USE vietfilm;
CREATE TABLE IF NOT EXISTS activity_by_user (user_id text,event_date date,event_time timestamp,event_id timeuuid,action text,movie_id text,metadata text,PRIMARY KEY ((user_id,event_date),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC);
CREATE TABLE IF NOT EXISTS activity_by_month (month text,action text,event_time timestamp,event_id timeuuid,user_id text,movie_id text,metadata text,PRIMARY KEY ((month,action),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC);
CREATE TABLE IF NOT EXISTS views_by_movie (movie_id text,view_date date,viewed_at timestamp,event_id timeuuid,user_id text,PRIMARY KEY ((movie_id,view_date),viewed_at,event_id)) WITH CLUSTERING ORDER BY (viewed_at DESC);

-- Truy vấn theo đúng partition key và khoảng clustering key.
SELECT * FROM activity_by_user WHERE user_id='demo-user-id' AND event_date='2026-09-22' LIMIT 50;
SELECT * FROM activity_by_month WHERE month='2026-09' AND action='VIEW_MOVIE' LIMIT 100;
SELECT * FROM views_by_movie WHERE movie_id='movie-id' AND view_date='2026-09-22' LIMIT 100;
