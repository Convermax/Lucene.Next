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

namespace Lucene.Util;
public abstract class FilterIterator<T, InnerT> : Java2CSAdapterIterator<T>, IPeekableEnumerator<T>
    where InnerT: T
    where T: notnull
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