using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using StackExchange.Redis;

namespace VietFilm.Services;

public sealed class NotificationMessage
{
    /// <summary>null/empty = gửi cho mọi người đang mở website.</summary>
    public string? TargetUserId { get; set; }
    public string Kind { get; set; } = "info";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string Url { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Giữ danh sách trình duyệt đang kết nối SSE trên instance hiện tại và phát tin nhắn tới đúng người.
/// </summary>
public sealed class NotificationHub
{
    private readonly ConcurrentDictionary<Guid, (string? UserId, Channel<string> Channel)> _clients = new();

    public int ConnectionCount => _clients.Count;

    public (Guid Id, ChannelReader<string> Reader) Connect(string? userId)
    {
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(50) { FullMode = BoundedChannelFullMode.DropOldest });
        var id = Guid.NewGuid();
        _clients[id] = (userId, channel);
        return (id, channel.Reader);
    }

    public void Disconnect(Guid id)
    {
        if (_clients.TryRemove(id, out var client)) client.Channel.Writer.TryComplete();
    }

    public void Dispatch(NotificationMessage message)
    {
        var payload = JsonSerializer.Serialize(message, NotificationService.JsonOptions);
        foreach (var (_, client) in _clients)
        {
            if (string.IsNullOrWhiteSpace(message.TargetUserId) || message.TargetUserId == client.UserId)
            {
                client.Channel.Writer.TryWrite(payload);
            }
        }
    }
}

/// <summary>
/// Nguồn sự kiện realtime: ghi lên Redis Pub/Sub kênh vietfilm:notifications, mọi instance web đều nhận và
/// đẩy xuống trình duyệt qua Server-Sent Events. Tin cá nhân cũng được lưu vào Redis List để xem lại.
/// </summary>
public sealed class NotificationService(IConnectionMultiplexer redis, NotificationHub hub, ILogger<NotificationService> logger)
{
    public const string ChannelName = "vietfilm:notifications";
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task PublishAsync(NotificationMessage message)
    {
        var payload = JsonSerializer.Serialize(message, JsonOptions);
        try
        {
            var db = redis.GetDatabase();
            if (!string.IsNullOrWhiteSpace(message.TargetUserId))
            {
                var key = $"notifications:{message.TargetUserId}";
                var tx = db.CreateTransaction();
                _ = tx.ListLeftPushAsync(key, payload);
                _ = tx.ListTrimAsync(key, 0, 19);
                _ = tx.KeyExpireAsync(key, TimeSpan.FromDays(7));
                await tx.ExecuteAsync();
            }
            await redis.GetSubscriber().PublishAsync(RedisChannel.Literal(ChannelName), payload);
        }
        catch (Exception ex)
        {
            // Redis down: still deliver to browsers connected to this instance.
            logger.LogWarning(ex, "Không thể publish thông báo qua Redis, phát trực tiếp trên instance hiện tại");
            hub.Dispatch(message);
        }
    }

    public async Task<List<NotificationMessage>> GetRecentAsync(string userId, int limit = 10)
    {
        try
        {
            var values = await redis.GetDatabase().ListRangeAsync($"notifications:{userId}", 0, limit - 1);
            return values
                .Where(v => !v.IsNullOrEmpty)
                .Select(v => JsonSerializer.Deserialize<NotificationMessage>(v.ToString(), JsonOptions))
                .OfType<NotificationMessage>()
                .ToList();
        }
        catch
        {
            return [];
        }
    }
}

/// <summary>Đăng ký nhận kênh Redis một lần cho cả ứng dụng và chuyển tin vào NotificationHub.</summary>
public sealed class NotificationSubscriber(IConnectionMultiplexer redis, NotificationHub hub, ILogger<NotificationSubscriber> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var queue = await redis.GetSubscriber().SubscribeAsync(RedisChannel.Literal(NotificationService.ChannelName));
                queue.OnMessage(msg =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<NotificationMessage>(msg.Message.ToString(), NotificationService.JsonOptions);
                        if (message is not null) hub.Dispatch(message);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Bỏ qua thông báo Redis không hợp lệ");
                    }
                });
                logger.LogInformation("Đã đăng ký kênh Redis Pub/Sub {Channel}", NotificationService.ChannelName);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Chưa đăng ký được Redis Pub/Sub, thử lại sau 10 giây");
                try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); } catch (OperationCanceledException) { break; }
            }
        }
    }
}
