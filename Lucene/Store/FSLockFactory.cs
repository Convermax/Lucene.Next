namespace Lucene.Store;

/// <summary>
/// Base class for file system based locking implementation. This class is explicitly checking that
/// the passed <see cref="Directory"/> is an <see cref="FSDirectory"/>.
/// </summary>
public abstract class FSLockFactory : LockFactory
{
    /// <summary>
    /// Returns the default locking implementation for this platform. This method currently always
    /// returns <see cref="NativeFSLockFactory"/>.
    /// </summary>
    public static FSLockFactory GetDefault()
    {
        return NativeFSLockFactory.INSTANCE;
    }

    public override Lock ObtainLock(Directory dir, string lockName)
    {
        if (!(dir is FSDirectory))
        {
            throw new NotSupportedException(GetType().GetSimpleName() + " can only be used with FSDirectory subclasses, got: " + dir);
        }

        return ObtainFSLock((FSDirectory)dir, lockName);
    }

    /// <summary>
    /// Implement this method to obtain a lock for a FSDirectory instance.
    /// </summary>
    /// <exception cref = "IOException">if the lock could not be obtained.</exception>
    protected abstract Lock ObtainFSLock(FSDirectory dir, string lockName);
}
