using VietFilm.Utilities;
using Xunit;

namespace VietFilm.Tests;

public sealed class YouTubeHelperTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=IkaP0KJWTsQ", "IkaP0KJWTsQ")]
    [InlineData("https://youtu.be/d1ZHdosjNX8", "d1ZHdosjNX8")]
    [InlineData("https://www.youtube-nocookie.com/embed/BoLcxRpylpA", "BoLcxRpylpA")]
    [InlineData("https://www.youtube.com/shorts/Sx0gdaeeGi4", "Sx0gdaeeGi4")]
    [InlineData("https://www.youtube.com/v/IOco8EYgxx4", "IOco8EYgxx4")]
    [InlineData("jluSu8Rw6YE", "jluSu8Rw6YE")]
    [InlineData("  https://www.youtube.com/watch?v=jluSu8Rw6YE&feature=shared  ", "jluSu8Rw6YE")]
    [InlineData("https://www.youtube.com/watch?si=abc123xyz&v=3Y4j_lZhtB4", "3Y4j_lZhtB4")]
    public void GetVideoId_ExtractsSupportedYouTubeUrls(string url, string expected) =>
        Assert.Equal(expected, YouTubeHelper.GetVideoId(url));

    [Theory]
    [InlineData("https://www.youtube.com/results?search_query=trailer")]
    [InlineData("https://example.com/watch?v=IkaP0KJWTsQ")]
    [InlineData("")]
    public void GetVideoId_RejectsNonVideoUrls(string url) => Assert.Null(YouTubeHelper.GetVideoId(url));
}
