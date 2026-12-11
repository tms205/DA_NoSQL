using System.ComponentModel.DataAnnotations;
using VietFilm.Models;

namespace VietFilm.ViewModels;

public sealed class HomeViewModel
{
    public List<Movie> Featured { get; init; } = [];
    public List<Movie> Latest { get; init; } = [];
    public List<Movie> Recommended { get; init; } = [];
}

public sealed class HomePublicCache
{
    public List<Movie> Featured { get; set; } = [];
    public List<Movie> Latest { get; set; } = [];
}

public sealed class MovieListViewModel
{
    public List<Movie> Items { get; init; } = [];
    public List<string> Genres { get; init; } = [];
    public List<string> RecentSearches { get; init; } = [];
    public string Query { get; init; } = "";
    public string Genre { get; init; } = "";
    public int? Year { get; init; }
    public string Sort { get; init; } = "newest";
    public int Page { get; init; } = 1;
    public int Pages { get; init; } = 1;
    public long Total { get; init; }
}

public sealed class ReviewDisplay
{
    public required Review Review { get; init; }
    public User? User { get; init; }
    public Movie? Movie { get; init; }
}

public sealed class MovieDetailCacheItem
{
    public string MovieId { get; set; } = "";
    public string Reason { get; set; } = "";
}

public sealed class MovieDetailPublicCache
{
    public List<MovieDetailCacheItem> Related { get; set; } = [];
}

public sealed class MovieDetailViewModel
{
    public required Movie Movie { get; init; }
    public List<ReviewDisplay> Reviews { get; init; } = [];
    public Review? UserReview { get; init; }
    public bool IsFavorite { get; init; }
    public List<(Movie Movie, string Reason)> GraphRecommendations { get; set; } = [];
    public List<(string DateLabel, int Views)> DailyViews { get; init; } = [];
}

public sealed class AccountViewModel
{
    public required User User { get; init; }
    public List<Movie> Favorites { get; init; } = [];
    public List<ReviewDisplay> Reviews { get; init; } = [];
    public List<EnrichedActivityLog> RecentActivities { get; init; } = [];
    public ChangePasswordInput ChangePassword { get; set; } = new();
}

public sealed class ChangePasswordInput
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu mới phải có ít nhất 8 ký tự.")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class ForgotPasswordInput
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = "";
}

public sealed class VerifyOtpInput
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mã OTP.")]
    [StringLength(6, MinimumLength = 6, ErrorMessage = "Mã OTP gồm 6 chữ số.")]
    public string Otp { get; set; } = "";
}

public sealed class ResetPasswordInput
{
    [Required(ErrorMessage = "Phiên xác thực không hợp lệ.")]
    public string Token { get; set; } = "";

    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu mới phải có ít nhất 8 ký tự.")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class LoginInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập hoặc email.")]
    public string Identity { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    public string Password { get; set; } = "";
}

public sealed class RegisterInput
{
    [Required, StringLength(40, MinimumLength = 3)] public string Username { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp.")] public string ConfirmPassword { get; set; } = "";
}

public sealed class VerifyRegisterOtpInput
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mã OTP.")]
    [StringLength(6, MinimumLength = 6, ErrorMessage = "Mã OTP gồm 6 chữ số.")]
    public string Otp { get; set; } = "";
}

public sealed class PendingRegistration
{
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

public sealed class MovieInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên phim.")] public string Title { get; set; } = "";
    [Range(1950, 2100, ErrorMessage = "Năm phát hành từ 1950 đến 2100.")] public int ReleaseYear { get; set; } = DateTime.UtcNow.Year;
    [Range(1, 10000, ErrorMessage = "Thời lượng phim phải lớn hơn 0.")] public int RuntimeMinutes { get; set; } = 100;
    public string Type { get; set; } = "movie";
    [Required(ErrorMessage = "Vui lòng nhập thể loại phim.")] public string Genres { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập đạo diễn.")] public string Director { get; set; } = "";
    public string? Cast { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tóm tắt phim."), StringLength(5000, MinimumLength = 10, ErrorMessage = "Tóm tắt phim phải từ 10 đến 5000 ký tự.")] public string Summary { get; set; } = "";
    public string? PosterUrl { get; set; }
    public string? BannerUrl { get; set; }
    public string? TrailerUrl { get; set; }
    public bool Published { get; set; } = true;
}

public sealed class DashboardViewModel
{
    public long MovieCount { get; init; }
    public long UserCount { get; init; }
    public long ReviewCount { get; init; }
    public long PendingCount { get; init; }
    public List<(string Name, int Count)> ByGenre { get; init; } = [];
    public List<(int Stars, int Count)> RatingDistribution { get; init; } = [];
    public List<Movie> TopMovies { get; init; } = [];
}

public sealed class AdminReviewListViewModel
{
    public List<ReviewDisplay> Items { get; init; } = [];
    public string StatusFilter { get; init; } = "";
    public int Page { get; init; } = 1;
    public int Pages { get; init; } = 1;
    public long Total { get; init; }
}

public sealed class GraphPathStep
{
    public string NodeType { get; init; } = "";
    public string Label { get; init; } = "";
    public string Slug { get; init; } = "";
    public string RelationToNext { get; init; } = "";
}

public sealed class GraphExplorerViewModel
{
    public List<string> People { get; init; } = [];
    public string FromPerson { get; init; } = "";
    public string ToPerson { get; init; } = "";
    public bool Searched { get; init; }
    public List<GraphPathStep> PathSteps { get; init; } = [];
    public List<(string Name, int MovieCount, int DirectedCount, int ActedCount)> TopInfluencers { get; init; } = [];
}
