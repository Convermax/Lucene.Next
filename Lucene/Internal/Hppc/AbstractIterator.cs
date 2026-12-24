namespace Lucene.Internal.Hppc;

/// <summary>
/// <para>
/// Simplifies the implementation of iterators a bit. Modeled loosely after Google Guava's API.
/// </para>
/// <para>
/// Forked from com.carrotsearch.hppc.AbstractIterator
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class AbstractIterator<E> : JavaIteratorAdapter<E>, IPeekableEnumerator<E>
    where E : class
{
    private static readonly int NOT_CACHED = 0;
    private static readonly int CACHED = 1;
    private static readonly int AT_END = 2;
    /// <summary>
    /// Current iterator state.
    /// </summary>
    private int state = NOT_CACHED;
    /// <summary>
    /// The next element to be returned from <see cref="Next()"/> if fetched.
    /// </summary>
    private E nextElement;

    public override bool HasNext()
    {
        if (state == NOT_CACHED)
        {
            state = CACHED;
            nextElement = Fetch();
        }

        return state == CACHED;
    }

    public override E Next()
    {
        if (!HasNext())
        {
            throw new NoSuchElementException();
        }

        state = NOT_CACHED;
        return nextElement;
    }

    /// <summary>
    /// Default implementation throws <see cref="NotSupportedException"/>.
    /// </summary>
    public virtual void Remove()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Fetch next element. The implementation must return <see cref="Done()"/> when all elements have been
    /// fetched.
    /// </summary>
    /// <returns>Returns the next value for the iterator or chain-calls <see cref="Done()"/>.</returns>
    protected abstract E Fetch();
    /// <summary>
    /// Call when done.
    /// </summary>
    /// <returns>Returns a unique sentinel value to indicate end-of-iteration.</returns>
    protected E Done()
    {
        state = AT_END;
        return null;
    }
}
