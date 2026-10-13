using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.ViewModels;

namespace VietFilm.Services;

public sealed class MovieService(MongoContext db, GraphService graph, CacheService cache)
{
    public async Task<MovieListViewModel> ListAsync(string? q, string? genre, int? year, string? sort, int page = 1)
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
            "rating" => Builders<Movie>.Sort.Descending(x => x.AverageRating),
            "views" => Builders<Movie>.Sort.Descending(x => x.ViewCount),
            _ => Builders<Movie>.Sort.Descending(x => x.CreatedAt)
        };
        var itemsTask = db.Movies.Find(filter).Sort(ordering).Skip((page - 1) * limit).Limit(limit).ToListAsync();
        var totalTask = db.Movies.CountDocumentsAsync(filter);
        var genreTask = db.Movies.Distinct<string>("genres", Builders<Movie>.Filter.Eq(x => x.Published, true)).ToListAsync();
        await Task.WhenAll(itemsTask, totalTask, genreTask);
        var total = totalTask.Result;
        return new MovieListViewModel
        {
            Items = itemsTask.Result, Total = total, Genres = genreTask.Result.Order().ToList(), Query = q ?? "", Genre = genre ?? "", Year = year,
            Sort = sort ?? "newest", Page = page, Pages = Math.Max(1, (int)Math.Ceiling(total / (double)limit))
        };
    }

    public async Task<MovieDetailViewModel?> DetailAsync(string slug, string? userId)
    {
        var movie = await db.Movies.Find(x => x.Slug == slug && x.Published).FirstOrDefaultAsync();
        if (movie is null) return null;
        var reviews = await db.Reviews.Find(x => x.MovieId == ObjectId.Parse(movie.Id) && x.Status == "approved").SortByDescending(x => x.CreatedAt).ToListAsync();
        var userIds = reviews.Select(x => x.UserId).Distinct().ToList();
        var users = userIds.Count == 0 ? [] : await db.Users.Find(Builders<User>.Filter.In("_id", userIds)).ToListAsync();
        var lookup = users.ToDictionary(x => x.Id);
        var displays = reviews.Select(r => new ReviewDisplay { Review = r, User = lookup.GetValueOrDefault(r.UserId.ToString()) }).ToList();
        var favorite = false;
        if (ObjectId.TryParse(userId, out var uid)) favorite = await db.Users.Find(x => x.Id == uid.ToString() && x.FavoriteMovieIds.Contains(ObjectId.Parse(movie.Id))).AnyAsync();

        // Nạp phim gợi ý từ đồ thị tri thức Neo4j
        var graphRecs = await graph.GetRelatedMoviesViaGraphAsync(movie.Id, 4);
        var recIds = graphRecs.Select(x => x.MovieId).ToList();
        var recMovies = recIds.Count == 0 ? [] : await db.Movies.Find(Builders<Movie>.Filter.In("_id", recIds) & Builders<Movie>.Filter.Eq(x => x.Published, true)).ToListAsync();
        var recMap = recMovies.ToDictionary(x => x.Id);
        var graphRecommendations = graphRecs
            .Where(x => recMap.ContainsKey(x.MovieId))
            .Select(x => (Movie: recMap[x.MovieId], Reason: x.Reason))
            .ToList();

        return new MovieDetailViewModel
        {
            Movie = movie,
            Reviews = displays,
            IsFavorite = favorite,
            GraphRecommendations = graphRecommendations
        };
    }

    public async Task RecalculateRatingAsync(ObjectId movieId)
    {
        var approved = await db.Reviews.Find(x => x.MovieId == movieId && x.Status == "approved").ToListAsync();
        var average = approved.Count == 0 ? 0 : approved.Average(x => x.Rating);
        await db.Movies.UpdateOneAsync(x => x.Id == movieId.ToString(), Builders<Movie>.Update.Set(x => x.AverageRating, average).Set(x => x.ReviewCount, approved.Count));
        await cache.InvalidateMovieAsync(movieId.ToString());
    }

    public async Task<List<Movie>> RecommendationsAsync(string? userId)
    {
        var published = Builders<Movie>.Filter.Eq(x => x.Published, true);
        if (string.IsNullOrWhiteSpace(userId)) return await db.Movies.Find(published).SortByDescending(x => x.AverageRating).Limit(6).ToListAsync();
        var ids = await graph.RecommendAsync(userId, 6);
        var objectIds = ids.Where(id => ObjectId.TryParse(id, out _)).Select(ObjectId.Parse).ToList();
        var movies = objectIds.Count == 0 ? [] : await db.Movies.Find(published & Builders<Movie>.Filter.In("_id", objectIds)).ToListAsync();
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
