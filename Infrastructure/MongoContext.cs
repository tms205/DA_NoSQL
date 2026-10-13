using MongoDB.Driver;
using VietFilm.Models;

namespace VietFilm.Infrastructure;

public sealed class MongoContext(IMongoDatabase database)
{
    public IMongoCollection<Movie> Movies { get; } = database.GetCollection<Movie>("movies");
    public IMongoCollection<User> Users { get; } = database.GetCollection<User>("users");
    public IMongoCollection<Review> Reviews { get; } = database.GetCollection<Review>("reviews");
}
