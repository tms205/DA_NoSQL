using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.Services;
using VietFilm.Utilities;
using VietFilm.ViewModels;

namespace VietFilm.Controllers;

[Authorize]
public sealed class AccountController(MongoContext db, ActivityService activity) : Controller
{
    [HttpGet("tai-khoan")]
    public async Task<IActionResult> Index()
    {
        var id = User.FindFirst("id")?.Value;
        if (string.IsNullOrWhiteSpace(id) || !ObjectId.TryParse(id, out var userOid))
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/dang-nhap");
        }

        var user = await db.Users.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (user is null)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/dang-nhap");
        }

        var favoritesTask = user.FavoriteMovieIds.Count == 0
            ? Task.FromResult<List<Movie>>([])
            : db.Movies.Find(Builders<Movie>.Filter.In("_id", user.FavoriteMovieIds)).ToListAsync();
        var reviewsTask = db.Reviews.Find(x => x.UserId == userOid).SortByDescending(x => x.CreatedAt).ToListAsync();
        var activitiesTask = activity.GetUserActivitiesAsync(id, days: 7, limit: 15);

        await Task.WhenAll(favoritesTask, reviewsTask, activitiesTask);

        var reviews = reviewsTask.Result;
        var rawActivities = activitiesTask.Result;

        var referencedMovieIds = reviews.Select(x => x.MovieId)
            .Concat(rawActivities.Where(a => ObjectId.TryParse(a.MovieId, out _)).Select(a => ObjectId.Parse(a.MovieId)))
            .Distinct()
            .ToList();

        var relatedMovies = referencedMovieIds.Count == 0
            ? []
            : await db.Movies.Find(Builders<Movie>.Filter.In("_id", referencedMovieIds)).ToListAsync();
        var movieMap = relatedMovies.ToDictionary(x => x.Id);

        var reviewDisplays = reviews
            .Select(r => new ReviewDisplay { Review = r, User = user, Movie = movieMap.GetValueOrDefault(r.MovieId.ToString()) })
            .ToList();

        var enrichedActivities = rawActivities.Select(a =>
        {
            var title = !string.IsNullOrWhiteSpace(a.MovieId) && movieMap.TryGetValue(a.MovieId, out var m) ? m.Title : "";
            return new EnrichedActivityLog
            {
                EventTime = a.EventTime,
                Action = a.Action,
                UserName = user.FullName,
                MovieTitle = title,
                Details = !string.IsNullOrWhiteSpace(title) ? title : a.Metadata
            };
        }).ToList();

        return View(new AccountViewModel
        {
            User = user,
            Favorites = favoritesTask.Result,
            Reviews = reviewDisplays,
            RecentActivities = enrichedActivities
        });
    }

    [HttpPost("tai-khoan")]
    public async Task<IActionResult> Update(string? fullName, string? avatarUrl, IFormFile? avatarFile, [FromServices] IWebHostEnvironment env)
    {
        var id = User.FindFirst("id")!.Value;
        var name = TextHelper.Clean(fullName, 100);
        if (name.Length < 2)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Họ tên phải có ít nhất 2 ký tự.";
            return Redirect("/tai-khoan");
        }

        var user = await db.Users.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (user is null) return Redirect("/dang-nhap");

        var finalAvatar = TextHelper.CleanUrl(avatarUrl, 1000);
        if (!string.IsNullOrWhiteSpace(avatarUrl) && string.IsNullOrWhiteSpace(finalAvatar))
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Đường dẫn ảnh đại diện không hợp lệ (chỉ chấp nhận http/https hoặc đường dẫn nội bộ).";
            return Redirect("/tai-khoan");
        }

        if (avatarFile is { Length: > 0 })
        {
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            var ext = Path.GetExtension(avatarFile.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext))
            {
                TempData["FlashType"] = "danger";
                TempData["FlashMessage"] = "Chỉ chấp nhận file ảnh (.jpg, .jpeg, .png, .webp, .gif).";
                return Redirect("/tai-khoan");
            }

            if (avatarFile.Length > 5 * 1024 * 1024)
            {
                TempData["FlashType"] = "danger";
                TempData["FlashMessage"] = "Kích thước file ảnh tối đa 5MB.";
                return Redirect("/tai-khoan");
            }

            var webRoot = !string.IsNullOrWhiteSpace(env.WebRootPath) ? env.WebRootPath : Path.Combine(env.ContentRootPath, "wwwroot");
            var uploadDir = Path.Combine(webRoot, "uploads", "avatars");
            Directory.CreateDirectory(uploadDir);

            var fileName = $"{id}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
            var filePath = Path.Combine(uploadDir, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await avatarFile.CopyToAsync(stream);
            }

            finalAvatar = $"/uploads/avatars/{fileName}";
        }
        else if (string.IsNullOrWhiteSpace(finalAvatar))
        {
            finalAvatar = user.AvatarUrl;
        }

        await db.Users.UpdateOneAsync(
            x => x.Id == id,
            Builders<User>.Update
                .Set(x => x.FullName, name)
                .Set(x => x.AvatarUrl, finalAvatar)
                .Set(x => x.UpdatedAt, DateTime.UtcNow)
        );

        // Re-issue auth cookie so the updated display name reflects immediately in the header.
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim("id", user.Id),
            new Claim(ClaimTypes.Name, name),
            new Claim("username", user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties { IsPersistent = true });

        await activity.LogAsync(id, "UPDATE_PROFILE");
        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = "Đã cập nhật hồ sơ thành công.";
        return Redirect("/tai-khoan");
    }

    [HttpPost("tai-khoan/doi-mat-khau")]
    public async Task<IActionResult> ChangePassword(ChangePasswordInput input)
    {
        if (!ModelState.IsValid)
        {
            var err = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage ?? "Dữ liệu không hợp lệ.";
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = err;
            return Redirect("/tai-khoan?tab=password");
        }

        var id = User.FindFirst("id")!.Value;
        var user = await db.Users.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (user is null) return Redirect("/dang-nhap");

        if (!BCrypt.Net.BCrypt.Verify(input.CurrentPassword, user.PasswordHash))
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Mật khẩu hiện tại không chính xác.";
            return Redirect("/tai-khoan?tab=password");
        }

        if (input.NewPassword == input.CurrentPassword)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Mật khẩu mới không được trùng với mật khẩu cũ.";
            return Redirect("/tai-khoan?tab=password");
        }

        var newHash = BCrypt.Net.BCrypt.HashPassword(input.NewPassword, 12);
        await db.Users.UpdateOneAsync(
            x => x.Id == id,
            Builders<User>.Update
                .Set(x => x.PasswordHash, newHash)
                .Set(x => x.UpdatedAt, DateTime.UtcNow)
        );

        await activity.LogAsync(id, "CHANGE_PASSWORD");
        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = "Đổi mật khẩu thành công!";
        return Redirect("/tai-khoan?tab=password");
    }
}
