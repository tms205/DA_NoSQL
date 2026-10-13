CREATE CONSTRAINT movie_id IF NOT EXISTS FOR (m:Movie) REQUIRE m.id IS UNIQUE;
CREATE CONSTRAINT user_id IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE;
CREATE CONSTRAINT genre_name IF NOT EXISTS FOR (g:Genre) REQUIRE g.name IS UNIQUE;
CREATE CONSTRAINT person_name IF NOT EXISTS FOR (p:Person) REQUIRE p.name IS UNIQUE;

// Cơ bản: phim cùng thể loại.
MATCH (m:Movie {id:$movieId})-[:IN_GENRE]->(g)<-[:IN_GENRE]-(similar:Movie)
RETURN similar.title, collect(g.name) AS commonGenres ORDER BY size(commonGenres) DESC LIMIT 10;

// Nâng cao: gợi ý dựa trên sở thích nhiều cấp.
MATCH (u:User {id:$userId})-[:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
WHERE NOT (u)-[:LIKES|RATED]->(candidate)
RETURN candidate.id, candidate.title, count(DISTINCT seen) AS relevance ORDER BY relevance DESC LIMIT 10;

// Nâng cao: cộng đồng người dùng có sở thích tương tự.
MATCH (u:User {id:$userId})-[:LIKES]->(m:Movie)<-[:LIKES]-(other:User)-[:LIKES]->(recommendation:Movie)
WHERE NOT (u)-[:LIKES]->(recommendation)
RETURN recommendation.title, count(DISTINCT other) AS peerScore ORDER BY peerScore DESC LIMIT 10;
