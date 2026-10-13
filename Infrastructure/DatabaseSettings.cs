namespace VietFilm.Infrastructure;

public sealed class DatabaseSettings
{
    public string MongoConnection { get; set; } = "mongodb://localhost:27017";
    public string MongoDatabase { get; set; } = "vietfilm";
    public string RedisConnection { get; set; } = "localhost:6379";
    public string[] CassandraContactPoints { get; set; } = ["localhost"];
    public string CassandraDataCenter { get; set; } = "datacenter1";
    public string CassandraKeyspace { get; set; } = "vietfilm";
    public string Neo4jUri { get; set; } = "bolt://localhost:7687";
    public string Neo4jUser { get; set; } = "neo4j";
    public string Neo4jPassword { get; set; } = "change-me-neo4j";
    public string AdminEmail { get; set; } = "admin@vietfilm.vn";
    public string AdminPassword { get; set; } = "Admin@123";
}
