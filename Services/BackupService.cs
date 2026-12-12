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
            return ReadExtendedJsonObjectId(ref reader) ?? ObjectId.Empty;
        }
        return ObjectId.Empty;
    }

    public override void Write(Utf8JsonWriter writer, ObjectId value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }

    internal static ObjectId? ReadExtendedJsonObjectId(ref Utf8JsonReader reader)
    {
        ObjectId? parsed = null;
        var depth = 1;
        while (depth > 0 && reader.Read())
        {
            if (reader.TokenType == JsonTokenType.StartObject) depth++;
            else if (reader.TokenType == JsonTokenType.EndObject) depth--;
            else if (depth == 1 && reader.TokenType == JsonTokenType.PropertyName && reader.GetString() == "$oid")
            {
                if (reader.Read() && reader.TokenType == JsonTokenType.String && ObjectId.TryParse(reader.GetString(), out var oid))
                {
                    parsed = oid;
                }
            }
        }
        return parsed;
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
            return ObjectIdJsonConverter.ReadExtendedJsonObjectId(ref reader);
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
    public string Version { get; set; } = "1.1";
    public List<Movie> Movies { get; set; } = [];
    public List<Review> Reviews { get; set; } = [];
    public List<User> Users { get; set; } = [];
}

public sealed class BackupService(MongoContext db, MovieService movieService, GraphService graph, CacheService cache, IWebHostEnvironment env, ILogger<BackupService> logger)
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
            else
            {
                throw new InvalidDataException("Tệp JSON phải chứa mảng phim hoặc đối tượng BackupSnapshot.");
            }
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi phân tích cú pháp JSON khi nhập phim");
            throw new InvalidDataException("Tệp JSON không đúng định dạng hợp lệ.", ex);
        }

        if (movies is null || movies.Count == 0) return 0;

        var count = 0;
        var movieIdRemap = new Dictionary<ObjectId, ObjectId>();
        foreach (var m in movies)
        {
            if (string.IsNullOrWhiteSpace(m.Title)) continue;
            if (string.IsNullOrWhiteSpace(m.Slug)) m.Slug = TextHelper.Slugify(m.Title);
            var originalOid = ObjectId.TryParse(m.Id, out var parsedOriginal) ? parsedOriginal : ObjectId.GenerateNewId();
            m.Id = originalOid.ToString();

            var existing = await db.Movies.Find(x => x.Slug == m.Slug).FirstOrDefaultAsync();
            NormalizeMovieTrailer(m, existing);

            if (existing is null)
            {
                m.CreatedAt = m.CreatedAt == default ? DateTime.UtcNow : m.CreatedAt;
                m.UpdatedAt = DateTime.UtcNow;
                await db.Movies.InsertOneAsync(m);
            }
            else
            {
                var existingOid = ObjectId.Parse(existing.Id);
                if (originalOid != existingOid) movieIdRemap[originalOid] = existingOid;
                m.Id = existing.Id;
                m.CreatedAt = existing.CreatedAt;
                m.UpdatedAt = DateTime.UtcNow;
                if (m.ViewCount == 0 && existing.ViewCount > 0) m.ViewCount = existing.ViewCount;
                if (m.AverageRating == 0 && existing.AverageRating > 0) m.AverageRating = existing.AverageRating;
                if (m.ReviewCount == 0 && existing.ReviewCount > 0) m.ReviewCount = existing.ReviewCount;
                await db.Movies.ReplaceOneAsync(x => x.Id == m.Id, m);
            }

            try { await graph.SyncMovieAsync(m); }
            catch (Exception ex) { logger.LogWarning(ex, "Không thể đồng bộ phim {Slug} sang Neo4j khi import", m.Slug); }
            count++;
        }

        if (reviews is not null && reviews.Count > 0)
        {
            var affectedMovies = new HashSet<ObjectId>();
            try
            {
                var validReviews = new List<Review>();
                var seenKeys = new HashSet<string>();
                foreach (var r in reviews)
                {
                    if (r.MovieId == ObjectId.Empty || r.UserId == ObjectId.Empty) continue;
                    if (movieIdRemap.TryGetValue(r.MovieId, out var remapped)) r.MovieId = remapped;
                    if (string.IsNullOrWhiteSpace(r.Id) || !ObjectId.TryParse(r.Id, out _))
                    {
                        r.Id = ObjectId.GenerateNewId().ToString();
                    }
                    var key = $"{r.MovieId}_{r.UserId}";
                    if (seenKeys.Add(key))
                    {
                        validReviews.Add(r);
                        affectedMovies.Add(r.MovieId);
                    }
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

            foreach (var mid in affectedMovies)
            {
                await movieService.RecalculateRatingAsync(mid);
            }
        }

        await cache.ClearCacheKeysAsync();
        return count;
    }

    public async Task<string> CreateBackupSnapshotAsync()
    {
        EnsureDir();
        var moviesTask = db.Movies.Find(Builders<Movie>.Filter.Empty).ToListAsync();
        var reviewsTask = db.Reviews.Find(Builders<Review>.Filter.Empty).ToListAsync();
        var usersTask = db.Users.Find(Builders<User>.Filter.Empty).ToListAsync();
        await Task.WhenAll(moviesTask, reviewsTask, usersTask);

        var snapshot = new BackupSnapshot
        {
            CreatedAt = DateTime.UtcNow,
            Version = "1.1",
            Movies = moviesTask.Result,
            Reviews = reviewsTask.Result,
            Users = usersTask.Result
        };

        var fileName = $"vietfilm_backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";
        var filePath = Path.Combine(_backupDir, fileName);

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, new UTF8Encoding(true));

        logger.LogInformation("Đã tạo bản sao lưu dữ liệu NoSQL: {FileName} ({Movies} phim, {Reviews} đánh giá, {Users} người dùng)",
            fileName, snapshot.Movies.Count, snapshot.Reviews.Count, snapshot.Users.Count);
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

        // Pre-validate all movies, reviews, and users BEFORE mutating MongoDB so a corrupt snapshot never destroys live data.
        var validMovies = new List<Movie>();
        var seenSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in snapshot.Movies)
        {
            if (string.IsNullOrWhiteSpace(m.Title)) continue;
            if (string.IsNullOrWhiteSpace(m.Slug)) m.Slug = TextHelper.Slugify(m.Title);
            if (string.IsNullOrWhiteSpace(m.Id) || !ObjectId.TryParse(m.Id, out _))
            {
                m.Id = ObjectId.GenerateNewId().ToString();
            }
            NormalizeMovieTrailer(m);
            if (seenSlugs.Add(m.Slug))
            {
                validMovies.Add(m);
            }
        }
        if (validMovies.Count == 0)
        {
            throw new InvalidDataException("Bản sao lưu không có bộ phim hợp lệ nào; hủy thao tác khôi phục để bảo toàn dữ liệu hiện tại.");
        }

        var validReviews = new List<Review>();
        var seenReviewKeys = new HashSet<string>();
        foreach (var r in snapshot.Reviews ?? [])
        {
            if (r.MovieId == ObjectId.Empty || r.UserId == ObjectId.Empty) continue;
            if (string.IsNullOrWhiteSpace(r.Id) || !ObjectId.TryParse(r.Id, out _))
            {
                r.Id = ObjectId.GenerateNewId().ToString();
            }
            if (seenReviewKeys.Add($"{r.MovieId}_{r.UserId}"))
            {
                validReviews.Add(r);
            }
        }

        var validUsers = new List<User>();
        var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in snapshot.Users ?? [])
        {
            if (string.IsNullOrWhiteSpace(u.Email) || string.IsNullOrWhiteSpace(u.Username)) continue;
            if (string.IsNullOrWhiteSpace(u.Id) || !ObjectId.TryParse(u.Id, out _))
            {
                u.Id = ObjectId.GenerateNewId().ToString();
            }
            if (seenEmails.Add(u.Email) && seenUsernames.Add(u.Username))
            {
                validUsers.Add(u);
            }
        }

        // 1. Replace movies & reviews atomically per collection after validation passes.
        await db.Movies.DeleteManyAsync(Builders<Movie>.Filter.Empty);
        await db.Movies.InsertManyAsync(validMovies, new InsertManyOptions { IsOrdered = true });

        await db.Reviews.DeleteManyAsync(Builders<Review>.Filter.Empty);
        if (validReviews.Count > 0)
        {
            await db.Reviews.InsertManyAsync(validReviews, new InsertManyOptions { IsOrdered = true });
        }

        // 2. Users are MERGED, never wiped: accounts created after the snapshot keep existing, and existing
        //    accounts keep their current password/status. Only accounts missing from MongoDB are re-inserted.
        await MergeMissingUsersAsync(validUsers);

        // Favorites pointing to movies that no longer exist after the restore are removed.
        var restoredMovieIds = new BsonArray(validMovies.Select(m => ObjectId.Parse(m.Id)));
        await db.Users.UpdateManyAsync(
            Builders<User>.Filter.Empty,
            new BsonDocument("$pull", new BsonDocument("favoriteMovieIds", new BsonDocument("$nin", restoredMovieIds))));
        var currentUsers = await db.Users.Find(Builders<User>.Filter.Empty).ToListAsync();

        // 3. Rebuild Neo4j graph cleanly (removes stale movies and restores LIKES & approved RATED edges).
        try
        {
            await graph.RebuildFromMongoAsync(validMovies, currentUsers, validReviews);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tái đồng bộ đồ thị Neo4j sau khi khôi phục MongoDB");
        }

        // 4. Clear only cache:* keys in Redis and re-sync leaderboard from restored view counts.
        await cache.ClearCacheKeysAsync();
        try
        {
            await cache.SyncLeaderboardAsync(validMovies.Select(m => (m.Id, m.ViewCount)));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đồng bộ lại leaderboard Redis sau khi khôi phục");
        }

        logger.LogInformation("Đã khôi phục thành công bản sao lưu NoSQL: {FileName}", safeFileName);
        return true;
    }

    private async Task<int> MergeMissingUsersAsync(List<User> snapshotUsers)
    {
        if (snapshotUsers.Count == 0) return 0;
        var existing = await db.Users.Find(Builders<User>.Filter.Empty)
            .Project(x => new { x.Id, x.Email, x.Username })
            .ToListAsync();
        var ids = existing.Select(x => x.Id).ToHashSet();
        var emails = existing.Select(x => x.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var usernames = existing.Select(x => x.Username).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = SelectMissingUsers(snapshotUsers, ids, emails, usernames);
        if (missing.Count > 0)
        {
            await db.Users.InsertManyAsync(missing, new InsertManyOptions { IsOrdered = false });
        }
        return missing.Count;
    }

    /// <summary>Snapshot users whose id, email and username are all absent from the live database.</summary>
    public static List<User> SelectMissingUsers(IEnumerable<User> snapshotUsers, ISet<string> ids, ISet<string> emails, ISet<string> usernames) =>
        snapshotUsers.Where(u => !ids.Contains(u.Id) && !emails.Contains(u.Email) && !usernames.Contains(u.Username)).ToList();

    public string? GetBackupFilePath(string fileName)
    {
        var safeFileName = Path.GetFileName(fileName);
        var filePath = Path.Combine(_backupDir, safeFileName);
        return File.Exists(filePath) ? filePath : null;
    }
}
