CREATE CONSTRAINT movie_id IF NOT EXISTS FOR (m:Movie) REQUIRE m.id IS UNIQUE;
CREATE CONSTRAINT user_id IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE;
CREATE CONSTRAINT genre_name IF NOT EXISTS FOR (g:Genre) REQUIRE g.name IS UNIQUE;
CREATE CONSTRAINT person_name IF NOT EXISTS FOR (p:Person) REQUIRE p.name IS UNIQUE;

// Tạo Node & Relationship mẫu (4 loại Node, 6 loại Relationship)
MERGE (m:Movie {id: 'demo-movie-1'}) SET m.title = 'Mắt Biếc', m.year = 2019, m.slug = 'mat-biec';
MERGE (g:Genre {name: 'Tình cảm'});
MERGE (d:Person {name: 'Victor Vũ'});
MERGE (a:Person {name: 'Trần Nghĩa'});
MERGE (u:User {id: 'demo-user-1'});
MERGE (m)-[:IN_GENRE]->(g);
MERGE (d)-[:DIRECTED]->(m);
MERGE (a)-[:ACTED_IN]->(m);
MERGE (u)-[r1:LIKES]->(m) SET r1.updatedAt = datetime();
MERGE (u)-[r2:RATED]->(m) SET r2.rating = 5, r2.updatedAt = datetime();
MERGE (u)-[r3:VIEWED]->(m) SET r3.updatedAt = datetime();

// Cơ bản: phim cùng thể loại.
MATCH (m:Movie {id:$movieId})-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(similar:Movie)
WHERE similar.id <> $movieId
RETURN similar.title, collect(g.name) AS commonGenres ORDER BY size(commonGenres) DESC LIMIT 10;

// Nâng cao 1: phim liên quan theo Đạo diễn, Diễn viên hoặc Thể loại (đúng logic GraphService.GetRelatedMoviesViaGraphAsync).
MATCH (m:Movie {id:$movieId})-[r1:IN_GENRE|DIRECTED|ACTED_IN]-(common)-[r2:IN_GENRE|DIRECTED|ACTED_IN]-(rec:Movie)
WHERE rec.id <> $movieId
RETURN rec.id, rec.title, count(DISTINCT common) AS score ORDER BY score DESC, rec.title ASC LIMIT 4;

// Nâng cao 2: gợi ý cá nhân kết hợp thể loại + đánh giá tích cực + cộng đồng 4-hop.
MATCH (u:User {id:$userId})-[pref:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
WHERE (type(pref) <> 'RATED' OR pref.rating IS NULL OR pref.rating >= 3)
  AND NOT (u)-[:LIKES|RATED]->(candidate)
OPTIONAL MATCH (candidate)<-[r:RATED]-()
OPTIONAL MATCH (u)-[:LIKES]->(:Movie)<-[:LIKES]-(peer:User)-[:LIKES]->(candidate)
WHERE peer.id <> $userId
RETURN candidate.id, candidate.title,
       count(DISTINCT seen) * 3 + count(DISTINCT peer) * 4 + count(DISTINCT r) AS score
ORDER BY score DESC LIMIT 10;

// Nâng cao 3: cộng đồng người dùng có sở thích tương tự.
MATCH (u:User {id:$userId})-[:LIKES]->(m:Movie)<-[:LIKES]-(other:User)-[:LIKES]->(recommendation:Movie)
WHERE other.id <> $userId AND NOT (u)-[:LIKES]->(recommendation)
RETURN recommendation.title, count(DISTINCT other) AS peerScore ORDER BY peerScore DESC LIMIT 10;
