using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;
public interface IPeekableEnumerator<out T>: IEnumerator<T>
{
    bool HasNext();
    T Next();
}
public class PeekableEnumerator<T> : IPeekableEnumerator<T>
{
    private IEnumerator<T> enumerator;
    bool checkedNext = false;
    bool hasNext = false;
    T nextCurrent;

    public PeekableEnumerator(IEnumerator<T> enumerator)
    {
        this.enumerator = enumerator;
    }

    public T Current { get; private set; }

    object IEnumerator.Current => Current;

    public void Dispose()
    {
        enumerator.Dispose();
    }

    public bool HasNext()
    {
        if (!checkedNext)
        {
            hasNext = enumerator.MoveNext();
            checkedNext = true;
            if (!hasNext)
            {
                nextCurrent = default;
                return hasNext;
            }
            nextCurrent = enumerator.Current;
        }
        return hasNext;
    }

    public bool MoveNext()
    {
        if (checkedNext)
        {
            if (!hasNext)
                return false;
            Current = nextCurrent;
            checkedNext = false;
            return true;
        }
        var res = enumerator.MoveNext();
        Current = enumerator.Current;
        return res;
    }

    public T Next()
    {
        if (!MoveNext())
            throw new Exception();
        return Current;
    }

    public void Reset()
    {
        enumerator.Reset();
    }
}
public static class PeekableEnumeratorUtils
{
    public static IPeekableEnumerator<T> AsPeekable<T>(this IEnumerator<T> enumerator)
    {
        return enumerator is IPeekableEnumerator<T> peekable
            ? peekable
            : new PeekableEnumerator<T>(enumerator);
    } 
}

