using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;
using VietFilm.Utilities;

namespace VietFilm.Services;

public sealed class ObjectIdJsonConverter : JsonConverter<ObjectId>
{
    public override ObjectId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (ObjectId.TryParse(str, out var oid)) return oid;
        }
        else if (reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject) break;
            }
        }
        return ObjectId.Empty;
    }

    public override void Write(Utf8JsonWriter writer, ObjectId value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}

public sealed class NullableObjectIdJsonConverter : JsonConverter<ObjectId?>
{
    public override ObjectId? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (ObjectId.TryParse(str, out var oid)) return oid;
        }
        else if (reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject) break;
            }
        }
        return null;
    }

    public override void Write(Utf8JsonWriter writer, ObjectId? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(value.Value.ToString());
        else writer.WriteNullValue();
    }
}

public sealed class BackupInfo
{
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int MovieCount { get; set; }
}

public sealed class BackupSnapshot
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "1.0";
    public List<Movie> Movies { get; set; } = [];
    public List<Review> Reviews { get; set; } = [];
}

public sealed class BackupService(MongoContext db, GraphService graph, CacheService cache, IWebHostEnvironment env, ILogger<BackupService> logger)
{
    private readonly string _backupDir = Path.Combine(env.ContentRootPath, "backups");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new ObjectIdJsonConverter(),
            new NullableObjectIdJsonConverter()
        }
    };

    private void EnsureDir()
    {
        if (!Directory.Exists(_backupDir))
        {
            Directory.CreateDirectory(_backupDir);
        }
    }

    public async Task<string> ExportMoviesJsonAsync()
    {
        var movies = await db.Movies.Find(Builders<Movie>.Filter.Empty).SortBy(x => x.Title).ToListAsync();
        return JsonSerializer.Serialize(movies, JsonOptions);
    }

    private static readonly Dictionary<string, string> DefaultTrailers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mai"] = "https://www.youtube.com/watch?v=IOco8EYgxx4",
        ["dat-rung-phuong-nam"] = "https://www.youtube.com/watch?v=yrMDJduy4wI",
        ["mat-biec"] = "https://www.youtube.com/watch?v=ITlQ0oU7tDA",
        ["hai-phuong"] = "https://www.youtube.com/watch?v=THXPCF6UHh8",
        ["bo-gia"] = "https://www.youtube.com/watch?v=jluSu8Rw6YE",
        ["toi-thay-hoa-vang-tren-co-xanh"] = "https://www.youtube.com/watch?v=wmjiCP6R-7I",
        ["song-lang"] = "https://www.youtube.com/watch?v=7Fo_SD81-08",
        ["tiec-trang-mau"] = "https://www.youtube.com/watch?v=PqNGHKLyPD0",
        ["nha-ba-nu"] = "https://www.youtube.com/watch?v=IkaP0KJWTsQ",
        ["lat-mat-7-mot-dieu-uoc"] = "https://www.youtube.com/watch?v=d1ZHdosjNX8",
        ["em-va-trinh"] = "https://www.youtube.com/watch?v=BoLcxRpylpA",
        ["tro-tan-ruc-ro"] = "https://www.youtube.com/watch?v=Sx0gdaeeGi4",
        ["nguoi-vo-cuoi-cung"] = "https://www.youtube.com/watch?v=cpAESa3yUyw",
        ["rom"] = "https://www.youtube.com/watch?v=NR_CX7zdUUA",
        ["cam"] = "https://www.youtube.com/watch?v=vYNEJubb_DM",
        ["ma-da"] = "https://www.youtube.com/watch?v=l0E3vhaG9i4",
        ["lam-giau-voi-ma"] = "https://www.youtube.com/watch?v=t00odRlJh_A",
        ["gap-lai-chi-bau"] = "https://www.youtube.com/watch?v=3Y4j_lZhtB4",
        ["mua-do"] = "https://www.youtube.com/watch?v=BD6PoZJdt_M"
    };

    private static void NormalizeMovieTrailer(Movie m, Movie? existing = null)
    {
        if (string.IsNullOrWhiteSpace(m.TrailerUrl))
        {
            if (existing is not null && !string.IsNullOrWhiteSpace(existing.TrailerUrl))
            {
                m.TrailerUrl = existing.TrailerUrl;
            }
            else if (DefaultTrailers.TryGetValue(m.Slug, out var def))
            {
                m.TrailerUrl = def;
            }
        }
        else
        {
            var vid = YouTubeHelper.GetVideoId(m.TrailerUrl);
            if (!string.IsNullOrWhiteSpace(vid))
            {
                m.TrailerUrl = $"https://www.youtube.com/watch?v={vid}";
            }
            else if (DefaultTrailers.TryGetValue(m.Slug, out var def))
            {
                m.TrailerUrl = def;
            }
        }
    }

    public async Task<int> ImportMoviesJsonAsync(Stream stream)
    {
        EnsureDir();
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        if (ms.Length == 0) return 0;
        ms.Position = 0;

        List<Movie>? movies = null;
        List<Review>? reviews = null;

        try
        {
            using var doc = await JsonDocument.ParseAsync(ms);
            ms.Position = 0;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                movies = await JsonSerializer.DeserializeAsync<List<Movie>>(ms, JsonOptions);
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                var snapshot = await JsonSerializer.DeserializeAsync<BackupSnapshot>(ms, JsonOptions);
                if (snapshot is not null)
                {
                    movies = snapshot.Movies;
                    reviews = snapshot.Reviews;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi phân tích cú pháp JSON khi nhập phim");
            return 0;
        }

        if (movies is null || movies.Count == 0) return 0;

        var count = 0;
        foreach (var m in movies)
        {
            if (string.IsNullOrWhiteSpace(m.Title)) continue;
            if (string.IsNullOrWhiteSpace(m.Slug)) m.Slug = TextHelper.Slugify(m.Title);
            if (string.IsNullOrWhiteSpace(m.Id) || !ObjectId.TryParse(m.Id, out _))
            {
                m.Id = ObjectId.GenerateNewId().ToString();
            }

            var existing = await db.Movies.Find(x => x.Slug == m.Slug).FirstOrDefaultAsync();
            NormalizeMovieTrailer(m, existing);

            if (existing is null)
            {
                m.CreatedAt = DateTime.UtcNow;
                m.UpdatedAt = DateTime.UtcNow;
                m.Published = true;
                await db.Movies.InsertOneAsync(m);
            }
            else
            {
                m.Id = existing.Id;
                m.CreatedAt = existing.CreatedAt;
                m.UpdatedAt = DateTime.UtcNow;
                m.Published = true;
                if (m.ViewCount == 0 && existing.ViewCount > 0) m.ViewCount = existing.ViewCount;
                if (m.AverageRating == 0 && existing.AverageRating > 0) m.AverageRating = existing.AverageRating;
                if (m.ReviewCount == 0 && existing.ReviewCount > 0) m.ReviewCount = existing.ReviewCount;
                await db.Movies.ReplaceOneAsync(x => x.Id == m.Id, m);
            }

            await graph.SyncMovieAsync(m);
            count++;
        }

        if (reviews is not null && reviews.Count > 0)
        {
            try
            {
                var validReviews = new List<Review>();
                var seenKeys = new HashSet<string>();
                foreach (var r in reviews)
                {
                    if (r.MovieId == ObjectId.Empty || r.UserId == ObjectId.Empty) continue;
                    if (string.IsNullOrWhiteSpace(r.Id) || !ObjectId.TryParse(r.Id, out _))
                    {
                        r.Id = ObjectId.GenerateNewId().ToString();
                    }
                    var key = $"{r.MovieId}_{r.UserId}";
                    if (seenKeys.Add(key)) validReviews.Add(r);
                }
                if (validReviews.Count > 0)
                {
                    await db.Reviews.InsertManyAsync(validReviews, new InsertManyOptions { IsOrdered = false });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Bỏ qua đánh giá trùng khi nhập từ snapshot");
            }
        }

        await cache.FlushAllCacheAsync();
        return count;
    }

    public async Task<string> CreateBackupSnapshotAsync()
    {
        EnsureDir();
        var movies = await db.Movies.Find(Builders<Movie>.Filter.Empty).ToListAsync();
        var reviews = await db.Reviews.Find(Builders<Review>.Filter.Empty).ToListAsync();

        var snapshot = new BackupSnapshot
        {
            CreatedAt = DateTime.UtcNow,
            Version = "1.0",
            Movies = movies,
            Reviews = reviews
        };

        var fileName = $"vietfilm_backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";
        var filePath = Path.Combine(_backupDir, fileName);

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, new UTF8Encoding(true));

        logger.LogInformation("Đã tạo bản sao lưu dữ liệu NoSQL: {FileName} ({Count} phim)", fileName, movies.Count);
        return fileName;
    }

    public List<BackupInfo> GetBackupsList()
    {
        EnsureDir();
        var dirInfo = new DirectoryInfo(_backupDir);
        var files = dirInfo.GetFiles("*.json").OrderByDescending(x => x.CreationTimeUtc).ToList();

        var list = new List<BackupInfo>();
        foreach (var f in files)
        {
            var info = new BackupInfo
            {
                FileName = f.Name,
                FileSizeBytes = f.Length,
                CreatedAt = f.CreationTimeUtc.ToLocalTime(),
                MovieCount = 0
            };

            try
            {
                using var fs = f.OpenRead();
                using var doc = JsonDocument.Parse(fs);
                if (doc.RootElement.TryGetProperty("Movies", out var moviesEl) && moviesEl.ValueKind == JsonValueKind.Array)
                {
                    info.MovieCount = moviesEl.GetArrayLength();
                }
            }
            catch {}

            list.Add(info);
        }
        return list;
    }

    public async Task<bool> RestoreBackupSnapshotAsync(string fileName)
    {
        EnsureDir();
        var safeFileName = Path.GetFileName(fileName);
        var filePath = Path.Combine(_backupDir, safeFileName);
        if (!File.Exists(filePath)) return false;

        var json = await File.ReadAllTextAsync(filePath);
        var snapshot = JsonSerializer.Deserialize<BackupSnapshot>(json, JsonOptions);
        if (snapshot is null || snapshot.Movies is null) return false;

        // 1. Xóa và phục hồi collection movies trong MongoDB
        await db.Movies.DeleteManyAsync(Builders<Movie>.Filter.Empty);
        if (snapshot.Movies is not null && snapshot.Movies.Count > 0)
        {
            try
            {
                var validMovies = new List<Movie>();
                var seenSlugs = new HashSet<string>();

                foreach (var m in snapshot.Movies)
                {
                    if (string.IsNullOrWhiteSpace(m.Title)) continue;
                    if (string.IsNullOrWhiteSpace(m.Slug)) m.Slug = TextHelper.Slugify(m.Title);
                    if (string.IsNullOrWhiteSpace(m.Id) || !ObjectId.TryParse(m.Id, out _))
                    {
                        m.Id = ObjectId.GenerateNewId().ToString();
                    }

                    NormalizeMovieTrailer(m);
                    m.Published = true;

                    if (seenSlugs.Add(m.Slug))
                    {
                        validMovies.Add(m);
                    }
                }

                if (validMovies.Count > 0)
                {
                    await db.Movies.InsertManyAsync(validMovies, new InsertManyOptions { IsOrdered = false });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Cảnh báo khi phục hồi danh sách phim");
            }
        }

        // 2. Xóa và phục hồi collection reviews trong MongoDB (Lọc bỏ trùng lặp và ObjectId rỗng)
        await db.Reviews.DeleteManyAsync(Builders<Review>.Filter.Empty);
        if (snapshot.Reviews is not null && snapshot.Reviews.Count > 0)
        {
            try
            {
                var validReviews = new List<Review>();
                var seenKeys = new HashSet<string>();

                foreach (var r in snapshot.Reviews)
                {
                    if (r.MovieId == ObjectId.Empty || r.UserId == ObjectId.Empty)
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(r.Id) || !ObjectId.TryParse(r.Id, out _))
                    {
                        r.Id = ObjectId.GenerateNewId().ToString();
                    }

                    var key = $"{r.MovieId}_{r.UserId}";
                    if (seenKeys.Add(key))
                    {
                        validReviews.Add(r);
                    }
                }

                if (validReviews.Count > 0)
                {
                    await db.Reviews.InsertManyAsync(validReviews, new InsertManyOptions { IsOrdered = false });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Bỏ qua một số đánh giá trùng lặp trong bản sao lưu");
            }
        }

        // 3. Tái đồng bộ dữ liệu vào đồ thị Neo4j
        if (snapshot.Movies is not null)
        {
            foreach (var movie in snapshot.Movies)
            {
                await graph.SyncMovieAsync(movie);
            }
        }

        // 4. Làm sạch bộ nhớ đệm Redis
        await cache.FlushAllCacheAsync();

        logger.LogInformation("Đã khôi phục thành công bản sao lưu NoSQL: {FileName}", safeFileName);
        return true;
    }

    public string? GetBackupFilePath(string fileName)
    {
        var safeFileName = Path.GetFileName(fileName);
        var filePath = Path.Combine(_backupDir, safeFileName);
        return File.Exists(filePath) ? filePath : null;
    }
}
