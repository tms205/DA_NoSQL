// ============================================================================
// VIETFILM NoSQL - TỔNG HỢP TOÀN BỘ TRUY VẤN NEO4J (NEO4J BROWSER / CYPHER-SHELL)
// Kết nối: http://localhost:7474 | Bolt: bolt://localhost:7687
// User: neo4j | Password: change-me-neo4j (hoặc theo .env)
// ============================================================================

// ----------------------------------------------------------------------------
// PHẦN 1: HEALTH CHECK, UNIQUE CONSTRAINTS & TỔNG QUAN ĐỒ THỊ
// ----------------------------------------------------------------------------

// 1.1. Ping kiểm tra kết nối (GraphService.PingAsync)
RETURN 1 AS ok;

// 1.2. Khai báo 4 Unique Constraints cho 4 loại Node (DatabaseInitializer.StartAsync)
CREATE CONSTRAINT movie_id IF NOT EXISTS FOR (m:Movie) REQUIRE m.id IS UNIQUE;
CREATE CONSTRAINT user_id IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE;
CREATE CONSTRAINT genre_name IF NOT EXISTS FOR (g:Genre) REQUIRE g.name IS UNIQUE;
CREATE CONSTRAINT person_name IF NOT EXISTS FOR (p:Person) REQUIRE p.name IS UNIQUE;

// 1.3. Xem danh sách constraints & thống kê số lượng Node / Relationship theo nhãn
SHOW CONSTRAINTS;
MATCH (n) RETURN labels(n) AS nodeLabels, count(*) AS total ORDER BY total DESC;
MATCH ()-[r]->() RETURN type(r) AS relType, count(*) AS total ORDER BY total DESC;

// ----------------------------------------------------------------------------
// PHẦN 2: TẠO NODE, TẠO 6 LOẠI RELATIONSHIP & ĐỒNG BỘ IDEMPOTENT (MERGE / FOREACH)
// ----------------------------------------------------------------------------

// 2.1. Tạo Node & 6 loại Relationship mẫu (Movie, Genre, Person, User)
MERGE (m:Movie {id: 'demo-graph-movie'})
SET m.title = 'Phim Demo Đồ Thị', m.year = 2026, m.slug = 'phim-demo-do-thi'
WITH m
FOREACH (gName IN ['Tâm lý', 'Gia đình'] |
  MERGE (g:Genre {name: gName})
  MERGE (m)-[:IN_GENRE]->(g)
)
FOREACH (dName IN ['Trấn Thành', 'Vũ Ngọc Đãng'] |
  MERGE (d:Person {name: dName})
  MERGE (d)-[:DIRECTED]->(m)
)
FOREACH (aName IN ['Tuấn Trần', 'Phương Anh Đào'] |
  MERGE (a:Person {name: aName})
  MERGE (a)-[:ACTED_IN]->(m)
)
WITH m
MERGE (u:User {id: 'demo-graph-user'})
MERGE (u)-[r1:LIKES]->(m) SET r1.updatedAt = datetime()
MERGE (u)-[r2:RATED]->(m) SET r2.rating = 5, r2.updatedAt = datetime()
MERGE (u)-[r3:VIEWED]->(m) SET r3.updatedAt = datetime()
RETURN m.title AS createdMovie;

// 2.2. Xóa cạnh riêng lẻ (RemoveLikeAsync / RemoveRatingAsync) & Xóa toàn vẹn Node (DETACH DELETE)
MATCH (:User {id: 'demo-graph-user'})-[r:LIKES]->(:Movie {id: 'demo-graph-movie'}) DELETE r;
MATCH (:User {id: 'demo-graph-user'})-[r:RATED]->(:Movie {id: 'demo-graph-movie'}) DELETE r;
MATCH (m:Movie {id: 'demo-graph-movie'}) DETACH DELETE m;
MATCH (u:User {id: 'demo-graph-user'}) DETACH DELETE u;

// ----------------------------------------------------------------------------
// PHẦN 3: TRUY VẤN ĐỒ THỊ CƠ BẢN (KHÁM PHÁ THỂ LOẠI, ĐẠO DIỄN, DIỄN VIÊN)
// ----------------------------------------------------------------------------

// 3.1. Trực quan hóa mạng lưới phim - thể loại - đạo diễn - diễn viên (chạy đẹp trên Neo4j Browser)
MATCH (m:Movie)-[r:IN_GENRE|DIRECTED|ACTED_IN]-(n)
RETURN m, r, n
LIMIT 80;

// 3.2. Tìm tất cả phim có sự tham gia của 1 nghệ sĩ (đồng thời cả Đạo diễn & Diễn viên)
MATCH (p:Person {name: 'Trấn Thành'})-[r:DIRECTED|ACTED_IN]->(m:Movie)
RETURN p.name AS ngheSi, type(r) AS vaiTro, m.title AS phim, m.year AS nam
ORDER BY m.year DESC;

// 3.3. Tìm các phim cùng thể loại với "Mắt Biếc"
MATCH (m:Movie {slug: 'mat-biec'})-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(similar:Movie)
WHERE similar.id <> m.id
RETURN similar.title AS phimTuongTu, collect(DISTINCT g.name) AS theLoaiChung
ORDER BY size(theLoaiChung) DESC, similar.title ASC
LIMIT 10;

// 3.4. Đếm số lượng phim theo từng thể loại trên đồ thị
MATCH (g:Genre)<-[:IN_GENRE]-(m:Movie)
RETURN g.name AS theLoai, count(DISTINCT m) AS soPhim
ORDER BY soPhim DESC, theLoai ASC;

// ----------------------------------------------------------------------------
// PHẦN 4: TRUY VẤN ĐỒ THỊ NÂNG CAO (ĐANG CHẠY TRỰC TIẾP TRONG ỨNG DỤNG)
// ----------------------------------------------------------------------------

// 4.1. [APP - 2-HOP EXPLAINABLE] Gợi ý phim liên quan trên trang Chi tiết phim (GraphService.GetRelatedMoviesViaGraphAsync)
// Ưu tiên giải thích: Cùng đạo diễn > Cùng diễn viên > Liên quan nhân sự > Cùng thể loại
MATCH (m:Movie {slug: 'mai'})
MATCH (m)-[r1:IN_GENRE|DIRECTED|ACTED_IN]-(common)-[r2:IN_GENRE|DIRECTED|ACTED_IN]-(rec:Movie)
WHERE rec.id <> m.id
WITH rec,
     collect(DISTINCT CASE
       WHEN type(r1) = 'DIRECTED' AND type(r2) = 'DIRECTED' THEN '1|Cùng đạo diễn ' + common.name
       WHEN type(r1) = 'ACTED_IN' AND type(r2) = 'ACTED_IN' THEN '2|Cùng diễn viên ' + common.name
       WHEN type(r1) = 'DIRECTED' OR type(r2) = 'DIRECTED' THEN '3|Liên quan đạo diễn ' + common.name
       WHEN type(r1) = 'ACTED_IN' OR type(r2) = 'ACTED_IN' THEN '4|Liên quan diễn viên ' + common.name
       ELSE '5|Cùng thể loại ' + common.name END) AS taggedReasons,
     count(DISTINCT common) AS score
UNWIND taggedReasons AS tr
WITH rec, score, tr ORDER BY tr ASC
WITH rec, score, collect(tr)[0] AS bestReason
RETURN rec.id AS id, rec.title AS title, substring(bestReason, 2) AS primaryReason, score
ORDER BY score DESC, rec.title ASC
LIMIT 4;

// 4.2. [APP - 3-HOP CONTENT + 4-HOP COLLABORATIVE] Gợi ý cá nhân hóa trang chủ (GraphService.RecommendAsync)
// Lấy 1 user bất kỳ đang có tương tác trên đồ thị để minh họa tự chạy được ngay
MATCH (u:User)
WITH u LIMIT 1
MATCH (u)-[pref:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
WHERE (type(pref) <> 'RATED' OR pref.rating IS NULL OR pref.rating >= 3)
  AND NOT (u)-[:LIKES|RATED]->(candidate)
OPTIONAL MATCH (candidate)<-[r:RATED]-()
OPTIONAL MATCH (u)-[:LIKES]->(:Movie)<-[:LIKES]-(peer:User)-[:LIKES]->(candidate)
WHERE peer.id <> u.id
RETURN u.id AS userId,
       candidate.title AS goiY,
       count(DISTINCT seen) AS phimCungGu,
       count(DISTINCT peer) AS banCungThich,
       count(DISTINCT r) AS luotDanhGia,
       count(DISTINCT seen) * 3 + count(DISTINCT peer) * 4 + count(DISTINCT r) AS score
ORDER BY score DESC
LIMIT 6;

// 4.3. [APP - SHORTEST PATH] Tìm đường kết nối ngắn nhất giữa 2 nghệ sĩ điện ảnh Việt (GraphService.FindShortestPathAsync -> /kham-pha-do-thi)
MATCH (a:Person {name: 'Phương Anh Đào'}), (b:Person {name: 'Lê Giang'}),
      p = shortestPath((a)-[:ACTED_IN|DIRECTED*..10]-(b))
RETURN [n IN nodes(p) | coalesce(n.title, n.name)] AS duongKetNoi,
       [r IN relationships(p) | type(r)] AS quanHe,
       length(p) AS soCanh;

// 4.4. [APP - DEGREE CENTRALITY] Top 10 Nghệ sĩ có độ kết nối cao nhất trong mạng lưới điện ảnh (GraphService.GetTopInfluencersAsync)
MATCH (p:Person)-[r:ACTED_IN|DIRECTED]->(m:Movie)
RETURN p.name AS ngheSi,
       count(DISTINCT m) AS tongPhim,
       count(DISTINCT CASE WHEN type(r) = 'DIRECTED' THEN m END) AS soPhimDaoDien,
       count(DISTINCT CASE WHEN type(r) = 'ACTED_IN' THEN m END) AS soPhimDienVien
ORDER BY tongPhim DESC, soPhimDaoDien DESC, ngheSi ASC
LIMIT 10;

// 4.5. [NÂNG CAO] Cặp nghệ sĩ hợp tác chung nhiều phim nhất (Co-Collaboration Analysis)
MATCH (p1:Person)-[:ACTED_IN|DIRECTED]->(m:Movie)<-[:ACTED_IN|DIRECTED]-(p2:Person)
WHERE p1.name < p2.name
RETURN p1.name AS ngheSi1, p2.name AS ngheSi2, count(DISTINCT m) AS soPhimChung, collect(DISTINCT m.title) AS danhSachPhim
ORDER BY soPhimChung DESC, ngheSi1 ASC
LIMIT 10;

// 4.6. [NÂNG CAO] Cộng đồng người dùng có sở thích tương tự (Peer Collaborative Filtering 4-hop)
MATCH (u:User)-[:LIKES]->(m:Movie)<-[:LIKES]-(other:User)-[:LIKES]->(rec:Movie)
WHERE other.id <> u.id AND NOT (u)-[:LIKES]->(rec)
RETURN u.id AS userId, rec.title AS goiY, count(DISTINCT other) AS peerScore
ORDER BY peerScore DESC
LIMIT 10;

// ----------------------------------------------------------------------------
// PHẦN 5: PHÂN TÍCH HIỆU NĂNG TRUY VẤN (PROFILE / EXPLAIN)
// ----------------------------------------------------------------------------
// Chạy lệnh sau trong Neo4j Browser để chụp kế hoạch thực thi (DB Hits & NodeUniqueIndexSeek):
// PROFILE MATCH (m:Movie {slug: 'mai'})-[:IN_GENRE|DIRECTED|ACTED_IN]-(c)-[:IN_GENRE|DIRECTED|ACTED_IN]-(rec:Movie)
// WHERE rec.id <> m.id
// RETURN rec.title, count(DISTINCT c) AS score ORDER BY score DESC LIMIT 4;
