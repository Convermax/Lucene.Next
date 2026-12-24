using J2N;

namespace Lucene.Util;

public abstract class FilterIterator<T, InnerT> : Java2CSAdapterIterator<T>, IPeekableEnumerator<T>
    where InnerT : T
    where T : notnull
{
    private readonly IEnumerator<InnerT> iterator;
    private T next = default(T);
    private bool nextIsSet = false;

    /// <summary>
    /// returns true, if this element should be returned by {@link #next()}.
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

        if (Asserts.Enabled && !(nextIsSet))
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
