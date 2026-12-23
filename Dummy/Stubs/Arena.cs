
namespace J2N;
public class Arena
{
    private MemorySegment.SegmentScope scope;
    // Only set for a confined arena. Reads are not checked, only what asks IsAccessibleBy.
    private Thread? owner;
    internal bool IsDisposed;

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
        this.OnDispose?.Invoke(this, null);
    }

    public MemorySegment.SegmentScope Scope()
    {
        if(scope is null)
        {
            scope = new MemorySegment.SegmentScope(this);
        }
        return scope;
    }
    public event EventHandler OnDispose;

}