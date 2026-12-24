namespace Lucene.Util;

/// <summary>
/// Manages reference counting for a given object. Extensions can override <c>Release()</c> to do
/// custom logic when reference counting hits 0.
/// </summary>
public class RefCount<T>
{
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    protected readonly T @object;
    public RefCount(T @object)
    {
        this.@object = @object;
    }

    /// <summary>
    /// Called when reference counting hits 0. By default this method does nothing, but extensions can
    /// override to e.g. release resources attached to object that is managed by this class.
    /// </summary>
    protected virtual void Release()
    {
    }

    /// <summary>
    /// Decrements the reference counting of this object. When reference counting hits 0, calls <see cref="Release()"/>.
    /// </summary>
    public void DecRef()
    {
        int rc = refCount.DecrementAndGet();
        if (rc == 0)
        {
            try
            {
                Release();
            }
            catch (Exception)
            {
                // Put reference back on failure
                refCount.IncrementAndGet();
                throw;
            }
        }
        else if (rc < 0)
        {
            throw new InvalidOperationException("too many decRef calls: refCount is " + rc + " after decrement");
        }
    }

    public T Get()
    {
        return @object;
    }

    /// <summary>
    /// Returns the current reference count.
    /// </summary>
    public int GetRefCount()
    {
        return refCount.Get();
    }

    /// <summary>
    /// Increments the reference count. Calls to this method must be matched with calls to <see cref="DecRef()"/>.
    /// </summary>
    public void IncRef()
    {
        refCount.IncrementAndGet();
    }
}
