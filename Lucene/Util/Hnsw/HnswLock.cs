using J2N;

namespace Lucene.Util.Hnsw;

public sealed class HnswLock
{
    private static readonly int NUM_LOCKS = 512;
    private readonly J2N.ReentrantReadWriteLock[] locks;
    internal HnswLock()
    {
        locks = new J2N.ReentrantReadWriteLock[NUM_LOCKS];
        for (int i = 0; i < NUM_LOCKS; i++)
        {
            locks[i] = new J2N.ReentrantReadWriteLock();
        }
    }

    internal J2N.ReentrantReadWriteLock.Lock Read(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        ReentrantReadWriteLock.ReadLock @lock = locks[lockid].GetReadLock();
        @lock.Lock();
        return @lock;
    }

    internal J2N.ReentrantReadWriteLock.Lock Write(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        ReentrantReadWriteLock.WriteLock @lock = locks[lockid].GetWriteLock();
        @lock.Lock();
        return @lock;
    }

    private static int Hash(int v1, int v2)
    {
        return v1 * 31 + v2;
    }
}
