using VietFilm.Utilities;
using Xunit;

namespace VietFilm.Tests;

public sealed class TextHelperTests
{
    [Fact]
    public void Clean_StripsAngleBracketsAndTrims() => Assert.Equal("scriptalert('x')/script", TextHelper.Clean("  <script>alert('x')</script>  ", 100));

    [Fact]
    public void Clean_LimitsLength() => Assert.Equal("abc", TextHelper.Clean("abcdef", 3));

    [Fact]
    public void ParseList_RemovesBlankAndDuplicateValues() => Assert.Equal(["Tâm lý", "Hài"], TextHelper.ParseList("Tâm lý, , Hài, tâm lý"));

    [Theory]
    [InlineData("Mắt Biếc", "mat-biec")]
    [InlineData("Đất Rừng Phương Nam", "dat-rung-phuong-nam")]
    [InlineData("Bố Già!", "bo-gia")]
    public void Slugify_ConvertsVietnameseText(string value, string expected) => Assert.Equal(expected, TextHelper.Slugify(value));

    [Theory]
    [InlineData("/uploads/avatars/u1.jpg", "/uploads/avatars/u1.jpg")]
    [InlineData("https://example.com/poster.jpg", "https://example.com/poster.jpg")]
    [InlineData("javascript:alert(1)", "")]
    [InlineData("data:text/html,<script>alert(1)</script>", "")]
    [InlineData("//evil.example/a.png", "")]
    public void CleanUrl_AllowsSafeSchemesAndRejectsUnsafeSchemes(string input, string expected) =>
        Assert.Equal(expected, TextHelper.CleanUrl(input));
}
