using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;

namespace VietFilm.Services;

public sealed class LatencyStats
{
    public int Iterations { get; set; }
    public double AvgMs { get; set; }
    public double P50Ms { get; set; }
    public double P95Ms { get; set; }

    public static LatencyStats From(IReadOnlyList<double> samples)
    {
        if (samples.Count == 0) return new LatencyStats();
        var sorted = samples.OrderBy(x => x).ToArray();
        return new LatencyStats
        {
            Iterations = sorted.Length,
            AvgMs = Math.Round(sorted.Average(), 3),
            P50Ms = Math.Round(Percentile(sorted, 0.50), 3),
            P95Ms = Math.Round(Percentile(sorted, 0.95), 3)
        };
    }

    /// <summary>Nearest-rank percentile on an ascending array.</summary>
    public static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var rank = (int)Math.Ceiling(p * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }
}

public sealed class CacheBenchmarkResult
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public string CacheKey { get; set; } = "";
    public LatencyStats WithoutCache { get; set; } = new();
    public LatencyStats WithCache { get; set; } = new();
    public double SpeedUp => WithCache.AvgMs <= 0 ? 0 : Math.Round(WithoutCache.AvgMs / WithCache.AvgMs, 1);
}

public sealed class ExplainStats
{
    public string Stages { get; set; } = "";
    public bool UsesIndex { get; set; }
    public string IndexName { get; set; } = "";
    public long KeysExamined { get; set; }
    public long DocsExamined { get; set; }
    public long Returned { get; set; }
    public long ExecutionMs { get; set; }
    public LatencyStats Latency { get; set; } = new();
}

public sealed class IndexBenchmarkResult
{
    public string Name { get; set; } = "";
    public string Collection { get; set; } = "";
    public string Query { get; set; } = "";
    public long DocumentCount { get; set; }
    public ExplainStats WithIndex { get; set; } = new();
    public ExplainStats WithoutIndex { get; set; } = new();
}

public sealed class BenchmarkPageModel
{
    public bool Ran { get; set; }
    public int Iterations { get; set; }
    public long SyntheticCount { get; set; }
    public string? Error { get; set; }
    public List<CacheBenchmarkResult> Cache { get; set; } = [];
    public List<IndexBenchmarkResult> Index { get; set; } = [];
}

/// <summary>
/// Thí nghiệm đo hiệu năng cho chương 7 của báo cáo: (1) có cache Redis vs không cache,
/// (2) có index MongoDB vs COLLSCAN (hint $natural), kèm explain("executionStats").
/// </summary>
public sealed class BenchmarkService(MongoContext db, MovieService movies, CacheService cache, ILogger<BenchmarkService> logger)
{
    public const string SyntheticCollection = "benchmark_movies";
    public const int SyntheticSize = 50_000;
    private static readonly string[] Genres = ["Tâm lý", "Hài", "Kinh dị", "Hành động", "Gia đình", "Tình cảm", "Chính kịch", "Hoạt hình", "Lịch sử", "Phiêu lưu"];

    private IMongoCollection<BsonDocument> Synthetic => db.Database.GetCollection<BsonDocument>(SyntheticCollection);

    public Task<long> GetSyntheticCountAsync() => Synthetic.EstimatedDocumentCountAsync();

    /// <summary>Sinh 50.000 phim giả lập (bản sao cấu trúc collection movies) để thấy rõ khác biệt khi có/không index.</summary>
    public async Task<long> SeedSyntheticAsync()
    {
        await db.Database.DropCollectionAsync(SyntheticCollection);
        var random = new Random(2026);
        const int batchSize = 5_000;
        for (var offset = 0; offset < SyntheticSize; offset += batchSize)
        {
            var batch = new List<BsonDocument>(batchSize);
            for (var i = offset; i < offset + batchSize; i++)
            {
                batch.Add(new BsonDocument
                {
                    { "title", $"Phim thử nghiệm {i:D5}" },
                    { "slug", $"phim-thu-nghiem-{i:D5}" },
                    { "releaseYear", 1990 + random.Next(36) },
                    { "genres", new BsonArray { Genres[random.Next(Genres.Length)], Genres[random.Next(Genres.Length)] } },
                    { "published", random.NextDouble() < 0.9 },
                    { "averageRating", Math.Round(1 + random.NextDouble() * 4, 2) },
                    { "viewCount", (long)random.Next(0, 1_000_000) },
                    { "createdAt", DateTime.UtcNow.AddMinutes(-random.Next(0, 525_600)) }
                });
            }
            await Synthetic.InsertManyAsync(batch, new InsertManyOptions { IsOrdered = false });
        }
        // Same compound index as movies {published:1, viewCount:-1} (Equality -> Sort, ESR rule).
        await Synthetic.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
            Builders<BsonDocument>.IndexKeys.Ascending("published").Descending("viewCount"),
            new CreateIndexOptions { Name = "published_1_viewCount_-1" }));
        return await Synthetic.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
    }

    public async Task<BenchmarkPageModel> RunAsync(int iterations)
    {
        iterations = Math.Clamp(iterations, 10, 500);
        var model = new BenchmarkPageModel { Ran = true, Iterations = iterations, SyntheticCount = await GetSyntheticCountAsync() };
        try
        {
            model.Cache = await RunCacheBenchmarksAsync(iterations);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Benchmark cache thất bại");
            model.Error = "Không đo được cache: Redis hoặc Neo4j đang không khả dụng.";
        }
        model.Index = await RunIndexBenchmarksAsync(iterations, model.SyntheticCount);
        return model;
    }

    private async Task<List<CacheBenchmarkResult>> RunCacheBenchmarksAsync(int iterations)
    {
        var results = new List<CacheBenchmarkResult>();

        // 1. Trang chủ: 2 truy vấn MongoDB vs 1 lệnh GET cache:home.
        var homeWithout = await MeasureAsync(iterations, () => movies.LoadHomePublicAsync());
        await cache.SetAsync(MovieService.HomeCacheKey, await movies.LoadHomePublicAsync(), TimeSpan.FromMinutes(5));
        var homeWith = await MeasureAsync(iterations, () => cache.GetAsync<VietFilm.ViewModels.HomePublicCache>(MovieService.HomeCacheKey));
        results.Add(new CacheBenchmarkResult
        {
            Name = "Trang chủ (phim nổi bật + phim mới)",
            Source = "MongoDB: 2 truy vấn find().sort().limit()",
            CacheKey = MovieService.HomeCacheKey,
            WithoutCache = homeWithout,
            WithCache = homeWith
        });

        // 2. Gợi ý liên quan trên trang chi tiết: duyệt đồ thị Neo4j vs GET cache:movie:{id}.
        var movie = await db.Movies.Find(x => x.Published).SortByDescending(x => x.ViewCount).FirstOrDefaultAsync();
        if (movie is not null)
        {
            var key = MovieService.MovieCacheKey(movie.Id);
            var relatedWithout = await MeasureAsync(iterations, () => movies.LoadMovieRelatedAsync(movie.Id));
            await cache.SetAsync(key, await movies.LoadMovieRelatedAsync(movie.Id), TimeSpan.FromMinutes(3));
            var relatedWith = await MeasureAsync(iterations, () => cache.GetAsync<VietFilm.ViewModels.MovieDetailPublicCache>(key));
            results.Add(new CacheBenchmarkResult
            {
                Name = $"Phim gợi ý liên quan — \"{movie.Title}\"",
                Source = "Neo4j: Cypher duyệt đạo diễn / diễn viên / thể loại",
                CacheKey = key,
                WithoutCache = relatedWithout,
                WithCache = relatedWith
            });
        }
        return results;
    }

    private async Task<List<IndexBenchmarkResult>> RunIndexBenchmarksAsync(int iterations, long syntheticCount)
    {
        var cases = new List<(string Name, string Collection, BsonDocument Filter, BsonDocument Sort, int Limit, string Query)>
        {
            ("Top 10 phim xem nhiều", "movies",
                new BsonDocument("published", true), new BsonDocument("viewCount", -1), 10,
                "db.movies.find({published:true}).sort({viewCount:-1}).limit(10)")
        };

        var sampleReview = await db.Reviews.Find(x => x.Status == "approved").FirstOrDefaultAsync();
        if (sampleReview is not null)
        {
            cases.Add(("Đánh giá đã duyệt của một phim", "reviews",
                new BsonDocument { { "movieId", sampleReview.MovieId }, { "status", "approved" } }, new BsonDocument("createdAt", -1), 50,
                $"db.reviews.find({{movieId:ObjectId(\"{sampleReview.MovieId}\"), status:\"approved\"}}).sort({{createdAt:-1}})"));
        }

        if (syntheticCount > 0)
        {
            cases.Add(($"Top 10 phim xem nhiều — {syntheticCount:N0} bản ghi giả lập", SyntheticCollection,
                new BsonDocument("published", true), new BsonDocument("viewCount", -1), 10,
                $"db.{SyntheticCollection}.find({{published:true}}).sort({{viewCount:-1}}).limit(10)"));
        }

        var results = new List<IndexBenchmarkResult>();
        foreach (var c in cases)
        {
            try
            {
                var collection = db.Database.GetCollection<BsonDocument>(c.Collection);
                var natural = new BsonDocument("$natural", 1);
                results.Add(new IndexBenchmarkResult
                {
                    Name = c.Name,
                    Collection = c.Collection,
                    Query = c.Query,
                    DocumentCount = await collection.EstimatedDocumentCountAsync(),
                    WithIndex = await ExplainAndMeasureAsync(collection, c.Collection, c.Filter, c.Sort, c.Limit, null, iterations),
                    WithoutIndex = await ExplainAndMeasureAsync(collection, c.Collection, c.Filter, c.Sort, c.Limit, natural, iterations)
                });
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không đo được index cho {Case}", c.Name);
            }
        }
        return results;
    }

    private async Task<ExplainStats> ExplainAndMeasureAsync(IMongoCollection<BsonDocument> collection, string name, BsonDocument filter, BsonDocument sort, int limit, BsonDocument? hint, int iterations)
    {
        var find = new BsonDocument { { "find", name }, { "filter", filter }, { "sort", sort }, { "limit", limit } };
        if (hint is not null) find.Add("hint", hint);
        var explain = await db.Database.RunCommandAsync<BsonDocument>(new BsonDocument { { "explain", find }, { "verbosity", "executionStats" } });
        var stats = ParseExplain(explain);

        var options = new FindOptions { Hint = hint };
        stats.Latency = await MeasureAsync(iterations, () => collection.Find(filter, options).Sort(sort).Limit(limit).ToListAsync());
        return stats;
    }

    public static ExplainStats ParseExplain(BsonDocument explain)
    {
        var stats = new ExplainStats();
        var planner = explain.GetValue("queryPlanner", new BsonDocument()).AsBsonDocument;
        var plan = planner.GetValue("winningPlan", new BsonDocument()).AsBsonDocument;
        if (plan.TryGetValue("queryPlan", out var sbePlan) && sbePlan.IsBsonDocument) plan = sbePlan.AsBsonDocument;

        var stages = new List<string>();
        BsonDocument? node = plan;
        while (node is not null)
        {
            if (node.TryGetValue("stage", out var stage))
            {
                stages.Add(stage.AsString);
                if (stage.AsString == "IXSCAN" && node.TryGetValue("indexName", out var idx)) stats.IndexName = idx.AsString;
            }
            node = node.TryGetValue("inputStage", out var input) && input.IsBsonDocument
                ? input.AsBsonDocument
                : node.TryGetValue("inputStages", out var inputs) && inputs.IsBsonArray && inputs.AsBsonArray.Count > 0
                    ? inputs.AsBsonArray[0].AsBsonDocument
                    : null;
        }
        stats.Stages = string.Join(" → ", stages);
        stats.UsesIndex = stages.Contains("IXSCAN") || stages.Contains("IDHACK") || stages.Contains("EXPRESS_IXSCAN");

        if (explain.TryGetValue("executionStats", out var exec) && exec.IsBsonDocument)
        {
            var e = exec.AsBsonDocument;
            stats.Returned = e.GetValue("nReturned", 0).ToInt64();
            stats.KeysExamined = e.GetValue("totalKeysExamined", 0).ToInt64();
            stats.DocsExamined = e.GetValue("totalDocsExamined", 0).ToInt64();
            stats.ExecutionMs = e.GetValue("executionTimeMillis", 0).ToInt64();
        }
        return stats;
    }

    private static async Task<LatencyStats> MeasureAsync<T>(int iterations, Func<Task<T>> action)
    {
        await action(); // warm-up: connection pool, plan cache
        var samples = new List<double>(iterations);
        for (var i = 0; i < iterations; i++)
        {
            var sw = Stopwatch.StartNew();
            await action();
            sw.Stop();
            samples.Add(sw.Elapsed.TotalMilliseconds);
        }
        return LatencyStats.From(samples);
    }
}
