namespace Lucene.Util.Hnsw;

/// <summary>
/// Provide (read-and-write) striped locks for access to nodes of an <see cref="OnHeapHnswGraph"/>. For use
/// by <see cref="HnswConcurrentMergeBuilder"/> and its HnswGraphBuilders.
/// </summary>
internal sealed class HnswLock
{
    private static readonly int NUM_LOCKS = 512;
    private readonly ReentrantReadWriteLock[] locks;
    internal HnswLock()
    {
        locks = new ReentrantReadWriteLock[NUM_LOCKS];
        for (int i = 0; i < NUM_LOCKS; i++)
        {
            locks[i] = new ReentrantReadWriteLock();
        }
    }

    internal ReentrantReadWriteLock.Lock Read(int level, int node)
    {
        int lockid = Hash(level, node) % NUM_LOCKS;
        ReentrantReadWriteLock.ReadLock @lock = locks[lockid].GetReadLock();
        @lock.Lock();
        return @lock;
    }

    internal ReentrantReadWriteLock.Lock Write(int level, int node)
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
