using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;
using VietFilm.Models;

namespace VietFilm.Infrastructure;

public sealed class MongoContext(IMongoDatabase database)
{
    public IMongoDatabase Database { get; } = database;
    public IMongoCollection<Movie> Movies { get; } = database.GetCollection<Movie>("movies");
    public IMongoCollection<User> Users { get; } = database.GetCollection<User>("users");
    public IMongoCollection<Review> Reviews { get; } = database.GetCollection<Review>("reviews");

    public async Task<(bool Online, long LatencyMs)> PingAsync(CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await Database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
            return (true, sw.ElapsedMilliseconds);
        }
        catch
        {
            return (false, sw.ElapsedMilliseconds);
        }
    }
}
