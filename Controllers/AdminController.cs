using System.IO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.Services;
using VietFilm.Utilities;
using VietFilm.ViewModels;

namespace VietFilm.Controllers;

[Authorize(Roles = "admin")]
[Route("admin")]
public sealed class AdminController(MongoContext db, MovieService movies, GraphService graph, CacheService cache, ActivityService activity, BackupService backup) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Dashboard()
    {
        var allMoviesTask = db.Movies.Find(Builders<Movie>.Filter.Empty).ToListAsync();
        var userCountTask = db.Users.CountDocumentsAsync(x => x.Role == "user");
        var reviewCountTask = db.Reviews.CountDocumentsAsync(Builders<Review>.Filter.Empty);
        var pendingTask = db.Reviews.CountDocumentsAsync(x => x.Status == "pending");
        await Task.WhenAll(allMoviesTask, userCountTask, reviewCountTask, pendingTask);
        var all = allMoviesTask.Result;
        var byGenre = all.SelectMany(x => x.Genres).GroupBy(x => x).Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).ToList();
        return View(new DashboardViewModel
        {
            MovieCount = all.Count, UserCount = userCountTask.Result, ReviewCount = reviewCountTask.Result, PendingCount = pendingTask.Result,
            ByGenre = byGenre, TopMovies = all.OrderByDescending(x => x.ViewCount).Take(8).ToList()
        });
    }

    [HttpGet("phim")]
    public async Task<IActionResult> MovieList() => View(await db.Movies.Find(Builders<Movie>.Filter.Empty).SortByDescending(x => x.CreatedAt).ToListAsync());

    [HttpGet("phim/them")]
    public IActionResult MovieCreate() => View("MovieForm", (Movie: (Movie?)null, Input: new MovieInput()));

    [HttpGet("phim/{id}/sua")]
    public async Task<IActionResult> MovieEdit(string id)
    {
        var movie = await db.Movies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (movie is null) return Error404("Không tìm thấy phim cần chỉnh sửa.");
        var input = new MovieInput { Title = movie.Title, ReleaseYear = movie.ReleaseYear, RuntimeMinutes = movie.RuntimeMinutes, Type = movie.Type, Genres = string.Join(", ", movie.Genres), Director = movie.Director, Cast = string.Join(", ", movie.Cast.Select(x => x.Name)), Summary = movie.Summary, PosterUrl = movie.PosterUrl, BannerUrl = movie.BannerUrl, TrailerUrl = movie.TrailerUrl, Published = movie.Published };
        return View("MovieForm", (Movie: movie, Input: input));
    }

    [HttpPost("phim")]
    public async Task<IActionResult> MovieCreate(MovieInput input, IFormFile? posterFile, IFormFile? bannerFile, [FromServices] IWebHostEnvironment env)
    {
        if (!ModelState.IsValid)
        {
            var firstErr = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
            if (!string.IsNullOrWhiteSpace(firstErr))
            {
                TempData["FlashType"] = "danger";
                TempData["FlashMessage"] = firstErr;
            }
            return View("MovieForm", (Movie: (Movie?)null, Input: input));
        }

        var slug = TextHelper.Slugify(input.Title);
        if (string.IsNullOrWhiteSpace(slug)) slug = $"phim-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        if (await db.Movies.Find(x => x.Slug == slug).AnyAsync()) slug += $"-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

        if (posterFile is { Length: > 0 })
        {
            var savedPath = await SaveImageFileAsync(posterFile, "poster", slug, env);
            if (savedPath is not null) input.PosterUrl = savedPath;
        }

        if (bannerFile is { Length: > 0 })
        {
            var savedPath = await SaveImageFileAsync(bannerFile, "banner", slug, env);
            if (savedPath is not null) input.BannerUrl = savedPath;
        }

        if (string.IsNullOrWhiteSpace(input.PosterUrl)) input.PosterUrl = $"/media/poster/{slug}.jpg";
        if (string.IsNullOrWhiteSpace(input.BannerUrl)) input.BannerUrl = $"/media/banner/{slug}.jpg";

        var movie = ToMovie(input); movie.Slug = slug;
        await db.Movies.InsertOneAsync(movie);
        await graph.SyncMovieAsync(movie);
        await activity.LogAsync(User.FindFirst("id")!.Value, "CREATE_MOVIE", movie.Id);
        Flash("Đã thêm phim mới thành công.");
        return Redirect("/admin/phim");
    }

    [HttpPost("phim/{id}")]
    public async Task<IActionResult> MovieUpdate(string id, MovieInput input, IFormFile? posterFile, IFormFile? bannerFile, [FromServices] IWebHostEnvironment env)
    {
        if (!ModelState.IsValid)
        {
            var firstErr = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
            if (!string.IsNullOrWhiteSpace(firstErr))
            {
                TempData["FlashType"] = "danger";
                TempData["FlashMessage"] = firstErr;
            }
            var current = await db.Movies.Find(x => x.Id == id).FirstOrDefaultAsync();
            return View("MovieForm", (Movie: current, Input: input));
        }
        var movie = await db.Movies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (movie is null) return Error404("Không tìm thấy phim cần cập nhật.");

        if (posterFile is { Length: > 0 })
        {
            var savedPath = await SaveImageFileAsync(posterFile, "poster", movie.Slug, env);
            if (savedPath is not null) input.PosterUrl = savedPath;
        }

        if (bannerFile is { Length: > 0 })
        {
            var savedPath = await SaveImageFileAsync(bannerFile, "banner", movie.Slug, env);
            if (savedPath is not null) input.BannerUrl = savedPath;
        }

        Apply(movie, input);
        await db.Movies.ReplaceOneAsync(x => x.Id == id, movie);
        await Task.WhenAll(graph.SyncMovieAsync(movie), cache.InvalidateMovieAsync(id), activity.LogAsync(User.FindFirst("id")!.Value, "UPDATE_MOVIE", id));
        Flash("Đã cập nhật phim thành công.");
        return Redirect("/admin/phim");
    }

    private static async Task<string?> SaveImageFileAsync(IFormFile file, string category, string slug, IWebHostEnvironment env)
    {
        try
        {
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext)) return null;
            if (file.Length > 10 * 1024 * 1024) return null;

            var webRoot = !string.IsNullOrWhiteSpace(env.WebRootPath) ? env.WebRootPath : Path.Combine(env.ContentRootPath, "wwwroot");
            var uploadDir = Path.Combine(webRoot, "media", category);
            Directory.CreateDirectory(uploadDir);

            slug = TextHelper.Slugify(slug);
            if (string.IsNullOrWhiteSpace(slug)) slug = $"img_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

            var fileName = $"{slug}{ext}";
            var filePath = Path.Combine(uploadDir, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            {
                await file.CopyToAsync(stream);
            }

            return $"/media/{category}/{fileName}";
        }
        catch
        {
            return null;
        }
    }

    [HttpPost("phim/{id}/xoa")]
    public async Task<IActionResult> MovieDelete(string id)
    {
        if (ObjectId.TryParse(id, out var oid))
        {
            await db.Movies.DeleteOneAsync(x => x.Id == id);
            await db.Reviews.DeleteManyAsync(x => x.MovieId == oid);
            await Task.WhenAll(graph.DeleteMovieAsync(id), cache.InvalidateMovieAsync(id));
        }
        Flash("Đã xóa phim.");
        return Redirect("/admin/phim");
    }

    [HttpGet("danh-gia")]
    public async Task<IActionResult> ReviewList()
    {
        var reviews = await db.Reviews.Find(Builders<Review>.Filter.Empty).SortByDescending(x => x.CreatedAt).ToListAsync();
        var userIds = reviews.Select(x => x.UserId).Distinct().ToList();
        var movieIds = reviews.Select(x => x.MovieId).Distinct().ToList();
        var users = userIds.Count == 0 ? [] : await db.Users.Find(Builders<User>.Filter.In("_id", userIds)).ToListAsync();
        var movieList = movieIds.Count == 0 ? [] : await db.Movies.Find(Builders<Movie>.Filter.In("_id", movieIds)).ToListAsync();
        var userMap = users.ToDictionary(x => x.Id); var movieMap = movieList.ToDictionary(x => x.Id);
        return View(new AdminReviewListViewModel { Items = reviews.Select(x => new ReviewDisplay { Review = x, User = userMap.GetValueOrDefault(x.UserId.ToString()), Movie = movieMap.GetValueOrDefault(x.MovieId.ToString()) }).ToList() });
    }

    [HttpPost("danh-gia/{id}/{statusAction}")]
    public async Task<IActionResult> ReviewModerate(string id, string statusAction)
    {
        var status = statusAction switch { "approve" => "approved", "hide" => "hidden", "pending" => "pending", _ => "" };
        if (status == "") return BadRequest("Hành động không hợp lệ.");
        if (!ObjectId.TryParse(id, out _)) return Error404("Không tìm thấy đánh giá.");
        var adminId = User.FindFirst("id")?.Value;
        var moderatedBy = ObjectId.TryParse(adminId, out var parsedAdminId) ? parsedAdminId : (ObjectId?)null;
        var update = Builders<Review>.Update.Set(x => x.Status, status).Set(x => x.ModeratedBy, moderatedBy).Set(x => x.ModeratedAt, DateTime.UtcNow);
        var review = await db.Reviews.FindOneAndUpdateAsync(x => x.Id == id, update, new FindOneAndUpdateOptions<Review> { ReturnDocument = ReturnDocument.After });
        if (review is not null) await movies.RecalculateRatingAsync(review.MovieId);
        Flash("Đã cập nhật trạng thái đánh giá.");
        return Redirect("/admin/danh-gia");
    }

    [HttpGet("nguoi-dung")]
    public async Task<IActionResult> UserList() => View(await db.Users.Find(x => x.Role == "user").SortByDescending(x => x.CreatedAt).ToListAsync());

    [HttpPost("nguoi-dung/{id}/khoa")]
    public async Task<IActionResult> UserToggle(string id)
    {
        var user = await db.Users.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (user is not null) await db.Users.UpdateOneAsync(x => x.Id == id, Builders<User>.Update.Set(x => x.Status, user.Status == "active" ? "locked" : "active"));
        Flash("Đã cập nhật trạng thái tài khoản.");
        return Redirect("/admin/nguoi-dung");
    }

    [HttpGet("du-lieu")]
    public async Task<IActionResult> DataManagement()
    {
        var moviesCount = await db.Movies.CountDocumentsAsync(Builders<Movie>.Filter.Empty);
        var reviewsCount = await db.Reviews.CountDocumentsAsync(Builders<Review>.Filter.Empty);
        var usersCount = await db.Users.CountDocumentsAsync(Builders<User>.Filter.Empty);
        var backups = backup.GetBackupsList();

        ViewBag.MovieCount = moviesCount;
        ViewBag.ReviewCount = reviewsCount;
        ViewBag.UserCount = usersCount;
        return View(backups);
    }

    [HttpGet("du-lieu/xuat-phim")]
    public async Task<IActionResult> ExportMovies()
    {
        var json = await backup.ExportMoviesJsonAsync();
        var bytes = new System.Text.UTF8Encoding(true).GetBytes(json);
        return File(bytes, "application/json; charset=utf-8", $"vietfilm_movies_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json");
    }

    [HttpPost("du-lieu/nhap-phim")]
    public async Task<IActionResult> ImportMovies(IFormFile? jsonFile)
    {
        if (jsonFile is null || jsonFile.Length == 0)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Vui lòng chọn file JSON để nhập dữ liệu.";
            return Redirect("/admin/du-lieu");
        }

        try
        {
            using var stream = jsonFile.OpenReadStream();
            var count = await backup.ImportMoviesJsonAsync(stream);
            Flash($"Đã nhập thành công {count} bộ phim vào MongoDB và đồng bộ sang Neo4j!");
        }
        catch (Exception ex)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = $"Lỗi khi nhập dữ liệu: {ex.Message}";
        }
        return Redirect("/admin/du-lieu");
    }

    [HttpPost("du-lieu/sao-luu")]
    public async Task<IActionResult> CreateBackup()
    {
        try
        {
            var fileName = await backup.CreateBackupSnapshotAsync();
            Flash($"Đã tạo thành công bản sao lưu NoSQL: {fileName}");
        }
        catch (Exception ex)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = $"Lỗi sao lưu: {ex.Message}";
        }
        return Redirect("/admin/du-lieu");
    }

    [HttpPost("du-lieu/khoi-phuc")]
    public async Task<IActionResult> RestoreBackup(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Tên file sao lưu không hợp lệ.";
            return Redirect("/admin/du-lieu");
        }

        try
        {
            var success = await backup.RestoreBackupSnapshotAsync(fileName);
            if (success)
            {
                Flash($"Đã phục hồi dữ liệu thành công từ bản sao lưu {fileName}!");
            }
            else
            {
                TempData["FlashType"] = "danger";
                TempData["FlashMessage"] = "Không tìm thấy hoặc không thể đọc file sao lưu.";
            }
        }
        catch (Exception ex)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = $"Lỗi khôi phục: {ex.Message}";
        }
        return Redirect("/admin/du-lieu");
    }

    [HttpGet("du-lieu/tai-ve/{fileName}")]
    public IActionResult DownloadBackup(string fileName)
    {
        var filePath = backup.GetBackupFilePath(fileName);
        if (filePath is null) return Error404("Không tìm thấy file sao lưu.");
        var bytes = System.IO.File.ReadAllBytes(filePath);
        return File(bytes, "application/json; charset=utf-8", fileName);
    }

    [HttpGet("he-thong")]
    public async Task<IActionResult> SystemHealth()
    {
        var moviesCountTask = db.Movies.CountDocumentsAsync(Builders<Movie>.Filter.Empty);
        var usersCountTask = db.Users.CountDocumentsAsync(Builders<User>.Filter.Empty);
        var reviewsCountTask = db.Reviews.CountDocumentsAsync(Builders<Review>.Filter.Empty);
        var graphMetricsTask = graph.GetGraphMetricsAsync();
        var redisStatsTask = cache.GetRedisStatsAsync();
        var cassandraLogsTask = activity.GetRecentActivitiesAsync(25);
        var allMoviesTask = db.Movies.Find(Builders<Movie>.Filter.Empty).ToListAsync();
        var allUsersTask = db.Users.Find(Builders<User>.Filter.Empty).ToListAsync();

        await Task.WhenAll(moviesCountTask, usersCountTask, reviewsCountTask, graphMetricsTask, redisStatsTask, cassandraLogsTask, allMoviesTask, allUsersTask);

        var (nodeCount, relCount) = graphMetricsTask.Result;
        var (redisKeys, redisMem, redisLeaderboard) = redisStatsTask.Result;
        var cassandraLogs = cassandraLogsTask.Result;
        var allMovies = allMoviesTask.Result;
        var allUsers = allUsersTask.Result;

        var movieMap = new Dictionary<string, string>();
        var slugMap = new Dictionary<string, string>();
        foreach (var m in allMovies)
        {
            if (!string.IsNullOrWhiteSpace(m.Id)) movieMap[m.Id] = m.Title;
            if (!string.IsNullOrWhiteSpace(m.Slug)) slugMap[m.Slug] = m.Title;
        }

        var userMap = new Dictionary<string, string>();
        foreach (var u in allUsers)
        {
            if (!string.IsNullOrWhiteSpace(u.Id))
            {
                userMap[u.Id] = string.IsNullOrWhiteSpace(u.FullName) ? u.Username : $"{u.FullName} (@{u.Username})";
            }
        }

        var enrichedCassandraLogs = cassandraLogs.Select(log =>
        {
            var userName = "Khách vãng lai";
            if (!string.IsNullOrWhiteSpace(log.UserId) && log.UserId != "anonymous")
            {
                if (userMap.TryGetValue(log.UserId, out var name))
                {
                    userName = name;
                }
                else
                {
                    userName = log.UserId.Length > 10 ? log.UserId[..10] + "..." : log.UserId;
                }
            }

            var movieTitle = "";
            if (!string.IsNullOrWhiteSpace(log.MovieId))
            {
                if (movieMap.TryGetValue(log.MovieId, out var title))
                {
                    movieTitle = title;
                }
                else if (slugMap.TryGetValue(log.MovieId, out var titleBySlug))
                {
                    movieTitle = titleBySlug;
                }
                else
                {
                    movieTitle = log.MovieId;
                }
            }

            return new EnrichedActivityLog
            {
                EventTime = log.EventTime,
                Action = log.Action,
                UserName = userName,
                MovieTitle = movieTitle,
                Details = !string.IsNullOrWhiteSpace(movieTitle) ? movieTitle : (log.Metadata ?? "")
            };
        }).ToList();

        ViewBag.MongoMovies = moviesCountTask.Result;
        ViewBag.MongoUsers = usersCountTask.Result;
        ViewBag.MongoReviews = reviewsCountTask.Result;
        ViewBag.GraphNodes = nodeCount;
        ViewBag.GraphRels = relCount;
        ViewBag.RedisKeys = redisKeys;
        ViewBag.RedisMem = redisMem;
        var validLeaderboard = new List<(string Movie, double Score)>();
        foreach (var item in redisLeaderboard)
        {
            if (movieMap.TryGetValue(item.MovieId, out var title))
            {
                validLeaderboard.Add((title, item.Views));
            }
            else if (slugMap.TryGetValue(item.MovieId, out var slugTitle))
            {
                validLeaderboard.Add((slugTitle, item.Views));
            }
            else
            {
                // Xóa mã ID rác khỏi Redis ZSET (id từ bản dữ liệu cũ đã bị xóa khỏi MongoDB)
                _ = cache.RemoveLeaderboardMemberAsync(item.MovieId);
            }
        }

        // Nếu bảng xếp hạng Redis ít hơn 5 phim, tự động đồng bộ lượt xem từ MongoDB
        if (validLeaderboard.Count < 5 && allMovies.Count > 0)
        {
            var topFromDb = allMovies.OrderByDescending(x => x.ViewCount).Take(10).ToList();
            await cache.SyncLeaderboardAsync(topFromDb.Select(x => (x.Id, x.ViewCount)));
            validLeaderboard = topFromDb.Select(x => (x.Title, (double)x.ViewCount)).ToList();
        }

        ViewBag.RedisLeaderboard = validLeaderboard.Take(10).ToList();
        ViewBag.CassandraLogs = enrichedCassandraLogs;

        return View();
    }

    [HttpPost("he-thong/xoa-cache")]
    public async Task<IActionResult> FlushCache()
    {
        await cache.FlushAllCacheAsync();
        Flash("Đã làm sạch toàn bộ bộ nhớ đệm Redis (Flush Cache) thành công!");
        return Redirect("/admin/he-thong");
    }

    private static Movie ToMovie(MovieInput input) { var movie = new Movie(); Apply(movie, input); return movie; }
    private static void Apply(Movie movie, MovieInput input)
    {
        movie.Title = TextHelper.Clean(input.Title, 200); movie.ReleaseYear = input.ReleaseYear; movie.RuntimeMinutes = input.RuntimeMinutes; movie.Type = input.Type == "series" ? "series" : "movie";
        movie.Genres = TextHelper.ParseList(input.Genres); movie.Director = TextHelper.Clean(input.Director, 200); movie.Cast = TextHelper.ParseList(input.Cast).Select(x => new Person { Name = x }).ToList();
        movie.Summary = TextHelper.Clean(input.Summary, 5000); movie.PosterUrl = TextHelper.Clean(input.PosterUrl, 1000); movie.BannerUrl = TextHelper.Clean(input.BannerUrl, 1000); movie.TrailerUrl = TextHelper.Clean(input.TrailerUrl, 1000); movie.Published = input.Published; movie.UpdatedAt = DateTime.UtcNow;
    }
    private void Flash(string message) { TempData["FlashType"] = "success"; TempData["FlashMessage"] = message; }
    private IActionResult Error404(string message) { Response.StatusCode = 404; return View("~/Views/Shared/Error.cshtml", (Status: 404, Message: message)); }
}
