namespace Lucene.Store;

/// <summary>
/// <para>
/// An interprocess mutex lock.
/// </para>
/// <para>
/// Typical use might look like:
/// </para>
/// <code>
///   try (final Lock lock = directory.obtainLock("my.lock")) {
///     // ... code to execute while locked ...
///   }
/// </code>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="Directory.ObtainLock(string)"/>
public abstract class Lock : IDisposable
{
    /// <summary>
    /// <para>
    /// Releases exclusive access.
    /// </para>
    /// <para>
    /// Note that exceptions thrown from close may require human intervention, as it may mean the
    /// lock was no longer valid, or that fs permissions prevent removal of the lock file, or other
    /// reasons.
    /// </para>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// </summary>
    /// <exception cref="LockReleaseFailedException">optional specific exception) if the lock could not be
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
