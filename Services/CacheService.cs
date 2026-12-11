using System.Diagnostics;
using System.Text.Json;
using StackExchange.Redis;

namespace VietFilm.Services;

public sealed class CacheService(IConnectionMultiplexer redis)
{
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

    public Task RecordMovieViewAsync(string movieId) => _db.SortedSetIncrementAsync("leaderboard:movies", movieId, 1);

    public async Task RememberSearchAsync(string? userId, string term)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(term)) return;
        var key = $"recent-searches:{userId}";
        await _db.ListRemoveAsync(key, term);
        await _db.ListLeftPushAsync(key, term);
        await _db.ListTrimAsync(key, 0, 9);
        await _db.KeyExpireAsync(key, TimeSpan.FromDays(7));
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
