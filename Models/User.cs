using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace VietFilm.Models;

[BsonIgnoreExtraElements]
public sealed class User
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string Id { get; set; } = "";
    [BsonElement("username")] public string Username { get; set; } = "";
    [BsonElement("email")] public string Email { get; set; } = "";
    [BsonElement("passwordHash")] public string PasswordHash { get; set; } = "";
    [BsonElement("fullName")] public string FullName { get; set; } = "";
    [BsonElement("avatarUrl")] public string AvatarUrl { get; set; } = "";
    [BsonElement("role")] public string Role { get; set; } = "user";
    [BsonElement("status")] public string Status { get; set; } = "active";
    [BsonElement("favoriteMovieIds")] public List<ObjectId> FavoriteMovieIds { get; set; } = [];
    [BsonElement("createdAt")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [BsonElement("updatedAt")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
