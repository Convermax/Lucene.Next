namespace Lucene.Store;

public sealed class SingleInstanceLockFactory : LockFactory
{
    internal readonly HashSet<string> locks = new HashSet<string>();
    public override Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName)
    {
        lock (locks)
        {
            if (locks.Add(lockName))
            {
                return new SingleInstanceLock(lockName, this);
            }
            else
            {
                throw new LockObtainFailedException("lock instance already obtained: (dir=" + dir + ", lockName=" + lockName + ")");
            }
        }
    }

    private class SingleInstanceLock : Lucene.Store.Lock
    {
        private readonly string lockName;
        private volatile bool closed;
        public SingleInstanceLock(string lockName, SingleInstanceLockFactory pclass)
        {
            this.lockName = lockName;
            this.pclass = pclass;
        }

        public override void EnsureValid()
        {
            if (closed)
            {
                throw new ObjectDisposedException("Lock instance already released: " + this);
            }

            // check we are still in the locks map (some debugger or something crazy didn't remove us)
            lock (this.pclass.locks)
            {
                if (!this.pclass.locks.Contains(lockName))
                {
                    throw new ObjectDisposedException("Lock instance was invalidated from map: " + this);
                }
            }
        }

        public override void Dispose()
        {
            lock (this)
            {
                if (closed)
                {
                    return;
                }

                try
                {
                    lock (this.pclass.locks)
                    {
                        if (!this.pclass.locks.Remove(lockName))
                        {
                            throw new ObjectDisposedException("Lock was already released: " + this);
                        }
                    }
                }
                finally
                {
                    closed = true;
                }
            }
        }

        public override string ToString()
        {
            return base.ToString() + ": " + lockName;
        }

        private readonly SingleInstanceLockFactory pclass;
    }
}
