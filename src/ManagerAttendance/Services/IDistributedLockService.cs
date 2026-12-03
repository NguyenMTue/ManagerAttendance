namespace ManagerAttendance.Services;

public interface IDistributedLockService
{
    /// <summary>
    /// Attempts to acquire an exclusive non-blocking lock on the specified resource key.
    /// Returns an <see cref="IAsyncDisposable"/> handle if acquired, or null if already locked.
    /// </summary>
    Task<IAsyncDisposable?> AcquireLockAsync(string resourceKey, TimeSpan expiry, CancellationToken cancellationToken = default);
}
