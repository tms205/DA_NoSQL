using System.Text.Encodings.Web;
using System.Text.Json;
using MongoDB.Bson;
using VietFilm.Models;
using VietFilm.Services;
using Xunit;

namespace VietFilm.Tests;

public sealed class BackupJsonTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new ObjectIdJsonConverter(),
            new NullableObjectIdJsonConverter()
        }
    };

    [Fact]
    public void Serialize_VietnameseText_IsNotEscapedToUnicodeSequences()
    {
        var movie = new Movie
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Title = "Bố Già",
            Director = "Trấn Thành, Vũ Ngọc Đãng",
            Summary = "Câu chuyện tình cảm gia đình Việt Nam chân thực và xúc động."
        };

        var json = JsonSerializer.Serialize(movie, JsonOptions);

        Assert.Contains("\"Bố Già\"", json);
        Assert.Contains("\"Trấn Thành, Vũ Ngọc Đãng\"", json);
        Assert.DoesNotContain("\\u1ED1", json); // Does NOT escape 'ố'
        Assert.DoesNotContain("\\u00E0", json); // Does NOT escape 'à'
    }

    [Fact]
    public void Deserialize_MovieJson_RoundtripPreservesVietnameseTextAndObjectId()
    {
        var id = ObjectId.GenerateNewId().ToString();
        var movie = new Movie
        {
            Id = id,
            Title = "Đất Rừng Phương Nam",
            Summary = "Hành trình tìm cha đầy gian nan của cậu bé An."
        };

        var json = JsonSerializer.Serialize(movie, JsonOptions);
        var deserialized = JsonSerializer.Deserialize<Movie>(json, JsonOptions);

        Assert.NotNull(deserialized);
        Assert.Equal(id, deserialized.Id);
        Assert.Equal("Đất Rừng Phương Nam", deserialized.Title);
        Assert.Equal("Hành trình tìm cha đầy gian nan của cậu bé An.", deserialized.Summary);
    }

    [Fact]
    public void Deserialize_ExtendedJsonObjectId_PreservesMovieAndUserIds()
    {
        var movieOid = ObjectId.GenerateNewId();
        var userOid = ObjectId.GenerateNewId();
        var json = $$"""
        {
          "MovieId": { "$oid": "{{movieOid}}" },
          "UserId": { "$oid": "{{userOid}}" },
          "ModeratedBy": { "$oid": "{{userOid}}" },
          "Rating": 5,
          "Content": "Rất hay"
        }
        """;

        var review = JsonSerializer.Deserialize<Review>(json, JsonOptions);

        Assert.NotNull(review);
        Assert.Equal(movieOid, review.MovieId);
        Assert.Equal(userOid, review.UserId);
        Assert.Equal(userOid, review.ModeratedBy);
    }
}
