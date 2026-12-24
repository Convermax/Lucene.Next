namespace Lucene.Support;

public class SynchronousQueue
{
    internal int QueueCapacity { get; }

    public SynchronousQueue()
    {
    }

    protected SynchronousQueue(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentException($"capacity <= 0: {capacity}", nameof(capacity));
        QueueCapacity = capacity;
    }
}
