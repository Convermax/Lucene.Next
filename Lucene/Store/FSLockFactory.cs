using J2N;

namespace Lucene.Store;

public abstract class FSLockFactory : LockFactory
{
    /// <summary>
    /// Returns the default locking implementation for this platform. This method currently always
    /// returns {@link NativeFSLockFactory}.
    /// </summary>
    public static FSLockFactory GetDefault()
    {
        return NativeFSLockFactory.INSTANCE;
    }

    public override Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName)
    {
        if (!(dir is FSDirectory))
        {
            throw new NotSupportedException(GetType().GetSimpleName() + " can only be used with FSDirectory subclasses, got: " + dir);
        }

        return ObtainFSLock((FSDirectory)(dir), lockName);
    }

    /// <summary>
    /// Implement this method to obtain a lock for a FSDirectory instance.
    /// </summary>
    /// <exception cref = "IOException">if the lock could not be obtained.</exception>
    protected abstract Lucene.Store.Lock ObtainFSLock(FSDirectory dir, string lockName);
}
