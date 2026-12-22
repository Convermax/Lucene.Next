
namespace J2N;
public class Arena
{
    private MemorySegment.SegmentScope scope;
    internal bool IsDisposed;

    public static Arena OfConfined()
    {
        return new Arena();
    }

    public static Arena OfShared()
    {
        return new Arena();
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