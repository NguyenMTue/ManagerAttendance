using System.Collections.Concurrent;
using StackExchange.Redis;

namespace ManagerAttendance.Services;

/// <summary>
/// Distributed mutex backed by Redis SET NX PX with atomic Lua compare-and-delete release.
/// Falls back to an in-process per-key SemaphoreSlim when Redis is not configured or unreachable.
/// </summary>
public class RedisDistributedLockService : IDistributedLockService
{
    private const string ReleaseScript =
        "if redis.call('get', KEYS[1]) == ARGV[1] then return redis.call('del', KEYS[1]) else return 0 end";

    private readonly IConnectionMultiplexer? _connectionMultiplexer;
    private readonly ILogger<RedisDistributedLockService>? _logger;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _localLocks = new(StringComparer.Ordinal);

    public RedisDistributedLockService(
        IConnectionMultiplexer? connectionMultiplexer = null,
        ILogger<RedisDistributedLockService>? logger = null)
    {
        _connectionMultiplexer = connectionMultiplexer;
        _logger = logger;
    }

    public async Task<IAsyncDisposable?> AcquireLockAsync(
        string resourceKey,
        TimeSpan expiry,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            throw new ArgumentException("Lock resource key cannot be empty.", nameof(resourceKey));
        }

        if (_connectionMultiplexer is { IsConnected: true })
        {
            try
            {
                var db = _connectionMultiplexer.GetDatabase();
                var lockToken = Guid.NewGuid().ToString("N");
                var acquired = await db.StringSetAsync(resourceKey, lockToken, expiry, When.NotExists);

                return acquired
                    ? new RedisLockHandle(db, resourceKey, lockToken, _logger)
                    : null;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Redis lock error for key '{ResourceKey}'. Falling back to in-process lock.", resourceKey);
            }
        }

        var semaphore = _localLocks.GetOrAdd(resourceKey, _ => new SemaphoreSlim(1, 1));
        if (!await semaphore.WaitAsync(0, cancellationToken))
        {
            return null;
        }

        return new LocalLockHandle(semaphore);
    }

    private sealed class RedisLockHandle : IAsyncDisposable
    {
        private readonly IDatabase _database;
        private readonly string _key;
        private readonly string _token;
        private readonly ILogger? _logger;
        private int _released;

        public RedisLockHandle(IDatabase database, string key, string token, ILogger? logger)
        {
            _database = database;
            _key = key;
            _token = token;
            _logger = logger;
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0)
            {
                return;
            }

            try
            {
                await _database.ScriptEvaluateAsync(ReleaseScript, [(RedisKey)_key], [(RedisValue)_token]);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to release Redis lock '{ResourceKey}'. It will expire automatically.", _key);
            }
        }
    }

    private sealed class LocalLockHandle : IAsyncDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private int _released;

        public LocalLockHandle(SemaphoreSlim semaphore)
        {
            _semaphore = semaphore;
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                _semaphore.Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
