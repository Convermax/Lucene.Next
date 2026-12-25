namespace Lucene.Store;

/// <summary>
/// Use this <see cref="LockFactory"/> to disable locking entirely. This is a singleton, you have to use
/// <c>INSTANCE</c>.
/// </summary>
/// <seealso cref="LockFactory"/>
public sealed class NoLockFactory : LockFactory
{
    /// <summary>
    /// The singleton
    /// </summary>
    public static readonly NoLockFactory Instance = new NoLockFactory();
    // visible for AssertingLock!
    private static readonly NoLock SingletonLock = new NoLock();
    private NoLockFactory()
    {
    }

    public override Lock ObtainLock(Directory dir, string lockName)
    {
        return SingletonLock;
    }

    private class NoLock : Lock
    {
        public override void Dispose()
        {
        }

        public override void EnsureValid()
        {
        }

        public override string ToString()
        {
            return "NoLock";
        }
    }
}
