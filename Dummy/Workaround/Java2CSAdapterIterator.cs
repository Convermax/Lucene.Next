using System.Collections;

namespace J2N;

public abstract class Java2CSAdapterIterator<T> : IPeekableEnumerator<T>, IEnumerator<T>
{
    public T Current { get; internal set; }

    object IEnumerator.Current => Current;

    public abstract bool HasNext();
    public abstract T Next();
    public bool MoveNext()
    {
        if (!HasNext())
            return false;

        Current = Next();
        return true;
    }

    public virtual void Dispose()
    {
    }

    public virtual void Reset()
    {
        throw new NotImplementedException();
    }
}
