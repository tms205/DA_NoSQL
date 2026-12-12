using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Neo4j.Driver;
using StackExchange.Redis;
using VietFilm.Infrastructure;
using VietFilm.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 10_485_760);

builder.Services.Configure<DatabaseSettings>(builder.Configuration.GetSection("Databases"));
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<EmailSettings>(settings => settings.ApplySmtpOverrides(builder.Configuration));
var keyDirectory = builder.Configuration["DataProtection:KeyPath"] ?? Path.Combine(builder.Environment.ContentRootPath, ".keys");
Directory.CreateDirectory(keyDirectory);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keyDirectory)).SetApplicationName("VietFilm");
builder.Services.AddSingleton(sp =>
{
    var settings = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
    return new MongoClient(settings.MongoConnection).GetDatabase(settings.MongoDatabase);
});
builder.Services.AddSingleton<MongoContext>();
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
    var config = ConfigurationOptions.Parse(settings.RedisConnection);
    config.AllowAdmin = true;
    config.AbortOnConnectFail = false;
    config.ConnectTimeout = 3000;
    return ConnectionMultiplexer.Connect(config);
});
builder.Services.AddSingleton<IDriver>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
    // Fail fast when Neo4j is down: the driver's default 30s retry window would stall every page
    // that touches the graph, even though callers already degrade gracefully on errors.
    return GraphDatabase.Driver(settings.Neo4jUri, AuthTokens.Basic(settings.Neo4jUser, settings.Neo4jPassword), o => o
        .WithConnectionTimeout(TimeSpan.FromSeconds(1))
        .WithConnectionAcquisitionTimeout(TimeSpan.FromSeconds(1.5))
        .WithMaxTransactionRetryTime(TimeSpan.FromSeconds(1)));
});
builder.Services.AddSingleton<CassandraContext>();
builder.Services.AddScoped<MovieService>();
builder.Services.AddScoped<CacheService>();
builder.Services.AddScoped<GraphService>();
builder.Services.AddScoped<ActivityService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddScoped<BenchmarkService>();
builder.Services.AddSingleton<NotificationHub>();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddHostedService<DatabaseInitializer>();
builder.Services.AddHostedService<NotificationSubscriber>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/dang-nhap";
        options.AccessDeniedPath = "/loi/403";
        options.Cookie.Name = "VietFilm.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userId = context.Principal?.FindFirst("id")?.Value;
                if (string.IsNullOrWhiteSpace(userId) || !ObjectId.TryParse(userId, out _))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                try
                {
                    var db = context.HttpContext.RequestServices.GetRequiredService<MongoContext>();
                    var user = await db.Users.Find(x => x.Id == userId)
                        .Project(x => new { x.Status, x.Role })
                        .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
                    if (user is null || user.Status != "active")
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                }
                catch
                {
                    // Allow request to proceed cleanly if MongoDB check transiently fails.
                }
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddRouting(options => options.LowercaseUrls = true);

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/loi/500");
    app.UseHsts();
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
