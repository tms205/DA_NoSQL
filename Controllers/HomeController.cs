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
    ActivityService activity) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        var publicData = await cache.GetOrCreateAsync(MovieService.HomeCacheKey, TimeSpan.FromMinutes(5), movies.LoadHomePublicAsync);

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
