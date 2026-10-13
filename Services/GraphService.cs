using Neo4j.Driver;
using VietFilm.Models;

namespace VietFilm.Services;

public sealed class GraphService(IDriver driver, ILogger<GraphService> logger)
{
    private async Task ExecuteAsync(string query, object parameters)
    {
        await using var session = driver.AsyncSession();
        await session.ExecuteWriteAsync(async tx => { await tx.RunAsync(query, parameters); return 0; });
    }

    public Task SyncMovieAsync(Movie movie) => ExecuteAsync("""
        MERGE (m:Movie {id:$id}) SET m.title=$title,m.year=$year,m.slug=$slug
        WITH m OPTIONAL MATCH (m)-[gr:IN_GENRE]->(:Genre) DELETE gr
        WITH DISTINCT m OPTIONAL MATCH (:Person)-[pr:DIRECTED|ACTED_IN]->(m) DELETE pr
        WITH DISTINCT m
        FOREACH (genre IN $genres | MERGE (g:Genre {name:genre}) MERGE (m)-[:IN_GENRE]->(g))
        FOREACH (director IN CASE WHEN $director='' THEN [] ELSE [$director] END | MERGE (d:Person {name:director}) MERGE (d)-[:DIRECTED]->(m))
        FOREACH (actor IN $cast | MERGE (a:Person {name:actor}) MERGE (a)-[:ACTED_IN]->(m))
        """, new { id = movie.Id, title = movie.Title, year = movie.ReleaseYear, slug = movie.Slug, genres = movie.Genres, director = movie.Director, cast = movie.Cast.Select(x => x.Name).ToArray() });

    public Task RecordPreferenceAsync(string userId, string movieId, string relationship)
    {
        var rel = relationship is "LIKES" or "RATED" or "VIEWED" ? relationship : "VIEWED";
        return ExecuteAsync($"MERGE (u:User {{id:$userId}}) MERGE (m:Movie {{id:$movieId}}) MERGE (u)-[r:{rel}]->(m) SET r.updatedAt=datetime()", new { userId, movieId });
    }

    public Task RemoveLikeAsync(string userId, string movieId) => ExecuteAsync("MATCH (:User {id:$userId})-[r:LIKES]->(:Movie {id:$movieId}) DELETE r", new { userId, movieId });
    public Task DeleteMovieAsync(string movieId) => ExecuteAsync("MATCH (m:Movie {id:$movieId}) DETACH DELETE m", new { movieId });

    public async Task<List<string>> RecommendAsync(string userId, int limit = 6)
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("""
                    MATCH (u:User {id:$userId})-[:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
                    WHERE NOT (u)-[:LIKES|RATED]->(candidate)
                    OPTIONAL MATCH (candidate)<-[r:RATED]-()
                    RETURN candidate.id AS id,count(DISTINCT seen)*3+count(r) AS score
                    ORDER BY score DESC LIMIT $limit
                    """, new { userId, limit = (long)Math.Max(0, limit) });
                var records = await cursor.ToListAsync();
                return records.Select(x => x["id"].As<string>()).ToList();
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể lấy gợi ý từ Neo4j");
            return [];
        }
    }

    public async Task<(long NodeCount, long RelCount)> GetGraphMetricsAsync()
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var nCursor = await tx.RunAsync("MATCH (n) RETURN count(n) AS cnt");
                var rCursor = await tx.RunAsync("MATCH ()-[r]->() RETURN count(r) AS cnt");
                var nRec = await nCursor.SingleAsync();
                var rRec = await rCursor.SingleAsync();
                return (nRec["cnt"].As<long>(), rRec["cnt"].As<long>());
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc metrics từ Neo4j");
            return (0, 0);
        }
    }

    public async Task<List<(string MovieId, string Reason)>> GetRelatedMoviesViaGraphAsync(string movieId, int limit = 4)
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("""
                    MATCH (m:Movie {id: $movieId})
                    MATCH (m)-[r1:IN_GENRE|DIRECTED|ACTED_IN]-(common)-[r2:IN_GENRE|DIRECTED|ACTED_IN]-(rec:Movie)
                    WHERE rec.id <> $movieId
                    WITH rec, 
                         collect(DISTINCT CASE 
                            WHEN type(r1) = 'DIRECTED' THEN 'Cùng đạo diễn ' + common.name
                            WHEN type(r1) = 'ACTED_IN' THEN 'Cùng diễn viên ' + common.name
                            ELSE 'Cùng thể loại ' + common.name END) AS reasons,
                         count(DISTINCT common) AS score
                    RETURN rec.id AS id, reasons[0] AS primaryReason
                    ORDER BY score DESC, rec.title ASC
                    LIMIT $limit
                    """, new { movieId, limit = (long)limit });
                var list = new List<(string, string)>();
                await foreach (var record in cursor)
                {
                    list.Add((record["id"].As<string>(), record["primaryReason"].As<string>()));
                }
                return list;
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể lấy graph recommendation từ Neo4j");
            return [];
        }
    }
}
