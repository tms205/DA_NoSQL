using System.Text.RegularExpressions;

namespace VietFilm.Utilities;

public static partial class YouTubeHelper
{
    public static string? GetVideoId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        url = url.Trim();

        // 1. If url is already an 11-char YouTube Video ID
        if (VideoIdPattern().IsMatch(url)) return url;

        // 2. Comprehensive regex matching for all YouTube URL variants
        var match = FullYouTubeRegex().Match(url);
        if (match.Success && match.Groups[1].Success)
        {
            var id = match.Groups[1].Value;
            if (VideoIdPattern().IsMatch(id)) return id;
        }

        // 3. Fallback Uri-based parsing
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var host = uri.Host.ToLowerInvariant();
            string? candidate = null;
            if (host is "youtu.be" or "www.youtu.be")
            {
                candidate = uri.AbsolutePath.Trim('/').Split('/')[0];
            }
            else if (host.EndsWith("youtube.com", StringComparison.Ordinal) || host.EndsWith("youtube-nocookie.com", StringComparison.Ordinal))
            {
                var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length >= 2 && (segments[0] is "embed" or "shorts" or "live" or "v"))
                {
                    candidate = segments[1];
                }
                else if (segments.Length >= 1 && segments[0] == "watch")
                {
                    candidate = uri.Query.TrimStart('?')
                        .Split('&', StringSplitOptions.RemoveEmptyEntries)
                        .Select(part => part.Split('=', 2))
                        .Where(part => part.Length == 2 && string.Equals(part[0], "v", StringComparison.OrdinalIgnoreCase))
                        .Select(part => Uri.UnescapeDataString(part[1]))
                        .FirstOrDefault();
                }
            }

            if (!string.IsNullOrWhiteSpace(candidate) && VideoIdPattern().IsMatch(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant)]
    private static partial Regex VideoIdPattern();

    [GeneratedRegex(@"(?:youtu\.be\/|youtube\.com\/(?:embed\/|v\/|shorts\/|live\/|watch\?(?:.*&)?v=))([A-Za-z0-9_-]{11})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FullYouTubeRegex();
}
