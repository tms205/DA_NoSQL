using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.Services;
using VietFilm.Utilities;
using VietFilm.ViewModels;

namespace VietFilm.Controllers;

public sealed class AuthController(MongoContext db, ActivityService activity, CacheService cache, EmailService emailService, ILogger<AuthController> logger) : Controller
{
    private const int MaxOtpAttempts = 5;
    private const int MaxLoginAttempts = 10;
    public const string ForgotPasswordSentMessage = "Nếu email này đã đăng ký, mã OTP khôi phục đã được gửi tới hộp thư (kiểm tra cả thư mục Spam).";

    [HttpGet("dang-nhap")]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginInput());
    }

    [HttpPost("dang-nhap")]
    public async Task<IActionResult> Login(LoginInput input, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(input);
        var identity = TextHelper.Clean(input.Identity, 120).ToLowerInvariant();

        if (await cache.GetLoginAttemptsAsync(identity) >= MaxLoginAttempts)
        {
            ModelState.AddModelError("", "Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau 15 phút.");
            return View(input);
        }

        var user = await db.Users.Find(x => x.Username == identity || x.Email == identity).FirstOrDefaultAsync();
        if (user is null || !BCrypt.Net.BCrypt.Verify(input.Password, user.PasswordHash))
        {
            await cache.RecordFailedLoginAsync(identity);
            ModelState.AddModelError("", "Tên đăng nhập hoặc mật khẩu không đúng.");
            return View(input);
        }
        if (user.Status != "active")
        {
            ModelState.AddModelError("", "Tài khoản đang bị khóa.");
            return View(input);
        }
        await cache.ResetLoginAttemptsAsync(identity);
        await SignInAsync(user);
        await activity.LogAsync(user.Id, "LOGIN");
        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = $"Xin chào {user.FullName}.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return Redirect(user.Role == "admin" ? "/admin" : "/");
    }

    [HttpGet("dang-ky")]
    public IActionResult Register() => View(new RegisterInput());

    [HttpPost("dang-ky")]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var username = TextHelper.Clean(input.Username, 40).ToLowerInvariant();
        var email = TextHelper.Clean(input.Email, 120).ToLowerInvariant();
        if (await db.Users.Find(x => x.Username == username || x.Email == email).AnyAsync())
        {
            ModelState.AddModelError("", "Tên đăng nhập hoặc email đã tồn tại.");
            return View(input);
        }

        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("register", email);
        if (cooldown > 0)
        {
            ModelState.AddModelError("", $"Mã OTP đã được gửi trước đó. Vui lòng đợi {cooldown} giây nữa trước khi gửi lại yêu cầu.");
            return View(input);
        }

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(input.Password, 12);
        var pending = new PendingRegistration
        {
            Username = username,
            Email = email,
            FullName = TextHelper.Clean(input.FullName, 100),
            PasswordHash = passwordHash
        };

        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        try
        {
            await cache.SetRegisterDataAsync(email, pending, TimeSpan.FromMinutes(10));
            await cache.SetRegisterOtpAsync(email, otp, TimeSpan.FromMinutes(5));
            await cache.ResetOtpAttemptsAsync("register", email);
            await emailService.SendRegisterOtpEmailAsync(email, otp, pending.FullName);
            await cache.SetOtpCooldownAsync("register", email, TimeSpan.FromSeconds(60));
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = $"Mã OTP xác thực đã được gửi tới email {email}. Vui lòng nhập mã để kích hoạt tài khoản.";
            return Redirect($"/xac-thuc-dang-ky?email={Uri.EscapeDataString(email)}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể gửi OTP đăng ký tới {Email}", email);
            ModelState.AddModelError("", "Không thể gửi email OTP kích hoạt. Vui lòng kiểm tra cấu hình SMTP hoặc Redis và thử lại sau.");
            return View(input);
        }
    }

    [HttpGet("xac-thuc-dang-ky")]
    public async Task<IActionResult> VerifyRegisterOtp(string? email = null)
    {
        if (string.IsNullOrWhiteSpace(email)) return Redirect("/dang-ky");
        var cleanEmail = TextHelper.Clean(email, 120).ToLowerInvariant();
        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("register", cleanEmail);
        ViewBag.CooldownSeconds = cooldown;
        return View(new VerifyRegisterOtpInput { Email = cleanEmail });
    }

    [HttpPost("xac-thuc-dang-ky")]
    public async Task<IActionResult> VerifyRegisterOtp(VerifyRegisterOtpInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var email = TextHelper.Clean(input.Email, 120).ToLowerInvariant();

        var cachedOtp = await cache.GetRegisterOtpAsync(email);
        if (string.IsNullOrWhiteSpace(cachedOtp))
        {
            ModelState.AddModelError("Otp", "Mã OTP đã hết hạn hoặc chưa được tạo. Vui lòng yêu cầu gửi lại mã.");
            return View(input);
        }

        if (cachedOtp != input.Otp.Trim())
        {
            var attempts = await cache.IncrementOtpAttemptsAsync("register", email, TimeSpan.FromMinutes(5));
            if (attempts >= MaxOtpAttempts)
            {
                await cache.DeleteRegisterOtpAsync(email);
                ModelState.AddModelError("Otp", "Bạn đã nhập sai OTP quá 5 lần. Mã OTP đã bị hủy, vui lòng gửi lại mã mới.");
                return View(input);
            }
            ModelState.AddModelError("Otp", $"Mã OTP không chính xác (còn {MaxOtpAttempts - attempts} lần thử).");
            return View(input);
        }

        var pending = await cache.GetRegisterDataAsync<PendingRegistration>(email);
        if (pending is null)
        {
            ModelState.AddModelError("", "Phiên đăng ký đã hết hạn (quá 10 phút). Vui lòng thực hiện đăng ký lại.");
            return View(input);
        }

        if (await db.Users.Find(x => x.Username == pending.Username || x.Email == pending.Email).AnyAsync())
        {
            ModelState.AddModelError("", "Tên đăng nhập hoặc email này vừa được đăng ký bởi người khác.");
            return View(input);
        }

        var user = new User
        {
            Username = pending.Username,
            Email = pending.Email,
            FullName = pending.FullName,
            PasswordHash = pending.PasswordHash,
            Role = "user",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await db.Users.InsertOneAsync(user);
        await cache.DeleteRegisterOtpAsync(email);
        await cache.DeleteRegisterDataAsync(email);
        await cache.ResetOtpAttemptsAsync("register", email);

        await SignInAsync(user);
        await activity.LogAsync(user.Id, "REGISTER");

        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = $"Chúc mừng {user.FullName}, tài khoản đã được kích hoạt thành công!";
        return Redirect("/");
    }

    [HttpPost("gui-lai-otp-dang-ky")]
    public async Task<IActionResult> ResendRegisterOtp(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return Redirect("/dang-ky");
        var cleanEmail = TextHelper.Clean(email, 120).ToLowerInvariant();
        var pending = await cache.GetRegisterDataAsync<PendingRegistration>(cleanEmail);
        if (pending is null)
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Phiên đăng ký đã hết hạn. Vui lòng đăng ký lại.";
            return Redirect("/dang-ky");
        }

        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("register", cleanEmail);
        if (cooldown > 0)
        {
            TempData["FlashType"] = "warning";
            TempData["FlashMessage"] = $"Vui lòng đợi {cooldown} giây nữa trước khi gửi lại mã OTP mới.";
            return Redirect($"/xac-thuc-dang-ky?email={Uri.EscapeDataString(cleanEmail)}");
        }

        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        try
        {
            await cache.SetRegisterDataAsync(cleanEmail, pending, TimeSpan.FromMinutes(10));
            await cache.SetRegisterOtpAsync(cleanEmail, otp, TimeSpan.FromMinutes(5));
            await cache.ResetOtpAttemptsAsync("register", cleanEmail);
            await emailService.SendRegisterOtpEmailAsync(cleanEmail, otp, pending.FullName);
            await cache.SetOtpCooldownAsync("register", cleanEmail, TimeSpan.FromSeconds(60));
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = $"Đã gửi lại mã OTP kích hoạt mới tới email {cleanEmail}.";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể gửi lại OTP đăng ký tới {Email}", cleanEmail);
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Không thể gửi lại email OTP. Vui lòng thử lại sau.";
        }

        return Redirect($"/xac-thuc-dang-ky?email={Uri.EscapeDataString(cleanEmail)}");
    }

    [HttpGet("quen-mat-khau")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordInput());

    [HttpPost("quen-mat-khau")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var email = TextHelper.Clean(input.Email, 120).ToLowerInvariant();
        var user = await db.Users.Find(x => x.Email == email).FirstOrDefaultAsync();
        if (user is null)
        {
            // Same response as a real account so the form cannot be used to discover registered emails.
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = ForgotPasswordSentMessage;
            return Redirect($"/xac-thuc-otp?email={Uri.EscapeDataString(email)}");
        }

        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("forgot", email);
        if (cooldown > 0)
        {
            ModelState.AddModelError("", $"Mã OTP khôi phục đã được gửi. Vui lòng đợi {cooldown} giây nữa trước khi yêu cầu lại.");
            return View(input);
        }

        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        try
        {
            await cache.SetOtpAsync(email, otp, TimeSpan.FromMinutes(5));
            await cache.ResetOtpAttemptsAsync("forgot", email);
            await emailService.SendOtpEmailAsync(email, otp);
            await cache.SetOtpCooldownAsync("forgot", email, TimeSpan.FromSeconds(60));
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = ForgotPasswordSentMessage;
            return Redirect($"/xac-thuc-otp?email={Uri.EscapeDataString(email)}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể gửi OTP khôi phục mật khẩu tới {Email}", email);
            ModelState.AddModelError("", "Không thể gửi email OTP khôi phục mật khẩu. Vui lòng kiểm tra cấu hình SMTP hoặc Redis và thử lại sau.");
            return View(input);
        }
    }

    [HttpGet("xac-thuc-otp")]
    public async Task<IActionResult> VerifyOtp(string? email = null)
    {
        var cleanEmail = TextHelper.Clean(email ?? "", 120).ToLowerInvariant();
        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("forgot", cleanEmail);
        ViewBag.CooldownSeconds = cooldown;
        return View(new VerifyOtpInput { Email = cleanEmail });
    }

    [HttpPost("gui-lai-otp-quen-mat-khau")]
    public async Task<IActionResult> ResendForgotOtp(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return Redirect("/quen-mat-khau");
        var cleanEmail = TextHelper.Clean(email, 120).ToLowerInvariant();
        var user = await db.Users.Find(x => x.Email == cleanEmail).FirstOrDefaultAsync();
        if (user is null)
        {
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = ForgotPasswordSentMessage;
            return Redirect($"/xac-thuc-otp?email={Uri.EscapeDataString(cleanEmail)}");
        }

        var cooldown = await cache.GetOtpCooldownRemainingSecondsAsync("forgot", cleanEmail);
        if (cooldown > 0)
        {
            TempData["FlashType"] = "warning";
            TempData["FlashMessage"] = $"Vui lòng đợi {cooldown} giây nữa trước khi gửi lại mã OTP mới.";
            return Redirect($"/xac-thuc-otp?email={Uri.EscapeDataString(cleanEmail)}");
        }

        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        try
        {
            await cache.SetOtpAsync(cleanEmail, otp, TimeSpan.FromMinutes(5));
            await cache.ResetOtpAttemptsAsync("forgot", cleanEmail);
            await emailService.SendOtpEmailAsync(cleanEmail, otp);
            await cache.SetOtpCooldownAsync("forgot", cleanEmail, TimeSpan.FromSeconds(60));
            TempData["FlashType"] = "success";
            TempData["FlashMessage"] = $"Đã gửi lại mã xác thực OTP mới tới email {cleanEmail}.";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể gửi lại OTP khôi phục mật khẩu tới {Email}", cleanEmail);
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Không thể gửi lại email OTP. Vui lòng thử lại sau.";
        }

        return Redirect($"/xac-thuc-otp?email={Uri.EscapeDataString(cleanEmail)}");
    }

    [HttpPost("xac-thuc-otp")]
    public async Task<IActionResult> VerifyOtp(VerifyOtpInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var email = TextHelper.Clean(input.Email, 120).ToLowerInvariant();

        var cachedOtp = await cache.GetOtpAsync(email);
        if (string.IsNullOrWhiteSpace(cachedOtp))
        {
            ModelState.AddModelError("Otp", "Mã OTP đã hết hạn hoặc chưa được tạo. Vui lòng yêu cầu gửi lại mã.");
            return View(input);
        }

        if (cachedOtp != input.Otp.Trim())
        {
            var attempts = await cache.IncrementOtpAttemptsAsync("forgot", email, TimeSpan.FromMinutes(5));
            if (attempts >= MaxOtpAttempts)
            {
                await cache.DeleteOtpAsync(email);
                ModelState.AddModelError("Otp", "Bạn đã nhập sai OTP quá 5 lần. Mã OTP đã bị hủy, vui lòng yêu cầu gửi lại mã mới.");
                return View(input);
            }
            ModelState.AddModelError("Otp", $"Mã OTP không chính xác (còn {MaxOtpAttempts - attempts} lần thử).");
            return View(input);
        }

        await cache.DeleteOtpAsync(email);
        await cache.ResetOtpAttemptsAsync("forgot", email);
        var resetToken = Guid.NewGuid().ToString("N");
        await cache.SetResetTokenAsync(resetToken, email, TimeSpan.FromMinutes(10));

        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = "Mã OTP chính xác! Vui lòng thiết lập mật khẩu mới.";
        return Redirect($"/dat-lai-mat-khau?token={resetToken}");
    }

    [HttpGet("dat-lai-mat-khau")]
    public async Task<IActionResult> ResetPassword(string? token = null)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Phiên đặt lại mật khẩu không hợp lệ.";
            return Redirect("/quen-mat-khau");
        }

        var email = await cache.GetEmailByResetTokenAsync(token);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["FlashType"] = "danger";
            TempData["FlashMessage"] = "Phiên đặt lại mật khẩu đã hết hạn (quá 10 phút). Vui lòng yêu cầu lại mã OTP.";
            return Redirect("/quen-mat-khau");
        }

        return View(new ResetPasswordInput { Token = token, Email = email });
    }

    [HttpPost("dat-lai-mat-khau")]
    public async Task<IActionResult> ResetPassword(ResetPasswordInput input)
    {
        if (!ModelState.IsValid) return View(input);

        var email = await cache.ConsumeResetTokenAsync(input.Token);
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("", "Phiên đặt lại mật khẩu đã hết hạn hoặc không hợp lệ. Vui lòng thực hiện lại.");
            return View(input);
        }

        var user = await db.Users.Find(x => x.Email == email).FirstOrDefaultAsync();
        if (user is null)
        {
            ModelState.AddModelError("", "Tài khoản không tồn tại.");
            return View(input);
        }

        var newHash = BCrypt.Net.BCrypt.HashPassword(input.NewPassword, 12);
        await db.Users.UpdateOneAsync(
            x => x.Id == user.Id,
            Builders<User>.Update
                .Set(x => x.PasswordHash, newHash)
                .Set(x => x.UpdatedAt, DateTime.UtcNow)
        );

        await activity.LogAsync(user.Id, "RESET_PASSWORD");

        TempData["FlashType"] = "success";
        TempData["FlashMessage"] = "Đổi mật khẩu thành công! Bạn có thể đăng nhập bằng mật khẩu mới ngay.";
        return Redirect("/dang-nhap");
    }

    [HttpPost("dang-xuat")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/");
    }

    private async Task SignInAsync(User user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim("id", user.Id),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim("username", user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties { IsPersistent = true });
    }
}
