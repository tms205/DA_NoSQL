using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace VietFilm.Models;

[BsonIgnoreExtraElements]
public sealed class Review
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string Id { get; set; } = "";
    [BsonElement("movieId")] public ObjectId MovieId { get; set; }
    [BsonElement("userId")] public ObjectId UserId { get; set; }
    [BsonElement("rating")] public int Rating { get; set; }
    [BsonElement("title")] public string Title { get; set; } = "";
    [BsonElement("content")] public string Content { get; set; } = "";
    [BsonElement("status")] public string Status { get; set; } = "pending";
    [BsonElement("moderatedBy")] public ObjectId? ModeratedBy { get; set; }
    [BsonElement("moderatedAt")] public DateTime? ModeratedAt { get; set; }
    [BsonElement("createdAt")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [BsonElement("updatedAt")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
