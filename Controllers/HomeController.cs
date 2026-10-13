using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Services;
using VietFilm.ViewModels;

namespace VietFilm.Controllers;

public sealed class HomeController(MongoContext db, MovieService movies, CacheService cache, ILogger<HomeController> logger) : Controller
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

        var recommendedTask = movies.RecommendationsAsync(User.FindFirst("id")?.Value);
        await recommendedTask;
        return View(new HomeViewModel { Featured = publicData.Featured, Latest = publicData.Latest, Recommended = recommendedTask.Result });
    }

    [HttpGet("health"), IgnoreAntiforgeryToken]
    public IActionResult Health() => Json(new { status = "ok", time = DateTime.UtcNow });

    [HttpGet("loi/{statusCode:int}")]
    public IActionResult Error(int statusCode)
    {
        Response.StatusCode = statusCode;
        var message = statusCode switch { 403 => "Bạn không có quyền truy cập nội dung này.", 404 => "Không tìm thấy nội dung yêu cầu.", _ => "Đã xảy ra lỗi hệ thống. Vui lòng thử lại." };
        return View("Error", (Status: statusCode, Message: message));
    }
}
