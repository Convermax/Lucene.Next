namespace Lucene.Store;

public abstract class Lock : IDisposable
{
    /// <summary>
    /// Releases exclusive access.
    ///
    /// <p>Note that exceptions thrown from close may require human intervention, as it may mean the
    /// lock was no longer valid, or that fs permissions prevent removal of the lock file, or other
    /// reasons.
    ///
    /// <p>{@inheritDoc}
    /// </summary>
    /// <exception cref = "LockReleaseFailedException">optional specific exception) if the lock could not be
    ///     properly released.</exception>
    public abstract void Dispose();
    /// <summary>
    /// Best effort check that this lock is still valid. Locks could become invalidated externally for
    /// a number of reasons, for example if a user deletes the lock file manually or when a network
    /// filesystem is in use.
    /// </summary>
    /// <exception cref = "IOException">if the lock is no longer valid.</exception>
    public abstract void EnsureValid();
}
