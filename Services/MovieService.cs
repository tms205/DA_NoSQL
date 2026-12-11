using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.ViewModels;

namespace VietFilm.Services;

public sealed class MovieService(MongoContext db, GraphService graph, CacheService cache, ActivityService activity)
{
    public static FilterDefinition<Movie> BuildPublishedIdsFilter(IEnumerable<string> movieIds)
    {
        var objectIds = movieIds
            .Where(id => ObjectId.TryParse(id, out _))
            .Select(ObjectId.Parse)
            .Distinct()
            .ToList();
        return Builders<Movie>.Filter.In("_id", objectIds) & Builders<Movie>.Filter.Eq(x => x.Published, true);
    }

    public async Task<MovieListViewModel> ListAsync(string? q, string? genre, int? year, string? sort, int page = 1, string? userId = null)
    {
        page = Math.Max(1, page);
        const int limit = 12;
        var filter = Builders<Movie>.Filter.Eq(x => x.Published, true);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var regex = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(q.Trim()), "i");
            filter &= Builders<Movie>.Filter.Or(
                Builders<Movie>.Filter.Regex(x => x.Title, regex),
                Builders<Movie>.Filter.Regex(x => x.Director, regex),
                Builders<Movie>.Filter.Regex("cast.name", regex));
        }
        if (!string.IsNullOrWhiteSpace(genre)) filter &= Builders<Movie>.Filter.AnyEq(x => x.Genres, genre);
        if (year.HasValue) filter &= Builders<Movie>.Filter.Eq(x => x.ReleaseYear, year.Value);
        var ordering = sort switch
        {
            "rating" => Builders<Movie>.Sort.Descending(x => x.AverageRating).Descending(x => x.ReviewCount),
            "views" => Builders<Movie>.Sort.Descending(x => x.ViewCount),
            _ => Builders<Movie>.Sort.Descending(x => x.CreatedAt)
        };
        var itemsTask = db.Movies.Find(filter).Sort(ordering).Skip((page - 1) * limit).Limit(limit).ToListAsync();
        var totalTask = db.Movies.CountDocumentsAsync(filter);
        var genreTask = db.Movies.Distinct<string>("genres", Builders<Movie>.Filter.Eq(x => x.Published, true)).ToListAsync();
        var searchesTask = cache.GetRecentSearchesAsync(userId);
        await Task.WhenAll(itemsTask, totalTask, genreTask, searchesTask);
        var total = totalTask.Result;
        return new MovieListViewModel
        {
            Items = itemsTask.Result,
            Total = total,
            Genres = genreTask.Result.Order().ToList(),
            RecentSearches = searchesTask.Result,
            Query = q ?? "",
            Genre = genre ?? "",
            Year = year,
            Sort = sort ?? "newest",
            Page = page,
            Pages = Math.Max(1, (int)Math.Ceiling(total / (double)limit))
        };
    }

    public async Task<MovieDetailViewModel?> DetailAsync(string slug, string? userId)
    {
        var movie = await db.Movies.Find(x => x.Slug == slug && x.Published).FirstOrDefaultAsync();
        if (movie is null) return null;

        var movieOid = ObjectId.Parse(movie.Id);
        var reviewsTask = db.Reviews.Find(x => x.MovieId == movieOid && x.Status == "approved").SortByDescending(x => x.CreatedAt).Limit(50).ToListAsync();
        var dailyViewsTask = activity.GetMovieViewsByDaysAsync(movie.Id, 7);

        Task<bool> favoriteTask = Task.FromResult(false);
        Task<Review?> userReviewTask = Task.FromResult<Review?>(null);
        if (ObjectId.TryParse(userId, out var uid))
        {
            favoriteTask = db.Users.Find(x => x.Id == uid.ToString() && x.FavoriteMovieIds.Contains(movieOid)).AnyAsync();
            userReviewTask = db.Reviews.Find(x => x.MovieId == movieOid && x.UserId == uid).FirstOrDefaultAsync()!;
        }

        // Read/populate Redis cache:movie:{id} for Neo4j graph related movies
        MovieDetailPublicCache? cachedDetail = null;
        try { cachedDetail = await cache.GetAsync<MovieDetailPublicCache>($"cache:movie:{movie.Id}"); }
        catch { /* Fallback directly to Neo4j if Redis is unavailable */ }

        List<(string MovieId, string Reason)> graphRecs;
        if (cachedDetail is not null)
        {
            graphRecs = cachedDetail.Related.Select(x => (x.MovieId, x.Reason)).ToList();
        }
        else
        {
            graphRecs = await graph.GetRelatedMoviesViaGraphAsync(movie.Id, 4);
            try
            {
                await cache.SetAsync($"cache:movie:{movie.Id}", new MovieDetailPublicCache
                {
                    Related = graphRecs.Select(x => new MovieDetailCacheItem { MovieId = x.MovieId, Reason = x.Reason }).ToList()
                }, TimeSpan.FromMinutes(3));
            }
            catch { /* Ignore cache write failure */ }
        }

        await Task.WhenAll(reviewsTask, dailyViewsTask, favoriteTask, userReviewTask);

        var reviews = reviewsTask.Result;
        var userIds = reviews.Select(x => x.UserId).Distinct().ToList();
        var users = userIds.Count == 0 ? [] : await db.Users.Find(Builders<User>.Filter.In("_id", userIds)).ToListAsync();
        var lookup = users.ToDictionary(x => x.Id);
        var displays = reviews.Select(r => new ReviewDisplay { Review = r, User = lookup.GetValueOrDefault(r.UserId.ToString()) }).ToList();

        var recIds = graphRecs.Select(x => x.MovieId).Where(id => ObjectId.TryParse(id, out _)).ToList();
        var recMovies = recIds.Count == 0 ? [] : await db.Movies.Find(BuildPublishedIdsFilter(recIds)).ToListAsync();
        var recMap = recMovies.ToDictionary(x => x.Id);
        var graphRecommendations = graphRecs
            .Where(x => recMap.ContainsKey(x.MovieId))
            .Select(x => (Movie: recMap[x.MovieId], Reason: x.Reason))
            .ToList();

        return new MovieDetailViewModel
        {
            Movie = movie,
            Reviews = displays,
            UserReview = userReviewTask.Result,
            IsFavorite = favoriteTask.Result,
            GraphRecommendations = graphRecommendations,
            DailyViews = dailyViewsTask.Result
        };
    }

    public async Task RecalculateRatingAsync(ObjectId movieId)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument { { "movieId", movieId }, { "status", "approved" } }),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "avgRating", new BsonDocument("$avg", "$rating") },
                { "reviewCount", new BsonDocument("$sum", 1) }
            })
        };

        var agg = await db.Reviews.Aggregate<BsonDocument>(pipeline).FirstOrDefaultAsync();
        var average = agg is null ? 0.0 : agg["avgRating"].ToDouble();
        var count = agg is null ? 0 : agg["reviewCount"].ToInt32();

        await db.Movies.UpdateOneAsync(
            x => x.Id == movieId.ToString(),
            Builders<Movie>.Update
                .Set(x => x.AverageRating, Math.Round(average, 2))
                .Set(x => x.ReviewCount, count));
        try { await cache.InvalidateMovieAsync(movieId.ToString()); }
        catch { /* Do not fail rating update when Redis is down */ }
    }

    public async Task<List<(string Name, int Count)>> GetGenreStatsAsync()
    {
        var pipeline = new[]
        {
            new BsonDocument("$unwind", "$genres"),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$genres" },
                { "count", new BsonDocument("$sum", 1) }
            }),
            new BsonDocument("$sort", new BsonDocument("count", -1))
        };

        var docs = await db.Movies.Aggregate<BsonDocument>(pipeline).ToListAsync();
        return docs.Select(d => (d["_id"].AsString, d["count"].ToInt32())).ToList();
    }

    public async Task<List<Movie>> RecommendationsAsync(string? userId)
    {
        var published = Builders<Movie>.Filter.Eq(x => x.Published, true);
        if (string.IsNullOrWhiteSpace(userId)) return await db.Movies.Find(published).SortByDescending(x => x.AverageRating).Limit(6).ToListAsync();
        var ids = await graph.RecommendAsync(userId, 6);
        var validIds = ids.Where(id => ObjectId.TryParse(id, out _)).ToList();
        var movies = validIds.Count == 0 ? [] : await db.Movies.Find(BuildPublishedIdsFilter(validIds)).ToListAsync();
        movies = movies.OrderBy(x => ids.IndexOf(x.Id)).ToList();
        if (movies.Count < 6)
        {
            var excluded = movies.Select(x => ObjectId.Parse(x.Id)).ToList();
            var fallbackFilter = excluded.Count == 0 ? published : published & Builders<Movie>.Filter.Nin("_id", excluded);
            movies.AddRange(await db.Movies.Find(fallbackFilter).SortByDescending(x => x.AverageRating).ThenByDescending(x => x.ViewCount).Limit(6 - movies.Count).ToListAsync());
        }
        return movies;
    }
}
