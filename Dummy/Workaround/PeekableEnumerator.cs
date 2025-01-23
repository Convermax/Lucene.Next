using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;
public interface IPeekableEnumerator<T>: IEnumerator<T>
{
    bool HasNext();
}
public class PeekableEnumerator<T> : IPeekableEnumerator<T>
{
    private IEnumerator<T> enumerator;

    public PeekableEnumerator(IEnumerator<T> enumerator)
    {
        this.enumerator = enumerator;
    }

    public T Current => throw new NotImplementedException();

    object IEnumerator.Current => throw new NotImplementedException();

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public bool HasNext()
    {
        throw new NotImplementedException();
    }

    public bool MoveNext()
    {
        throw new NotImplementedException();
    }

    public void Reset()
    {
        throw new NotImplementedException();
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

