using Cassandra;
using Microsoft.Extensions.Options;

namespace VietFilm.Infrastructure;

public sealed class CassandraContext
{
    private readonly DatabaseSettings _settings;
    private readonly Lazy<Task<Cassandra.ISession>> _session;

    public CassandraContext(IOptions<DatabaseSettings> options)
    {
        _settings = options.Value;
        _session = new Lazy<Task<Cassandra.ISession>>(ConnectAsync);
    }

    public Task<Cassandra.ISession> GetSessionAsync() => _session.Value;

    private async Task<Cassandra.ISession> ConnectAsync()
    {
        var cluster = Cluster.Builder()
            .AddContactPoints(_settings.CassandraContactPoints)
            .WithLoadBalancingPolicy(new DCAwareRoundRobinPolicy(_settings.CassandraDataCenter))
            .Build();
        var session = await cluster.ConnectAsync();
        await session.ExecuteAsync(new SimpleStatement($"CREATE KEYSPACE IF NOT EXISTS {_settings.CassandraKeyspace} WITH replication = {{'class':'SimpleStrategy','replication_factor':1}}"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.activity_by_user (user_id text,event_date date,event_time timestamp,event_id timeuuid,action text,movie_id text,metadata text,PRIMARY KEY ((user_id,event_date),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC)"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.activity_by_month (month text,action text,event_time timestamp,event_id timeuuid,user_id text,movie_id text,metadata text,PRIMARY KEY ((month,action),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC)"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.views_by_movie (movie_id text,view_date date,viewed_at timestamp,event_id timeuuid,user_id text,PRIMARY KEY ((movie_id,view_date),viewed_at,event_id)) WITH CLUSTERING ORDER BY (viewed_at DESC)"));
        return session;
    }
}
