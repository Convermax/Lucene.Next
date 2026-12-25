namespace Lucene.Support;

public class ReentrantReadWriteLock : ReadWriteLock
{
    private readonly object sync = new object();
    private readonly Dictionary<int, int> readHolds = new Dictionary<int, int>();
    private int writer;
    private int writeHolds;
    private int waitingWriters;
    private readonly ReadLock readLock;
    private readonly WriteLock writeLock;

    public ReentrantReadWriteLock()
    {
        readLock = new ReadLock(this);
        writeLock = new WriteLock(this);
    }

    public ReadLock GetReadLock()
    {
        return readLock;
    }

    public WriteLock GetWriteLock()
    {
        return writeLock;
    }

    private void Wait(ref bool interrupted)
    {
        try
        {
            Monitor.Wait(sync);
        }
        catch (ThreadInterruptedException)
        {
            interrupted = true;
            while (!Monitor.IsEntered(sync))
            {
                try
                {
                    Monitor.Enter(sync);
                }
                catch (ThreadInterruptedException)
                {
                }
            }
        }
    }

    public abstract class Lock
    {
        public abstract bool IsHeldByCurrentThread { get; }

        public abstract void Unlock();
    }

    public class ReadLock : Lock
    {
        private readonly ReentrantReadWriteLock owner;

        internal ReadLock(ReentrantReadWriteLock owner)
        {
            this.owner = owner;
        }

        public void Lock()
        {
            var me = Environment.CurrentManagedThreadId;
            var interrupted = false;
            lock (owner.sync)
            {
                var reentrant = owner.writer == me || owner.readHolds.ContainsKey(me);
                while (!reentrant && (owner.writer != 0 || owner.waitingWriters > 0))
                {
                    owner.Wait(ref interrupted);
                }
                owner.readHolds[me] = owner.readHolds.GetValueOrDefault(me) + 1;
            }
            if (interrupted)
                Thread.CurrentThread.Interrupt();
        }

        public override bool IsHeldByCurrentThread
        {
            get
            {
                lock (owner.sync)
                {
                    return owner.readHolds.ContainsKey(Environment.CurrentManagedThreadId);
                }
            }
        }

        public override void Unlock()
        {
            var me = Environment.CurrentManagedThreadId;
            lock (owner.sync)
            {
                if (!owner.readHolds.TryGetValue(me, out var holds))
                    throw new SynchronizationLockException("attempt to unlock read lock, not locked by current thread");
                if (holds == 1)
                    owner.readHolds.Remove(me);
                else
                    owner.readHolds[me] = holds - 1;
                Monitor.PulseAll(owner.sync);
            }
        }
    }

    public class WriteLock : Lock
    {
        private readonly ReentrantReadWriteLock owner;

        internal WriteLock(ReentrantReadWriteLock owner)
        {
            this.owner = owner;
        }

        public void Lock()
        {
            var me = Environment.CurrentManagedThreadId;
            var interrupted = false;
            lock (owner.sync)
            {
                if (owner.writer != me)
                {
                    owner.waitingWriters++;
                    while (owner.writer != 0 || owner.readHolds.Count > 0)
                    {
                        owner.Wait(ref interrupted);
                    }
                    owner.waitingWriters--;
                    owner.writer = me;
                }
                owner.writeHolds++;
            }
            if (interrupted)
                Thread.CurrentThread.Interrupt();
        }

        public override bool IsHeldByCurrentThread
        {
            get
            {
                lock (owner.sync)
                {
                    return owner.writer == Environment.CurrentManagedThreadId;
                }
            }
        }

        public override void Unlock()
        {
            lock (owner.sync)
            {
                if (owner.writer != Environment.CurrentManagedThreadId)
                    throw new SynchronizationLockException("current thread does not hold the write lock");
                if (--owner.writeHolds == 0)
                {
                    owner.writer = 0;
                    Monitor.PulseAll(owner.sync);
                }
            }
        }
    }
}
