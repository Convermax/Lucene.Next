namespace Lucene.Store;

public sealed class NoLockFactory : LockFactory
{
    /// <summary>
    /// The singleton
    /// </summary>
    public static readonly NoLockFactory INSTANCE = new NoLockFactory();
    // visible for AssertingLock!
    private static readonly NoLock SINGLETON_LOCK = new NoLock();
    private NoLockFactory()
    {
    }

    public override Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName)
    {
        return SINGLETON_LOCK;
    }

    private class NoLock : Lucene.Store.Lock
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
