using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace VietFilm.Models;

[BsonIgnoreExtraElements]
public sealed class Person
{
    [BsonElement("name")] public string Name { get; set; } = "";
    [BsonElement("role")] public string Role { get; set; } = "";
    [BsonElement("photoUrl")] public string PhotoUrl { get; set; } = "";
}

[BsonIgnoreExtraElements]
public sealed class Movie
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string Id { get; set; } = "";
    [BsonElement("title")] public string Title { get; set; } = "";
    [BsonElement("slug")] public string Slug { get; set; } = "";
    [BsonElement("summary")] public string Summary { get; set; } = "";
    [BsonElement("releaseYear")] public int ReleaseYear { get; set; }
    [BsonElement("runtimeMinutes")] public int RuntimeMinutes { get; set; } = 100;
    [BsonElement("type")] public string Type { get; set; } = "movie";
    [BsonElement("genres")] public List<string> Genres { get; set; } = [];
    [BsonElement("director")] public string Director { get; set; } = "";
    [BsonElement("cast")] public List<Person> Cast { get; set; } = [];
    [BsonElement("posterUrl")] public string PosterUrl { get; set; } = "";
    [BsonElement("bannerUrl")] public string BannerUrl { get; set; } = "";
    [BsonElement("trailerUrl")] public string TrailerUrl { get; set; } = "";
    [BsonElement("published")] public bool Published { get; set; } = true;
    [BsonElement("averageRating")] public double AverageRating { get; set; }
    [BsonElement("reviewCount")] public int ReviewCount { get; set; }
    [BsonElement("viewCount")] public long ViewCount { get; set; }
    [BsonElement("createdAt")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [BsonElement("updatedAt")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
