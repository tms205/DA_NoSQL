using System.Diagnostics;
using Cassandra;
using Microsoft.Extensions.Options;

namespace VietFilm.Infrastructure;

public sealed class CassandraContext : IDisposable
{
    private readonly DatabaseSettings _settings;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private ICluster? _cluster;
    private Cassandra.ISession? _session;

    public CassandraContext(IOptions<DatabaseSettings> options)
    {
        _settings = options.Value;
    }

    public async Task<Cassandra.ISession> GetSessionAsync()
    {
        if (_session is { IsDisposed: false }) return _session;

        await _lock.WaitAsync();
        try
        {
            if (_session is { IsDisposed: false }) return _session;

            _cluster?.Dispose();
            _cluster = Cluster.Builder()
                .AddContactPoints(_settings.CassandraContactPoints)
                .WithLoadBalancingPolicy(new DCAwareRoundRobinPolicy(_settings.CassandraDataCenter))
                .Build();
            var session = await _cluster.ConnectAsync();
            await EnsureSchemaAsync(session);
            _session = session;
            return _session;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<(bool Online, long LatencyMs)> PingAsync()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var session = await GetSessionAsync();
            await session.ExecuteAsync(new SimpleStatement("SELECT now() FROM system.local"));
            return (true, sw.ElapsedMilliseconds);
        }
        catch
        {
            return (false, sw.ElapsedMilliseconds);
        }
    }

    private async Task EnsureSchemaAsync(Cassandra.ISession session)
    {
        const int ttlSeconds = 7_776_000; // 90 days
        await session.ExecuteAsync(new SimpleStatement($"CREATE KEYSPACE IF NOT EXISTS {_settings.CassandraKeyspace} WITH replication = {{'class':'SimpleStrategy','replication_factor':1}}"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.activity_by_user (user_id text,event_date date,event_time timestamp,event_id timeuuid,action text,movie_id text,metadata text,PRIMARY KEY ((user_id,event_date),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC) AND default_time_to_live = {ttlSeconds}"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.activity_by_month (month text,action text,event_time timestamp,event_id timeuuid,user_id text,movie_id text,metadata text,PRIMARY KEY ((month,action),event_time,event_id)) WITH CLUSTERING ORDER BY (event_time DESC) AND default_time_to_live = {ttlSeconds}"));
        await session.ExecuteAsync(new SimpleStatement($"CREATE TABLE IF NOT EXISTS {_settings.CassandraKeyspace}.views_by_movie (movie_id text,view_date date,viewed_at timestamp,event_id timeuuid,user_id text,PRIMARY KEY ((movie_id,view_date),viewed_at,event_id)) WITH CLUSTERING ORDER BY (viewed_at DESC) AND default_time_to_live = {ttlSeconds}"));
        // Ensure existing tables created prior to TTL configuration also receive the 90-day default TTL.
        await session.ExecuteAsync(new SimpleStatement($"ALTER TABLE {_settings.CassandraKeyspace}.activity_by_user WITH default_time_to_live = {ttlSeconds}"));
        await session.ExecuteAsync(new SimpleStatement($"ALTER TABLE {_settings.CassandraKeyspace}.activity_by_month WITH default_time_to_live = {ttlSeconds}"));
        await session.ExecuteAsync(new SimpleStatement($"ALTER TABLE {_settings.CassandraKeyspace}.views_by_movie WITH default_time_to_live = {ttlSeconds}"));
    }

    public void Dispose()
    {
        _session?.Dispose();
        _cluster?.Dispose();
        _lock.Dispose();
    }
}
