namespace Lucene.Store;

/// <summary>
/// <para>
/// Base class for Locking implementation. <see cref="Directory"/> uses instances of this class to
/// implement locking.
/// </para>
/// <para>
/// Lucene uses <see cref="NativeFSLockFactory"/> by default for <see cref="FSDirectory"/>-based index
/// directories.
/// </para>
/// <para>
/// Special care needs to be taken if you change the locking implementation: First be certain that
/// no writer is in fact writing to the index otherwise you can easily corrupt your index. Be sure to
/// do the LockFactory change on all Lucene instances and clean up all leftover lock files before
/// starting the new configuration for the first time. Different implementations can not work
/// together!
/// </para>
/// <para>
/// If you suspect that some LockFactory implementation is not working properly in your
/// environment, you can easily test it by using <see cref="VerifyingLockFactory"/>, <c>LockVerifyServer</c> and <c>LockStressTest</c>.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>LockVerifyServer</c></para>
/// <para>See <c>LockStressTest</c></para>
/// </remarks>
/// <seealso cref="VerifyingLockFactory"/>
public abstract class LockFactory
{
    /// <summary>
    /// Return a new obtained Lock instance identified by lockName.
    /// </summary>
    /// <param name = "lockName">name of the lock to be created.</param>
    /// <exception cref = "LockObtainFailedException">(optional specific exception) if the lock could not be
    ///     obtained because it is currently held elsewhere.</exception>
    /// <exception cref = "IOException">if any i/o error occurs attempting to gain the lock</exception>
    public abstract Lock ObtainLock(Directory dir, string lockName);
}
