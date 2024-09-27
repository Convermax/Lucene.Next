using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using System.Collections;

namespace Lucene.Internal.Hppc;
public abstract class AbstractIterator<E> : IEnumerator<E>
    where E: class
{
    private static readonly int NOT_CACHED = 0;
    private static readonly int CACHED = 1;
    private static readonly int AT_END = 2;
    /// <summary>
    /// Current iterator state.
    /// </summary>
    private int state = NOT_CACHED;
    /// <summary>
    /// The next element to be returned from {@link #next()} if fetched.
    /// </summary>
    private E nextElement;

    public E Current => throw new NotImplementedException();

    object IEnumerator.Current => throw new NotImplementedException();

    public virtual bool HasNext()
    {
        if (state == NOT_CACHED)
        {
            state = CACHED;
            nextElement = Fetch();
        }

        return state == CACHED;
    }

    public virtual E Next()
    {
        if (!HasNext())
        {
            throw new NoSuchElementException();
        }

        state = NOT_CACHED;
        return nextElement;
    }

    /// <summary>
    /// Default implementation throws {@link UnsupportedOperationException}.
    /// </summary>
    public virtual void Remove()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Fetch next element. The implementation must return {@link #done()} when all elements have been
    /// fetched.
    /// </summary>
    /// <returns>Returns the next value for the iterator or chain-calls {@link #done()}.</returns>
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

    public bool MoveNext()
    {
        throw new NotImplementedException();
    }

    public void Reset()
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        throw new NotImplementedException();
    }
}