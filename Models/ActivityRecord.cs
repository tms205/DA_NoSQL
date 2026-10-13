using System;

namespace VietFilm.Models;

public sealed class ActivityRecord
{
    public string Action { get; set; } = string.Empty;
    public DateTime EventTime { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = "anonymous";
    public string MovieId { get; set; } = string.Empty;
    public string Metadata { get; set; } = "{}";
}

public sealed class EnrichedActivityLog
{
    public DateTime EventTime { get; set; } = DateTime.UtcNow;
    public string Action { get; set; } = string.Empty;
    public string UserName { get; set; } = "Khách vãng lai";
    public string MovieTitle { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}
