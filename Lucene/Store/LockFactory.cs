namespace Lucene.Store;

public abstract class LockFactory
{
    /// <summary>
    /// Return a new obtained Lock instance identified by lockName.
    /// </summary>
    /// <param name = "lockName">name of the lock to be created.</param>
    /// <exception cref = "LockObtainFailedException">(optional specific exception) if the lock could not be
    ///     obtained because it is currently held elsewhere.</exception>
    /// <exception cref = "IOException">if any i/o error occurs attempting to gain the lock</exception>
    public abstract Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName);
}
