using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using StackExchange.Redis;

namespace VietFilm.Services;

public sealed class CacheService(IConnectionMultiplexer redis)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> StampedeLocks = new();
    private readonly IDatabase _db = redis.GetDatabase();

    public async Task<(bool Online, long LatencyMs)> PingAsync()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var ping = await _db.PingAsync();
            return (true, (long)Math.Max(0, Math.Round(ping.TotalMilliseconds)));
        }
        catch
        {
            return (false, sw.ElapsedMilliseconds);
        }
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        var value = await _db.StringGetAsync(key);
        return value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(value!);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan ttl) =>
        _db.StringSetAsync(key, JsonSerializer.Serialize(value), ttl);

    // Cache-Aside with per-key single-flight lock (anti-cache stampede) + Redis Hash hit/miss telemetry.
    // shouldCache lets callers skip caching a result that may only reflect a failing origin
    // (for example an empty recommendation list while Neo4j is down).
    public async Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory, Func<T, bool>? shouldCache = null) where T : class
    {
        try
        {
            var cached = await GetAsync<T>(key);
            if (cached is not null)
            {
                await SafeRecordMetricAsync("hits");
                return cached;
            }
        }
        catch
        {
            return await factory();
        }

        var gate = StampedeLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            try
            {
                var recheck = await GetAsync<T>(key);
                if (recheck is not null)
                {
                    await SafeRecordMetricAsync("hits");
                    return recheck;
                }
            }
            catch
            {
                // Continue to origin factory if Redis transiently fails.
            }

            await SafeRecordMetricAsync("misses");
            var created = await factory();
            if (shouldCache is null || shouldCache(created))
            {
                try { await SetAsync(key, created, ttl); }
                catch { /* Ignore cache write failure */ }
            }
            return created;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task SafeRecordMetricAsync(string field)
    {
        try { await _db.HashIncrementAsync("metrics:cache", field, 1); }
        catch { /* Telemetry must never fail request */ }
    }

    public async Task<(long Hits, long Misses, double HitRatePercent)> GetCacheMetricsAsync()
    {
        try
        {
            var entries = await _db.HashGetAllAsync("metrics:cache");
            long hits = 0, misses = 0;
            foreach (var e in entries)
            {
                if (e.Name == "hits" && e.Value.TryParse(out long h)) hits = h;
                if (e.Name == "misses" && e.Value.TryParse(out long m)) misses = m;
            }
            var total = hits + misses;
            var rate = total == 0 ? 0.0 : Math.Round(hits * 100.0 / total, 1);
            return (hits, misses, rate);
        }
        catch
        {
            return (0, 0, 0.0);
        }
    }

    public Task RecordMovieViewAsync(string movieId) => _db.SortedSetIncrementAsync("leaderboard:movies", movieId, 1);

    /// <summary>
    /// Chống spam lượt xem: SET viewed:{movieId}:{viewer} NX EX window. Trả về true nếu đây là lượt xem mới
    /// trong khung thời gian. Redis lỗi thì vẫn tính lượt xem để không mất dữ liệu.
    /// </summary>
    public async Task<bool> TryMarkViewAsync(string movieId, string viewerKey, TimeSpan window)
    {
        try
        {
            return await _db.StringSetAsync($"viewed:{movieId}:{viewerKey}", "1", window, When.NotExists);
        }
        catch
        {
            return true;
        }
    }

    public async Task RememberSearchAsync(string? userId, string term)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(term)) return;
        var key = $"recent-searches:{userId}";
        // Atomic MULTI/EXEC transaction keeps list dedup, push, trim, and TTL consistent.
        var tx = _db.CreateTransaction();
        _ = tx.ListRemoveAsync(key, term);
        _ = tx.ListLeftPushAsync(key, term);
        _ = tx.ListTrimAsync(key, 0, 9);
        _ = tx.KeyExpireAsync(key, TimeSpan.FromDays(7));
        await tx.ExecuteAsync();
    }

    public async Task<List<string>> GetRecentSearchesAsync(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return [];
        try
        {
            var values = await _db.ListRangeAsync($"recent-searches:{userId}", 0, 9);
            return values.Where(v => !v.IsNullOrEmpty).Select(v => v.ToString()).ToList();
        }
        catch
        {
            return [];
        }
    }

    public Task InvalidateMovieAsync(string id) => _db.KeyDeleteAsync(["cache:home", $"cache:movie:{id}"]);

    public Task InvalidateHomeAsync() => _db.KeyDeleteAsync("cache:home");

    public Task SetOtpAsync(string email, string otpCode, TimeSpan ttl) =>
        _db.StringSetAsync($"otp:{email.ToLowerInvariant()}", otpCode, ttl);

    public async Task<string?> GetOtpAsync(string email)
    {
        var value = await _db.StringGetAsync($"otp:{email.ToLowerInvariant()}");
        return value.IsNullOrEmpty ? null : value.ToString();
    }

    public Task DeleteOtpAsync(string email) =>
        _db.KeyDeleteAsync($"otp:{email.ToLowerInvariant()}");

    public Task SetResetTokenAsync(string token, string email, TimeSpan ttl) =>
        _db.StringSetAsync($"reset-token:{token}", email.ToLowerInvariant(), ttl);

    public async Task<string?> GetEmailByResetTokenAsync(string token)
    {
        var value = await _db.StringGetAsync($"reset-token:{token}");
        return value.IsNullOrEmpty ? null : value.ToString();
    }

    public async Task<string?> ConsumeResetTokenAsync(string token)
    {
        var value = await _db.StringGetDeleteAsync($"reset-token:{token}");
        return value.IsNullOrEmpty ? null : value.ToString();
    }

    public Task DeleteResetTokenAsync(string token) =>
        _db.KeyDeleteAsync($"reset-token:{token}");

    public Task SetRegisterOtpAsync(string email, string otpCode, TimeSpan ttl) =>
        _db.StringSetAsync($"reg-otp:{email.ToLowerInvariant()}", otpCode, ttl);

    public async Task<string?> GetRegisterOtpAsync(string email)
    {
        var value = await _db.StringGetAsync($"reg-otp:{email.ToLowerInvariant()}");
        return value.IsNullOrEmpty ? null : value.ToString();
    }

    public Task DeleteRegisterOtpAsync(string email) =>
        _db.KeyDeleteAsync($"reg-otp:{email.ToLowerInvariant()}");

    public Task SetRegisterDataAsync<T>(string email, T data, TimeSpan ttl) =>
        _db.StringSetAsync($"reg-data:{email.ToLowerInvariant()}", JsonSerializer.Serialize(data), ttl);

    public async Task<T?> GetRegisterDataAsync<T>(string email)
    {
        var value = await _db.StringGetAsync($"reg-data:{email.ToLowerInvariant()}");
        return value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(value!);
    }

    public Task DeleteRegisterDataAsync(string email) =>
        _db.KeyDeleteAsync($"reg-data:{email.ToLowerInvariant()}");

    public async Task<long> IncrementOtpAttemptsAsync(string type, string email, TimeSpan ttl)
    {
        try
        {
            var key = $"otp-attempts:{type}:{email.ToLowerInvariant()}";
            var count = await _db.StringIncrementAsync(key);
            if (count == 1) await _db.KeyExpireAsync(key, ttl);
            return count;
        }
        catch
        {
            return 0;
        }
    }

    public async Task ResetOtpAttemptsAsync(string type, string email)
    {
        try
        {
            await _db.KeyDeleteAsync($"otp-attempts:{type}:{email.ToLowerInvariant()}");
        }
        catch
        {
            // Ignore transient Redis error when clearing attempt counter.
        }
    }

    public async Task<long> GetLoginAttemptsAsync(string identity)
    {
        try
        {
            var val = await _db.StringGetAsync($"login-attempts:{identity.ToLowerInvariant()}");
            return val.TryParse(out long count) ? count : 0;
        }
        catch
        {
            return 0;
        }
    }

    public async Task<long> RecordFailedLoginAsync(string identity)
    {
        try
        {
            var key = $"login-attempts:{identity.ToLowerInvariant()}";
            var count = await _db.StringIncrementAsync(key);
            if (count == 1) await _db.KeyExpireAsync(key, TimeSpan.FromMinutes(15));
            return count;
        }
        catch
        {
            return 0;
        }
    }

    public async Task ResetLoginAttemptsAsync(string identity)
    {
        try
        {
            await _db.KeyDeleteAsync($"login-attempts:{identity.ToLowerInvariant()}");
        }
        catch
        {
            // Ignore transient Redis error when clearing login rate limit.
        }
    }

    public async Task<long> GetOtpCooldownRemainingSecondsAsync(string type, string email)
    {
        try
        {
            var key = $"otp-cooldown:{type}:{email.ToLowerInvariant()}";
            var ttl = await _db.KeyTimeToLiveAsync(key);
            if (ttl.HasValue && ttl.Value.TotalSeconds > 0)
            {
                return (long)Math.Ceiling(ttl.Value.TotalSeconds);
            }
            return 0;
        }
        catch
        {
            return 0;
        }
    }

    public async Task SetOtpCooldownAsync(string type, string email, TimeSpan cooldown)
    {
        try
        {
            var key = $"otp-cooldown:{type}:{email.ToLowerInvariant()}";
            await _db.StringSetAsync(key, "1", cooldown);
        }
        catch
        {
            // Bỏ qua lỗi Redis nếu có
        }
    }

    public async Task<(bool Online, long LatencyMs, long KeyCount, string MemoryUsed, List<(string MovieId, double Views)> Leaderboard)> GetRedisStatsAsync()
    {
        var (online, latencyMs) = await PingAsync();
        if (!online) return (false, latencyMs, 0, "Offline", []);

        try
        {
            var endpoint = redis.GetEndPoints().FirstOrDefault();
            string mem = "N/A";
            long count = 0;
            if (endpoint is not null)
            {
                var server = redis.GetServer(endpoint);
                try
                {
                    count = await server.DatabaseSizeAsync();
                    var info = await server.InfoAsync();
                    var memVal = info.SelectMany(g => g)
                        .FirstOrDefault(x => string.Equals(x.Key, "used_memory_human", StringComparison.OrdinalIgnoreCase)).Value;
                    if (!string.IsNullOrWhiteSpace(memVal)) mem = memVal;
                }
                catch
                {
                    // Admin commands may be disabled; continue with leaderboard stats.
                }
            }

            var zset = await _db.SortedSetRangeByRankWithScoresAsync("leaderboard:movies", 0, 19, Order.Descending);
            var leaderboard = zset.Select(x => (x.Element.ToString()!, x.Score)).ToList();

            return (true, latencyMs, count, mem, leaderboard);
        }
        catch
        {
            return (false, latencyMs, 0, "N/A", []);
        }
    }

    public Task RemoveLeaderboardMemberAsync(string movieId) => _db.SortedSetRemoveAsync("leaderboard:movies", movieId);

    public async Task SyncLeaderboardAsync(IEnumerable<(string MovieId, long Views)> movies)
    {
        var entries = movies.Select(m => new SortedSetEntry(m.MovieId, m.Views)).ToArray();
        if (entries.Length > 0)
        {
            await _db.SortedSetAddAsync("leaderboard:movies", entries);
        }
    }

    public async Task<long> ClearCacheKeysAsync()
    {
        try
        {
            var keys = new List<RedisKey> { "cache:home" };
            var endpoint = redis.GetEndPoints().FirstOrDefault();
            if (endpoint is not null)
            {
                var server = redis.GetServer(endpoint);
                await foreach (var key in server.KeysAsync(pattern: "cache:*"))
                {
                    keys.Add(key);
                }
            }
            var distinct = keys.Distinct().ToArray();
            return distinct.Length == 0 ? 0 : await _db.KeyDeleteAsync(distinct);
        }
        catch
        {
            return 0;
        }
    }

    public Task FlushAllCacheAsync() => ClearCacheKeysAsync();
}
