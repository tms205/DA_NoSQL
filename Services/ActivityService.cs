using System.Collections.Concurrent;
using System.Text.Json;
using Cassandra;
using Microsoft.Extensions.Options;
using VietFilm.Infrastructure;
using VietFilm.Models;

namespace VietFilm.Services;

public sealed class ActivityService(CassandraContext cassandra, IOptions<DatabaseSettings> options, ILogger<ActivityService> logger)
{
    public static readonly string[] KnownActions =
    [
        "VIEW_MOVIE",
        "LOGIN",
        "REGISTER",
        "SUBMIT_REVIEW",
        "APPROVE_REVIEW",
        "HIDE_REVIEW",
        "PENDING_REVIEW",
        "UPDATE_PROFILE",
        "CHANGE_PASSWORD",
        "RESET_PASSWORD",
        "CREATE_MOVIE",
        "UPDATE_MOVIE",
        "DELETE_MOVIE"
    ];

    private readonly string _keyspace = options.Value.CassandraKeyspace;
    private readonly ConcurrentDictionary<string, PreparedStatement> _prepared = new();

    private async Task<PreparedStatement> PrepareAsync(Cassandra.ISession session, string cql)
    {
        if (_prepared.TryGetValue(cql, out var stmt)) return stmt;
        stmt = await session.PrepareAsync(cql);
        _prepared[cql] = stmt;
        return stmt;
    }

    public Task<(bool Online, long LatencyMs)> PingAsync() => cassandra.PingAsync();

    public async Task LogAsync(string? userId, string action, string? movieId = null, object? metadata = null, DateTime? timestamp = null)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var now = (timestamp ?? DateTime.UtcNow).ToUniversalTime();
            var id = TimeUuid.NewId(now);
            var payload = JsonSerializer.Serialize(metadata ?? new { });
            var uid = string.IsNullOrWhiteSpace(userId) ? "anonymous" : userId;
            var mid = movieId ?? "";

            var userStmt = await PrepareAsync(session,
                $"INSERT INTO {_keyspace}.activity_by_user (user_id,event_date,event_time,event_id,action,movie_id,metadata) VALUES (?,?,?,?,?,?,?)");
            var monthStmt = await PrepareAsync(session,
                $"INSERT INTO {_keyspace}.activity_by_month (month,action,event_time,event_id,user_id,movie_id,metadata) VALUES (?,?,?,?,?,?,?)");

            // LOGGED BATCH keeps the two denormalized query tables atomic in Cassandra.
            var batch = new BatchStatement()
                .SetBatchType(BatchType.Logged)
                .Add(userStmt.Bind(uid, new LocalDate(now.Year, now.Month, now.Day), now, id, action, mid, payload))
                .Add(monthStmt.Bind(now.ToString("yyyy-MM"), action, now, id, uid, mid, payload))
                .SetConsistencyLevel(ConsistencyLevel.LocalOne);

            await session.ExecuteAsync(batch);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi hoạt động {Action} vào Cassandra", action); }
    }

    public async Task LogMovieViewAsync(string? userId, string movieId, DateTime? timestamp = null)
    {
        var now = (timestamp ?? DateTime.UtcNow).ToUniversalTime();
        try
        {
            var session = await cassandra.GetSessionAsync();
            var viewStmt = await PrepareAsync(session,
                $"INSERT INTO {_keyspace}.views_by_movie (movie_id,view_date,viewed_at,event_id,user_id) VALUES (?,?,?,?,?)");
            var bound = viewStmt.Bind(movieId, new LocalDate(now.Year, now.Month, now.Day), now, TimeUuid.NewId(now), string.IsNullOrWhiteSpace(userId) ? "anonymous" : userId)
                .SetConsistencyLevel(ConsistencyLevel.LocalOne);
            await session.ExecuteAsync(bound);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi lượt xem vào Cassandra"); }
        await LogAsync(userId, "VIEW_MOVIE", movieId, timestamp: now);
    }

    public async Task<List<(string Action, long Count)>> GetMonthlyActionBreakdownAsync(string? month = null)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var targetMonth = string.IsNullOrWhiteSpace(month) ? DateTime.UtcNow.ToString("yyyy-MM") : month.Trim();
            var stmt = await PrepareAsync(session,
                $"SELECT count(*) AS cnt FROM {_keyspace}.activity_by_month WHERE month = ? AND action = ?");

            var tasks = KnownActions.Select(async act =>
            {
                var rs = await session.ExecuteAsync(stmt.Bind(targetMonth, act).SetConsistencyLevel(ConsistencyLevel.LocalOne));
                var row = rs.FirstOrDefault();
                return (Action: act, Count: row is null ? 0L : row.GetValue<long>("cnt"));
            }).ToArray();

            var results = await Task.WhenAll(tasks);
            return results.Where(x => x.Count > 0).OrderByDescending(x => x.Count).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc thống kê hành động theo tháng từ Cassandra");
            return [];
        }
    }

    public async Task<List<ActivityRecord>> GetRecentActivitiesAsync(int limit = 30, string? month = null, string? action = null)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var now = DateTime.UtcNow;
            var targetMonth = string.IsNullOrWhiteSpace(month) ? now.ToString("yyyy-MM") : month.Trim();
            var actionsToQuery = !string.IsNullOrWhiteSpace(action) && KnownActions.Contains(action, StringComparer.OrdinalIgnoreCase)
                ? [KnownActions.First(a => string.Equals(a, action, StringComparison.OrdinalIgnoreCase))]
                : KnownActions;

            var stmt = await PrepareAsync(session,
                $"SELECT action, event_time, user_id, movie_id, metadata FROM {_keyspace}.activity_by_month WHERE month = ? AND action = ? LIMIT ?");

            var list = await QueryMonthActionsAsync(session, stmt, targetMonth, actionsToQuery, limit);

            // If viewing default current month and fewer than limit activities exist, also read previous month using exact partition keys.
            if (string.IsNullOrWhiteSpace(month) && list.Count < limit)
            {
                var prevMonth = now.AddMonths(-1).ToString("yyyy-MM");
                var prevItems = await QueryMonthActionsAsync(session, stmt, prevMonth, actionsToQuery, limit);
                list.AddRange(prevItems);
            }

            return list.OrderByDescending(x => x.EventTime).Take(limit).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc hoạt động từ Cassandra");
            return [];
        }
    }

    public async Task<List<ActivityRecord>> GetUserActivitiesAsync(string userId, int days = 7, int limit = 20)
    {
        if (string.IsNullOrWhiteSpace(userId)) return [];
        try
        {
            var session = await cassandra.GetSessionAsync();
            var stmt = await PrepareAsync(session,
                $"SELECT action, event_time, user_id, movie_id, metadata FROM {_keyspace}.activity_by_user WHERE user_id = ? AND event_date = ? LIMIT ?");

            var today = DateTime.UtcNow.Date;
            var tasks = Enumerable.Range(0, Math.Max(1, days)).Select(offset =>
            {
                var d = today.AddDays(-offset);
                return session.ExecuteAsync(stmt.Bind(userId, new LocalDate(d.Year, d.Month, d.Day), limit));
            }).ToArray();

            var rowSets = await Task.WhenAll(tasks);
            var list = new List<ActivityRecord>();
            foreach (var rs in rowSets)
            {
                foreach (var row in rs)
                {
                    list.Add(MapActivityRow(row));
                }
            }

            return list.OrderByDescending(x => x.EventTime).Take(limit).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc lịch sử người dùng từ Cassandra");
            return [];
        }
    }

    public async Task<List<(string DateLabel, int Views)>> GetMovieViewsByDaysAsync(string movieId, int days = 7)
    {
        if (string.IsNullOrWhiteSpace(movieId)) return [];
        try
        {
            var session = await cassandra.GetSessionAsync();
            var stmt = await PrepareAsync(session,
                $"SELECT count(*) AS cnt FROM {_keyspace}.views_by_movie WHERE movie_id = ? AND view_date = ?");

            var today = DateTime.UtcNow.Date;
            var dates = Enumerable.Range(0, Math.Max(1, days))
                .Select(offset => today.AddDays(-(days - 1 - offset)))
                .ToList();

            var tasks = dates.Select(d =>
                session.ExecuteAsync(stmt.Bind(movieId, new LocalDate(d.Year, d.Month, d.Day)))).ToArray();

            var rowSets = await Task.WhenAll(tasks);
            var result = new List<(string, int)>(dates.Count);
            for (int i = 0; i < dates.Count; i++)
            {
                var row = rowSets[i].FirstOrDefault();
                var cnt = row is null ? 0 : (int)row.GetValue<long>("cnt");
                result.Add((dates[i].ToString("dd/MM"), cnt));
            }
            return result;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc thống kê lượt xem theo ngày từ Cassandra");
            return [];
        }
    }

    private static async Task<List<ActivityRecord>> QueryMonthActionsAsync(
        Cassandra.ISession session,
        PreparedStatement stmt,
        string month,
        string[] actions,
        int limit)
    {
        var tasks = actions.Select(a => session.ExecuteAsync(stmt.Bind(month, a, limit))).ToArray();
        var rowSets = await Task.WhenAll(tasks);
        var list = new List<ActivityRecord>();
        foreach (var rs in rowSets)
        {
            foreach (var row in rs)
            {
                list.Add(MapActivityRow(row));
            }
        }
        return list;
    }

    private static ActivityRecord MapActivityRow(Row row)
    {
        var eventTime = DateTime.UtcNow;
        try
        {
            eventTime = DateTime.SpecifyKind(row.GetValue<DateTimeOffset>("event_time").UtcDateTime, DateTimeKind.Utc);
        }
        catch
        {
            // Keep default UTC timestamp if driver type conversion fails.
        }

        return new ActivityRecord
        {
            Action = row.GetValue<string>("action") ?? "",
            EventTime = eventTime,
            UserId = row.GetValue<string>("user_id") ?? "anonymous",
            MovieId = row.GetValue<string>("movie_id") ?? "",
            Metadata = row.GetValue<string>("metadata") ?? "{}"
        };
    }
}
