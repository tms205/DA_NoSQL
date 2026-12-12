using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VietFilm.Services;

namespace VietFilm.Controllers;

public sealed class NotificationsController(NotificationHub hub, NotificationService notifications) : Controller
{
    /// <summary>Server-Sent Events: trình duyệt giữ kết nối và nhận thông báo realtime.</summary>
    [HttpGet("thong-bao/stream")]
    public async Task Stream()
    {
        var userId = User.Identity?.IsAuthenticated == true ? User.FindFirst("id")?.Value : null;
        Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        var ct = HttpContext.RequestAborted;
        var (id, reader) = hub.Connect(userId);
        try
        {
            await Response.WriteAsync("retry: 5000\n: connected\n\n", ct);
            await Response.Body.FlushAsync(ct);
            while (!ct.IsCancellationRequested)
            {
                // Heartbeat every 25s keeps proxies from closing the idle connection.
                using var heartbeat = CancellationTokenSource.CreateLinkedTokenSource(ct);
                heartbeat.CancelAfter(TimeSpan.FromSeconds(25));
                try
                {
                    if (await reader.WaitToReadAsync(heartbeat.Token))
                    {
                        while (reader.TryRead(out var payload))
                        {
                            await Response.WriteAsync($"data: {payload}\n\n", ct);
                        }
                    }
                    else break;
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    await Response.WriteAsync(": ping\n\n", ct);
                }
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Browser closed the tab.
        }
        finally
        {
            hub.Disconnect(id);
        }
    }

    /// <summary>10 thông báo cá nhân gần nhất (Redis List notifications:{userId}).</summary>
    [Authorize, HttpGet("thong-bao")]
    public async Task<IActionResult> Recent()
    {
        var userId = User.FindFirst("id")!.Value;
        return Json(await notifications.GetRecentAsync(userId));
    }
}
