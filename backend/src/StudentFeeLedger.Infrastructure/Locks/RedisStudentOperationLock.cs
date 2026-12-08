using StackExchange.Redis;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Infrastructure.Locks;

/// <summary>
/// Per-student operation lock backed by Redis (production).
/// Coordination only — the database transaction is the source of
/// truth and the backstop (see DECISIONS.md M7). The lock key is
/// <c>student-operation-lock:{studentId}</c>; the value is a random
/// token so only the holder can release it.
///
/// Robustness rules:
/// <list type="bullet">
/// <item><description>Redis down at first use: the connection is
/// attempted lazily and a failure returns
/// <see cref="LockAcquisitionOutcome.StoreUnavailable"/> instead of
/// throwing, so the caller falls back to database-only
/// serialization and a payment is never refused just because the
/// cache is down. A later call retries the connection, so the
/// lock recovers when Redis comes back.</description></item>
/// <item><description>Redis dying mid-operation: a command failure
/// also returns StoreUnavailable; a lock that was acquired but
/// cannot be released expires on its own after 10 seconds, so a
/// stuck lock can never block a student forever.</description></item>
/// <item><description>Lock held by another operation: the caller
/// waits up to 2 seconds (polling every 50 ms) and then gets
/// <see cref="LockAcquisitionOutcome.Busy"/> — the API turns
/// that into a 409, and the cashier retries, instead of the
/// payment being taken twice.</description></item>
/// </list>
/// </summary>
public sealed class RedisStudentOperationLock : IStudentOperationLock
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    private const string ReleaseScript =
        "if redis.call('get', KEYS[1]) == ARGV[1] then return redis.call('del', KEYS[1]) else return 0 end";

    private readonly string _connectionString;
    private readonly object _gate = new();
    private IConnectionMultiplexer? _connection;

    /// <summary>
    /// When the last connection attempt failed. A failed attempt is
    /// not retried for 5 seconds: without this, every payment
    /// while Redis is down would pay the 1-second connect timeout
    /// before falling back to the database.
    /// </summary>
    private DateTime _lastConnectAttemptUtc = DateTime.MinValue;
    private static readonly TimeSpan ConnectRetryDelay = TimeSpan.FromSeconds(5);

    public RedisStudentOperationLock(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<LockAcquisition> AcquireAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var database = TryGetDatabase();
        if (database is null)
        {
            return new LockAcquisition(LockAcquisitionOutcome.StoreUnavailable, Releaser: null);
        }

        var key = LockKey(studentId);
        var token = Guid.NewGuid().ToString("N");
        var deadline = DateTime.UtcNow + WaitTimeout;

        while (true)
        {
            try
            {
                // SET key token NX PX 10000: atomic "take the lock
                // only if nobody holds it". The 10-second expiry is
                // the safety net if the holder crashes before
                // releasing.
                if (await database.StringSetAsync(key, token, LockTtl, When.NotExists))
                {
                    return new LockAcquisition(
                        LockAcquisitionOutcome.Acquired,
                        new RedisLockReleaser(database, key, token));
                }
            }
            catch (RedisException)
            {
                // Redis died mid-operation: fall back to the
                // database transaction rather than failing the
                // payment.
                return new LockAcquisition(LockAcquisitionOutcome.StoreUnavailable, Releaser: null);
            }

            if (DateTime.UtcNow >= deadline)
            {
                return new LockAcquisition(LockAcquisitionOutcome.Busy, Releaser: null);
            }

            await Task.Delay(RetryDelay, cancellationToken);
        }
    }

    private static string LockKey(Guid studentId) => $"student-operation-lock:{studentId:N}";

    /// <summary>
    /// Returns a usable database, or null when Redis cannot be
    /// reached. A failed connection is never cached: the next call
    /// tries again, so the lock recovers when Redis comes back.
    /// <c>AbortOnConnectFail=false</c> means Connect returns a
    /// multiplexer instead of throwing when Redis is down; the
    /// <see cref="IConnectionMultiplexer.IsConnected"/> check then
    /// decides. Timeouts are short (1 second) so a down Redis
    /// costs the payment at most a second before the database
    /// fallback takes over.
    /// </summary>
    private IDatabase? TryGetDatabase()
    {
        if (_connection is { IsConnected: true })
        {
            return _connection.GetDatabase();
        }

        lock (_gate)
        {
            if (_connection is { IsConnected: true })
            {
                return _connection.GetDatabase();
            }

            // Redis was recently unreachable: do not pay the
            // connect timeout again — fall back to the database
            // immediately and retry the connection after the delay.
            if (DateTime.UtcNow - _lastConnectAttemptUtc < ConnectRetryDelay)
            {
                return null;
            }

            _lastConnectAttemptUtc = DateTime.UtcNow;

            try
            {
                _connection?.Dispose();
            }
            catch (RedisException)
            {
                // Disposing a dead connection must not fail the
                // payment either.
            }

            _connection = null;

            try
            {
                var options = ConfigurationOptions.Parse(_connectionString);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 1000;
                options.SyncTimeout = 1000;
                options.AsyncTimeout = 1000;
                _connection = ConnectionMultiplexer.Connect(options);
            }
            catch (RedisException)
            {
                return null;
            }

            return _connection.IsConnected ? _connection.GetDatabase() : null;
        }
    }

    /// <summary>
    /// Releases one lock, only if this holder still owns it: the
    /// Lua script deletes the key only when its value is still
    /// this holder's token, so a lock that expired and was taken by
    /// someone else is never deleted by mistake. Release failures
    /// are swallowed — the 10-second expiry cleans up, and a
    /// payment must never fail because its lock could not be
    /// released.
    /// </summary>
    private sealed class RedisLockReleaser : IAsyncDisposable
    {
        private readonly IDatabase _database;
        private readonly string _key;
        private readonly string _token;
        private bool _released;

        public RedisLockReleaser(IDatabase database, string key, string token)
        {
            _database = database;
            _key = key;
            _token = token;
        }

        public async ValueTask DisposeAsync()
        {
            if (_released)
            {
                return;
            }

            _released = true;
            try
            {
                await _database.ScriptEvaluateAsync(
                    ReleaseScript,
                    new RedisKey[] { _key },
                    new RedisValue[] { _token });
            }
            catch (RedisException)
            {
                // The lock expires on its own; never fail the
                // payment for a release error.
            }
            catch (ObjectDisposedException)
            {
                // The connection went away; same reasoning.
            }
        }
    }
}
