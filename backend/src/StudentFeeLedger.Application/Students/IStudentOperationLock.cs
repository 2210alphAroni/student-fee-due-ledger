namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Outcome of trying to acquire the per-student operation lock.
/// <list type="bullet">
/// <item><description><see cref="Acquired"/> — this caller holds the lock; release it through <see cref="LockAcquisition.Releaser"/>.</description></item>
/// <item><description><see cref="Busy"/> — another payment or reversal for the same student is already in progress; the caller must not proceed.</description></item>
/// <item><description><see cref="StoreUnavailable"/> — the lock store itself (Redis) could not be reached. The caller falls back to database-only serialization (the serializable transaction plus the unique receipt index still guarantee the brief's rules); the payment is never refused just because the cache is down.</description></item>
/// </list>
/// </summary>
public enum LockAcquisitionOutcome
{
    Acquired,
    Busy,
    StoreUnavailable,
}

/// <summary>
/// The result of a lock acquisition attempt. <see cref="Releaser"/>
/// is non-null only when <see cref="Outcome"/> is
/// <see cref="LockAcquisitionOutcome.Acquired"/>.
/// </summary>
public sealed record LockAcquisition(LockAcquisitionOutcome Outcome, IAsyncDisposable? Releaser);

/// <summary>
/// Per-student operation lock: at most one payment or reversal for
/// a given student runs at a time, across all app instances. The
/// lock is coordination only — the database transaction is the
/// source of truth and the backstop (see DECISIONS.md M7).
/// Implementations: Redis (production) and in-memory (tests).
/// </summary>
public interface IStudentOperationLock
{
    /// <summary>
    /// Tries to acquire the lock for one student. Waits briefly for
    /// a lock held by another operation; returns
    /// <see cref="LockAcquisitionOutcome.Busy"/> when it stays held,
    /// and <see cref="LockAcquisitionOutcome.StoreUnavailable"/>
    /// when the lock store itself cannot be reached.
    /// </summary>
    Task<LockAcquisition> AcquireAsync(Guid studentId, CancellationToken cancellationToken = default);
}
