using System.Diagnostics;
using Neo4j.Driver;
using VietFilm.Models;
using VietFilm.Utilities;

namespace VietFilm.Services;

public sealed class GraphService(IDriver driver, ILogger<GraphService> logger)
{
    public static List<string> SplitDirectors(string? director) => TextHelper.ParseList(director);

    private async Task ExecuteAsync(string query, object parameters)
    {
        await using var session = driver.AsyncSession();
        await session.ExecuteWriteAsync(async tx => { await tx.RunAsync(query, parameters); return 0; });
    }

    public async Task<(bool Online, long LatencyMs)> PingAsync()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("RETURN 1 AS ok");
                await cursor.SingleAsync();
                return 0;
            });
            return (true, sw.ElapsedMilliseconds);
        }
        catch
        {
            return (false, sw.ElapsedMilliseconds);
        }
    }

    public Task SyncMovieAsync(Movie movie) => ExecuteAsync("""
        MERGE (m:Movie {id:$id}) SET m.title=$title,m.year=$year,m.slug=$slug
        WITH m OPTIONAL MATCH (m)-[gr:IN_GENRE]->(:Genre) DELETE gr
        WITH DISTINCT m OPTIONAL MATCH (:Person)-[pr:DIRECTED|ACTED_IN]->(m) DELETE pr
        WITH DISTINCT m
        FOREACH (genre IN $genres | MERGE (g:Genre {name:genre}) MERGE (m)-[:IN_GENRE]->(g))
        FOREACH (director IN $directors | MERGE (d:Person {name:director}) MERGE (d)-[:DIRECTED]->(m))
        FOREACH (actor IN $cast | MERGE (a:Person {name:actor}) MERGE (a)-[:ACTED_IN]->(m))
        """, new
    {
        id = movie.Id,
        title = movie.Title,
        year = movie.ReleaseYear,
        slug = movie.Slug,
        genres = movie.Genres,
        directors = SplitDirectors(movie.Director),
        cast = movie.Cast.Select(x => x.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    });

    public Task RecordPreferenceAsync(string userId, string movieId, string relationship, int? rating = null)
    {
        var rel = relationship is "LIKES" or "RATED" or "VIEWED" ? relationship : "VIEWED";
        if (rel == "RATED" && rating.HasValue)
        {
            return ExecuteAsync(
                "MERGE (u:User {id:$userId}) MERGE (m:Movie {id:$movieId}) MERGE (u)-[r:RATED]->(m) SET r.updatedAt=datetime(), r.rating=$rating",
                new { userId, movieId, rating = rating.Value });
        }
        return ExecuteAsync(
            $"MERGE (u:User {{id:$userId}}) MERGE (m:Movie {{id:$movieId}}) MERGE (u)-[r:{rel}]->(m) SET r.updatedAt=datetime()",
            new { userId, movieId });
    }

    public Task RemoveLikeAsync(string userId, string movieId) =>
        ExecuteAsync("MATCH (:User {id:$userId})-[r:LIKES]->(:Movie {id:$movieId}) DELETE r", new { userId, movieId });

    public Task RemoveRatingAsync(string userId, string movieId) =>
        ExecuteAsync("MATCH (:User {id:$userId})-[r:RATED]->(:Movie {id:$movieId}) DELETE r", new { userId, movieId });

    public Task DeleteMovieAsync(string movieId) =>
        ExecuteAsync("MATCH (m:Movie {id:$movieId}) DETACH DELETE m", new { movieId });

    public async Task RebuildFromMongoAsync(IEnumerable<Movie> movies, IEnumerable<User> users, IEnumerable<Review> reviews)
    {
        await ExecuteAsync("MATCH (n) DETACH DELETE n", new { });
        foreach (var movie in movies)
        {
            await SyncMovieAsync(movie);
        }
        foreach (var user in users)
        {
            foreach (var favMovieId in user.FavoriteMovieIds)
            {
                await RecordPreferenceAsync(user.Id, favMovieId.ToString(), "LIKES");
            }
        }
        foreach (var review in reviews.Where(r => r.Status == "approved"))
        {
            await RecordPreferenceAsync(review.UserId.ToString(), review.MovieId.ToString(), "RATED", review.Rating);
        }
    }

    public async Task<List<string>> RecommendAsync(string userId, int limit = 6)
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("""
                    MATCH (u:User {id:$userId})-[pref:LIKES|RATED|VIEWED]->(seen:Movie)-[:IN_GENRE]->(g:Genre)<-[:IN_GENRE]-(candidate:Movie)
                    WHERE (type(pref) <> 'RATED' OR pref.rating IS NULL OR pref.rating >= 3)
                      AND NOT (u)-[:LIKES|RATED]->(candidate)
                    OPTIONAL MATCH (candidate)<-[r:RATED]-()
                    OPTIONAL MATCH (u)-[:LIKES]->(:Movie)<-[:LIKES]-(peer:User)-[:LIKES]->(candidate)
                    WHERE peer.id <> $userId
                    RETURN candidate.id AS id,
                           count(DISTINCT seen) * 3 + count(DISTINCT peer) * 4 + count(DISTINCT r) AS score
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

    public async Task<(bool Online, long LatencyMs, long NodeCount, long RelCount)> GetGraphMetricsAsync()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            var (nodes, rels) = await session.ExecuteReadAsync(async tx =>
            {
                var nCursor = await tx.RunAsync("MATCH (n) RETURN count(n) AS cnt");
                var rCursor = await tx.RunAsync("MATCH ()-[r]->() RETURN count(r) AS cnt");
                var nRec = await nCursor.SingleAsync();
                var rRec = await rCursor.SingleAsync();
                return (nRec["cnt"].As<long>(), rRec["cnt"].As<long>());
            });
            return (true, sw.ElapsedMilliseconds, nodes, rels);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc metrics từ Neo4j");
            return (false, sw.ElapsedMilliseconds, 0, 0);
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
                            WHEN type(r1) = 'DIRECTED' AND type(r2) = 'DIRECTED' THEN '1|Cùng đạo diễn ' + common.name
                            WHEN type(r1) = 'ACTED_IN' AND type(r2) = 'ACTED_IN' THEN '2|Cùng diễn viên ' + common.name
                            WHEN type(r1) = 'DIRECTED' OR type(r2) = 'DIRECTED' THEN '3|Liên quan đạo diễn ' + common.name
                            WHEN type(r1) = 'ACTED_IN' OR type(r2) = 'ACTED_IN' THEN '4|Liên quan diễn viên ' + common.name
                            ELSE '5|Cùng thể loại ' + common.name END) AS taggedReasons,
                         count(DISTINCT common) AS score
                    UNWIND taggedReasons AS tr
                    WITH rec, score, tr ORDER BY tr ASC
                    WITH rec, score, collect(tr)[0] AS bestReason
                    RETURN rec.id AS id, substring(bestReason, 2) AS primaryReason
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

    public async Task<List<string>> GetAllPeopleNamesAsync()
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("MATCH (p:Person) RETURN p.name AS name ORDER BY p.name ASC");
                var records = await cursor.ToListAsync();
                return records.Select(x => x["name"].As<string>()).ToList();
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc danh sách nghệ sĩ từ Neo4j");
            return [];
        }
    }

    public async Task<List<VietFilm.ViewModels.GraphPathStep>> FindShortestPathAsync(string fromPerson, string toPerson)
    {
        if (string.IsNullOrWhiteSpace(fromPerson) || string.IsNullOrWhiteSpace(toPerson) ||
            string.Equals(fromPerson, toPerson, StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("""
                    MATCH (a:Person {name: $from}), (b:Person {name: $to}),
                          p = shortestPath((a)-[:ACTED_IN|DIRECTED*..10]-(b))
                    RETURN [n IN nodes(p) | {
                              type: labels(n)[0],
                              label: coalesce(n.title, n.name),
                              slug: coalesce(n.slug, '')
                           }] AS pathNodes,
                           [r IN relationships(p) | type(r)] AS pathRels
                    """, new { from = fromPerson.Trim(), to = toPerson.Trim() });

                var records = await cursor.ToListAsync();
                if (records.Count == 0) return [];

                var pathNodes = records[0]["pathNodes"].As<List<IDictionary<string, object>>>();
                var pathRels = records[0]["pathRels"].As<List<string>>();
                var steps = new List<VietFilm.ViewModels.GraphPathStep>(pathNodes.Count);
                for (int i = 0; i < pathNodes.Count; i++)
                {
                    var node = pathNodes[i];
                    steps.Add(new VietFilm.ViewModels.GraphPathStep
                    {
                        NodeType = node.TryGetValue("type", out var t) ? t?.ToString() ?? "" : "",
                        Label = node.TryGetValue("label", out var l) ? l?.ToString() ?? "" : "",
                        Slug = node.TryGetValue("slug", out var s) ? s?.ToString() ?? "" : "",
                        RelationToNext = i < pathRels.Count ? pathRels[i] : ""
                    });
                }
                return steps;
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tìm shortestPath trong Neo4j giữa {From} và {To}", fromPerson, toPerson);
            return [];
        }
    }

    public async Task<List<(string Name, int MovieCount, int DirectedCount, int ActedCount)>> GetTopInfluencersAsync(int limit = 10)
    {
        try
        {
            await using var session = driver.AsyncSession(o => o.WithDefaultAccessMode(AccessMode.Read));
            return await session.ExecuteReadAsync(async tx =>
            {
                var cursor = await tx.RunAsync("""
                    MATCH (p:Person)-[r:ACTED_IN|DIRECTED]->(m:Movie)
                    RETURN p.name AS name,
                           count(DISTINCT m) AS movieCount,
                           count(DISTINCT CASE WHEN type(r) = 'DIRECTED' THEN m END) AS directedCount,
                           count(DISTINCT CASE WHEN type(r) = 'ACTED_IN' THEN m END) AS actedCount
                    ORDER BY movieCount DESC, directedCount DESC, name ASC
                    LIMIT $limit
                    """, new { limit = (long)limit });

                var records = await cursor.ToListAsync();
                return records.Select(r => (
                    r["name"].As<string>(),
                    r["movieCount"].As<int>(),
                    r["directedCount"].As<int>(),
                    r["actedCount"].As<int>()
                )).ToList();
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tính Degree Centrality từ Neo4j");
            return [];
        }
    }
}
