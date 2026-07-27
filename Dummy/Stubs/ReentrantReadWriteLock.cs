namespace J2N;
public class ReentrantReadWriteLock:ReadWriteLock
{
    private bool v;

    public ReentrantReadWriteLock()
    {
    }

    public ReentrantReadWriteLock(bool v)
    {
        this.v = v;
    }
    public static ReentrantReadWriteLock Create(ReaderWriterLockSlim l)
    {
        throw new NotImplementedException();
    }
    public ReadLock GetReadLock()
    {
        throw new NotImplementedException();
    }

    public WriteLock GetWriteLock()
    {
        throw new NotImplementedException();
    }

    public class Lock
    {
        public bool IsHeldByCurrentThread()
        {
            throw new NotImplementedException();
        }
        
        public void Unlock()
        {
            throw new NotImplementedException();
        }
    }
    
    public class ReadLock: Lock
    {
        public void Lock()
        {
            throw new NotImplementedException();
        }
        public bool TryLock()
        {
            throw new NotImplementedException();
        }
    }

    public class WriteLock: Lock
    {
        public void Lock()
        {
            throw new NotImplementedException();
        }
    }
}