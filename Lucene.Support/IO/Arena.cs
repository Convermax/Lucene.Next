namespace Lucene.Support;

public class Arena
{
    private static long lastId;

    internal readonly long Id = Interlocked.Increment(ref lastId);
    private readonly MemorySegment.SegmentScope scope;
    // Only set for a confined arena. Reads are not checked, only what asks IsAccessibleBy.
    private Thread? owner;
    internal volatile bool IsDisposed;

    public Arena()
    {
        scope = new MemorySegment.SegmentScope(this);
    }

    public static Arena OfConfined()
    {
        return new Arena { owner = Thread.CurrentThread };
    }

    public static Arena OfShared()
    {
        return new Arena();
    }

    internal bool IsAccessibleBy(Thread thread)
    {
        return owner is null || owner == thread;
    }

    // Virtual so a ref-counted arena unmaps only on its last release: callers hold it as Arena.
    public virtual void Dispose()
    {
        IsDisposed = true;
        MappedReads.Await(this);
        Interlocked.Exchange(ref OnDispose, null)?.Invoke(this, EventArgs.Empty);
    }

    public MemorySegment.SegmentScope Scope()
    {
        return scope;
    }

    public event EventHandler? OnDispose;
}
