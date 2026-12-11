using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Services;
using VietFilm.ViewModels;

namespace VietFilm.Controllers;

public sealed class HomeController(
    MongoContext db,
    MovieService movies,
    CacheService cache,
    GraphService graph,
    ActivityService activity,
    ILogger<HomeController> logger) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        HomePublicCache? publicData = null;
        try { publicData = await cache.GetAsync<HomePublicCache>("cache:home"); }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể đọc cache trang chủ"); }

        if (publicData is null)
        {
            var featuredTask = db.Movies.Find(x => x.Published).SortByDescending(x => x.AverageRating).ThenByDescending(x => x.ReviewCount).Limit(5).ToListAsync();
            var latestTask = db.Movies.Find(x => x.Published).SortByDescending(x => x.CreatedAt).Limit(8).ToListAsync();
            await Task.WhenAll(featuredTask, latestTask);
            publicData = new HomePublicCache { Featured = featuredTask.Result, Latest = latestTask.Result };
            try { await cache.SetAsync("cache:home", publicData, TimeSpan.FromMinutes(5)); }
            catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi cache trang chủ"); }
        }

        var recommended = await movies.RecommendationsAsync(User.FindFirst("id")?.Value);
        return View(new HomeViewModel { Featured = publicData.Featured, Latest = publicData.Latest, Recommended = recommended });
    }

    [HttpGet("health"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Health()
    {
        var mongoTask = db.PingAsync(HttpContext.RequestAborted);
        var redisTask = cache.PingAsync();
        var cassandraTask = activity.PingAsync();
        var neo4jTask = graph.PingAsync();
        await Task.WhenAll(mongoTask, redisTask, cassandraTask, neo4jTask);

        var allOnline = mongoTask.Result.Online && redisTask.Result.Online && cassandraTask.Result.Online && neo4jTask.Result.Online;
        return Json(new
        {
            status = allOnline ? "ok" : "degraded",
            time = DateTime.UtcNow,
            databases = new
            {
                mongodb = new { online = mongoTask.Result.Online, latencyMs = mongoTask.Result.LatencyMs },
                redis = new { online = redisTask.Result.Online, latencyMs = redisTask.Result.LatencyMs },
                cassandra = new { online = cassandraTask.Result.Online, latencyMs = cassandraTask.Result.LatencyMs },
                neo4j = new { online = neo4jTask.Result.Online, latencyMs = neo4jTask.Result.LatencyMs }
            }
        });
    }

    [HttpGet("loi/{statusCode:int}")]
    public IActionResult Error(int statusCode)
    {
        Response.StatusCode = statusCode;
        var message = statusCode switch { 403 => "Bạn không có quyền truy cập nội dung này.", 404 => "Không tìm thấy nội dung yêu cầu.", _ => "Đã xảy ra lỗi hệ thống. Vui lòng thử lại." };
        return View("Error", (Status: statusCode, Message: message));
    }
}
