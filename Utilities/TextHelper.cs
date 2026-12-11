using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VietFilm.Utilities;

public static partial class TextHelper
{
    public static string Clean(string? value, int maxLength)
    {
        var clean = AngleBrackets().Replace(value?.Trim() ?? "", "");
        return clean.Length <= maxLength ? clean : clean[..maxLength];
    }

    public static string CleanUrl(string? value, int maxLength = 1000)
    {
        var clean = Clean(value, maxLength);
        if (string.IsNullOrWhiteSpace(clean)) return "";
        if (clean.StartsWith('/') && !clean.StartsWith("//")) return clean;
        if (Uri.TryCreate(clean, UriKind.Absolute, out var uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return clean;
        }
        return "";
    }

    public static List<string> ParseList(string? value) => (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string Slugify(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c == 'đ' || c == 'Đ' ? 'd' : char.ToLowerInvariant(c));
        return InvalidSlug().Replace(builder.ToString(), "-").Trim('-');
    }

    [GeneratedRegex("[<>]")] private static partial Regex AngleBrackets();
    [GeneratedRegex("[^a-z0-9]+", RegexOptions.IgnoreCase)] private static partial Regex InvalidSlug();
}
