using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.Services;
using VietFilm.Utilities;

namespace VietFilm.Controllers;

public sealed class MoviesController(MongoContext db, MovieService movies, CacheService cache, ActivityService activity, GraphService graph, ILogger<MoviesController> logger) : Controller
{
    [HttpGet("phim")]
    public async Task<IActionResult> Index(string? q, string? genre, int? year, string? sort, int page = 1)
    {
        var userId = User.FindFirst("id")?.Value;
        if (!string.IsNullOrWhiteSpace(q)) await SafeAsync(() => cache.RememberSearchAsync(userId, TextHelper.Clean(q, 100)));
        var model = await movies.ListAsync(q, genre, year, sort, page, userId);
        return View(model);
    }

    [HttpGet("kham-pha-do-thi")]
    public async Task<IActionResult> GraphExplorer(string? from = null, string? to = null)
    {
        var peopleTask = graph.GetAllPeopleNamesAsync();
        var influencersTask = graph.GetTopInfluencersAsync(10);
        var searched = !string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(to);
        var pathTask = searched
            ? graph.FindShortestPathAsync(from!, to!)
            : Task.FromResult<List<VietFilm.ViewModels.GraphPathStep>>([]);

        await Task.WhenAll(peopleTask, influencersTask, pathTask);
        return View(new VietFilm.ViewModels.GraphExplorerViewModel
        {
            People = peopleTask.Result,
            FromPerson = from?.Trim() ?? "",
            ToPerson = to?.Trim() ?? "",
            Searched = searched,
            PathSteps = pathTask.Result,
            TopInfluencers = influencersTask.Result
        });
    }

    [HttpGet("phim/{slug}")]
    public async Task<IActionResult> Detail(string slug)
    {
        var model = await movies.DetailAsync(slug, User.FindFirst("id")?.Value);
        if (model is null) return NotFoundView("Phim không tồn tại hoặc chưa được công bố.");
        await db.Movies.UpdateOneAsync(x => x.Id == model.Movie.Id, Builders<Movie>.Update.Inc(x => x.ViewCount, 1));
        await SafeAsync(() => cache.RecordMovieViewAsync(model.Movie.Id));
        await activity.LogMovieViewAsync(User.FindFirst("id")?.Value, model.Movie.Id);
        if (User.Identity?.IsAuthenticated == true) await SafeAsync(() => graph.RecordPreferenceAsync(User.FindFirst("id")!.Value, model.Movie.Id, "VIEWED"));
        return View(model);
    }

    [Authorize, HttpPost("phim/{id}/yeu-thich")]
    public async Task<IActionResult> Favorite(string id)
    {
        if (!ObjectId.TryParse(id, out var movieId)) return NotFoundView("Không tìm thấy phim.");
        var movie = await db.Movies.Find(x => x.Id == id).FirstOrDefaultAsync();
        var userId = User.FindFirst("id")!.Value;
        var user = await db.Users.Find(x => x.Id == userId).FirstOrDefaultAsync();
        if (movie is null || user is null) return NotFoundView("Không tìm thấy phim.");
        var exists = user.FavoriteMovieIds.Contains(movieId);
        var update = exists ? Builders<User>.Update.Pull(x => x.FavoriteMovieIds, movieId) : Builders<User>.Update.AddToSet(x => x.FavoriteMovieIds, movieId);
        await db.Users.UpdateOneAsync(x => x.Id == userId, update);
        await SafeAsync(() => exists ? graph.RemoveLikeAsync(userId, id) : graph.RecordPreferenceAsync(userId, id, "LIKES"));
        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = exists ? "Đã bỏ khỏi danh sách yêu thích." : "Đã thêm vào danh sách yêu thích.";
        return Redirect($"/phim/{movie.Slug}");
    }

    [Authorize, HttpPost("phim/{id}/danh-gia")]
    public async Task<IActionResult> Review(string id, int rating, string? title, string? content)
    {
        if (!ObjectId.TryParse(id, out var movieId)) return NotFoundView("Không tìm thấy phim.");
        var movie = await db.Movies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (movie is null) return NotFoundView("Không tìm thấy phim.");
        content = TextHelper.Clean(content, 2000);
        if (rating is < 1 or > 5 || content.Length < 3)
        {
            TempData["FlashType"] = "danger"; TempData["FlashMessage"] = "Đánh giá phải có 1-5 sao và nội dung từ 3 ký tự.";
            return Redirect($"/phim/{movie.Slug}");
        }
        var userId = ObjectId.Parse(User.FindFirst("id")!.Value);
        var update = Builders<Review>.Update.Set(x => x.Rating, rating).Set(x => x.Title, TextHelper.Clean(title, 120)).Set(x => x.Content, content)
            .Set(x => x.Status, "pending").Set(x => x.ModeratedBy, null).Set(x => x.ModeratedAt, null).Set(x => x.UpdatedAt, DateTime.UtcNow).SetOnInsert(x => x.CreatedAt, DateTime.UtcNow);
        await db.Reviews.UpdateOneAsync(x => x.MovieId == movieId && x.UserId == userId, update, new UpdateOptions { IsUpsert = true });
        await movies.RecalculateRatingAsync(movieId);
        await activity.LogAsync(userId.ToString(), "SUBMIT_REVIEW", id, new { rating });
        await SafeAsync(() => graph.RecordPreferenceAsync(userId.ToString(), id, "RATED", rating));
        TempData["FlashType"] = "success"; TempData["FlashMessage"] = "Đánh giá đã gửi và đang chờ quản trị viên duyệt.";
        return Redirect($"/phim/{movie.Slug}");
    }

    [Authorize, HttpPost("danh-gia/{id}/xoa")]
    public async Task<IActionResult> DeleteReview(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return Redirect("/tai-khoan");
        var userId = User.FindFirst("id")!.Value;
        var review = await db.Reviews.FindOneAndDeleteAsync(x => x.Id == id && x.UserId == ObjectId.Parse(userId));
        if (review is not null)
        {
            await movies.RecalculateRatingAsync(review.MovieId);
            await SafeAsync(() => graph.RemoveRatingAsync(userId, review.MovieId.ToString()));
        }
        TempData["FlashType"] = "success"; TempData["FlashMessage"] = "Đã xóa đánh giá.";
        return Redirect("/tai-khoan");
    }

    private IActionResult NotFoundView(string message) { Response.StatusCode = 404; return View("~/Views/Shared/Error.cshtml", (Status: 404, Message: message)); }
    private async Task SafeAsync(Func<Task> action) { try { await action(); } catch (Exception ex) { logger.LogWarning(ex, "Dịch vụ NoSQL phụ trợ tạm thời không khả dụng"); } }
}
