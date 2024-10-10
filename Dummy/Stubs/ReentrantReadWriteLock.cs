namespace System;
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