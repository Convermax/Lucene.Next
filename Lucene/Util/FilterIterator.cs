namespace Lucene.Util;

/// <summary>
/// An <see cref="IEnumerator{T}"/> implementation that filters elements with a boolean predicate.
/// </summary>
/// <typeparam name="T">generic parameter for this iterator instance: this iterator implements <see cref="IEnumerator{T}">Iterator&lt;T&gt;</see></typeparam>
/// <typeparam name="InnerT">generic parameter of the wrapped iterator, must be <c>T</c> or extend
///     <c>T</c></typeparam>
/// <remarks>
/// <para>See <c>PredicateFunction</c></para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class FilterIterator<T, InnerT> : JavaIteratorAdapter<T>, IPeekableEnumerator<T>
    where InnerT : T
    where T : notnull
{
    private readonly IEnumerator<InnerT> iterator;
    private T next = default(T);
    private bool nextIsSet = false;

    /// <summary>
    /// returns true, if this element should be returned by <see cref="Next()"/>.
    /// </summary>
    protected abstract bool PredicateFunction(InnerT @object);
    public FilterIterator(IEnumerator<InnerT> baseIterator)
    {
        this.iterator = baseIterator;
    }

    public override bool HasNext()
    {
        return nextIsSet || SetNext();
    }

    public override T Next()
    {
        if (!HasNext())
        {
            throw new NoSuchElementException();
        }

        if (Asserts.Enabled && !nextIsSet)
            throw new InvalidOperationException("nextIsSet");
        try
        {
            return next;
        }
        finally
        {
            nextIsSet = false;
            next = default(T);
        }
    }

    public void Remove()
    {
        throw new NotSupportedException();
    }

    private bool SetNext()
    {
        while (iterator.MoveNext())
        {
            InnerT @object = iterator.Current;
            if (PredicateFunction(@object))
            {
                next = @object;
                nextIsSet = true;
                return true;
            }
        }

        return false;
    }
}
