using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Neo4j.Driver;
using StackExchange.Redis;
using VietFilm.Infrastructure;
using VietFilm.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 10_485_760);

builder.Services.Configure<DatabaseSettings>(builder.Configuration.GetSection("Databases"));
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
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
    return ConnectionMultiplexer.Connect(config);
});
builder.Services.AddSingleton<IDriver>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
    return GraphDatabase.Driver(settings.Neo4jUri, AuthTokens.Basic(settings.Neo4jUser, settings.Neo4jPassword));
});
builder.Services.AddSingleton<CassandraContext>();
builder.Services.AddScoped<MovieService>();
builder.Services.AddScoped<CacheService>();
builder.Services.AddScoped<GraphService>();
builder.Services.AddScoped<ActivityService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddHostedService<DatabaseInitializer>();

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

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
