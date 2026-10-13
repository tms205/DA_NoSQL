using System.Text.Json;
using Cassandra;
using Microsoft.Extensions.Options;
using VietFilm.Infrastructure;

namespace VietFilm.Services;

public sealed class ActivityService(CassandraContext cassandra, IOptions<DatabaseSettings> options, ILogger<ActivityService> logger)
{
    private readonly string _keyspace = options.Value.CassandraKeyspace;

    public async Task LogAsync(string? userId, string action, string? movieId = null, object? metadata = null)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var now = DateTime.UtcNow;
            var id = TimeUuid.NewId(now);
            var payload = JsonSerializer.Serialize(metadata ?? new { });
            await Task.WhenAll(
                session.ExecuteAsync(new SimpleStatement($"INSERT INTO {_keyspace}.activity_by_user (user_id,event_date,event_time,event_id,action,movie_id,metadata) VALUES (?,?,?,?,?,?,?)", userId ?? "anonymous", new LocalDate(now.Year, now.Month, now.Day), now, id, action, movieId ?? "", payload)),
                session.ExecuteAsync(new SimpleStatement($"INSERT INTO {_keyspace}.activity_by_month (month,action,event_time,event_id,user_id,movie_id,metadata) VALUES (?,?,?,?,?,?,?)", now.ToString("yyyy-MM"), action, now, id, userId ?? "anonymous", movieId ?? "", payload))
            );
        }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi hoạt động {Action} vào Cassandra", action); }
    }

    public async Task LogMovieViewAsync(string? userId, string movieId)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var now = DateTime.UtcNow;
            await session.ExecuteAsync(new SimpleStatement($"INSERT INTO {_keyspace}.views_by_movie (movie_id,view_date,viewed_at,event_id,user_id) VALUES (?,?,?,?,?)", movieId, new LocalDate(now.Year, now.Month, now.Day), now, TimeUuid.NewId(now), userId ?? "anonymous"));
        }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi lượt xem vào Cassandra"); }
        await LogAsync(userId, "VIEW_MOVIE", movieId);
    }

    public async Task<List<VietFilm.Models.ActivityRecord>> GetRecentActivitiesAsync(int limit = 30)
    {
        try
        {
            var session = await cassandra.GetSessionAsync();
            var now = DateTime.UtcNow;
            var currentMonth = now.ToString("yyyy-MM");
            var prevMonth = now.AddMonths(-1).ToString("yyyy-MM");

            var list = new List<VietFilm.Models.ActivityRecord>();

            // Query current month
            var rs = await session.ExecuteAsync(new SimpleStatement(
                $"SELECT action, event_time, user_id, movie_id, metadata FROM {_keyspace}.activity_by_month WHERE month = ? LIMIT ? ALLOW FILTERING",
                currentMonth, limit));

            foreach (var row in rs)
            {
                var eventTime = DateTime.UtcNow;
                try
                {
                    eventTime = row.GetValue<DateTimeOffset>("event_time").DateTime;
                }
                catch {}

                list.Add(new VietFilm.Models.ActivityRecord
                {
                    Action = row.GetValue<string>("action") ?? "",
                    EventTime = eventTime,
                    UserId = row.GetValue<string>("user_id") ?? "anonymous",
                    MovieId = row.GetValue<string>("movie_id") ?? "",
                    Metadata = row.GetValue<string>("metadata") ?? "{}"
                });
            }

            // If current month has fewer than limit activities, query previous month to ensure rich monitoring
            if (list.Count < limit)
            {
                try
                {
                    var rsPrev = await session.ExecuteAsync(new SimpleStatement(
                        $"SELECT action, event_time, user_id, movie_id, metadata FROM {_keyspace}.activity_by_month WHERE month = ? LIMIT ? ALLOW FILTERING",
                        prevMonth, limit - list.Count));

                    foreach (var row in rsPrev)
                    {
                        var eventTime = DateTime.UtcNow;
                        try { eventTime = row.GetValue<DateTimeOffset>("event_time").DateTime; } catch {}

                        list.Add(new VietFilm.Models.ActivityRecord
                        {
                            Action = row.GetValue<string>("action") ?? "",
                            EventTime = eventTime,
                            UserId = row.GetValue<string>("user_id") ?? "anonymous",
                            MovieId = row.GetValue<string>("movie_id") ?? "",
                            Metadata = row.GetValue<string>("metadata") ?? "{}"
                        });
                    }
                }
                catch {}
            }

            return list.OrderByDescending(x => x.EventTime).Take(limit).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đọc hoạt động từ Cassandra");
            return [];
        }
    }
}
