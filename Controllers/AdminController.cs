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
public sealed class AdminController(
    MongoContext db,
    MovieService movies,
    GraphService graph,
    CacheService cache,
    ActivityService activity,
    BackupService backup,
    NotificationService notifications,
    BenchmarkService benchmark,
    ILogger<AdminController> logger) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Dashboard()
    {
        var movieCountTask = db.Movies.CountDocumentsAsync(Builders<Movie>.Filter.Empty);
        var userCountTask = db.Users.CountDocumentsAsync(x => x.Role == "user");
        var reviewCountTask = db.Reviews.CountDocumentsAsync(Builders<Review>.Filter.Empty);
        var pendingTask = db.Reviews.CountDocumentsAsync(x => x.Status == "pending");
        var byGenreTask = movies.GetGenreStatsAsync();
        var ratingDistTask = movies.GetRatingDistributionAsync();
        var topMoviesTask = db.Movies.Find(Builders<Movie>.Filter.Empty).SortByDescending(x => x.ViewCount).Limit(8).ToListAsync();
        await Task.WhenAll(movieCountTask, userCountTask, reviewCountTask, pendingTask, byGenreTask, ratingDistTask, topMoviesTask);
        return View(new DashboardViewModel
        {
            MovieCount = movieCountTask.Result,
            UserCount = userCountTask.Result,
            ReviewCount = reviewCountTask.Result,
            PendingCount = pendingTask.Result,
            ByGenre = byGenreTask.Result,
            RatingDistribution = ratingDistTask.Result,
            TopMovies = topMoviesTask.Result
        });
    }

    [HttpGet("phim")]
    public async Task<IActionResult> MovieList() => View(await db.Movies.Find(Builders<Movie>.Filter.Empty).SortByDescending(x => x.CreatedAt).ToListAsync());

    [HttpGet("phim/them")]
    public IActionResult MovieCreate() => View("MovieForm", (Movie: (Movie?)null, Input: new MovieInput()));

    [HttpGet("phim/{id}/sua")]
    public async Task<IActionResult> MovieEdit(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return Error404("Mã phim không hợp lệ.");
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
        await Task.WhenAll(
            SafeAsync(() => graph.SyncMovieAsync(movie)),
            SafeAsync(() => cache.InvalidateHomeAsync()),
            activity.LogAsync(User.FindFirst("id")!.Value, "CREATE_MOVIE", movie.Id)
        );
        if (movie.Published)
        {
            await notifications.PublishAsync(new NotificationMessage
            {
                Kind = "info",
                Title = "Phim mới trên VietFilm",
                Message = $"\"{movie.Title}\" ({movie.ReleaseYear}) vừa được thêm vào kho phim.",
                Url = $"/phim/{movie.Slug}"
            });
        }
        Flash("Đã thêm phim mới thành công.");
        return Redirect("/admin/phim");
    }

    [HttpPost("phim/{id}")]
    public async Task<IActionResult> MovieUpdate(string id, MovieInput input, IFormFile? posterFile, IFormFile? bannerFile, [FromServices] IWebHostEnvironment env)
    {
        if (!ObjectId.TryParse(id, out _)) return Error404("Mã phim không hợp lệ.");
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
        // Use targeted $set update instead of ReplaceOne so concurrent $inc ViewCount / rating updates are preserved.
        await db.Movies.UpdateOneAsync(
            x => x.Id == id,
            Builders<Movie>.Update
                .Set(x => x.Title, movie.Title)
                .Set(x => x.ReleaseYear, movie.ReleaseYear)
                .Set(x => x.RuntimeMinutes, movie.RuntimeMinutes)
                .Set(x => x.Type, movie.Type)
                .Set(x => x.Genres, movie.Genres)
                .Set(x => x.Director, movie.Director)
                .Set(x => x.Cast, movie.Cast)
                .Set(x => x.Summary, movie.Summary)
                .Set(x => x.PosterUrl, movie.PosterUrl)
                .Set(x => x.BannerUrl, movie.BannerUrl)
                .Set(x => x.TrailerUrl, movie.TrailerUrl)
                .Set(x => x.Published, movie.Published)
                .Set(x => x.UpdatedAt, movie.UpdatedAt));
        await Task.WhenAll(
            SafeAsync(() => graph.SyncMovieAsync(movie)),
            SafeAsync(() => cache.InvalidateMovieAsync(id)),
            activity.LogAsync(User.FindFirst("id")!.Value, "UPDATE_MOVIE", id)
        );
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
        if (!ObjectId.TryParse(id, out var oid)) return Error404("Mã phim không hợp lệ.");
        await db.Movies.DeleteOneAsync(x => x.Id == id);
        await db.Reviews.DeleteManyAsync(x => x.MovieId == oid);
        await db.Users.UpdateManyAsync(
            Builders<User>.Filter.AnyEq(x => x.FavoriteMovieIds, oid),
            Builders<User>.Update.Pull(x => x.FavoriteMovieIds, oid));
        await Task.WhenAll(
            SafeAsync(() => graph.DeleteMovieAsync(id)),
            SafeAsync(() => cache.InvalidateMovieAsync(id)),
            SafeAsync(() => cache.RemoveLeaderboardMemberAsync(id)),
            activity.LogAsync(User.FindFirst("id")!.Value, "DELETE_MOVIE", id)
        );
        Flash("Đã xóa phim.");
        return Redirect("/admin/phim");
    }

    [HttpGet("danh-gia")]
    public async Task<IActionResult> ReviewList(string? status = null, int page = 1)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var (items, total) = await movies.GetAdminReviewsViaLookupAsync(status, page, pageSize);
        return View(new AdminReviewListViewModel
        {
            Items = items,
            StatusFilter = status ?? "",
            Page = page,
            Pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)),
            Total = total
        });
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
        if (review is not null)
        {
            await movies.RecalculateRatingAsync(review.MovieId);
            var reviewerId = review.UserId.ToString();
            var movieId = review.MovieId.ToString();
            // Only approved reviews exist as RATED edges in Neo4j (same rule as BackupService restore).
            await SafeAsync(() => status == "approved"
                ? graph.RecordPreferenceAsync(reviewerId, movieId, "RATED", review.Rating)
                : graph.RemoveRatingAsync(reviewerId, movieId));
            await activity.LogAsync(adminId, status == "approved" ? "APPROVE_REVIEW" : status == "hidden" ? "HIDE_REVIEW" : "PENDING_REVIEW", movieId, new { reviewId = review.Id, reviewerId });

            var movie = await db.Movies.Find(x => x.Id == movieId).Project(x => new { x.Title, x.Slug }).FirstOrDefaultAsync();
            if (movie is not null)
            {
                var (title, message) = status switch
                {
                    "approved" => ("Đánh giá đã được duyệt", $"Đánh giá {review.Rating}★ của bạn cho phim \"{movie.Title}\" đã hiển thị công khai."),
                    "hidden" => ("Đánh giá đã bị ẩn", $"Đánh giá của bạn cho phim \"{movie.Title}\" đã bị quản trị viên ẩn."),
                    _ => ("Đánh giá chuyển về chờ duyệt", $"Đánh giá của bạn cho phim \"{movie.Title}\" đang chờ duyệt lại.")
                };
                await notifications.PublishAsync(new NotificationMessage
                {
                    TargetUserId = reviewerId,
                    Kind = status == "approved" ? "success" : "warning",
                    Title = title,
                    Message = message,
                    Url = $"/phim/{movie.Slug}"
                });
            }
        }
        Flash("Đã cập nhật trạng thái đánh giá.");
        return Redirect("/admin/danh-gia");
    }

    [HttpGet("nguoi-dung")]
    public async Task<IActionResult> UserList() => View(await db.Users.Find(x => x.Role == "user").SortByDescending(x => x.CreatedAt).ToListAsync());

    [HttpPost("nguoi-dung/{id}/khoa")]
    public async Task<IActionResult> UserToggle(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return Error404("Mã người dùng không hợp lệ.");
        var user = await db.Users.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (user is null) return Error404("Không tìm thấy người dùng.");
        await db.Users.UpdateOneAsync(x => x.Id == id, Builders<User>.Update.Set(x => x.Status, user.Status == "active" ? "locked" : "active"));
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
            if (count == 0)
            {
                TempData["FlashType"] = "warning";
                TempData["FlashMessage"] = "Tệp JSON không chứa bộ phim hợp lệ nào để nhập.";
            }
            else
            {
                Flash($"Đã nhập thành công {count} bộ phim vào MongoDB và đồng bộ sang Neo4j!");
            }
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
    public async Task<IActionResult> SystemHealth(string? month = null, string? actionFilter = null)
    {
        var mongoPingTask = db.PingAsync(HttpContext.RequestAborted);
        var cassandraPingTask = activity.PingAsync();
        var moviesCountTask = db.Movies.CountDocumentsAsync(Builders<Movie>.Filter.Empty);
        var usersCountTask = db.Users.CountDocumentsAsync(Builders<User>.Filter.Empty);
        var reviewsCountTask = db.Reviews.CountDocumentsAsync(Builders<Review>.Filter.Empty);
        var graphMetricsTask = graph.GetGraphMetricsAsync();
        var redisStatsTask = cache.GetRedisStatsAsync();
        var cacheMetricsTask = cache.GetCacheMetricsAsync();
        var cassandraLogsTask = activity.GetRecentActivitiesAsync(25, month, actionFilter);
        var cassandraBreakdownTask = activity.GetMonthlyActionBreakdownAsync(month);
        var movieRefsTask = db.Movies.Find(Builders<Movie>.Filter.Empty)
            .Project(x => new { x.Id, x.Title, x.Slug, x.ViewCount })
            .ToListAsync();
        var userRefsTask = db.Users.Find(Builders<User>.Filter.Empty)
            .Project(x => new { x.Id, x.FullName, x.Username })
            .ToListAsync();

        await Task.WhenAll(mongoPingTask, cassandraPingTask, moviesCountTask, usersCountTask, reviewsCountTask, graphMetricsTask, redisStatsTask, cacheMetricsTask, cassandraLogsTask, cassandraBreakdownTask, movieRefsTask, userRefsTask);

        var (mongoOnline, mongoLatency) = mongoPingTask.Result;
        var (cassandraOnline, cassandraLatency) = cassandraPingTask.Result;
        var (graphOnline, graphLatency, nodeCount, relCount) = graphMetricsTask.Result;
        var (redisOnline, redisLatency, redisKeys, redisMem, redisLeaderboard) = redisStatsTask.Result;
        var (cacheHits, cacheMisses, cacheHitRate) = cacheMetricsTask.Result;
        var cassandraLogs = cassandraLogsTask.Result;
        var cassandraBreakdown = cassandraBreakdownTask.Result;
        var movieRefs = movieRefsTask.Result;
        var userRefs = userRefsTask.Result;

        var movieMap = new Dictionary<string, string>();
        var slugMap = new Dictionary<string, string>();
        foreach (var m in movieRefs)
        {
            if (!string.IsNullOrWhiteSpace(m.Id)) movieMap[m.Id] = m.Title;
            if (!string.IsNullOrWhiteSpace(m.Slug)) slugMap[m.Slug] = m.Title;
        }

        var userMap = new Dictionary<string, string>();
        foreach (var u in userRefs)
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

        ViewBag.MongoOnline = mongoOnline;
        ViewBag.MongoLatency = mongoLatency;
        ViewBag.RedisOnline = redisOnline;
        ViewBag.RedisLatency = redisLatency;
        ViewBag.CassandraOnline = cassandraOnline;
        ViewBag.CassandraLatency = cassandraLatency;
        ViewBag.GraphOnline = graphOnline;
        ViewBag.GraphLatency = graphLatency;

        ViewBag.MongoMovies = moviesCountTask.Result;
        ViewBag.MongoUsers = usersCountTask.Result;
        ViewBag.MongoReviews = reviewsCountTask.Result;
        ViewBag.GraphNodes = nodeCount;
        ViewBag.GraphRels = relCount;
        ViewBag.RedisKeys = redisKeys;
        ViewBag.RedisMem = redisMem;
        ViewBag.CacheHits = cacheHits;
        ViewBag.CacheMisses = cacheMisses;
        ViewBag.CacheHitRate = cacheHitRate;
        ViewBag.CassandraBreakdown = cassandraBreakdown;

        var validLeaderboard = new List<(string Movie, double Score)>();
        var staleMembers = new List<string>();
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
                staleMembers.Add(item.MovieId);
            }
        }

        if (redisOnline && staleMembers.Count > 0)
        {
            await SafeAsync(() => Task.WhenAll(staleMembers.Select(cache.RemoveLeaderboardMemberAsync)));
        }

        if (redisOnline && validLeaderboard.Count < 5 && movieRefs.Count > 0)
        {
            var topFromDb = movieRefs.OrderByDescending(x => x.ViewCount).Take(10).ToList();
            await SafeAsync(() => cache.SyncLeaderboardAsync(topFromDb.Select(x => (x.Id, x.ViewCount))));
            validLeaderboard = topFromDb.Select(x => (x.Title, (double)x.ViewCount)).ToList();
        }

        ViewBag.RedisLeaderboard = validLeaderboard.Take(10).ToList();
        ViewBag.CassandraLogs = enrichedCassandraLogs;
        ViewBag.SelectedMonth = string.IsNullOrWhiteSpace(month) ? DateTime.UtcNow.ToString("yyyy-MM") : month;
        ViewBag.SelectedAction = actionFilter ?? "";
        ViewBag.KnownActions = ActivityService.KnownActions;

        return View();
    }

    [HttpGet("hieu-nang")]
    public async Task<IActionResult> Benchmark(int? n = null)
    {
        var model = n.HasValue
            ? await benchmark.RunAsync(n.Value)
            : new BenchmarkPageModel { SyntheticCount = await benchmark.GetSyntheticCountAsync(), Iterations = 50 };
        return View(model);
    }

    [HttpPost("hieu-nang/sinh-du-lieu")]
    public async Task<IActionResult> SeedBenchmark()
    {
        try
        {
            var count = await benchmark.SeedSyntheticAsync();
            Flash($"Đã sinh {count:N0} bản ghi vào collection {BenchmarkService.SyntheticCollection} kèm index {{published:1, viewCount:-1}}.");
        }
        catch (Exception ex)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = $"Không sinh được dữ liệu thử nghiệm: {ex.Message}";
        }
        return Redirect("/admin/hieu-nang");
    }

    [HttpPost("he-thong/xoa-cache")]
    public async Task<IActionResult> FlushCache()
    {
        var deleted = await cache.ClearCacheKeysAsync();
        Flash($"Đã làm sạch {deleted} key bộ nhớ đệm (cache:*) trên Redis mà vẫn bảo toàn OTP và bảng xếp hạng!");
        return Redirect("/admin/he-thong");
    }

    private static Movie ToMovie(MovieInput input) { var movie = new Movie(); Apply(movie, input); return movie; }
    private static void Apply(Movie movie, MovieInput input)
    {
        movie.Title = TextHelper.Clean(input.Title, 200); movie.ReleaseYear = input.ReleaseYear; movie.RuntimeMinutes = input.RuntimeMinutes; movie.Type = input.Type == "series" ? "series" : "movie";
        movie.Genres = TextHelper.ParseList(input.Genres); movie.Director = TextHelper.Clean(input.Director, 200); movie.Cast = TextHelper.ParseList(input.Cast).Select(x => new Person { Name = x }).ToList();
        movie.Summary = TextHelper.Clean(input.Summary, 5000); movie.PosterUrl = TextHelper.CleanUrl(input.PosterUrl, 1000); movie.BannerUrl = TextHelper.CleanUrl(input.BannerUrl, 1000); movie.TrailerUrl = TextHelper.CleanUrl(input.TrailerUrl, 1000); movie.Published = input.Published; movie.UpdatedAt = DateTime.UtcNow;
    }
    private async Task SafeAsync(Func<Task> action) { try { await action(); } catch (Exception ex) { logger.LogWarning(ex, "Dịch vụ NoSQL phụ trợ tạm thời không khả dụng"); } }
    private void Flash(string message) { TempData["FlashType"] = "success"; TempData["FlashMessage"] = message; }
    private IActionResult Error404(string message) { Response.StatusCode = 404; return View("~/Views/Shared/Error.cshtml", (Status: 404, Message: message)); }
}
